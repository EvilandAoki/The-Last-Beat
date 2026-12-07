using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto del Salto de Varkas (K4), siguiendo el video de referencia. Escucha a VarkasAttackVisual:
    ///  - Aviso: un círculo rojo en el suelo, sobre el blanco, que crece hasta su tamaño mientras Varkas se agacha
    ///    y cuyo relleno se va encendiendo hasta que cae.
    ///  - Al caer: onda por el suelo, grietas que salen al rojo y se enfrían, polvo, escombros y sacudida de cámara.
    /// Solo dibuja: el daño y el movimiento son de la IA. Sin IA el círculo sale unos metros por delante de Varkas;
    /// con IA, esta llama a <see cref="Aim"/> con la posición de Lira o de Brasa antes de lanzar el ataque.
    /// <see cref="Target"/> es el punto donde tiene que caer: quien lo mueva lo lleva hasta ahí mientras está en el aire.
    /// Si el aviso lo dibuja otro componente (A1), se apaga Draw Warning.
    /// </summary>
    public class VarkasLeapVfx : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;

        [Header("Aviso")]
        [SerializeField] private Renderer warningRing;
        [SerializeField] private Renderer warningFill;

        [Header("Caída")]
        [Tooltip("Padre de la onda, las grietas y las partículas. Play lo coloca en el punto de la caída.")]
        [SerializeField] private Transform impactRoot;
        [SerializeField] private Renderer shockwave;
        [SerializeField] private Renderer cracks;
        [SerializeField] private ParticleSystem burst;

        [Header("Salto")]
        [Tooltip("Radio del círculo en metros (tabla de combate: 3).")]
        [SerializeField, Min(0.5f)] private float radius = 3f;
        [Tooltip("Sin blanco (escena de prueba): metros por delante de Varkas donde cae.")]
        [SerializeField, Min(0f)] private float reach = 4f;
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool drawWarning = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Aspecto")]
        [SerializeField, Range(0.1f, 1f)] private float ringTextureRadius = 0.86f;
        [SerializeField] private float groundOffset = 0.05f;
        [Tooltip("Parte del aviso que tarda el círculo en crecer hasta su tamaño.")]
        [SerializeField, Range(0.05f, 1f)] private float growPart = 0.4f;
        [SerializeField, Range(0f, 1f)] private float fillAtStart = 0.2f;
        [SerializeField, Min(0.01f)] private float warningFade = 0.2f;
        [SerializeField] private Color warningColor = Color.white;
        [SerializeField, Min(0.05f)] private float shockwaveTime = 0.45f;
        [SerializeField, Min(0.1f)] private float shockwaveReach = 1.25f;
        [SerializeField] private Color shockwaveColor = new Color(1f, 0.86f, 0.62f, 0.9f);
        [SerializeField, Min(0.1f)] private float cracksSize = 0.9f;
        [SerializeField, Min(0f)] private float cracksHold = 3f;
        [SerializeField, Min(0.05f)] private float cracksFade = 1.2f;
        [SerializeField, Min(0.05f)] private float cracksCoolTime = 0.55f;
        [SerializeField] private Color cracksHot = new Color(1f, 0.62f, 0.24f, 1f);
        [SerializeField] private Color cracksCold = new Color(0.1f, 0.07f, 0.06f, 0.85f);

        private Vector3 target;
        private Vector3 aimPoint;
        private bool hasAim;
        private bool wasLeaping;
        private bool landed;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => shown > 0f;

        private float shown;
        private float grown;
        private float inside;
        private Vector3 hitCentre;
        private float hitTime;
        private bool playing;

        public float Radius
        {
            get { return radius; }
            set { radius = Mathf.Max(0.5f, value); }
        }

        /// <summary>Centro del círculo del Salto en curso: donde tiene que caer.</summary>
        public Vector3 Target => target;

        private void Awake()
        {
            HideWarning();
            HideImpact();
        }

        private void OnEnable()
        {
            if (varkas != null) varkas.LeapLanded += OnLanded;
        }

        private void OnDisable()
        {
            if (varkas != null) varkas.LeapLanded -= OnLanded;
            playing = false;
            landed = false;
            shown = 0f;
            HideWarning();
            HideImpact();
        }

        /// <summary>Centro del círculo en el suelo. La IA lo llama antes de lanzar el ataque; se olvida cuando termina.</summary>
        public void Aim(Vector3 groundCentre)
        {
            aimPoint = groundCentre;
            hasAim = true;
        }

        /// <summary>Caída en ese punto del suelo: onda, grietas, polvo, escombros y sacudida.</summary>
        public void Play(Vector3 groundCentre)
        {
            hitCentre = groundCentre;
            hitTime = Time.time;
            playing = true;

            if (impactRoot != null) impactRoot.SetPositionAndRotation(groundCentre, Quaternion.identity);
            if (cracks != null) cracks.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            ApplyImpact(0f);

            if (burst != null)
            {
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.ShapeModule shape = burst.shape;
                shape.radius = radius * 0.3f;
                burst.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundCentre, settings.shakeExplosion, true, settings);
            }
        }

        private void OnLanded()
        {
            landed = true;
        }

        private void LateUpdate()
        {
            bool leaping = varkas != null && varkas.isActiveAndEnabled && varkas.Phase == VarkasPhase.Leap;
            if (leaping && !wasLeaping)
            {
                // El círculo se fija al empezar: el blanco puede salir de él.
                Transform owner = varkas.transform;
                target = hasAim ? GroundQuad.OnGround(aimPoint, owner) : owner.position + GroundQuad.Flat(owner.forward) * reach;
            }

            if (wasLeaping && !leaping) hasAim = false;
            wasLeaping = leaping;

            if (landed)
            {
                landed = false;
                if (varkas != null && playWithAnimation) Play(target);
            }

            if (leaping && drawWarning && varkas.Windup01 < 1f)
            {
                float t = varkas.Windup01;
                grown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / growPart));
                inside = Mathf.Lerp(fillAtStart, 1f, t * t);
                shown = 1f;
            }
            else if (shown > 0f)
            {
                shown = Mathf.MoveTowards(shown, 0f, Time.deltaTime / warningFade);
            }

            if (shown <= 0f)
            {
                HideWarning();
                return;
            }

            Vector3 ground = target + Vector3.up * groundOffset;
            float diameter = Mathf.Max(0.1f, radius * grown) * 2f / ringTextureRadius;
            GroundQuad.Place(warningRing, ground, diameter, warningColor, shown);
            GroundQuad.Place(warningFill, ground + Vector3.up * 0.005f, diameter, warningColor, inside * shown);
        }

        private void Update()
        {
            if (!playing) return;
            float elapsed = Time.time - hitTime;
            ApplyImpact(elapsed);
            if (elapsed >= Mathf.Max(shockwaveTime, cracksHold + cracksFade))
            {
                playing = false;
                HideImpact();
            }
        }

        private void ApplyImpact(float elapsed)
        {
            float w = Mathf.Clamp01(elapsed / shockwaveTime);
            if (w < 1f)
            {
                float eased = 1f - (1f - w) * (1f - w);
                GroundQuad.Place(shockwave, hitCentre + Vector3.up * (groundOffset + 0.02f),
                    Mathf.Lerp(0.25f, shockwaveReach, eased) * radius * 2f / ringTextureRadius, shockwaveColor, 1f - w);
            }
            else
            {
                GroundQuad.Hide(shockwave);
            }

            float fade = elapsed <= cracksHold ? 1f : 1f - Mathf.Clamp01((elapsed - cracksHold) / cracksFade);
            if (fade > 0f)
                GroundQuad.Place(cracks, hitCentre + Vector3.up * groundOffset, radius * 2f * cracksSize,
                    Color.Lerp(cracksHot, cracksCold, Mathf.Clamp01(elapsed / cracksCoolTime)), fade);
            else
                GroundQuad.Hide(cracks);
        }

        private void HideWarning()
        {
            GroundQuad.Hide(warningRing);
            GroundQuad.Hide(warningFill);
        }

        private void HideImpact()
        {
            GroundQuad.Hide(shockwave);
            GroundQuad.Hide(cracks);
        }
    }
}
