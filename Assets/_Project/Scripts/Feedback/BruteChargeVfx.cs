using TheLastBeat.Combat;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efectos de la Arremetida del bruto (K4), siguiendo el video de referencia. Escucha a BruteAttackVisual, que
    /// sabe en qué momento va el Animator:
    ///  - Aviso: una línea roja en el suelo que sale del bruto y crece hasta el final de la carrera, y polvo en el
    ///    pie con el que raspa el suelo.
    ///  - Carrera: polvareda que va dejando detrás. La línea se acorta por donde ya pasó.
    ///  - Choque contra un muro: polvo, escombros, grietas en el muro y sacudida de cámara.
    ///  - Aturdido: estrellas que le dan vueltas sobre la cabeza.
    /// Solo dibuja: mover al bruto, el daño y el aturdimiento son de su IA. Sin IA (Play With Animation) la línea
    /// sale hacia donde mira el bruto y el choque se dibuja justo delante de él, que es como se ve en la escena de
    /// prueba. Con IA, esta llama a <see cref="Aim"/> mientras apunta y cambia <see cref="Distance"/> si un muro
    /// acorta la carrera; para que el choque quede en el punto de contacto de verdad, apaga Play With Animation y
    /// llama a <see cref="PlayCrash"/>. Si el aviso del suelo lo dibuja otro componente (A1), se apaga Draw Warning.
    /// Vive en la raíz de efectos suelta (DetachedEffects): el polvo y las grietas se quedan aunque el bruto muera.
    /// </summary>
    public class BruteChargeVfx : MonoBehaviour
    {
        [SerializeField] private BruteAttackVisual brute;

        [Header("Aviso")]
        [Tooltip("Línea del suelo: LineRenderer de 2 puntos en espacio del mundo.")]
        [SerializeField] private LineRenderer lane;

        [Header("Polvo")]
        [Tooltip("Polvo del pie que raspa el suelo durante el aviso. Lo suelta este script con Emit.")]
        [SerializeField] private ParticleSystem scrapeDust;
        [Tooltip("Polvareda de la carrera: emite por distancia recorrida.")]
        [SerializeField] private ParticleSystem trailDust;
        [Tooltip("Hueso del pie que raspa (la punta del pie izquierdo).")]
        [SerializeField] private Transform scrapeFoot;

        [Header("Choque")]
        [Tooltip("Padre del polvo y las grietas del choque. PlayCrash lo coloca en el muro, con el eje Z saliendo de él.")]
        [SerializeField] private Transform crashRoot;
        [Tooltip("Polvo del choque. Sus hijos (escombros y destello) salen con él.")]
        [SerializeField] private ParticleSystem crashBurst;
        [SerializeField] private Renderer wallCracks;

        [Header("Aturdido")]
        [SerializeField] private Transform starsRoot;
        [SerializeField] private Transform[] stars = new Transform[0];
        [Tooltip("Hueso de la cabeza: las estrellas giran encima.")]
        [SerializeField] private Transform head;

        [Header("Arremetida")]
        [Tooltip("Metros que corre (tabla de combate: 10).")]
        [SerializeField, Min(1f)] private float distance = 10f;
        [Tooltip("La línea y el choque salen solos con la animación. Apágalo si la IA llama a PlayCrash por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;
        [Tooltip("Apágalo si el aviso del suelo lo dibuja otro componente.")]
        [SerializeField] private bool drawWarning = true;
        [SerializeField] private bool drawWallCracks = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Línea de aviso")]
        [Tooltip("Metros por delante del bruto donde empieza la línea.")]
        [SerializeField, Min(0f)] private float lineStart = 0.6f;
        [Tooltip("Altura sobre el suelo, para que no parpadee contra el piso.")]
        [SerializeField] private float groundOffset = 0.06f;
        [SerializeField, Min(0.01f)] private float laneWidth = 0.3f;
        [Tooltip("Momentos del aviso (0 a 1) entre los que la línea crece desde el bruto hasta el final de la carrera.")]
        [SerializeField, Range(0f, 1f)] private float growFrom = 0.1f;
        [SerializeField, Range(0f, 1f)] private float growTo = 0.45f;
        [SerializeField, Range(0f, 1f)] private float alphaAtStart = 0.6f;
        [SerializeField, Range(0f, 1f)] private float alphaAtRun = 1f;
        [SerializeField] private Color laneColor = Color.white;

        [Header("Polvo del aviso (momentos del clip, de 0 a 1)")]
        [SerializeField, Range(0f, 1f)] private float scrapeFrom = 0.37f;
        [SerializeField, Range(0f, 1f)] private float scrapeTo = 0.77f;
        [SerializeField, Min(0.01f)] private float scrapeInterval = 0.07f;
        [SerializeField, Min(1)] private int scrapeCount = 2;

        [Header("Choque sin IA")]
        [Tooltip("Metros por delante del bruto donde queda el muro.")]
        [SerializeField, Min(0f)] private float crashReach = 1f;
        [Tooltip("Altura del golpe contra el muro.")]
        [SerializeField, Min(0f)] private float crashHeight = 1.4f;

        [Header("Grietas del muro")]
        [SerializeField, Min(0.1f)] private float cracksSize = 2.8f;
        [SerializeField, Min(0f)] private float cracksHold = 3f;
        [SerializeField, Min(0.05f)] private float cracksFade = 1f;
        [SerializeField] private Color cracksColor = new Color(0.06f, 0.05f, 0.04f, 0.95f);

        [Header("Estrellas")]
        [Tooltip("Metros por encima del hueso de la cabeza.")]
        [SerializeField] private float starHeight = 0.55f;
        [SerializeField, Min(0.05f)] private float starRadius = 0.55f;
        [SerializeField, Min(0.01f)] private float starSize = 0.24f;
        [Tooltip("Grados por segundo.")]
        [SerializeField] private float starSpin = 200f;
        [SerializeField, Min(0.01f)] private float starFade = 0.2f;
        [Tooltip("Momento del clip del choque (0 a 1) a partir del cual ya ve estrellas.")]
        [SerializeField, Range(0f, 1f)] private float starsFromCrash = 0.35f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Vector3 aimPoint;
        private bool hasAimPoint;
        private bool wasCharging;

        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => lane != null && lane.enabled;

        private bool laneActive;
        private Vector3 laneOrigin;
        private Vector3 laneDirection = Vector3.forward;

        private float scrapeTimer;
        private float crashTime;
        private bool crashPlaying;
        private float starWeight;
        private float starAngle;

        /// <summary>Metros de carrera que marca la línea. La IA lo acorta si hay un muro antes.</summary>
        public float Distance
        {
            get { return distance; }
            set { distance = Mathf.Max(1f, value); }
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (lane != null)
            {
                lane.useWorldSpace = true;
                lane.positionCount = 2;
                lane.enabled = false;
            }

            if (wallCracks != null) wallCracks.gameObject.SetActive(false);
            if (starsRoot != null) starsRoot.gameObject.SetActive(false);
            // Se mira desde el modelo (brute) y ahora: este efecto se suelta a una raíz aparte y ya no cuelga del enemigo.
            statusVfx = brute != null ? brute.GetComponentInParent<StatusEffectVfx>(true) : null;
        }

        // En el juego manda el aturdido de la biblioteca (VFX_Aturdido), que se lee igual en todos los enemigos: sin esto el bruto
        // tenía dos series de estrellas. El modelo suelto de Test_47 no tiene StatusEffects y conserva las suyas.
        private StatusEffectVfx statusVfx;

        private void OnEnable()
        {
            if (brute != null) brute.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            if (brute != null) brute.Crashed -= OnCrashed;
            laneActive = false;
            crashPlaying = false;
            starWeight = 0f;
            HideLane();
            SetTrailEmission(false);
            if (wallCracks != null) wallCracks.gameObject.SetActive(false);
            if (starsRoot != null) starsRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// Punto hacia el que va a arremeter. La IA lo llama al empezar el aviso, o cada frame mientras el bruto
        /// todavía gira hacia el blanco. Se olvida cuando la Arremetida termina.
        /// </summary>
        public void Aim(Vector3 targetPoint)
        {
            aimPoint = targetPoint;
            hasAimPoint = true;
        }

        /// <summary>
        /// Choque en ese punto de un muro: polvo, escombros, grietas y sacudida. normal sale del muro hacia el bruto.
        /// </summary>
        public void PlayCrash(Vector3 point, Vector3 normal)
        {
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.back;
            crashTime = Time.time;
            crashPlaying = true;

            if (crashRoot != null) crashRoot.SetPositionAndRotation(point, Quaternion.LookRotation(normal));
            if (wallCracks != null && drawWallCracks)
            {
                // Pegadas al muro, un poco por delante para que no parpadeen, y giradas de otra forma en cada choque.
                Transform quad = wallCracks.transform;
                quad.localPosition = new Vector3(0f, 0f, 0.03f);
                quad.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                quad.localScale = new Vector3(cracksSize, cracksSize, 1f);
                wallCracks.gameObject.SetActive(true);
                ApplyCracks(0f);
            }

            if (crashBurst != null)
            {
                crashBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                crashBurst.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(point, settings.shakeExplosion, true, settings);
            }
        }

        private void OnCrashed()
        {
            if (brute == null || !playWithAnimation) return;

            Transform owner = brute.transform;
            Vector3 forward = FlatForward(owner);
            PlayCrash(owner.position + forward * crashReach + Vector3.up * crashHeight, -forward);
        }

        private void Update()
        {
            if (!crashPlaying) return;

            float elapsed = Time.time - crashTime;
            ApplyCracks(elapsed);
            if (elapsed >= cracksHold + cracksFade)
            {
                crashPlaying = false;
                if (wallCracks != null) wallCracks.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            bool alive = brute != null && brute.isActiveAndEnabled;
            BrutePhase phase = alive ? brute.Phase : BrutePhase.None;
            Transform owner = alive ? brute.transform : null;

            UpdateLane(phase, owner);
            UpdateDust(phase, owner);
            UpdateStars(phase);

            bool charging = phase == BrutePhase.ChargeWindup || phase == BrutePhase.Charge;
            if (wasCharging && !charging) hasAimPoint = false;
            wasCharging = charging;
        }

        // ---------------------------------------------------------------- Línea de aviso

        /// <summary>
        /// Durante el aviso la línea sale del bruto y crece hasta el final de la carrera, siguiendo hacia dónde mira.
        /// Al arrancar queda fija en el suelo y se acorta por detrás a medida que el bruto avanza.
        /// </summary>
        private void UpdateLane(BrutePhase phase, Transform owner)
        {
            if (lane == null) return;

            if (phase == BrutePhase.ChargeWindup && owner != null)
            {
                laneOrigin = owner.position;
                laneDirection = AimDirection(owner);
                laneActive = true;
            }
            else if (phase != BrutePhase.Charge)
            {
                laneActive = false;
            }

            if (!laneActive || owner == null || !drawWarning || !(playWithAnimation || hasAimPoint))
            {
                HideLane();
                return;
            }

            float near;
            float far;
            float alpha;
            if (phase == BrutePhase.ChargeWindup)
            {
                float t = brute.Windup01;
                float grown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(growFrom, Mathf.Max(growFrom + 0.01f, growTo), t));
                near = lineStart;
                far = Mathf.Lerp(lineStart, Mathf.Max(lineStart, distance), grown);
                alpha = Mathf.Lerp(alphaAtStart, alphaAtRun, t);
                if (far <= near + 0.05f)
                {
                    HideLane();
                    return;
                }
            }
            else
            {
                float advanced = Vector3.Dot(owner.position - laneOrigin, laneDirection);
                near = Mathf.Max(0f, advanced) + lineStart;
                far = distance;
                alpha = alphaAtRun;
                if (near >= far - 0.05f)
                {
                    HideLane();
                    return;
                }
            }

            Vector3 lift = Vector3.up * groundOffset;
            lane.SetPosition(0, laneOrigin + laneDirection * near + lift);
            lane.SetPosition(1, laneOrigin + laneDirection * far + lift);
            lane.widthMultiplier = laneWidth;

            Color color = laneColor;
            color.a *= alpha;
            lane.startColor = color;
            lane.endColor = color;
            lane.enabled = true;
        }

        private void HideLane()
        {
            if (lane != null && lane.enabled) lane.enabled = false;
        }

        // ---------------------------------------------------------------- Polvo

        private void UpdateDust(BrutePhase phase, Transform owner)
        {
            // La polvareda sigue siempre al bruto, también apagada: así no hay un salto al encenderla, que con
            // emisión por distancia dejaría un reguero de polvo de un sitio al otro.
            if (trailDust != null && owner != null) trailDust.transform.position = owner.position + Vector3.up * 0.12f;
            SetTrailEmission(phase == BrutePhase.Charge);

            bool scraping = scrapeDust != null && owner != null && phase == BrutePhase.ChargeWindup &&
                            brute.PhaseTime >= scrapeFrom && brute.PhaseTime <= scrapeTo;
            if (!scraping)
            {
                scrapeTimer = 0f;
                return;
            }

            scrapeTimer -= Time.deltaTime;
            if (scrapeTimer > 0f) return;
            scrapeTimer = scrapeInterval;

            // Sale del pie, hacia atrás y un poco hacia arriba.
            Vector3 foot = scrapeFoot != null ? scrapeFoot.position : owner.position;
            foot.y = owner.position.y + 0.06f;
            Vector3 back = -FlatForward(owner) + Vector3.up * 0.7f;
            scrapeDust.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(back));
            scrapeDust.Emit(scrapeCount);
        }

        private void SetTrailEmission(bool on)
        {
            if (trailDust == null) return;
            ParticleSystem.EmissionModule emission = trailDust.emission;
            if (emission.enabled != on) emission.enabled = on;
        }

        // ---------------------------------------------------------------- Choque

        /// <summary>Las grietas del muro aguantan un momento y se borran.</summary>
        private void ApplyCracks(float elapsed)
        {
            if (wallCracks == null || !wallCracks.gameObject.activeSelf) return;

            float fade = elapsed <= cracksHold ? 1f : 1f - Mathf.Clamp01((elapsed - cracksHold) / cracksFade);
            Color color = cracksColor;
            color.a *= fade;
            wallCracks.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            wallCracks.SetPropertyBlock(block);
        }

        // ---------------------------------------------------------------- Estrellas

        /// <summary>
        /// Estrellas en círculo sobre la cabeza, de cara a la cámara, desde que rebota contra el muro hasta que deja
        /// de estar aturdido. Aparecen y desaparecen creciendo y encogiendo.
        /// </summary>
        private void UpdateStars(BrutePhase phase)
        {
            if (starsRoot == null) return;

            bool replaced = statusVfx != null && StatusEffectVfx.HasEffect(StatusKind.Stun);
            bool dizzy = !replaced && head != null && (phase == BrutePhase.Stunned ||
                                          (phase == BrutePhase.Crash && brute.PhaseTime >= starsFromCrash));
            starWeight = Mathf.MoveTowards(starWeight, dizzy ? 1f : 0f, Time.deltaTime / starFade);
            if (starWeight <= 0f || head == null)
            {
                if (starsRoot.gameObject.activeSelf) starsRoot.gameObject.SetActive(false);
                return;
            }

            if (!starsRoot.gameObject.activeSelf) starsRoot.gameObject.SetActive(true);
            starAngle = Mathf.Repeat(starAngle + starSpin * Time.deltaTime, 360f);

            Vector3 centre = head.position + Vector3.up * starHeight;
            Camera view = Camera.main;
            Quaternion facing = view != null ? view.transform.rotation : Quaternion.LookRotation(Vector3.down, Vector3.forward);

            int count = stars.Length;
            for (int i = 0; i < count; i++)
            {
                Transform star = stars[i];
                if (star == null) continue;

                float degrees = starAngle + i * 360f / count;
                float angle = degrees * Mathf.Deg2Rad;
                var offset = new Vector3(Mathf.Cos(angle) * starRadius, Mathf.Sin(angle * 2f) * 0.05f, Mathf.Sin(angle) * starRadius);
                float size = starSize * starWeight * (0.85f + 0.15f * Mathf.Sin(angle * 3f));

                star.SetPositionAndRotation(centre + offset, facing * Quaternion.Euler(0f, 0f, -degrees * 0.8f));
                star.localScale = new Vector3(size, size, size);
            }
        }

        // ---------------------------------------------------------------- Direcciones

        /// <summary>Dirección de la carrera en el plano del suelo: hacia el punto que dio la IA o hacia donde mira.</summary>
        private Vector3 AimDirection(Transform owner)
        {
            if (hasAimPoint)
            {
                Vector3 toTarget = aimPoint - owner.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f) return toTarget.normalized;
            }

            return FlatForward(owner);
        }

        private static Vector3 FlatForward(Transform owner)
        {
            Vector3 forward = owner.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }
    }
}
