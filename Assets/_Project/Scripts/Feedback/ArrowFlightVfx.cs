using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Flecha que vuela en línea recta de un punto a otro dejando una estela, y al llegar puede soltar un efecto de
    /// impacto. Solo dibuja: no golpea a nadie ni choca con nada. Quien la lanza decide dónde termina (el alcance,
    /// el blanco o el muro que la paró).
    /// En Flecha.fbx la cola está en el origen y la punta va por +Z, así que la estela sale de la cola.
    /// </summary>
    public class ArrowFlightVfx : MonoBehaviour
    {
        [Tooltip("La malla de la flecha. Se apaga mientras no vuela.")]
        [SerializeField] private Renderer[] arrowRenderers;
        [SerializeField] private TrailRenderer trail;
        [Tooltip("Opcional. Chispas y polvo al llegar.")]
        [SerializeField] private ParticleSystem impact;

        private Vector3 origin;
        private Vector3 destination;
        private float duration;
        private float elapsed;
        private bool burstAtEnd;

        public bool IsFlying { get; private set; }

        private void Awake()
        {
            Show(false);
            if (trail != null)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }

        private void OnDisable()
        {
            IsFlying = false;
            Show(false);
            if (trail != null)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }

        /// <summary>Lanza la flecha de un punto a otro. Con burst, al llegar suelta el efecto de impacto.</summary>
        public void Launch(Vector3 from, Vector3 to, float speed, bool burst)
        {
            Vector3 path = to - from;
            float distance = path.magnitude;
            if (distance < 0.05f) return;

            origin = from;
            destination = to;
            duration = distance / Mathf.Max(1f, speed);
            elapsed = 0f;
            burstAtEnd = burst;
            IsFlying = true;

            Vector3 direction = path / distance;
            Vector3 up = Mathf.Abs(direction.y) > 0.98f ? Vector3.forward : Vector3.up;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(direction, up));

            // Primero se mueve y después se limpia: si no, la estela dibujaría el salto desde el disparo anterior.
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = true;
            }

            Show(true);
        }

        private void Update()
        {
            if (!IsFlying) return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.LerpUnclamped(origin, destination, t);
            if (t < 1f) return;

            IsFlying = false;
            Show(false);
            if (trail != null) trail.emitting = false;   // lo que queda de estela se apaga sola

            if (!burstAtEnd || impact == null) return;
            // Las chispas saltan hacia atrás, por donde vino la flecha.
            impact.transform.SetPositionAndRotation(destination, transform.rotation * Quaternion.Euler(0f, 180f, 0f));
            impact.Play(true);
        }

        private void Show(bool show)
        {
            if (arrowRenderers == null) return;
            for (int i = 0; i < arrowRenderers.Length; i++)
                if (arrowRenderers[i] != null) arrowRenderers[i].enabled = show;
        }
    }
}
