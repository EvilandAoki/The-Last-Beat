using System;
using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Core;
using TheLastBeat.Enemies;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions
{
    /// <summary>
    /// Base de IA para los compañeros de la fase 2 (tarea 51): seguir sin estorbar, elegir objetivo y colocarse según el
    /// rol. Quien decide cuándo usar las habilidades es el componente de cada personaje, que le pregunta a este lo que ve
    /// (enemigos cerca, el mejor grupo, quién amenaza a quién) y mueve al compañero con AddMoveLock mientras castea.
    ///
    ///  · Puesto: un lugar a Follow Distance del caballero, a un lado de su espalda (Slot Angle). Se aparta de los demás
    ///    compañeros y de la bardo (Separation) y nunca se queda delante del caballero.
    ///  · Peligro (Support y Ranged): huye de los enemigos con histéresis (entra en Danger Radius, sale en Safe Radius).
    ///  · Tank: sale al encuentro del enemigo más cercano a él o a quienes protege.
    ///  · Atascos: se recoloca; si el caballero se aleja mucho, se teletransporta junto a él.
    ///  · Caída: queda fuera de combate (Fell). Si el rol lo pide, además es derrota (Defeated).
    ///  · Los efectos de estado se respetan: aturdido no se mueve y la ralentización baja su velocidad.
    ///
    /// Depuración visible: Gizmos con el puesto, los radios, el objetivo actual y el estado.
    /// Lo usan Gromm y Brasa. La bardo migra después (tarea 52). Sin asignaciones en combate.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class CompanionBrain : MonoBehaviour
    {
        public enum BrainState { Following, Fleeing, Engaging, Healing, Down }

        private const int ScanBuffer = 48;

        [SerializeField] private CompanionRole role;
        [Tooltip("Nombre que muestra el HUD. Vacío = el nombre del objeto.")]
        [SerializeField] private string displayName;
        [Tooltip("A quién sigue. Vacío = el PlayerController de la escena.")]
        [SerializeField] private Transform leader;
        [SerializeField] private bool drawGizmos = true;

        private static readonly List<CompanionBrain> all = new List<CompanionBrain>();

        private NavMeshAgent agent;
        private Health health;
        private StatusEffects status;
        private LayerMask enemyMask;
        private readonly Collider[] buffer = new Collider[ScanBuffer];
        private readonly List<EnemySoldier> soldiers = new List<EnemySoldier>(ScanBuffer);
        private readonly List<Health> enemies = new List<Health>(ScanBuffer);

        private int moveLocks;
        private float nextDecision;
        private float stuckTimer;
        private bool stunHeld;
        private Vector3 slot;
        private Vector3 lastCheckPosition;
        private Transform engageTarget;

        // Pista curativa de la bardo: al abrirse, cada compañero tira una vez según su vida si va a curarse en ella.
        private bool wantsHeal;
        private Vector3 healCenter;
        private float healRadius;
        private float healUntil;

        // Reunión (el director la pide antes de cerrar una arena): corre al máximo hasta este instante.
        private float regroupUntil;

        public CompanionRole Role => role;
        public string DisplayName => displayName;
        public Health Health => health;
        public BrainState State { get; private set; } = BrainState.Following;
        public bool IsDown => State == BrainState.Down;
        public bool IsStunned => status != null && status.IsStunned;
        public bool IsMoveLocked => moveLocks > 0;

        /// <summary>true = el cerebro no mueve al compañero (lo manda otro componente: cinemática, defensa del rescate).</summary>
        public bool Paused { get; set; }
        public Transform Leader => leader;
        public NavMeshAgent Agent => agent;
        /// <summary>El puesto al que quiere llegar (para depurar y para quien lo necesite).</summary>
        public Vector3 Slot => slot;

        /// <summary>Los compañeros activos de la escena (para no amontonarse y para el HUD).</summary>
        public static IReadOnlyList<CompanionBrain> All => all;

        /// <summary>Cambió el estado (para animación, interfaz o sonido).</summary>
        public event Action<BrainState> StateChanged;
        /// <summary>Cayó: queda fuera de combate. El nivel decide si es derrota.</summary>
        public event Action<CompanionBrain> Fell;
        /// <summary>Cayó y el rol dice que perderlo es perder el nivel.</summary>
        public event Action<CompanionBrain> Defeated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => all.Clear();

        public void SetRole(CompanionRole newRole) => role = newRole;
        public void SetLeader(Transform newLeader) => leader = newLeader;

        /// <summary>La deja clavada en el sitio (casteo, cinemática). Cada AddMoveLock necesita su RemoveMoveLock.</summary>
        public void AddMoveLock()
        {
            moveLocks++;
            if (moveLocks == 1) HoldAgent();
        }

        public void RemoveMoveLock()
        {
            if (moveLocks == 0) return;
            moveLocks--;
            if (moveLocks > 0 || IsDown) return;
            ReleaseAgent();
        }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            status = GetComponent<StatusEffects>();
            enemyMask = GameLayers.EnemyMask;
            gameObject.layer = GameLayers.Ally;
            health.SetTeam(Team.Heroes);
            agent.stoppingDistance = 0.1f;
        }

        private void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            health.Died += OnDied;
            DanceFloorAbility.FloorOpened += OnFloorOpened;
            wantsHeal = false;
            if (role != null && role.attackable) HeroTargets.RegisterAlly(health);
        }

        private void OnDisable()
        {
            all.Remove(this);
            health.Died -= OnDied;
            DanceFloorAbility.FloorOpened -= OnFloorOpened;
            HeroTargets.UnregisterAlly(health);
            moveLocks = 0;
        }

        private void Start()
        {
            if (leader == null)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player != null) leader = player.transform;
            }

            if (role == null) Debug.LogWarning("[CompanionBrain] Falta asignar un rol (CompanionRole).", this);
            if (leader == null) Debug.LogWarning("[CompanionBrain] No hay a quién seguir: asigna 'leader' o pon un PlayerController.", this);
        }

        // ---------------------------------------------------------------- Decisión

        private void Update()
        {
            if (IsDown || Paused || role == null || leader == null) return;
            if (!agent.isOnNavMesh)
            {
                Recover();
                return;
            }

            if (IsStunned)
            {
                if (!stunHeld) { stunHeld = true; HoldAgent(); }
                return;
            }

            if (stunHeld)
            {
                stunHeld = false;
                if (moveLocks == 0) ReleaseAgent();
            }

            if (moveLocks > 0) return;

            if (Time.time < nextDecision) return;
            nextDecision = Time.time + role.decisionInterval;

            // El tanque que protege a los demás también ve a los enemigos que rodean a sus aliados, aunque estén lejos de él.
            float scan = Mathf.Max(role.safeRadius, role.engageRadius);
            if (role.guardAllies && role.behavior == CompanionRole.Behavior.Tank) scan = Mathf.Max(scan, role.engageRadius + role.guardRadius);
            // A distancia (Brasa) también ve a los enemigos que se acercan a sus aliados, dentro de su alcance de ataque.
            if (role.behavior == CompanionRole.Behavior.Ranged) scan = Mathf.Max(scan, role.attackRange + 3f);
            ScanEnemies(scan);
            Decide();
            CheckStuck();
        }

        private void Decide()
        {
            float slow = status != null ? status.SpeedMultiplier : 1f;
            Vector3 threat = default;
            bool threatened = role.flees && role.behavior != CompanionRole.Behavior.Tank &&
                              NearestEnemy(State == BrainState.Fleeing ? role.safeRadius : role.dangerRadius, out threat);

            if (threatened)
            {
                SetState(BrainState.Fleeing);
                Flee(threat, slow);
                return;
            }

            if (TryHeal(slow)) return;

            if (role.behavior == CompanionRole.Behavior.Tank && TryEngage(slow)) return;

            SetState(BrainState.Following);
            Follow(slow);
        }

        // ---------------------------------------------------------------- Pista curativa

        private void OnFloorOpened(Vector3 center, float radius, float seconds)
        {
            wantsHeal = false;
            if (role == null || !role.seeksHealingFloor || IsDown || leader == null) return;
            if (Flat(center - leader.position).magnitude > role.leashRadius + radius) return; // quedaría fuera de su correa

            float life = health.MaxHealth > 0f ? health.CurrentHealth / health.MaxHealth : 1f;
            if (life >= role.healFloorIgnoreAbove) return;
            if (life >= role.healFloorSureBelow && UnityEngine.Random.value > role.healFloorChanceBelow) return;

            wantsHeal = true;
            healCenter = center;
            healRadius = radius;
            healUntil = Time.time + seconds;
        }

        /// <summary>
        /// Va a la Pista de baile y se queda dentro mientras dure y le falte vida. Va después de huir de un peligro (y de castear,
        /// que bloquea el movimiento) y antes de seguir al caballero.
        /// </summary>
        private bool TryHeal(float slow)
        {
            if (!wantsHeal) return false;
            if (Time.time >= healUntil || health.CurrentHealth >= health.MaxHealth * 0.98f ||
                Flat(healCenter - leader.position).magnitude > role.leashRadius + healRadius)
            {
                wantsHeal = false;
                return false;
            }

            SetState(BrainState.Healing);
            agent.speed = role.followSpeed * slow * role.catchUpMaxMultiplier * 0.8f; // va con prisa: la pista dura poco
            agent.stoppingDistance = 0.1f;
            if (Flat(healCenter - transform.position).magnitude <= healRadius * 0.6f)
            {
                agent.isStopped = true; // ya está dentro
                return true;
            }

            agent.isStopped = false;
            MoveTo(healCenter);
            return true;
        }

        /// <summary>El director de una arena pide reunir al grupo: durante ese tiempo corre al máximo hacia su puesto.</summary>
        public void Regroup(float seconds) => regroupUntil = Time.time + seconds;

        /// <summary>true si está a menos de radius (en el plano) de ese punto.</summary>
        public bool IsNear(Vector3 point, float radius) => Flat(point - transform.position).magnitude <= radius;

        /// <summary>Lo lleva junto al caballero ya, con un destello (último recurso cuando no hay camino).</summary>
        public void TeleportToLeader() => WarpNearLeader();

        private void Follow(float slow)
        {
            slot = ComputeSlot();
            Vector3 toSlot = Flat(slot - transform.position);
            Vector3 fromLeader = Flat(transform.position - leader.position);

            bool tooClose = fromLeader.magnitude < role.minDistance;
            if (toSlot.magnitude <= role.tolerance && !tooClose)
            {
                agent.isStopped = true;
                return;
            }

            // Cuanto más lejos de su puesto, más rápido corre para alcanzar al caballero (o al máximo si lo reúnen).
            float far = Mathf.InverseLerp(role.catchUpStartDistance, Mathf.Max(role.catchUpStartDistance + 0.1f, role.catchUpFullDistance), toSlot.magnitude);
            if (Time.time < regroupUntil) far = 1f;
            agent.speed = role.followSpeed * slow * Mathf.Lerp(1f, role.catchUpMaxMultiplier, far);
            agent.isStopped = false;
            MoveTo(slot);
        }

        /// <summary>El puesto: a Follow Distance, rotado Slot Angle desde la espalda del caballero y lejos de los demás.</summary>
        private Vector3 ComputeSlot()
        {
            Vector3 back = -Flat(leader.forward);
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            back.Normalize();

            Vector3 best = leader.position + Quaternion.Euler(0f, role.slotAngle, 0f) * back * role.followDistance;
            if (role.separation <= 0f || !TooCloseToOthers(best)) return best;

            // Prueba otros ángulos alrededor de la espalda (nunca por delante del caballero) hasta encontrar sitio libre.
            for (int step = 1; step <= 6; step++)
            {
                foreach (float sign in new[] { 1f, -1f })
                {
                    float angle = Mathf.Clamp(role.slotAngle + sign * step * 25f, -150f, 150f);
                    Vector3 candidate = leader.position + Quaternion.Euler(0f, angle, 0f) * back * role.followDistance;
                    if (!TooCloseToOthers(candidate)) return candidate;
                }
            }

            return best;
        }

        private bool TooCloseToOthers(Vector3 point)
        {
            float sqr = role.separation * role.separation;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain other = all[i];
                if (other == this || other == null || other.IsDown) continue;
                if (Flat(other.transform.position - point).sqrMagnitude < sqr) return true;
            }

            // Lira también cuenta, salvo que quien pregunta sea ella: si no, rechazaría su propio puesto por estar cerca de ella misma,
            // saltaría a otro ángulo y, al llegar, volvería a rechazarlo (oscilaba sin parar).
            Health bard = HeroTargets.Bard;
            return HeroTargets.IsAlive(bard) && bard.gameObject != gameObject && Flat(bard.transform.position - point).sqrMagnitude < sqr;
        }

        private void Flee(Vector3 threat, float slow)
        {
            Vector3 away = Flat(transform.position - threat);
            if (away.sqrMagnitude < 0.01f) away = -Flat(transform.forward);
            Vector3 toLeader = Flat(leader.position - transform.position);
            Vector3 direction = (away.normalized + toLeader.normalized * role.leaderBias).normalized;

            agent.speed = role.fleeSpeed * slow;
            agent.isStopped = false;

            // Con un tanque en el grupo (Gromm), el apoyo se refugia detrás de él en lugar de correr lejos.
            if (role.seeksShelter && FindShelter(threat, out Vector3 shelter))
            {
                if (Flat(shelter - transform.position).magnitude <= 0.8f) agent.isStopped = true; // ya está a salvo
                else MoveTo(shelter);
                return;
            }

            if (!MoveTo(Leashed(transform.position + direction * role.fleeDistance)))
                MoveTo(Leashed(transform.position + direction * role.fleeDistance * 0.5f));
        }

        /// <summary>El punto detrás del tanque más cercano (lejos del enemigo), dentro de la correa del caballero.</summary>
        private bool FindShelter(Vector3 threat, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain tank = all[i];
                if (tank == this || tank == null || tank.IsDown || tank.role == null || tank.role.behavior != CompanionRole.Behavior.Tank) continue;
                Vector3 awayFromThreat = Flat(tank.transform.position - threat);
                if (awayFromThreat.sqrMagnitude < 0.01f) continue;
                Vector3 candidate = tank.transform.position + awayFromThreat.normalized * role.shelterDistance;
                if (Flat(candidate - leader.position).magnitude > role.leashRadius) continue;
                float sqr = Flat(candidate - transform.position).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                point = candidate;
            }

            return best < float.MaxValue;
        }

        private bool TryEngage(float slow)
        {
            // Con aliados frágiles en peligro, se interpone entre ellos y el enemigo.
            if (role.guardAllies && FindGuardPoint(out Vector3 guardPoint, out Transform threat))
            {
                engageTarget = threat;
                SetState(BrainState.Engaging);
                agent.speed = role.followSpeed * slow;
                agent.stoppingDistance = 0.3f;
                if (Flat(guardPoint - transform.position).magnitude <= 0.8f) agent.isStopped = true; // ya está en su sitio
                else
                {
                    agent.isStopped = false;
                    MoveTo(guardPoint);
                }

                return true;
            }

            // El enemigo más cercano a él o al caballero, dentro de la correa.
            Transform best = null;
            float bestSqr = role.engageRadius * role.engageRadius;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health enemy = enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                if (Flat(enemy.transform.position - leader.position).magnitude > role.leashRadius) continue;
                float sqr = Flat(enemy.transform.position - transform.position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = enemy.transform; }
            }

            engageTarget = best;
            if (best == null) return false;

            SetState(BrainState.Engaging);
            agent.speed = role.followSpeed * slow;
            agent.stoppingDistance = role.engageStopDistance;
            agent.isStopped = false;
            MoveTo(best.position);
            return true;
        }

        /// <summary>
        /// El punto donde interponerse: junto al aliado frágil (Lira o un compañero que no sea tanque) con un enemigo
        /// cerca, a Guard Distance de él en dirección al enemigo. Elige al aliado con el enemigo más cercano.
        /// </summary>
        public bool FindGuardPoint(out Vector3 point, out Transform threat)
        {
            point = default;
            threat = null;
            float best = role.guardRadius * role.guardRadius;
            Health bard = HeroTargets.Bard;
            if (HeroTargets.IsAlive(bard)) ConsiderAlly(bard.transform, ref best, ref point, ref threat);
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain other = all[i];
                if (other == this || other == null || other.IsDown || other.role == null) continue;
                if (other.role.behavior != CompanionRole.Behavior.Ranged) continue; // el apoyo (Lira) ya entra por HeroTargets.Bard
                ConsiderAlly(other.transform, ref best, ref point, ref threat);
            }

            return threat != null;
        }

        private void ConsiderAlly(Transform ally, ref float best, ref Vector3 point, ref Transform threat)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                Health enemy = enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                Vector3 toEnemy = Flat(enemy.transform.position - ally.position);
                float sqr = toEnemy.sqrMagnitude;
                if (sqr >= best || sqr < 0.01f) continue;
                Vector3 candidate = ally.position + toEnemy.normalized * Mathf.Min(role.guardDistance, toEnemy.magnitude);
                if (Flat(candidate - leader.position).magnitude > role.leashRadius) continue;
                best = sqr;
                point = candidate;
                threat = enemy.transform;
            }
        }

        private bool MoveTo(Vector3 target)
        {
            if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return false;
            if (State != BrainState.Engaging) agent.stoppingDistance = 0.1f;
            return agent.SetDestination(hit.position);
        }

        private Vector3 Leashed(Vector3 destination)
        {
            Vector3 fromLeader = Flat(destination - leader.position);
            return fromLeader.magnitude > role.leashRadius ? leader.position + fromLeader.normalized * role.leashRadius : destination;
        }

        // ---------------------------------------------------------------- Lo que ve (para las habilidades)

        /// <summary>Revisa los enemigos vivos a menos de radius. Se llama solo al decidir; las habilidades usan los resultados.</summary>
        private void ScanEnemies(float radius)
        {
            soldiers.Clear();
            enemies.Clear();
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, buffer, enemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health enemy = buffer[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead || enemies.Contains(enemy)) continue;
                enemies.Add(enemy);
                EnemySoldier soldier = enemy.GetComponent<EnemySoldier>();
                if (soldier != null) soldiers.Add(soldier);
            }
        }

        /// <summary>Los enemigos vivos del último escaneo (hasta el mayor de Safe Radius y Engage Radius).</summary>
        public IReadOnlyList<Health> Enemies => enemies;

        /// <summary>Enemigo más cercano a menos de radius, y su posición.</summary>
        public bool NearestEnemy(float radius, out Vector3 position)
        {
            position = default;
            float best = radius * radius;
            bool found = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null || enemies[i].IsDead) continue;
                float sqr = (enemies[i].transform.position - transform.position).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                position = enemies[i].transform.position;
                found = true;
            }

            return found;
        }

        /// <summary>Cuántos enemigos vivos hay a menos de radius de un punto.</summary>
        public int CountEnemiesNear(Vector3 point, float radius)
        {
            int n = 0;
            float sqr = radius * radius;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i] != null && !enemies[i].IsDead && Flat(enemies[i].transform.position - point).sqrMagnitude <= sqr) n++;
            return n;
        }

        /// <summary>
        /// El centro del grupo de enemigos más grande: el enemigo con más vecinos a menos de clusterRadius, dentro de
        /// range de este compañero. Devuelve cuántos caen en ese grupo (0 si no hay enemigos).
        /// </summary>
        public int BestCluster(float range, float clusterRadius, out Vector3 center)
        {
            center = default;
            int bestCount = 0;
            float rangeSqr = range * range;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null || enemies[i].IsDead) continue;
                Vector3 p = enemies[i].transform.position;
                if (Flat(p - transform.position).sqrMagnitude > rangeSqr) continue;
                int n = CountEnemiesNear(p, clusterRadius);
                if (n > bestCount) { bestCount = n; center = p; }
            }

            return bestCount;
        }

        /// <summary>true si algún soldado cercano prepara un golpe contra target (para reaccionar al peligro de otro).</summary>
        public bool AnyoneWindingUpAgainst(Health target)
        {
            if (target == null) return false;
            for (int i = 0; i < soldiers.Count; i++)
                if (soldiers[i] != null && soldiers[i].IsPreparingAttack && soldiers[i].Target == target) return true;
            return false;
        }

        // ---------------------------------------------------------------- Atascos, caída y estados

        private void CheckStuck()
        {
            float leaderDistance = Flat(leader.position - transform.position).magnitude;
            if (leaderDistance > role.teleportDistance)
            {
                WarpNearLeader();
                return;
            }

            // Frente a su enemigo (tanque) o ya en su puesto no está atascado: solo espera.
            bool atEnemy = State == BrainState.Engaging && engageTarget != null &&
                           Flat(engageTarget.position - transform.position).magnitude <= role.engageStopDistance + 1.5f;
            bool tryingToMove = !atEnemy && !agent.isStopped && agent.hasPath && !agent.pathPending &&
                                agent.remainingDistance > agent.stoppingDistance + 1f;

            // Sin camino hasta su puesto (una barricada cerrada o un tramo sin NavMesh por el que el caballero sí pasa): el agente
            // llega al final del camino parcial y se queda quieto, pero ya no "intenta moverse". Si está lejos de su puesto y parado,
            // también cuenta como atascado.
            // (no se mira pathPending: MoveTo acaba de pedir el camino en esta misma decisión y siempre estaría pendiente)
            bool strandedFromSlot = State == BrainState.Following && !atEnemy &&
                                    Flat(slot - transform.position).magnitude > role.tolerance + 2.5f;
            // "Parado" se mide por lo que de verdad se movió desde la última decisión: contra un muro el agente puede seguir
            // diciendo que lleva velocidad mientras no avanza.
            float moved = Flat(transform.position - lastCheckPosition).magnitude;
            lastCheckPosition = transform.position;
            bool still = moved < 0.15f || agent.velocity.sqrMagnitude < 0.04f;
            stuckTimer = (tryingToMove || strandedFromSlot) && still ? stuckTimer + role.decisionInterval : 0f;
            // Si el jugador lo está viendo, espera más antes de saltar: que se note lo menos posible.
            if (stuckTimer >= (OnScreen() ? role.stuckTimeVisible : role.stuckTime))
            {
                stuckTimer = 0f;
                WarpNearLeader();
            }
        }

        private bool OnScreen()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(transform.position);
            return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
        }

        private void WarpNearLeader()
        {
            Vector3 target = ComputeSlot();
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas) ||
                NavMesh.SamplePosition(leader.position, out hit, 6f, NavMesh.AllAreas))
            {
                VFX.Vfx.Play(VFX.VfxKind.Impact, transform.position + Vector3.up, 1.5f); // destello de salida y de llegada
                agent.Warp(hit.position);
                VFX.Vfx.Play(VFX.VfxKind.Impact, hit.position + Vector3.up, 1.5f);
            }
        }

        private void Recover()
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) agent.Warp(hit.position);
            else if (leader != null) WarpNearLeader();
        }

        private void HoldAgent()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        private void ReleaseAgent()
        {
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            stuckTimer = 0f;
            nextDecision = 0f; // decide de inmediato qué hacer
        }

        private void OnDied(Health source, DamageInfo info)
        {
            SetState(BrainState.Down);
            moveLocks = 0;
            HoldAgent();
            HeroTargets.UnregisterAlly(health);
            Fell?.Invoke(this);
            if (role != null && role.lossIsDefeat) Defeated?.Invoke(this);
        }

        /// <summary>Lo levanta (reinicio del nivel): vida llena y a seguir al caballero.</summary>
        public void Revive(Vector3 position)
        {
            health.ResetHealth();
            if (status != null) status.ClearAll();
            moveLocks = 0;
            stunHeld = false;
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 4f, NavMesh.AllAreas)) position = hit.position;
            if (agent.enabled) agent.Warp(position);
            else transform.position = position;
            if (role != null && role.attackable) HeroTargets.RegisterAlly(health);
            ReleaseAgent();
            SetState(BrainState.Following);
        }

        private void SetState(BrainState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || role == null) return;
            Vector3 p = transform.position;
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.35f);
            Gizmos.DrawWireSphere(p, role.tolerance);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(p, role.dangerRadius);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.3f);
            Gizmos.DrawWireSphere(p, role.safeRadius);
            if (role.behavior == CompanionRole.Behavior.Tank)
            {
                Gizmos.color = new Color(0.9f, 0.5f, 0.2f, 0.4f);
                Gizmos.DrawWireSphere(p, role.engageRadius);
            }

            if (Application.isPlaying)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(slot, 0.4f);
                Gizmos.DrawLine(p + Vector3.up, slot + Vector3.up);
                if (engageTarget != null && State == BrainState.Engaging)
                {
                    Gizmos.color = Color.red;
                    Gizmos.DrawLine(p + Vector3.up, engageTarget.position + Vector3.up);
                }
#if UNITY_EDITOR
                UnityEditor.Handles.Label(p + Vector3.up * 2.8f, $"{role.displayName}: {State}");
#endif
            }
        }
    }
}
