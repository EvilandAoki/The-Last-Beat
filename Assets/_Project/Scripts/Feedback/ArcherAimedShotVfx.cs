using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Efecto de la Flecha apuntada del arquero (K4). Escucha a ArcherBowVisual, que sabe en qué momento del disparo
    /// va el Animator:
    ///  - Mientras apunta: una línea roja en el suelo, del arquero al final del alcance, que se estrecha y se
    ///    enciende hasta el instante de soltar. Es el aviso que el jugador lee para esquivar.
    ///  - Al soltar: la línea se apaga y sale una flecha con estela dorada que revienta en chispas al llegar.
    /// Solo dibuja: el daño y el proyectil de verdad son de la IA del arquero. Sin IA (Play With Animation) apunta
    /// y dispara hacia donde mira el arquero, que es como se ve en la escena de prueba. Con IA, esta llama a
    /// <see cref="Aim"/> mientras apunta y, si quiere que la flecha termine donde chocó la suya, apaga
    /// Play With Animation y llama a <see cref="Fire(Vector3, Vector3, float)"/>.
    /// Vive en la raíz de efectos suelta (DetachedEffects), así que una flecha ya lanzada llega aunque el arquero muera.
    /// </summary>
    public class ArcherAimedShotVfx : MonoBehaviour
    {
        [SerializeField] private ArcherBowVisual bow;
        [Tooltip("Línea del suelo: LineRenderer de 2 puntos en espacio del mundo.")]
        [SerializeField] private LineRenderer aimLine;
        [SerializeField] private ArrowFlightVfx arrow;

        [Header("Disparo")]
        [Tooltip("Alcance en metros (tabla de combate: 14).")]
        [SerializeField, Min(1f)] private float range = 14f;
        [SerializeField, Min(1f)] private float arrowSpeed = 32f;
        [Tooltip("La línea y la flecha salen solas con la animación. Apágalo si la IA llama a Fire por su cuenta.")]
        [SerializeField] private bool playWithAnimation = true;

        [Header("Línea de apuntado")]
        [Tooltip("Metros por delante del arquero donde empieza la línea.")]
        [SerializeField, Min(0f)] private float lineStart = 0.7f;
        [Tooltip("Altura sobre el suelo, para que no parpadee contra el piso.")]
        [SerializeField] private float groundOffset = 0.06f;
        [SerializeField, Min(0.01f)] private float widthAtStart = 0.55f;
        [SerializeField, Min(0.01f)] private float widthAtRelease = 0.16f;
        [SerializeField, Range(0f, 1f)] private float alphaAtStart = 0.3f;
        [SerializeField, Range(0f, 1f)] private float alphaAtRelease = 1f;
        [SerializeField] private Color lineColor = Color.white;

        /// <summary>Su aviso del suelo se está dibujando ahora (para las pruebas y para quien quiera saber si hay un aviso en pantalla).</summary>
        public bool IsWarning => aimLine != null && aimLine.enabled;

        private Vector3 aimPoint;
        private bool hasAimPoint;

        public float Range
        {
            get { return range; }
            set { range = Mathf.Max(1f, value); }
        }

        private void Awake()
        {
            if (aimLine != null)
            {
                aimLine.useWorldSpace = true;
                aimLine.positionCount = 2;
                aimLine.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (bow != null) bow.Released += OnReleased;
        }

        private void OnDisable()
        {
            if (bow != null) bow.Released -= OnReleased;
            HideLine();
        }

        /// <summary>
        /// Punto al que apunta en este disparo (los pies del blanco). La IA lo llama cada frame mientras apunta, o
        /// una vez si el tiro ya no sigue al blanco. Se olvida al terminar el disparo.
        /// </summary>
        public void Aim(Vector3 targetPoint)
        {
            aimPoint = targetPoint;
            hasAimPoint = true;
        }

        /// <summary>Lanza la flecha de un punto a otro y apaga la línea. Al llegar revienta en chispas.</summary>
        public void Fire(Vector3 from, Vector3 to, float speed)
        {
            HideLine();
            if (arrow != null) arrow.Launch(from, to, speed, true);
        }

        private void LateUpdate()
        {
            bool shooting = bow != null && bow.isActiveAndEnabled && bow.Shot == ArcherShot.Aimed;
            if (!shooting) hasAimPoint = false;

            bool aiming = shooting && bow.Windup01 < 1f && (playWithAnimation || hasAimPoint);
            if (!aiming || aimLine == null)
            {
                HideLine();
                return;
            }

            // La línea marca todo el alcance: la flecha sigue de largo si el blanco se aparta.
            Vector3 feet = bow.transform.position;
            Vector3 direction = FlatDirection(feet, out _);
            Vector3 lift = Vector3.up * groundOffset;
            aimLine.SetPosition(0, feet + direction * lineStart + lift);
            aimLine.SetPosition(1, feet + direction * Mathf.Max(lineStart + 0.5f, range) + lift);

            // Cuanto más cerca de soltar, más fina y más encendida.
            float t = bow.Windup01;
            float eased = t * t;
            aimLine.widthMultiplier = Mathf.Lerp(widthAtStart, widthAtRelease, eased);
            Color color = lineColor;
            color.a *= Mathf.Lerp(alphaAtStart, alphaAtRelease, eased);
            aimLine.startColor = color;
            aimLine.endColor = color;
            aimLine.enabled = true;
        }

        private void OnReleased()
        {
            if (bow == null || bow.Shot != ArcherShot.Aimed || !playWithAnimation) return;

            Transform spawn = bow.ArrowSpawn;
            Vector3 from = spawn != null ? spawn.position : bow.transform.position + Vector3.up * 1.35f;
            Vector3 direction = FlatDirection(bow.transform.position, out float distance);
            float reach = Mathf.Min(range, distance);

            // Vuela recta a la altura del arco. Con un punto de mira, termina sobre él.
            Vector3 to = new Vector3(bow.transform.position.x, from.y, bow.transform.position.z) + direction * reach;
            Fire(from, to, arrowSpeed);
        }

        /// <summary>Dirección en el plano del suelo hacia el punto de mira (o hacia donde mira el arquero) y su distancia.</summary>
        private Vector3 FlatDirection(Vector3 feet, out float distance)
        {
            Vector3 toTarget = hasAimPoint ? aimPoint - feet : bow.transform.forward * range;
            toTarget.y = 0f;
            distance = toTarget.magnitude;
            if (distance < 0.01f)
            {
                distance = range;
                Vector3 forward = bow.transform.forward;
                forward.y = 0f;
                return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            }

            return toTarget / distance;
        }

        private void HideLine()
        {
            if (aimLine != null && aimLine.enabled) aimLine.enabled = false;
        }
    }
}
