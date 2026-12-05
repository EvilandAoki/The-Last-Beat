using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Golpe de Gromm contra el suelo, en ocre: onda que corre hasta el radio del ataque, grietas que se enfrían,
    /// polvo, escombros y sacudida de cámara. El prefab lleva dos: uno para el Golpe de compás (2,5 m) y otro para el
    /// Temblor (4 m), que además enciende los puños mientras los sostiene en alto. Solo dibuja: el daño, la
    /// provocación y el aturdimiento son de la IA.
    ///
    /// Con Play With Animation sale solo cuando el puño toca el suelo. Si la IA lleva su propio reloj: apagarlo y
    /// llamar a Play(centro, radio). Aim(punto) mueve el centro sin apagarlo.
    /// </summary>
    public class GrommSlamVfx : MonoBehaviour
    {
        public enum Attack
        {
            BeatStrike,
            Quake,
        }

        [SerializeField] private GrommAttackVisual gromm;
        [Tooltip("Cuál de sus dos golpes dibuja este componente.")]
        [SerializeField] private Attack attack = Attack.BeatStrike;

        [Header("Golpe")]
        [Tooltip("Padre de la onda, las grietas y las partículas. Play lo coloca en el punto del golpe.")]
        [SerializeField] private Transform impactRoot;
        [SerializeField] private Renderer shockwave;
        [SerializeField] private Renderer cracks;
        [Tooltip("Polvo del golpe. Sus hijos (escombros y destello) salen con él.")]
        [SerializeField] private ParticleSystem burst;

        [Header("Puños encendidos (solo el Temblor)")]
        [SerializeField] private Renderer glowLeft;
        [SerializeField] private Renderer glowRight;
        [SerializeField, Min(0.1f)] private float glowSize = 1.2f;
        [SerializeField] private Color glowColor = new Color(1f, 0.74f, 0.3f, 0.9f);
        [Tooltip("Segundos que tarda el brillo en apagarse tras el golpe o si el ataque se corta.")]
        [SerializeField, Min(0.01f)] private float glowFade = 0.15f;

        [Header("Ajustes")]
        [Tooltip("Radio del ataque en metros (tabla de #42: 2,5 el Golpe de compás y 4 el Temblor).")]
        [SerializeField, Min(0.5f)] private float radius = 2.5f;
        [Tooltip("El golpe sale solo con la animación. Apágalo si la IA llama a Play por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool shakeCamera = true;
        [Tooltip("Sacudida grande (el Temblor) o corta (el Golpe de compás).")]
        [SerializeField] private bool bigShake;
        [Tooltip("Parte del quad que ocupa el círculo en la textura de la onda.")]
        [SerializeField, Range(0.1f, 1f)] private float ringTextureRadius = 0.86f;
        [Tooltip("Altura sobre el suelo, para que no parpadee contra el piso.")]
        [SerializeField] private float groundOffset = 0.05f;

        [Header("Onda y grietas")]
        [SerializeField, Min(0.05f)] private float shockwaveTime = 0.4f;
        [Tooltip("Hasta dónde llega la onda, en radios del ataque.")]
        [SerializeField, Min(0.1f)] private float shockwaveReach = 1f;
        [SerializeField] private Color shockwaveColor = new Color(1f, 0.8f, 0.42f, 0.9f);
        [Tooltip("Tamaño de las grietas, en radios del ataque.")]
        [SerializeField, Min(0.1f)] private float cracksSize = 0.7f;
        [Tooltip("Segundos que aguantan las grietas antes de empezar a borrarse.")]
        [SerializeField, Min(0f)] private float cracksHold = 0.5f;
        [SerializeField, Min(0.05f)] private float cracksFade = 0.45f;
        [Tooltip("Segundos que tardan las grietas en pasar del ocre encendido al color frío.")]
        [SerializeField, Min(0.05f)] private float cracksCoolTime = 0.4f;
        [SerializeField] private Color cracksHot = new Color(1f, 0.76f, 0.32f, 1f);
        [SerializeField] private Color cracksCold = new Color(0.2f, 0.13f, 0.06f, 0.85f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Vector3 aimPoint;
        private bool hasAimPoint;
        private bool landed;
        private bool landedLeft;
        private float glowShown;
        private float glowLevel;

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
            HideImpact();
            HideGlow();
        }

        private void OnEnable()
        {
            if (gromm == null) return;
            gromm.BeatStruck += OnBeatStruck;
            gromm.QuakeLanded += OnQuakeLanded;
        }

        private void OnDisable()
        {
            if (gromm != null)
            {
                gromm.BeatStruck -= OnBeatStruck;
                gromm.QuakeLanded -= OnQuakeLanded;
            }

            playing = false;
            landed = false;
            glowShown = 0f;
            HideImpact();
            HideGlow();
        }

        /// <summary>Centro del próximo golpe, sobre el suelo. Vale hasta que el golpe sale.</summary>
        public void Aim(Vector3 groundCentre)
        {
            aimPoint = groundCentre;
            hasAimPoint = true;
        }

        /// <summary>Dibuja el golpe ya: onda, grietas, polvo, escombros y sacudida.</summary>
        public void Play(Vector3 groundCentre, float attackRadius)
        {
            if (block == null) block = new MaterialPropertyBlock();
            hitCentre = groundCentre;
            hitRadius = Mathf.Max(0.5f, attackRadius);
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
                burst.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                ParticleSystem.ShapeModule shape = burst.shape;
                shape.radius = hitRadius * 0.3f;   // el polvo nace cerca del centro y corre hacia el borde
                burst.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundCentre, bigShake ? settings.shakeExplosion : settings.shakeHeavy, bigShake, settings);
            }
        }

        private void OnBeatStruck(bool withLeft)
        {
            if (attack != Attack.BeatStrike) return;
            // El evento llega mientras el Animator avanza. El golpe se dibuja en el LateUpdate de este mismo frame,
            // cuando el puño ya está en su pose final: así las grietas quedan justo debajo de él.
            landed = true;
            landedLeft = withLeft;
        }

        private void OnQuakeLanded()
        {
            if (attack == Attack.Quake) landed = true;
        }

        private void LateUpdate()
        {
            if (landed)
            {
                landed = false;
                if (gromm != null && playWithAnimation) Play(Centre(), radius);
                hasAimPoint = false;
            }

            if (attack != Attack.Quake || (glowLeft == null && glowRight == null)) return;

            // Los puños se encienden mientras los sube y los sostiene, y se apagan en cuanto golpean o se corta.
            bool charging = gromm != null && gromm.isActiveAndEnabled && gromm.Phase == GrommPhase.Quake && gromm.Windup01 < 1f;
            if (charging)
            {
                glowLevel = gromm.Windup01;
                glowShown = 1f;
            }
            else if (glowShown > 0f)
            {
                glowShown = Mathf.MoveTowards(glowShown, 0f, Time.deltaTime / glowFade);
            }

            if (glowShown <= 0f || gromm == null)
            {
                HideGlow();
                return;
            }

            float size = glowSize * Mathf.Lerp(0.35f, 1f, glowLevel);
            float alpha = Mathf.Lerp(0.25f, 1f, glowLevel) * glowShown;
            PlaceGlow(glowLeft, gromm.LeftFist, size, alpha);
            PlaceGlow(glowRight, gromm.RightFist, size, alpha);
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
            if (shockwave != null && shockwave.gameObject.activeSelf)
            {
                float w = Mathf.Clamp01(elapsed / shockwaveTime);
                float eased = 1f - (1f - w) * (1f - w);
                float diameter = Mathf.Lerp(0.2f, shockwaveReach, eased) * hitRadius * 2f / ringTextureRadius;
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

        /// <summary>Donde cae el golpe: el punto de Aim o, si no hay, debajo del puño (o entre los dos, en el Temblor).</summary>
        private Vector3 Centre()
        {
            if (hasAimPoint) return aimPoint;

            Transform owner = gromm.transform;
            Transform left = gromm.LeftFist;
            Transform right = gromm.RightFist;
            Vector3 point = owner.position + GroundQuad.Flat(owner.forward) * 0.75f;
            if (attack == Attack.Quake && left != null && right != null) point = (left.position + right.position) * 0.5f;
            else if (landedLeft && left != null) point = left.position;
            else if (!landedLeft && right != null) point = right.position;
            return GroundQuad.OnGround(point, owner);
        }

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

        private void PlaceGlow(Renderer quad, Transform fist, float size, float alpha)
        {
            if (quad == null || fist == null) return;
            if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);

            Transform target = quad.transform;
            target.position = fist.position;
            Camera view = Camera.main;
            if (view != null) target.rotation = view.transform.rotation;
            target.localScale = new Vector3(size, size, 1f);

            Color color = glowColor;
            color.a *= alpha;
            quad.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            quad.SetPropertyBlock(block);
        }

        private void HideImpact()
        {
            if (shockwave != null && shockwave.gameObject.activeSelf) shockwave.gameObject.SetActive(false);
            if (cracks != null && cracks.gameObject.activeSelf) cracks.gameObject.SetActive(false);
        }

        private void HideGlow()
        {
            if (glowLeft != null && glowLeft.gameObject.activeSelf) glowLeft.gameObject.SetActive(false);
            if (glowRight != null && glowRight.gameObject.activeSelf) glowRight.gameObject.SetActive(false);
        }
    }
}
