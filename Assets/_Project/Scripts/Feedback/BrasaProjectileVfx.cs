using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Proyectil de fuego de Brasa: la Chispa (en línea recta) y la Bola de fuego (en arco). Va de un punto a otro en
    /// el tiempo que le digan, dejando una estela y las partículas de su cabeza; al llegar avisa con
    /// <see cref="Arrived"/> y puede soltar un efecto de impacto. Solo dibuja: no golpea a nadie ni choca con nada.
    /// Quien lo lanza decide dónde termina.
    /// </summary>
    public class BrasaProjectileVfx : MonoBehaviour
    {
        [SerializeField] private TrailRenderer trail;
        [Tooltip("Partículas de la cabeza. El sistema está siempre en marcha y sin emisión: las suelta este script a lo largo del recorrido.")]
        [SerializeField] private ParticleSystem head;
        [Tooltip("Partículas de la cabeza por metro recorrido.")]
        [SerializeField, Min(0f)] private float headPerMetre = 5f;
        [Tooltip("Opcional. Efecto al llegar; se coloca en el punto de llegada.")]
        [SerializeField] private ParticleSystem impact;

        /// <summary>Llegó a su destino. Trae el punto de llegada.</summary>
        public event System.Action<Vector3> Arrived;

        public bool IsFlying { get; private set; }

        private Vector3 origin;
        private Vector3 destination;
        private Vector3 lastPoint;
        private float duration;
        private float elapsed;
        private float arc;
        private float pending;
        private bool burstAtEnd;

        private void Awake()
        {
            StopTrail();
        }

        private void OnDisable()
        {
            IsFlying = false;
            StopTrail();
        }

        /// <summary>
        /// Lo lanza de un punto a otro en esos segundos. Con arcHeight sube esa altura a mitad de camino; con 0 va
        /// recto. Con burst, al llegar suelta el efecto de impacto.
        /// </summary>
        public void Launch(Vector3 from, Vector3 to, float seconds, float arcHeight, bool burst)
        {
            origin = from;
            destination = to;
            lastPoint = from;
            duration = Mathf.Max(0.02f, seconds);
            arc = Mathf.Max(0f, arcHeight);
            elapsed = 0f;
            pending = 0f;
            burstAtEnd = burst;
            IsFlying = true;

            // Primero se mueve y después se limpia: si no, la estela dibujaría el salto desde el vuelo anterior.
            transform.position = from;
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = true;
            }
        }

        private void Update()
        {
            if (!IsFlying) return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 point = Vector3.LerpUnclamped(origin, destination, t);
            point.y += arc * 4f * t * (1f - t);

            transform.position = point;
            EmitHead(lastPoint, point);
            lastPoint = point;
            if (t < 1f) return;

            IsFlying = false;
            if (trail != null) trail.emitting = false;   // lo que queda de estela se apaga sola

            if (burstAtEnd && impact != null)
            {
                // Se corta la tanda anterior sin borrar lo que quede de ella: así dos impactos seguidos salen los dos.
                impact.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                impact.transform.position = destination;
                impact.Play(true);
            }

            Arrived?.Invoke(destination);
        }

        /// <summary>Reparte las partículas de la cabeza por el tramo recorrido en este cuadro, para que no queden huecos.</summary>
        private void EmitHead(Vector3 from, Vector3 to)
        {
            if (head == null || headPerMetre <= 0f) return;

            pending += Vector3.Distance(from, to) * headPerMetre;
            int count = Mathf.FloorToInt(pending);
            if (count <= 0) return;
            pending -= count;

            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                emit.position = Vector3.Lerp(from, to, (i + 1f) / count);
                head.Emit(emit, 1);
            }
        }

        private void StopTrail()
        {
            if (trail == null) return;
            trail.emitting = false;
            trail.Clear();
        }
    }
}
