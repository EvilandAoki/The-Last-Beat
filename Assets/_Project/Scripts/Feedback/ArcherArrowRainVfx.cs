using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Lluvia de flechas del arquero (K4), siguiendo el video de referencia:
    ///  - Al soltar: una flecha con estela dorada sube hacia el cielo.
    ///  - En el blanco: un aro rojo crece por el suelo hasta el radio del ataque y se queda encendido como aviso.
    ///  - Pasado el tiempo de aviso: las flechas caen dentro del aro durante un momento, cada una con su estela, se
    ///    clavan levantando polvo y se quedan ahí un rato antes de desaparecer. El aro se apaga al caer la última.
    /// Solo dibuja: el daño es de la IA del arquero. Sin IA (Play With Animation) el aro sale al soltar la flecha,
    /// unos metros por delante del arquero, que es como se ve en la escena de prueba. Con IA, esta apaga
    /// Play With Animation y llama a <see cref="Play"/> con el centro, el radio y el tiempo de aviso de verdad;
    /// si otro componente ya dibuja el aviso del suelo, apaga también Draw Ring.
    /// Vive en la raíz de efectos suelta (DetachedEffects): la lluvia cae aunque el arquero muera antes.
    /// </summary>
    public class ArcherArrowRainVfx : MonoBehaviour
    {
        [SerializeField] private ArcherBowVisual bow;
        [Tooltip("La flecha que sube al soltar.")]
        [SerializeField] private ArrowFlightVfx skyArrow;
        [Tooltip("Padre del aro, las flechas y el polvo. Play lo coloca en el centro del círculo.")]
        [SerializeField] private Transform rainRoot;
        [Tooltip("Quad plano con la textura del aro. Se apaga solo cuando no hay lluvia.")]
        [SerializeField] private Renderer ring;
        [Tooltip("Flechas que caen: partículas con la malla de la flecha clavada.")]
        [SerializeField] private ParticleSystem arrows;
        [SerializeField] private ParticleSystem dust;

        [Header("Lluvia")]
        [Tooltip("Radio del círculo en metros (tabla de combate: 2,5).")]
        [SerializeField, Min(0.5f)] private float radius = 2.5f;
        [Tooltip("Segundos entre que aparece el aro y caen las primeras flechas (tabla de combate: 1,2).")]
        [SerializeField, Min(0.1f)] private float warningTime = 1.2f;
        [Tooltip("Segundos durante los que siguen cayendo flechas.")]
        [SerializeField, Min(0.1f)] private float rainDuration = 0.7f;
        [SerializeField, Min(1)] private int arrowCount = 36;
        [Tooltip("Lo que tarda cada flecha en bajar. Debe coincidir con el del sistema de partículas (lo pone el menú).")]
        [SerializeField, Min(0.05f)] private float fallTime = 0.25f;

        [Header("Sin IA")]
        [Tooltip("El aro y la lluvia salen solos al soltar la flecha. Apágalo si la IA llama a Play por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;
        [Tooltip("Metros por delante del arquero donde cae la lluvia cuando sale sola.")]
        [SerializeField, Min(0f)] private float previewDistance = 5f;
        [SerializeField, Min(1f)] private float skyArrowSpeed = 34f;
        [SerializeField, Min(1f)] private float skyArrowDistance = 15f;

        [Header("Aro")]
        [Tooltip("Apágalo si el aviso del suelo lo dibuja otro componente.")]
        [SerializeField] private bool drawRing = true;
        [SerializeField, Min(0.01f)] private float ringGrowTime = 0.25f;
        [SerializeField, Min(0.01f)] private float ringFadeTime = 0.35f;
        [Tooltip("Parte del quad que ocupa el aro en su textura: con ella el filo cae justo en el radio.")]
        [SerializeField, Range(0.1f, 1f)] private float ringTextureRadius = 0.86f;
        [Tooltip("Altura sobre el suelo, para que no parpadee contra el piso.")]
        [SerializeField] private float groundOffset = 0.05f;
        [SerializeField] private Color ringColor = Color.white;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Vector3 center;
        private float currentRadius;
        private float currentWarning;
        private float startTime;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => running && drawRing && ring != null && ring.gameObject.activeSelf;

        private bool running;

        public float Radius
        {
            get { return radius; }
            set { radius = Mathf.Max(0.5f, value); }
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (ring != null) ring.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (bow != null) bow.Released += OnReleased;
        }

        private void OnDisable()
        {
            if (bow != null) bow.Released -= OnReleased;
            running = false;
            if (ring != null) ring.gameObject.SetActive(false);
        }

        private void OnReleased()
        {
            if (bow == null || bow.Shot != ArcherShot.Sky) return;

            // La flecha que sube va siempre con la animación.
            Transform spawn = bow.ArrowSpawn;
            if (skyArrow != null && spawn != null)
                skyArrow.Launch(spawn.position, spawn.position + spawn.forward * skyArrowDistance, skyArrowSpeed, false);

            if (!playWithAnimation) return;
            Vector3 forward = bow.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Play(bow.transform.position + forward * previewDistance, radius, warningTime);
        }

        /// <summary>
        /// Aro y lluvia en ese punto del suelo. El aro crece al llamar y las primeras flechas caen "secondsToFall"
        /// segundos después. Si ya había una lluvia en marcha, la reemplaza.
        /// </summary>
        public void Play(Vector3 groundCenter, float circleRadius, float secondsToFall)
        {
            center = groundCenter;
            currentRadius = Mathf.Max(0.5f, circleRadius);
            currentWarning = Mathf.Max(0f, secondsToFall);
            startTime = Time.time;
            running = true;

            if (rainRoot != null) rainRoot.SetPositionAndRotation(center, Quaternion.identity);
            if (ring != null)
            {
                ring.gameObject.SetActive(drawRing);
                if (drawRing) ApplyRing(0f, currentWarning + rainDuration);   // ya en su sitio en este mismo frame
            }

            // Las flechas nacen arriba y tardan fallTime en bajar: se adelantan para clavarse justo al acabar el aviso.
            Restart(arrows, Mathf.Max(0f, currentWarning - fallTime));
            Restart(dust, currentWarning);
        }

        /// <summary>Corta la lluvia en marcha (el arquero aturdido o muerto antes de soltarla): apaga el aro y borra las flechas.</summary>
        public void Cancel()
        {
            if (!running) return;
            running = false;
            if (ring != null) ring.gameObject.SetActive(false);
            if (arrows != null) arrows.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Restart(ParticleSystem system, float delay)
        {
            if (system == null) return;
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.startDelay = delay;
            main.duration = rainDuration;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.radius = currentRadius * 0.92f;   // un poco hacia dentro: ninguna flecha queda sobre el filo

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = arrowCount / rainDuration;

            system.Play(true);
        }

        private void Update()
        {
            if (!running) return;

            float elapsed = Time.time - startTime;
            float end = currentWarning + rainDuration;
            if (elapsed >= end + ringFadeTime)
            {
                running = false;
                if (ring != null) ring.gameObject.SetActive(false);
                return;
            }

            if (ring != null && drawRing) ApplyRing(elapsed, end);
        }

        /// <summary>Crece rápido al aparecer, se queda mientras caen las flechas y se apaga al final.</summary>
        private void ApplyRing(float elapsed, float end)
        {
            float grow = Mathf.Clamp01(elapsed / ringGrowTime);
            grow = 1f - (1f - grow) * (1f - grow) * (1f - grow);
            float alpha = elapsed < end ? 1f : 1f - Mathf.Clamp01((elapsed - end) / ringFadeTime);

            float diameter = Mathf.Lerp(0.06f, 1f, grow) * currentRadius * 2f / ringTextureRadius;
            Transform quad = ring.transform;
            quad.SetPositionAndRotation(center + Vector3.up * groundOffset, Quaternion.Euler(90f, 0f, 0f));
            quad.localScale = new Vector3(diameter, diameter, 1f);

            Color color = ringColor;
            color.a *= alpha;
            ring.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            ring.SetPropertyBlock(block);
        }
    }
}
