using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Barricada que cierra una arena. Cerrada: tiene collider y un NavMeshObstacle con carve, así que ni el jugador ni
    /// los enemigos pasan. Abierta: se hunde en el suelo y apaga el collider y el obstáculo. Close y Open animan la
    /// subida o la bajada en Y (unos 0,4 s). Va en una capa distinta de Ground para que no entre al horneado del NavMesh.
    /// </summary>
    public class Barricade : MonoBehaviour
    {
        [Tooltip("Empieza cerrada (la puerta del patio lateral de los brutos).")]
        [SerializeField] private bool startClosed;
        [Tooltip("Segundos que tarda en subir o bajar.")]
        [SerializeField, Min(0.01f)] private float duration = 0.4f;
        [Tooltip("Cuánto se hunde al abrirse. Debe ser mayor que su alto para quedar tapada por el suelo.")]
        [SerializeField, Min(0.1f)] private float sinkDepth = 2.6f;

        private BoxCollider box;
        private NavMeshObstacle obstacle;
        private Renderer[] renderers;
        private Vector3 closedLocal;
        private Coroutine moving;
        private bool initialized;

        public bool IsClosed { get; private set; }

        private void Awake() => Init();

        private void Init()
        {
            if (initialized) return;
            initialized = true;
            box = GetComponent<BoxCollider>();
            obstacle = GetComponent<NavMeshObstacle>();
            renderers = GetComponentsInChildren<Renderer>(true);
            closedLocal = transform.localPosition;
            // En el editor la barricada se guarda cerrada o abierta según startClosed: se parte de la posición cerrada.
            SetInstant(startClosed);
        }

        public void Close() => Move(true, false);
        public void Open() => Move(false, false);

        /// <summary>Cambia de estado sin animación (los saltos de depuración y el reinicio).</summary>
        public void SetInstant(bool closed) => Move(closed, true);

        private void Move(bool closed, bool instant)
        {
            Init();
            if (moving != null) StopCoroutine(moving);
            IsClosed = closed;

            // El collider y el obstáculo se encienden al empezar a cerrar y se apagan al terminar de abrir.
            if (closed) ApplyPhysics(true);
            if (instant || !isActiveAndEnabled)
            {
                transform.localPosition = closed ? closedLocal : closedLocal + Vector3.down * sinkDepth;
                ApplyPhysics(closed);
                return;
            }

            moving = StartCoroutine(Animate(closed));
        }

        private IEnumerator Animate(bool closed)
        {
            SetRenderers(true);
            Vector3 from = transform.localPosition;
            Vector3 to = closed ? closedLocal : closedLocal + Vector3.down * sinkDepth;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                transform.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }

            transform.localPosition = to;
            ApplyPhysics(closed);
            moving = null;
        }

        private void ApplyPhysics(bool closed)
        {
            if (box != null) box.enabled = closed;
            if (obstacle != null) obstacle.enabled = closed;
            SetRenderers(closed);
        }

        private void SetRenderers(bool on)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = on;
        }
    }
}
