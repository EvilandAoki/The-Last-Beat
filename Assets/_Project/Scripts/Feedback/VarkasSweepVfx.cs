using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto del Barrido de Varkas (K4), siguiendo el video de referencia. Escucha a VarkasAttackVisual:
    ///  - Aviso: una media luna roja se dibuja en el suelo de un lado al otro (dos arcos), y su relleno se va
    ///    encendiendo hasta el instante del golpe.
    ///  - Golpe: un tajo blanco y rojo sobre la media luna, chispas y una sacudida corta.
    ///  - Después: queda la marca quemada del arco, que se borra sola.
    /// Solo dibuja: el daño es de la IA. Sin IA la media luna sale delante de Varkas; con IA, esta llama a
    /// <see cref="Aim"/> con la dirección de verdad antes de lanzar el ataque. Si el aviso lo dibuja otro componente
    /// (A1), se apaga Draw Warning. La estela de la hoja la lleva VarkasHalberdTrail.
    /// </summary>
    public class VarkasSweepVfx : MonoBehaviour
    {
        [SerializeField] private VarkasAttackVisual varkas;

        [Header("Aviso")]
        [SerializeField] private LineRenderer outerArc;
        [SerializeField] private LineRenderer innerArc;
        [Tooltip("Quad plano con el relleno de la media luna.")]
        [SerializeField] private Renderer fill;

        [Header("Golpe")]
        [Tooltip("Quad plano y aditivo con el tajo.")]
        [SerializeField] private Renderer slash;
        [Tooltip("Quad plano con la marca quemada.")]
        [SerializeField] private Renderer scorch;
        [SerializeField] private ParticleSystem sparks;

        [Header("Barrido")]
        [Tooltip("Radio de la media luna en metros (tabla de combate: 4,5).")]
        [SerializeField, Min(0.5f)] private float radius = 4.5f;
        [Tooltip("Radio del arco de dentro: lo que queda pegado a Varkas no hace daño.")]
        [SerializeField, Min(0f)] private float innerRadius = 1.2f;
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField] private bool drawWarning = true;
        [SerializeField] private bool shakeCamera = true;

        [Header("Aspecto")]
        [Tooltip("Parte del quad que ocupa la media luna en su textura.")]
        [SerializeField, Range(0.1f, 1f)] private float textureRadius = 0.86f;
        [SerializeField] private float groundOffset = 0.05f;
        [Tooltip("Parte del aviso que tardan los arcos en dibujarse de un lado al otro.")]
        [SerializeField, Range(0.05f, 1f)] private float drawPart = 0.4f;
        [SerializeField, Min(0.01f)] private float arcWidth = 0.2f;
        [SerializeField] private Color warningColor = Color.white;
        [SerializeField, Min(0.01f)] private float warningFade = 0.15f;
        [SerializeField, Min(0.05f)] private float slashTime = 0.22f;
        [SerializeField] private Color slashColor = new Color(1f, 0.9f, 0.85f, 1f);
        [SerializeField, Min(0f)] private float scorchHold = 1.1f;
        [SerializeField, Min(0.05f)] private float scorchFade = 0.9f;
        [SerializeField] private Color scorchColor = new Color(0.08f, 0.05f, 0.05f, 0.8f);

        private const int ArcPoints = 28;
        private readonly Vector3[] points = new Vector3[ArcPoints];
        private Vector3 origin;
        private Vector3 facing = Vector3.forward;
        private Vector3 aimDirection;
        private bool hasAim;
        private bool wasSweeping;
        private bool hit;
        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => shown > 0f;

        private float shown;
        private float filled;
        private float drawn;
        private float hitTime;
        private bool playing;

        public float Radius
        {
            get { return radius; }
            set { radius = Mathf.Max(0.5f, value); }
        }

        private void Awake()
        {
            HideAll();
        }

        private void OnEnable()
        {
            if (varkas != null) varkas.SweepHit += OnSweepHit;
        }

        private void OnDisable()
        {
            if (varkas != null) varkas.SweepHit -= OnSweepHit;
            playing = false;
            hit = false;
            shown = 0f;
            HideAll();
        }

        /// <summary>Hacia dónde barre. La IA lo llama al empezar el ataque; se olvida cuando termina.</summary>
        public void Aim(Vector3 direction)
        {
            aimDirection = GroundQuad.Flat(direction);
            hasAim = true;
        }

        /// <summary>El tajo, las chispas y la marca quemada, con centro en ese punto y mirando hacia esa dirección.</summary>
        public void Play(Vector3 centre, Vector3 direction)
        {
            origin = centre;
            facing = GroundQuad.Flat(direction);
            hitTime = Time.time;
            playing = true;
            ApplyHit(0f);

            if (sparks != null)
            {
                sparks.transform.SetPositionAndRotation(origin + facing * (radius * 0.6f) + Vector3.up * 0.9f, Quaternion.LookRotation(facing, Vector3.up));
                sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                sparks.Play(true);
            }

            if (shakeCamera)
            {
                ImpactSettings settings = ImpactFeedback.Settings;
                CameraShake.Shake(origin, settings.shakeHeavy, false, settings);
            }
        }

        private void OnSweepHit()
        {
            hit = true;   // se dibuja en el LateUpdate de este mismo cuadro
        }

        private void LateUpdate()
        {
            bool sweeping = varkas != null && varkas.isActiveAndEnabled && varkas.Phase == VarkasPhase.Sweep;
            if (sweeping && !wasSweeping) Anchor();
            if (wasSweeping && !sweeping) hasAim = false;
            wasSweeping = sweeping;

            if (hit)
            {
                hit = false;
                if (varkas != null && playWithAnimation) Play(origin, facing);
            }

            bool warning = sweeping && drawWarning && varkas.Windup01 < 1f;
            if (warning)
            {
                float t = varkas.Windup01;
                drawn = Mathf.Clamp01(t / drawPart);
                filled = Mathf.Lerp(0.15f, 1f, t * t) * ModelStep(drawPart * 0.5f, drawPart, t);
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

            Vector3 ground = origin + Vector3.up * groundOffset;
            DrawArc(outerArc, ground, radius, drawn, shown);
            DrawArc(innerArc, ground, innerRadius, drawn, shown * 0.8f);
            GroundQuad.Place(fill, ground, facing, radius * 2f / textureRadius, warningColor, filled * shown);
        }

        private void Update()
        {
            if (!playing) return;
            float elapsed = Time.time - hitTime;
            ApplyHit(elapsed);
            if (elapsed >= Mathf.Max(slashTime, scorchHold + scorchFade))
            {
                playing = false;
                GroundQuad.Hide(slash);
                GroundQuad.Hide(scorch);
            }
        }

        /// <summary>El tajo se abre un poco y se apaga enseguida; la marca quemada aguanta y después se borra.</summary>
        private void ApplyHit(float elapsed)
        {
            Vector3 ground = origin + Vector3.up * groundOffset;
            float size = radius * 2f / textureRadius;

            float w = Mathf.Clamp01(elapsed / slashTime);
            if (w < 1f) GroundQuad.Place(slash, ground + Vector3.up * 0.02f, facing, size * Mathf.Lerp(0.94f, 1.05f, w), slashColor, 1f - w * w);
            else GroundQuad.Hide(slash);

            float fade = elapsed <= scorchHold ? 1f : 1f - Mathf.Clamp01((elapsed - scorchHold) / scorchFade);
            if (fade > 0f) GroundQuad.Place(scorch, ground - Vector3.up * 0.01f, facing, size, scorchColor, fade * Mathf.Clamp01(elapsed / 0.08f));
            else GroundQuad.Hide(scorch);
        }

        /// <summary>Fija el centro y la dirección de este Barrido: no giran con Varkas mientras carga el golpe.</summary>
        private void Anchor()
        {
            Transform owner = varkas.transform;
            origin = owner.position;
            facing = hasAim ? aimDirection : GroundQuad.Flat(owner.forward);
        }

        /// <summary>Arco de derecha a izquierda de Varkas, dibujado solo hasta esa parte (0 a 1).</summary>
        private void DrawArc(LineRenderer arc, Vector3 centre, float arcRadius, float part, float alpha)
        {
            if (arc == null) return;
            if (part <= 0.001f || alpha <= 0f)
            {
                arc.enabled = false;
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, facing);
            for (int i = 0; i < ArcPoints; i++)
            {
                float angle = Mathf.Lerp(90f, 90f - 180f * part, i / (ArcPoints - 1f)) * Mathf.Deg2Rad;
                points[i] = centre + (facing * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * arcRadius;
            }

            arc.positionCount = ArcPoints;
            arc.SetPositions(points);
            arc.widthMultiplier = arcWidth;
            Color color = warningColor;
            color.a *= alpha;
            arc.startColor = color;
            arc.endColor = color;
            arc.enabled = true;
        }

        private static float ModelStep(float edge0, float edge1, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, value));
        }

        private void HideWarning()
        {
            if (outerArc != null) outerArc.enabled = false;
            if (innerArc != null) innerArc.enabled = false;
            GroundQuad.Hide(fill);
        }

        private void HideAll()
        {
            HideWarning();
            GroundQuad.Hide(slash);
            GroundQuad.Hide(scorch);
        }
    }
}
