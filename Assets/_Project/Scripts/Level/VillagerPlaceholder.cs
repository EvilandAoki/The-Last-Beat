using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Aldeano demonio provisional: una cápsula con cuernos. No tiene Health, va en el bando Neutral y fuera de la capa
    /// Enemy, así que los soldados del ejército no lo atacan. Cower lo deja quieto y agachado; GoTo lo manda a un punto y
    /// al llegar mira hacia LookTarget. Los del refugio nacen dentro de la casa (sin NavMesh): el agente se enciende
    /// al darles una orden, con WarpAndGo.
    /// </summary>
    public class VillagerPlaceholder : MonoBehaviour
    {
        [Tooltip("Hacia dónde mira al llegar a su punto.")]
        [SerializeField] private Vector3 lookTarget;
        [SerializeField, Min(0.1f)] private float speed = 3.5f;
        [Tooltip("Empieza agachado y quieto (los escondidos del refugio).")]
        [SerializeField] private bool cowerOnStart;

        private NavMeshAgent agent;
        private bool walking;
        private Vector3 baseScale;

        public Vector3 LookTarget
        {
            get => lookTarget;
            set => lookTarget = value;
        }

        public bool Arrived => !walking;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            baseScale = transform.localScale;
            if (agent != null) agent.speed = speed;
        }

        private void Start()
        {
            if (cowerOnStart) Cower();
        }

        /// <summary>Quieto y agachado.</summary>
        public void Cower()
        {
            walking = false;
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            transform.localScale = new Vector3(baseScale.x, baseScale.y * 0.8f, baseScale.z);
        }

        public void GoTo(Vector3 destination)
        {
            transform.localScale = baseScale;
            if (agent == null) return;
            if (!agent.enabled) agent.enabled = true;
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.SetDestination(destination);
            walking = true;
        }

        /// <summary>Aparece en un punto del NavMesh y camina a su destino.</summary>
        public void WarpAndGo(Vector3 warpPoint, Vector3 destination)
        {
            if (agent == null) return;
            transform.localScale = baseScale;
            if (NavMesh.SamplePosition(warpPoint, out NavMeshHit hit, 4f, NavMesh.AllAreas)) transform.position = hit.position;
            if (!agent.enabled) agent.enabled = true; // se enciende ya sobre el NavMesh: dentro del granero no hay
            else agent.Warp(transform.position);
            GoTo(destination);
        }

        private void Update()
        {
            if (!walking || agent == null || !agent.enabled || !agent.isOnNavMesh) return;

            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.15f)
            {
                walking = false;
                agent.isStopped = true;
            }
        }

        private void LateUpdate()
        {
            if (walking || lookTarget == Vector3.zero) return;
            Vector3 direction = lookTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        }
    }
}
