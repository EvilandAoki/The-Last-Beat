using TheLastBeat.Core;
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

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int CowerHash = Animator.StringToHash("Cower");
        private static readonly int CelebrateHash = Animator.StringToHash("Celebrate");
        private static readonly int PushHash = Animator.StringToHash("Push");

        private NavMeshAgent agent;
        private AnimatorParams anim;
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
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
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
            if (anim.Has(CowerHash)) anim.SetBool(CowerHash, true); // con modelo animado se agacha su clip, no se achata el objeto
            else transform.localScale = new Vector3(baseScale.x, baseScale.y * 0.8f, baseScale.z);
        }

        /// <summary>Celebra (el final del nivel). Con el modelo definitivo dispara su clip; el provisional no hace nada.</summary>
        public void Celebrate() => anim.SetTrigger(CelebrateHash);

        /// <summary>Empuja o sujeta algo (el desvío del granero): parámetro Push del Animator.</summary>
        public void SetPushing(bool on) => anim.SetBool(PushHash, on);

        public void GoTo(Vector3 destination)
        {
            transform.localScale = baseScale;
            anim.SetBool(CowerHash, false);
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
            anim.SetBool(CowerHash, false);
            if (NavMesh.SamplePosition(warpPoint, out NavMeshHit hit, 4f, NavMesh.AllAreas)) transform.position = hit.position;
            if (!agent.enabled) agent.enabled = true; // se enciende ya sobre el NavMesh: dentro del granero no hay
            else agent.Warp(transform.position);
            GoTo(destination);
        }

        private void Update()
        {
            if (agent != null && agent.enabled && anim.IsValid)
                anim.SetFloat(SpeedHash, agent.speed > 0f ? agent.velocity.magnitude / agent.speed : 0f, 0.1f, Time.deltaTime);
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
