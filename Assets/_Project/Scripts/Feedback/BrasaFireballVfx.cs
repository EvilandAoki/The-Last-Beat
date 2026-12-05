using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Bola de fuego de Brasa, siguiendo el video de referencia. Escucha a BrasaSpellVisual:
    ///  - Casteo: un círculo de runas naranja en el suelo, sobre el blanco, que crece hasta su tamaño, gira despacio
    ///    y se va encendiendo. La llama del báculo la pone BrasaStaffVfx. Si el casteo se corta, el círculo se apaga.
    ///  - Lanzamiento (evento OnFireballThrow): la bola sale del cristal y cae en arco sobre el círculo.
    ///  - Al caer: destello, onda por el suelo, bolas de fuego que se abren y se vuelven humo, brasas, marca quemada
    ///    que se enfría y sacudida de cámara.
    /// Solo dibuja: el daño es del código de Brasa, que puede aplicarlo cuando llegue <see cref="Exploded"/>. Sin IA
    /// (Play With Animation) el círculo sale unos metros por delante de Brasa; con IA, esta llama a <see cref="Aim"/>
    /// con el centro antes de lanzar el hechizo y ajusta <see cref="Radius"/>. Con reloj propio: apagar Play With
    /// Animation y llamar a <see cref="Throw"/> o directamente a <see cref="Explode"/>.
    /// Vive en la raíz de efectos suelta (DetachedEffects): una bola ya lanzada cae aunque Brasa muera.
    /// </summary>
    public class BrasaFireballVfx : MonoBehaviour
    {
        [SerializeField] private BrasaSpellVisual brasa;

        [Header("Marca en el suelo")]
        [Tooltip("Quad plano y aditivo con el círculo de runas.")]
        [SerializeField] private Renderer marker;
        [Tooltip("Quad plano con el relleno translúcido del círculo.")]
        [SerializeField] private Renderer markerFill;

        [Header("Bola")]
        [SerializeField] private BrasaProjectileVfx ball;

        [Header("Explosión")]
        [Tooltip("Padre de la onda, la marca quemada y las partículas. Explode lo coloca en el centro.")]
        [SerializeField] private Transform blastRoot;
        [SerializeField] private Renderer shockwave;
        [SerializeField] private Renderer scorch;
        [Tooltip("Quad plano y aditivo con el resplandor de la explosión sobre el suelo.")]
        [SerializeField] private Renderer blastGlow;
        [Tooltip("Bolas de fuego. Sus hijos (humo, rescoldos, brasas y destello) salen con ellas.")]
        [SerializeField] private ParticleSystem burst;

        [Header("Bola de fuego")]
        [Tooltip("Radio de la explosión en metros (tabla de combate: 3).")]
        [SerializeField, Min(0.5f)] private float radius = 3f;
        [Tooltip("Segundos que tarda la bola en llegar desde el báculo.")]
        [SerializeField, Min(0.05f)] private float flightSeconds = 0.55f;
        [Tooltip("Altura que sube la bola a mitad de camino, en metros.")]
        [SerializeField, Min(0f)] private float arcHeight = 2.2f;
        [Tooltip("Sin blanco (escena de prueba): metros por delante de Brasa donde cae.")]
        [SerializeField, Min(0f)] private float previewDistance = 7f;
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool drawMarker = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Aspecto")]
        [Tooltip("Parte del quad que ocupa el círculo en su textura.")]
        [SerializeField, Range(0.1f, 1f)] private float textureRadius = 0.86f;
        [SerializeField] private float groundOffset = 0.05f;
        [Tooltip("Parte del casteo que tarda el círculo en crecer hasta su tamaño.")]
        [SerializeField, Range(0.05f, 1f)] private float growPart = 0.4f;
        [Tooltip("Grados por segundo que gira el círculo.")]
        [SerializeField] private float markerSpin = 22f;
        [SerializeField, Min(0.01f)] private float markerFade = 0.25f;
        [SerializeField] private Color markerColor = new Color(1f, 1f, 1f, 0.95f);
        [SerializeField] private Color fillColor = new Color(1f, 0.45f, 0.08f, 0.3f);
        [SerializeField, Range(0f, 1f)] private float fillAtStart = 0.25f;
        [Tooltip("Parte del radio de la que sale el fuego de la explosión.")]
        [SerializeField, Range(0.05f, 1f)] private float blastSpawn = 0.4f;
        [SerializeField, Min(0.05f)] private float shockwaveTime = 0.4f;
        [SerializeField, Min(0.1f)] private float shockwaveReach = 1.3f;
        [SerializeField] private Color shockwaveColor = new Color(1f, 0.7f, 0.3f, 0.9f);
        [SerializeField, Min(0.05f)] private float glowTime = 0.55f;
        [SerializeField] private Color glowColor = new Color(1f, 0.62f, 0.2f, 0.9f);
        [SerializeField, Min(0.1f)] private float scorchSize = 1.05f;
        [SerializeField, Min(0f)] private float scorchHold = 3f;
        [SerializeField, Min(0.05f)] private float scorchFade = 1.5f;
        [SerializeField, Min(0.05f)] private float scorchCoolTime = 0.9f;
        [SerializeField] private Color scorchHot = new Color(1f, 0.45f, 0.1f, 0.9f);
        [SerializeField] private Color scorchCold = new Color(0.07f, 0.05f, 0.04f, 0.8f);

        private Vector3 target;
        private Vector3 aimPoint;
        private bool hasAim;
        private bool wasCasting;
        private bool wasInSpell;
        private bool thrown;
        private bool flying;
        private float shown;
        private float grown;
        private float inside;
        private float spin;
        private Vector3 blastCentre;
        private float blastTime;
        private bool blasting;

        /// <summary>La bola cayó y explotó. Trae el centro, en el suelo.</summary>
        public event System.Action<Vector3> Exploded;

        public float Radius
        {
            get { return radius; }
            set { radius = Mathf.Max(0.5f, value); }
        }

        /// <summary>Segundos entre el lanzamiento y la explosión.</summary>
        public float FlightSeconds
        {
            get { return flightSeconds; }
            set { flightSeconds = Mathf.Max(0.05f, value); }
        }

        /// <summary>Centro del círculo de la Bola de fuego en curso: donde va a caer.</summary>
        public Vector3 Target => target;

        private void Awake()
        {
            HideMarker();
            HideBlast();
        }

        private void OnEnable()
        {
            if (brasa != null) brasa.FireballThrown += OnThrown;
            if (ball != null) ball.Arrived += OnArrived;
        }

        private void OnDisable()
        {
            if (brasa != null) brasa.FireballThrown -= OnThrown;
            if (ball != null) ball.Arrived -= OnArrived;
            thrown = false;
            flying = false;
            blasting = false;
            shown = 0f;
            HideMarker();
            HideBlast();
        }

        /// <summary>Centro del círculo en el suelo. La IA lo llama antes de lanzar el hechizo; se olvida cuando termina.</summary>
        public void Aim(Vector3 groundCentre)
        {
            aimPoint = groundCentre;
            hasAim = true;
        }

        /// <summary>Lanza la bola desde ese punto para que caiga en ese centro al cabo de esos segundos.</summary>
        public void Throw(Vector3 from, Vector3 groundCentre, float seconds)
        {
            target = groundCentre;
            if (ball == null)
            {
                Explode(groundCentre);
                return;
            }

            flying = true;
            ball.Launch(from, groundCentre + Vector3.up * 0.3f, seconds, arcHeight, false);
        }

        /// <summary>Explosión en ese punto del suelo: destello, onda, fuego, humo, brasas, marca quemada y sacudida.</summary>
        public void Explode(Vector3 groundCentre)
        {
            flying = false;
            blastCentre = groundCentre;
            blastTime = Time.time;
            blasting = true;

            if (blastRoot != null) blastRoot.SetPositionAndRotation(groundCentre, Quaternion.identity);
            if (scorch != null) scorch.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            ApplyBlast(0f);

            if (burst != null)
            {
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.ShapeModule shape = burst.shape;
                shape.radius = radius * blastSpawn;
                burst.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(groundCentre, settings.shakeExplosion, true, settings);
            }

            Exploded?.Invoke(groundCentre);
        }

        private void OnThrown()
        {
            thrown = true;
        }

        private void OnArrived(Vector3 point)
        {
            if (flying) Explode(target);
        }

        private void LateUpdate()
        {
            BrasaPhase phase = brasa != null && brasa.isActiveAndEnabled ? brasa.Phase : BrasaPhase.None;
            bool casting = phase == BrasaPhase.FireballCast;
            bool inSpell = casting || phase == BrasaPhase.FireballThrow;

            if (casting && !wasCasting)
            {
                // El círculo se fija al empezar el casteo: los enemigos pueden salir de él.
                Transform owner = brasa.transform;
                target = hasAim ? GroundQuad.OnGround(aimPoint, owner) : owner.position + GroundQuad.Flat(owner.forward) * previewDistance;
            }

            if (wasInSpell && !inSpell) hasAim = false;
            wasCasting = casting;
            wasInSpell = inSpell;

            // El evento llega a mitad del cuadro; la bola sale aquí, con el cristal ya en su sitio.
            if (thrown)
            {
                thrown = false;
                if (brasa != null && playWithAnimation)
                {
                    Transform crystal = brasa.Crystal;
                    Throw(crystal != null ? crystal.position : brasa.transform.position + Vector3.up * 1.6f, target, flightSeconds);
                }
            }

            // La marca se ve durante el casteo y mientras la bola vuela. Si el casteo se corta, se apaga.
            bool charging = inSpell && brasa.Windup01 < 1f;
            if (drawMarker && (charging || flying))
            {
                float t = flying ? 1f : brasa.Windup01;
                grown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / growPart));
                inside = Mathf.Lerp(fillAtStart, 1f, t * t);
                shown = Mathf.MoveTowards(shown, 1f, Time.deltaTime / markerFade);
            }
            else if (shown > 0f)
            {
                shown = Mathf.MoveTowards(shown, 0f, Time.deltaTime / markerFade);
            }

            if (shown <= 0f)
            {
                HideMarker();
                return;
            }

            spin += markerSpin * Time.deltaTime;
            Vector3 ground = target + Vector3.up * groundOffset;
            Vector3 facing = Quaternion.Euler(0f, spin, 0f) * Vector3.forward;
            float diameter = Mathf.Max(0.1f, radius * grown) * 2f / textureRadius;
            float pulse = 0.9f + 0.1f * Mathf.Sin(Time.time * 6f);
            GroundQuad.Place(marker, ground + Vector3.up * 0.005f, facing, diameter, markerColor, shown * pulse);
            GroundQuad.Place(markerFill, ground, diameter, fillColor, inside * shown);
        }

        private void Update()
        {
            if (!blasting) return;
            float elapsed = Time.time - blastTime;
            ApplyBlast(elapsed);
            if (elapsed >= Mathf.Max(shockwaveTime, glowTime, scorchHold + scorchFade))
            {
                blasting = false;
                HideBlast();
            }
        }

        private void ApplyBlast(float elapsed)
        {
            float w = Mathf.Clamp01(elapsed / shockwaveTime);
            if (w < 1f)
            {
                float eased = 1f - (1f - w) * (1f - w);
                GroundQuad.Place(shockwave, blastCentre + Vector3.up * (groundOffset + 0.02f),
                    Mathf.Lerp(0.25f, shockwaveReach, eased) * radius * 2f / textureRadius, shockwaveColor, 1f - w);
            }
            else
            {
                GroundQuad.Hide(shockwave);
            }

            float g = Mathf.Clamp01(elapsed / glowTime);
            if (g < 1f)
                GroundQuad.Place(blastGlow, blastCentre + Vector3.up * (groundOffset + 0.03f), radius * Mathf.Lerp(2.2f, 3.4f, g), glowColor, (1f - g) * (1f - g));
            else
                GroundQuad.Hide(blastGlow);

            float fade = elapsed <= scorchHold ? 1f : 1f - Mathf.Clamp01((elapsed - scorchHold) / scorchFade);
            if (fade > 0f)
                GroundQuad.Place(scorch, blastCentre + Vector3.up * groundOffset, radius * 2f * scorchSize,
                    Color.Lerp(scorchHot, scorchCold, Mathf.Clamp01(elapsed / scorchCoolTime)), fade);
            else
                GroundQuad.Hide(scorch);
        }

        private void HideMarker()
        {
            GroundQuad.Hide(marker);
            GroundQuad.Hide(markerFill);
        }

        private void HideBlast()
        {
            GroundQuad.Hide(shockwave);
            GroundQuad.Hide(blastGlow);
            GroundQuad.Hide(scorch);
        }
    }
}
