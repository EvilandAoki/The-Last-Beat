using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto del Mazazo del bruto (K4), siguiendo el video de referencia. Escucha a BruteAttackVisual, que sabe en
    /// qué momento del ataque va el Animator:
    ///  - Mientras levanta y sostiene la maza: un círculo rojo en el suelo que se va encendiendo hasta el instante
    ///    del golpe. Es el aviso que el jugador lee para esquivar.
    ///  - Al bajar: la maza deja una estela.
    ///  - Al golpear: onda que se abre por el suelo, grietas que salen al rojo y se enfrían, polvo, escombros y una
    ///    sacudida de cámara.
    /// Solo dibuja: el daño y el empujón son de la IA del bruto. Sin IA (Play With Animation) el círculo sale delante
    /// del bruto y el golpe cae donde toca la maza, que es como se ve en la escena de prueba. Con IA, esta llama a
    /// <see cref="Aim"/> con el centro de verdad; si lleva su propio reloj, apaga Play With Animation y llama a
    /// <see cref="Play"/>. Si el aviso del suelo lo dibuja otro componente (A1), se apaga Draw Warning.
    /// Vive en la raíz de efectos suelta (DetachedEffects): las grietas y el polvo se quedan aunque el bruto muera.
    /// </summary>
    public class BruteSmashVfx : MonoBehaviour
    {
        [SerializeField] private BruteAttackVisual brute;

        [Header("Aviso")]
        [Tooltip("Quad plano con el borde del círculo.")]
        [SerializeField] private Renderer warningRing;
        [Tooltip("Quad plano con el relleno, que se va encendiendo.")]
        [SerializeField] private Renderer warningFill;

        [Header("Golpe")]
        [Tooltip("Padre de la onda, las grietas y las partículas. Play lo coloca en el punto del golpe.")]
        [SerializeField] private Transform impactRoot;
        [SerializeField] private Renderer shockwave;
        [SerializeField] private Renderer cracks;
        [Tooltip("Polvo del golpe. Sus hijos (escombros y destello) salen con él.")]
        [SerializeField] private ParticleSystem burst;
        [Tooltip("Estela de la cabeza de la maza mientras baja.")]
        [SerializeField] private TrailRenderer maceTrail;

        [Header("Mazazo")]
        [Tooltip("Radio del círculo en metros.")]
        [SerializeField, Min(0.5f)] private float radius = 3.5f;
        [Tooltip("Metros por delante del bruto donde cae la maza.")]
        [SerializeField, Min(0f)] private float reach = 1.03f;
        [Tooltip("El aviso y el golpe salen solos con la animación. Apágalo si la IA llama a Play por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;
        [Tooltip("Apágalo si el aviso del suelo lo dibuja otro componente.")]
        [SerializeField] private bool drawWarning = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Círculo de aviso")]
        [Tooltip("Parte del quad que ocupa el círculo en su textura: con ella el borde cae justo en el radio.")]
        [SerializeField, Range(0.1f, 1f)] private float ringTextureRadius = 0.86f;
        [Tooltip("Altura sobre el suelo, para que no parpadee contra el piso.")]
        [SerializeField] private float groundOffset = 0.05f;
        [Tooltip("Lo que se ve el borde al empezar el aviso y en el instante del golpe.")]
        [SerializeField, Range(0f, 1f)] private float alphaAtStart = 0.55f;
        [SerializeField, Range(0f, 1f)] private float alphaAtHit = 1f;
        [Tooltip("Lo que se ve el relleno al empezar el aviso. En el instante del golpe llega a 1.")]
        [SerializeField, Range(0f, 1f)] private float fillAtStart = 0.2f;
        [Tooltip("Segundos que tarda el círculo en apagarse después del golpe.")]
        [SerializeField, Min(0.01f)] private float warningFade = 0.2f;
        [SerializeField] private Color warningColor = Color.white;

        [Header("Onda y grietas")]
        [SerializeField, Min(0.05f)] private float shockwaveTime = 0.45f;
        [Tooltip("Hasta dónde llega la onda, en radios del círculo.")]
        [SerializeField, Min(0.1f)] private float shockwaveReach = 1.15f;
        [SerializeField] private Color shockwaveColor = new Color(1f, 0.86f, 0.62f, 0.9f);
        [Tooltip("Tamaño de las grietas, en radios del círculo.")]
        [SerializeField, Min(0.1f)] private float cracksSize = 0.85f;
        [Tooltip("Segundos que aguantan las grietas antes de empezar a borrarse: siguen ahí cuando saca la maza.")]
        [SerializeField, Min(0f)] private float cracksHold = 3f;
        [SerializeField, Min(0.05f)] private float cracksFade = 1.2f;
        [Tooltip("Segundos que tardan las grietas en pasar del rojo vivo al color frío.")]
        [SerializeField, Min(0.05f)] private float cracksCoolTime = 0.55f;
        [SerializeField] private Color cracksHot = new Color(1f, 0.62f, 0.24f, 1f);
        [SerializeField] private Color cracksCold = new Color(0.1f, 0.07f, 0.06f, 0.85f);

        [Header("Estela de la maza (momentos del clip, de 0 a 1)")]
        [SerializeField, Range(0f, 1f)] private float trailFrom = 0.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Vector3 aimPoint;
        private bool hasAimPoint;
        private bool wasSmashing;
        private bool landed;

        private Vector3 warningCentre;
        private float warningEdge;
        private float warningInside;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => warningShown > 0f;

        private float warningShown;

        private Vector3 hitCentre;
        private float hitRadius;
        private float hitTime;
        private bool playing;

        public float Radius
        {
            get { return radius; }
            set { radius = Mathf.Max(0.5f, value); }
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            HideWarning();
            HideImpact();
            if (maceTrail != null) maceTrail.emitting = false;
        }

        private void OnEnable()
        {
            if (brute != null) brute.SmashLanded += OnLanded;
        }

        private void OnDisable()
        {
            if (brute != null) brute.SmashLanded -= OnLanded;
            playing = false;
            landed = false;
            warningShown = 0f;
            HideWarning();
            HideImpact();
        }

        /// <summary>
        /// Centro del círculo en el suelo para este Mazazo. La IA lo llama al empezar el ataque, o cada frame si el
        /// círculo sigue al blanco. Se olvida cuando el ataque termina.
        /// </summary>
        public void Aim(Vector3 groundCentre)
        {
            aimPoint = groundCentre;
            hasAimPoint = true;
        }

        /// <summary>Golpe en ese punto del suelo: onda, grietas, polvo, escombros y sacudida.</summary>
        public void Play(Vector3 groundCentre, float circleRadius)
        {
            hitCentre = groundCentre;
            hitRadius = Mathf.Max(0.5f, circleRadius);
            hitTime = Time.time;
            playing = true;

            if (impactRoot != null) impactRoot.SetPositionAndRotation(groundCentre, Quaternion.identity);
            if (shockwave != null) shockwave.gameObject.SetActive(true);
            if (cracks != null)
            {
                // Cada golpe deja las grietas giradas de otra forma.
                cracks.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                cracks.gameObject.SetActive(true);
            }

            ApplyImpact(0f);

            if (burst != null)
            {
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.ShapeModule shape = burst.shape;
                shape.radius = hitRadius * 0.3f;   // el polvo nace cerca del centro y corre hacia el borde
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
            // El evento llega mientras el Animator avanza. El golpe se dibuja en el LateUpdate de este mismo frame,
            // cuando la maza ya está en su pose final: así las grietas quedan justo debajo de ella.
            landed = true;
        }

        private void LateUpdate()
        {
            if (landed)
            {
                landed = false;
                if (brute != null && playWithAnimation) Play(Centre(true), radius);
            }

            bool smashing = brute != null && brute.isActiveAndEnabled && brute.Phase == BrutePhase.Smash;
            if (wasSmashing && !smashing) hasAimPoint = false;
            wasSmashing = smashing;

            if (maceTrail != null)
            {
                bool swinging = smashing && brute.PhaseTime >= trailFrom && brute.PhaseTime <= brute.SmashHitAt + 0.03f;
                if (maceTrail.emitting != swinging) maceTrail.emitting = swinging;
            }

            bool warning = smashing && drawWarning && brute.Windup01 < 1f && (playWithAnimation || hasAimPoint);
            if (warning)
            {
                // El borde marca toda la zona desde el principio; el relleno se va encendiendo hasta el golpe.
                float t = brute.Windup01;
                warningCentre = Centre(false) + Vector3.up * groundOffset;
                warningEdge = Mathf.Lerp(alphaAtStart, alphaAtHit, t);
                warningInside = Mathf.Lerp(fillAtStart, 1f, t * t);
                warningShown = 1f;
            }
            else if (warningShown > 0f)
            {
                // Tras el golpe, o si el ataque se corta, el círculo se apaga en un momento y no de golpe.
                warningShown = Mathf.MoveTowards(warningShown, 0f, Time.deltaTime / warningFade);
            }

            if (warningShown <= 0f)
            {
                HideWarning();
                return;
            }

            float diameter = radius * 2f / ringTextureRadius;
            Place(warningRing, warningCentre, diameter, warningColor, warningEdge * warningShown);
            Place(warningFill, warningCentre + Vector3.up * 0.005f, diameter, warningColor, warningInside * warningShown);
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

        /// <summary>La onda se abre rápido y se apaga; las grietas salen al rojo, se enfrían, aguantan y se borran.</summary>
        private void ApplyImpact(float elapsed)
        {
            if (shockwave != null && shockwave.gameObject.activeSelf)
            {
                float w = Mathf.Clamp01(elapsed / shockwaveTime);
                float eased = 1f - (1f - w) * (1f - w);
                float diameter = Mathf.Lerp(0.25f, shockwaveReach, eased) * hitRadius * 2f / ringTextureRadius;
                Place(shockwave, hitCentre + Vector3.up * (groundOffset + 0.02f), diameter, shockwaveColor, 1f - w);
                if (w >= 1f) shockwave.gameObject.SetActive(false);
            }

            if (cracks != null && cracks.gameObject.activeSelf)
            {
                float fade = elapsed <= cracksHold ? 1f : 1f - Mathf.Clamp01((elapsed - cracksHold) / cracksFade);
                Color color = Color.Lerp(cracksHot, cracksCold, Mathf.Clamp01(elapsed / cracksCoolTime));
                Place(cracks, hitCentre + Vector3.up * groundOffset, hitRadius * 2f * cracksSize, color, fade);
                if (fade <= 0f) cracks.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Centro del círculo: el punto que dio la IA o, si no hay, delante del bruto. Con atMace (en el instante del
        /// golpe) es el suelo que queda debajo de la cabeza de la maza.
        /// </summary>
        private Vector3 Centre(bool atMace)
        {
            if (hasAimPoint) return aimPoint;

            Transform owner = brute.transform;
            Transform mace = brute.MaceHead;
            if (atMace && mace != null) return new Vector3(mace.position.x, owner.position.y, mace.position.z);

            Vector3 forward = owner.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            return owner.position + forward * reach;
        }

        /// <summary>Enciende el quad, lo deja en ese punto con ese tamaño (conserva su giro) y le pone color.</summary>
        private void Place(Renderer quad, Vector3 position, float size, Color color, float alpha)
        {
            if (quad == null) return;
            if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);

            Transform target = quad.transform;
            target.position = position;
            target.localScale = new Vector3(size, size, 1f);

            color.a *= alpha;
            quad.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            quad.SetPropertyBlock(block);
        }

        private void HideWarning()
        {
            if (warningRing != null && warningRing.gameObject.activeSelf) warningRing.gameObject.SetActive(false);
            if (warningFill != null && warningFill.gameObject.activeSelf) warningFill.gameObject.SetActive(false);
        }

        private void HideImpact()
        {
            if (shockwave != null && shockwave.gameObject.activeSelf) shockwave.gameObject.SetActive(false);
            if (cracks != null && cracks.gameObject.activeSelf) cracks.gameObject.SetActive(false);
        }
    }
}
