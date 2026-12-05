using System;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions
{
    /// <summary>
    /// El demonio tanque provisional del Nivel 1 (todavía no es el compañero final). Es una víctima del pueblo, no un
    /// enemigo: bando Heroes y capa Ally.
    ///  - Defending (antes del rescate): se queda en su punto, los soldados lo atacan (se registra en HeroTargets) y da
    ///    un golpe en área cada 1,5 s. No puede morir: su vida no baja de 1 y al 15 % se arrodilla sin dejar de golpear.
    ///  - Following (tras Join): sigue al caballero a otra distancia y por otro lado que la bardo, y golpea a los
    ///    enemigos que estén cerca de él o de la bardo. Ya puede morir: avisa con Fell y el nivel sigue, sin derrota.
    ///  - Cutscene: lo manda el director en el final (MoveTo / Warp).
    /// Es también un IDamageFilter: Health lo ejecuta antes de aplicar cada golpe.
    /// TODO habilidades del tanque (aturdir, barreras de tierra): línea de compañeros.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class TankPlaceholder : MonoBehaviour, IDamageFilter, IRescuedCompanion
    {
        public enum TankState { Defending, Following, Cutscene, Down }

        [Header("Golpe en área")]
        [SerializeField, Min(0.5f)] private float strikeRadius = 2.5f;
        [SerializeField, Min(0.2f)] private float strikeInterval = 1.5f;
        [SerializeField, Min(0f)] private float strikeDamage = 25f;
        [SerializeField, Min(0f)] private float strikeKnockback = 5f;

        [Header("Defensa")]
        [Tooltip("Si su vida baja de este porcentaje se arrodilla (sin dejar de golpear).")]
        [SerializeField, Range(0f, 1f)] private float kneelAt = 0.15f;

        [Header("Seguimiento")]
        [SerializeField, Min(1f)] private float followDistance = 5f;
        [SerializeField, Min(0f)] private float followTolerance = 1.5f;
        [SerializeField, Min(0.1f)] private float followSpeed = 4.5f;
        [Tooltip("Cuántos grados se aparta de la bardo cuando están cerca (para no encimarse).")]
        [SerializeField] private float sideAngle = 70f;
        [Tooltip("Radio en el que ayuda: enemigos a menos de esto de él o de la bardo.")]
        [SerializeField, Min(1f)] private float coverRadius = 6f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int KneelHash = Animator.StringToHash("Kneel");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private NavMeshAgent agent;
        private AnimatorParams anim;
        private Health health;
        private Transform leader;
        private Transform bardTransform;
        private LayerMask enemyMask;
        private Vector3 baseScale;
        private float strikeTimer;
        private float repathTimer;
        private bool kneeling;
        private readonly Collider[] hits = new Collider[16];
        private readonly System.Collections.Generic.List<IDamageable> struck = new System.Collections.Generic.List<IDamageable>(8);

        public TankState State { get; private set; } = TankState.Defending;
        public bool IsJoined => State == TankState.Following || State == TankState.Cutscene || State == TankState.Down;
        public Health Health => health;

        /// <summary>Cayó después de unirse al grupo (el nivel sigue, sin derrota).</summary>
        public event Action Fell;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
            baseScale = transform.localScale;
            enemyMask = GameLayers.EnemyMask;
            gameObject.layer = GameLayers.Ally;
            health.SetTeam(Team.Heroes);
            agent.speed = followSpeed;
        }

        private void OnEnable()
        {
            HeroTargets.RegisterAlly(health);
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            HeroTargets.UnregisterAlly(health);
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        /// <summary>Pasa de defender la plaza a seguir al caballero. Desde aquí ya puede morir.</summary>
        public void Join(Transform newLeader)
        {
            if (State == TankState.Down) return;
            leader = newLeader;
            var bard = FindFirstObjectByType<BardCompanion>();
            bardTransform = bard != null ? bard.transform : null;
            Kneel(false);
            State = TankState.Following;
            health.Heal(health.MaxHealth * 0.5f);
            if (agent.isOnNavMesh) agent.isStopped = false;
        }

        /// <summary>Camina a un punto sin hacer nada más (el final del nivel).</summary>
        public void MoveTo(Vector3 point)
        {
            if (State == TankState.Down) return;
            State = TankState.Cutscene;
            Kneel(false);
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.SetDestination(point);
        }

        public bool HasArrived => !agent.enabled || !agent.isOnNavMesh ||
                                  (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f);

        public void Warp(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 4f, NavMesh.AllAreas)) point = hit.position;
            if (agent.enabled) agent.Warp(point);
            else transform.position = point;
        }

        // ---------------------------------------------------------------- IDamageFilter

        /// <summary>Mientras defiende, ningún golpe lo deja por debajo de 1 de vida.</summary>
        public bool Filter(ref DamageInfo info)
        {
            if (IsJoined) return true;
            float allowed = health.CurrentHealth - 1f;
            if (allowed <= 0f) return false;
            if (info.Amount > allowed) info.Amount = allowed;
            return true;
        }

        // ---------------------------------------------------------------- Comportamiento

        private void Update()
        {
            if (State == TankState.Down || health.IsDead) return;

            strikeTimer -= Time.deltaTime;
            if (anim.IsValid && agent.enabled)
                anim.SetFloat(SpeedHash, agent.speed > 0f ? agent.velocity.magnitude / agent.speed : 0f, 0.1f, Time.deltaTime);
            if (State == TankState.Defending)
            {
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                TryStrike();
            }
            else if (State == TankState.Following)
            {
                UpdateFollowing();
            }
        }

        private void UpdateFollowing()
        {
            if (leader == null || !agent.enabled || !agent.isOnNavMesh) return;

            Vector3 enemy;
            bool hasEnemy = FindEnemy(out enemy);
            repathTimer -= Time.deltaTime;

            if (hasEnemy)
            {
                // Va hacia el enemigo más cercano y golpea cuando lo tiene al alcance.
                agent.isStopped = false;
                if (repathTimer <= 0f)
                {
                    agent.SetDestination(enemy);
                    repathTimer = 0.25f;
                }

                TryStrike();
                return;
            }

            if (repathTimer > 0f) return;
            repathTimer = 0.25f;

            Vector3 fromLeader = Flat(transform.position - leader.position);
            float distance = fromLeader.magnitude;
            if (distance < 0.01f) fromLeader = -Flat(leader.forward);
            if (distance <= followDistance + followTolerance && distance >= 2f)
            {
                agent.isStopped = true;
                return;
            }

            Vector3 direction = fromLeader.normalized;
            Vector3 destination = leader.position + direction * followDistance;

            // Si la bardo ya está en ese lado, se aparta para no encimarse.
            if (bardTransform != null && Flat(destination - bardTransform.position).magnitude < 3f)
                destination = leader.position + Quaternion.Euler(0f, sideAngle, 0f) * direction * followDistance;

            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.isStopped = false;
                agent.SetDestination(hit.position);
            }
        }

        /// <summary>El enemigo más cercano al tanque entre los que están cerca de él o de la bardo.</summary>
        private bool FindEnemy(out Vector3 position)
        {
            position = default;
            float best = float.MaxValue;
            bool found = false;
            ScanEnemies(transform.position, ref best, ref position, ref found);
            if (bardTransform != null) ScanEnemies(bardTransform.position, ref best, ref position, ref found);
            return found;
        }

        private void ScanEnemies(Vector3 center, ref float best, ref Vector3 position, ref bool found)
        {
            int count = Physics.OverlapSphereNonAlloc(center, coverRadius, hits, enemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable enemy = hits[i].GetComponentInParent<IDamageable>();
                if (enemy == null || enemy.IsDead) continue;
                float sqr = (enemy.Transform.position - transform.position).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                position = enemy.Transform.position;
                found = true;
            }
        }

        private void TryStrike()
        {
            if (strikeTimer > 0f) return;

            int count = Physics.OverlapSphereNonAlloc(transform.position, strikeRadius, hits, enemyMask, QueryTriggerInteraction.Ignore);
            struck.Clear();
            for (int i = 0; i < count; i++)
            {
                IDamageable enemy = hits[i].GetComponentInParent<IDamageable>();
                if (enemy == null || enemy.IsDead || struck.Contains(enemy)) continue;
                struck.Add(enemy);
            }

            if (struck.Count == 0) return;
            strikeTimer = strikeInterval;
            for (int i = 0; i < struck.Count; i++)
            {
                Vector3 direction = struck[i].Transform.position - transform.position;
                direction.y = 0f;
                struck[i].TakeDamage(DamageInfo.Create(strikeDamage, gameObject, health.Team,
                    struck[i].Transform.position + Vector3.up, direction, strikeKnockback, true, true));
            }
        }

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) anim.SetTrigger(HitHash);
            if (State == TankState.Defending && !kneeling && health.Normalized <= kneelAt) Kneel(true);
        }

        private void OnDied(Health source, DamageInfo info)
        {
            State = TankState.Down;
            anim.SetTrigger(DieHash);
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            Kneel(true);
            Fell?.Invoke();
        }

        private void Kneel(bool on)
        {
            kneeling = on;
            // Con modelo animado se arrodilla su clip (parámetro Kneel); el provisional se achata.
            if (anim.Has(KneelHash)) anim.SetBool(KneelHash, on);
            else transform.localScale = on ? new Vector3(baseScale.x, baseScale.y * 0.8f, baseScale.z) : baseScale;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.9f, 0.5f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, strikeRadius);
            Gizmos.color = new Color(0.9f, 0.9f, 0.2f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, coverRadius);
        }
    }
}
