using System;
using System.Collections;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Core;
using TheLastBeat.Level;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Enemies.Boss
{
    public enum VarkasAttack { None, Sweep, Lance, Silence, Leap }

    /// <summary>
    /// Varkas, el teniente corrupto (tarea 57): el jefe del nivel 1, con 2 fases y ataques con aviso que el jugador aprende a esquivar.
    /// Va en el Teniente.prefab junto al EnemySoldier: el soldado le da el movimiento, la muerte y el pool (el nivel lo cuenta como
    /// siempre) y Varkas pone sus propios ataques. Mientras haya un aviso en el suelo, el soldado no se mueve (AddHold).
    ///
    ///  Fase 1:  Barrido (media luna de 4,5 m, 16 de daño, aviso de 0,9 s) y Lanzada (línea de 9 m hacia Lira, 18 de daño, aviso de 1 s;
    ///           después queda clavado 1,5 s y recibe más daño).
    ///  Fase 2:  a media vida, con el letrero «Varkas: ¡Basta de ruido!»: Orden de silencio (anillo que crece hasta 9 m en 1,5 s; corta la
    ///           canción y los hechizos y Lira no canta durante 6 s; el Muro de roca de Gromm lo bloquea) y Salto (círculo de 3 m sobre
    ///           Lira o Brasa, 22 de daño, aviso de 1,2 s). Sigue usando el Barrido.
    ///
    /// Un aturdimiento (el Temblor de Gromm) cancela el ataque en curso. Avisos en el suelo: Telegraph (A1, tarea 121).
    /// Sonidos: los de EnemySounds del prefab (aviso, golpe y grito). Para el HUD y las escenas: Phase, Normalized, PhaseChanged y Defeated.
    /// </summary>
    [RequireComponent(typeof(EnemySoldier), typeof(NavMeshAgent), typeof(Health))]
    public class Varkas : MonoBehaviour, IDamageFilter
    {
        [Header("Fase 2")]
        [Tooltip("Pasa a la fase 2 cuando su vida baja de esta fracción.")]
        [SerializeField, Range(0.1f, 0.9f)] private float phase2At = 0.5f;
        [SerializeField] private string phase2Text = "Varkas: ¡Basta de ruido!";
        [Tooltip("Segundos quieto y rugiendo al cambiar de fase (el golpe de la contera cae a los 0,73 s del clip). Corta el ataque que estuviera haciendo. 0: sigue como antes, andando mientras ruge.")]
        [SerializeField, Min(0f)] private float phaseChangePause = 1.2f;

        [Header("Ritmo")]
        [Tooltip("Segundos entre el final de un ataque y el siguiente.")]
        [SerializeField, Min(0f)] private float attackInterval = 2f;
        [Tooltip("Si Lira está a menos de esto, va por ella aunque el caballero esté más cerca.")]
        [SerializeField, Min(0f)] private float bardPriorityRadius = 6f;

        [Header("Barrido")]
        [SerializeField, Min(0.5f)] private float sweepRadius = 4.5f;
        [SerializeField, Range(30f, 360f)] private float sweepAngle = 180f;
        [SerializeField, Min(0f)] private float sweepDamage = 16f;
        [SerializeField, Min(0.1f)] private float sweepWindup = 0.9f;
        [SerializeField, Min(0f)] private float sweepRecover = 0.5f;
        [SerializeField, Min(0f)] private float sweepKnockback = 4f;

        [Header("Lanzada")]
        [SerializeField, Min(1f)] private float lanceLength = 9f;
        [SerializeField, Min(0.3f)] private float lanceWidth = 1.2f;
        [SerializeField, Min(0f)] private float lanceDamage = 18f;
        [SerializeField, Min(0.1f)] private float lanceWindup = 1f;
        [Tooltip("Segundos que queda clavado después de la Lanzada.")]
        [SerializeField, Min(0f)] private float lanceStuck = 1.5f;
        [Tooltip("Velocidad de la embestida de la Lanzada (m/s). El clip corre en el sitio y el código lo mueve.")]
        [SerializeField, Min(1f)] private float lungeSpeed = 30f;
        [Tooltip("Metros de la línea que cubre la punta de la alabarda al clavarse: Varkas recorre la línea menos este tramo.")]
        [SerializeField, Min(0f)] private float lungeTipReach = 2f;
        [Tooltip("Daño que recibe mientras está clavado (1,5 = un 50 % más).")]
        [SerializeField, Min(1f)] private float stuckDamageMultiplier = 1.5f;
        [SerializeField, Min(0f)] private float lanceCooldown = 6f;

        [Header("Orden de silencio (fase 2)")]
        [SerializeField, Min(1f)] private float silenceRadius = 9f;
        [Tooltip("Segundos que tarda el anillo en llegar al radio completo (el aviso).")]
        [SerializeField, Min(0.1f)] private float silenceExpand = 1.5f;
        [Tooltip("Segundos que Lira no canta (un corte normal son 4 s).")]
        [SerializeField, Min(0f)] private float silenceSeconds = 6f;
        [SerializeField, Min(0f)] private float silenceCooldown = 12f;

        [Header("Salto (fase 2)")]
        [SerializeField, Min(0.5f)] private float leapRadius = 3f;
        [SerializeField, Min(0f)] private float leapDamage = 22f;
        [SerializeField, Min(0.1f)] private float leapWindup = 1.2f;
        [SerializeField, Min(0.1f)] private float leapTime = 0.45f;
        [SerializeField, Min(0f)] private float leapCooldown = 8f;
        [SerializeField, Min(1f)] private float leapRange = 12f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int SweepHash = Animator.StringToHash("Attack");
        private static readonly int LanceHash = Animator.StringToHash("Lunge");
        private static readonly int LungingHash = Animator.StringToHash("Lunging");
        private static readonly int PlantHash = Animator.StringToHash("Plant");
        private static readonly int StuckHash = Animator.StringToHash("Stuck");
        private static readonly int SilenceHash = Animator.StringToHash("Silence");
        private static readonly int LeapHash = Animator.StringToHash("Leap");
        private static readonly int PhaseChangeHash = Animator.StringToHash("PhaseChange");
        private static readonly int HitHash = Animator.StringToHash("Hit");

        private EnemySoldier soldier;
        private Feedback.VarkasSweepVfx sweepVfx; // los efectos del modelo de Kevin (opcionales; salen con la animación)
        private Feedback.VarkasLungeVfx lungeVfx;
        private Feedback.VarkasLeapVfx leapVfx;
        private Feedback.VarkasSilenceVfx silenceVfx;
        private bool bardSilenced;
        private NavMeshAgent agent;
        private Health health;
        private EnemySounds sounds;
        private AnimatorParams anim;
        private LayerMask heroesMask;
        private readonly Collider[] hits = new Collider[16];

        private Coroutine routine;
        private TelegraphShape telegraph;
        private bool holding;
        private bool phasePausing;
        private Coroutine phaseRoutine;
        private bool stuck;
        private float attackTimer;
        private float lanceReadyAt, silenceReadyAt, leapReadyAt;

        /// <summary>Si es falso no elige ataques solo (pruebas y cinemáticas); DebugForceAttack sigue funcionando.</summary>
        public bool AutoAttack { get; set; } = true;

        public int Phase { get; private set; } = 1;
        public VarkasAttack CurrentAttack { get; private set; }
        public bool IsAttacking => CurrentAttack != VarkasAttack.None;
        public bool IsStuck => stuck;
        public Health Health => health;
        public float Normalized => health != null ? health.Normalized : 0f;
        public float Phase2Threshold => phase2At;
        public string Phase2Text => phase2Text;

        /// <summary>Cambió de fase (para el letrero, la barra de jefe y la música).</summary>
        public event Action<int> PhaseChanged;
        /// <summary>Cayó (para la escena teniente_cae).</summary>
        public event Action<Varkas> Defeated;
        /// <summary>Empieza a preparar un ataque (para sonidos y efectos de la línea C).</summary>
        public event Action<VarkasAttack> AttackStarted;
        /// <summary>Soltó el golpe de un ataque.</summary>
        public event Action<VarkasAttack> AttackLanded;

        private static readonly System.Collections.Generic.List<Varkas> active = new System.Collections.Generic.List<Varkas>(2);

        /// <summary>Los Varkas que hay en la escena ahora (la barra de jefe del HUD muestra el primero vivo).</summary>
        public static System.Collections.Generic.IReadOnlyList<Varkas> Active => active;

        public static event Action<Varkas, int> AnyPhaseChanged;
        public static event Action<Varkas> AnyDefeated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyPhaseChanged = null;
            AnyDefeated = null;
            active.Clear();
        }

        private void Awake()
        {
            soldier = GetComponent<EnemySoldier>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            sounds = GetComponent<EnemySounds>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
            sweepVfx = GetComponentInChildren<Feedback.VarkasSweepVfx>(true); // antes de que los efectos se suelten a la raíz
            lungeVfx = GetComponentInChildren<Feedback.VarkasLungeVfx>(true);
            leapVfx = GetComponentInChildren<Feedback.VarkasLeapVfx>(true);
            silenceVfx = GetComponentInChildren<Feedback.VarkasSilenceVfx>(true);
            if (silenceVfx != null) silenceVfx.MaxRadius = silenceRadius;
            if (sweepVfx != null) sweepVfx.Radius = sweepRadius;
            if (leapVfx != null) leapVfx.Radius = leapRadius;
            heroesMask = GameLayers.HeroesMask;
            soldier.SuppressOwnAttacks = true;
            Telegraph.Prewarm(4);
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            health.Damaged += OnDamaged;
            soldier.Died += OnSoldierDied;
            soldier.Respawned += OnRespawned;
        }

        private void OnDisable()
        {
            active.Remove(this);
            health.Damaged -= OnDamaged;
            soldier.Died -= OnSoldierDied;
            soldier.Respawned -= OnRespawned;
            AbortAttack();
            EndPhasePause();
        }

        /// <summary>Daño que recibe: mientras está clavado por su propia Lanzada, más.</summary>
        public bool Filter(ref DamageInfo info)
        {
            if (stuck) info.Amount *= stuckDamageMultiplier;
            return true;
        }

        private void OnRespawned()
        {
            AbortAttack();
            EndPhasePause();
            Phase = 1;
            attackTimer = 1f;
            stuck = false;
            lanceReadyAt = silenceReadyAt = leapReadyAt = Time.time;
        }

        // ---------------------------------------------------------------- Decidir

        private void Update()
        {
            if (anim.IsValid && agent.enabled && agent.isOnNavMesh)
                anim.SetFloat(SpeedHash, soldier.BaseSpeed > 0f ? agent.velocity.magnitude / soldier.BaseSpeed : 0f, 0.1f, Time.deltaTime); // contra la velocidad base: ralentizado, camina

            if (soldier.IsDead) return;

            // Un aturdimiento (el Temblor de Gromm) o la muerte cortan lo que esté haciendo.
            if (IsAttacking && soldier.State == EnemySoldier.SoldierState.Stunned && !stuck) AbortAttack();
            if (IsAttacking || phasePausing || soldier.State == EnemySoldier.SoldierState.Stunned) return;

            if (!AutoAttack) return;
            attackTimer -= Time.deltaTime;
            if (attackTimer > 0f) return;

            Health target = soldier.Target != null && HeroTargets.IsAlive(soldier.Target)
                ? soldier.Target
                : HeroTargets.FindBest(transform.position, bardPriorityRadius);
            if (target == null) return;

            VarkasAttack next = ChooseAttack(target);
            if (next != VarkasAttack.None) StartAttack(next, target);
        }

        private VarkasAttack ChooseAttack(Health target)
        {
            float now = Time.time;
            Health bard = HeroTargets.Bard;

            if (Phase >= 2)
            {
                // Orden de silencio: cuando Lira canta o alguien castea al alcance del anillo.
                if (now >= silenceReadyAt && SomeoneToSilence()) return VarkasAttack.Silence;
                // Salto: sobre Lira o Brasa si están a distancia de salto y no encima.
                if (now >= leapReadyAt && PickLeapTarget(out _)) return VarkasAttack.Leap;
            }

            if (now >= lanceReadyAt && HeroTargets.IsAlive(bard))
            {
                float d = Flat(bard.transform.position - transform.position).magnitude;
                if (d >= 3.5f && d <= lanceLength + 0.5f && !Blocked(bard.transform.position)) return VarkasAttack.Lance;
            }

            if (Flat(target.transform.position - transform.position).magnitude <= sweepRadius * 0.85f) return VarkasAttack.Sweep;
            return VarkasAttack.None;
        }

        private bool SomeoneToSilence()
        {
            Health bard = HeroTargets.Bard;
            var song = HeroTargets.IsAlive(bard) ? bard.GetComponent<SongBuff>() : null;
            if (song != null && song.IsSinging && Flat(bard.transform.position - transform.position).magnitude <= silenceRadius && !Blocked(bard.transform.position))
                return true;
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.IsDown) continue;
                var caster = brain.GetComponent<CompanionAbilityCaster>();
                if (caster != null && caster.IsCasting && Flat(brain.transform.position - transform.position).magnitude <= silenceRadius &&
                    !Blocked(brain.transform.position)) return true;
            }

            return false;
        }

        private bool PickLeapTarget(out Health picked)
        {
            picked = null;
            float best = float.MaxValue;
            Health bard = HeroTargets.Bard;
            if (HeroTargets.IsAlive(bard)) Consider(bard, ref picked, ref best);
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.IsDown || brain.Role == null || brain.Role.behavior == CompanionRole.Behavior.Tank) continue;
                Consider(brain.Health, ref picked, ref best);
            }

            return picked != null;
        }

        private void Consider(Health candidate, ref Health picked, ref float best)
        {
            float d = Flat(candidate.transform.position - transform.position).magnitude;
            if (d < 4f || d > leapRange || d >= best) return;
            picked = candidate;
            best = d;
        }

        private bool Blocked(Vector3 point) => RockWall.Blocks(transform.position + Vector3.up, point + Vector3.up);

        // ---------------------------------------------------------------- Ejecutar

        /// <summary>Lanza un ataque ya (para pruebas y para el director del nivel). Ignora las recargas.</summary>
        public void DebugForceAttack(VarkasAttack attack, Health forcedTarget = null)
        {
            AbortAttack();
            Health target = forcedTarget != null ? forcedTarget : soldier.Target != null ? soldier.Target : HeroTargets.FindBest(transform.position, bardPriorityRadius);
            if (target == null) target = HeroTargets.Knight;
            if (forcedTarget == null && attack == VarkasAttack.Leap && PickLeapTarget(out Health leapTarget)) target = leapTarget;
            if (forcedTarget == null && attack == VarkasAttack.Lance && HeroTargets.IsAlive(HeroTargets.Bard)) target = HeroTargets.Bard;
            StartAttack(attack, target);
        }

        private void StartAttack(VarkasAttack attack, Health target)
        {
            AbortAttack();
            CurrentAttack = attack;
            Hold();
            switch (attack)
            {
                case VarkasAttack.Sweep: routine = StartCoroutine(SweepRoutine(target)); break;
                case VarkasAttack.Lance: routine = StartCoroutine(LanceRoutine(target)); break;
                case VarkasAttack.Silence: routine = StartCoroutine(SilenceRoutine()); break;
                default: routine = StartCoroutine(LeapRoutine(target)); break;
            }

            AttackStarted?.Invoke(attack);
        }

        private IEnumerator SweepRoutine(Health target)
        {
            Face(target.transform.position);
            if (sweepVfx != null) sweepVfx.Aim(transform.forward);
            anim.SetTrigger(SweepHash);
            Windup();
            if (sweepVfx == null) telegraph = Telegraph.Cone(transform.position, transform.forward, sweepRadius, sweepAngle, sweepWindup); // con el modelo, el aviso es el de Kevin
            yield return WaitWhileNotInterrupted(sweepWindup);
            telegraph = null;

            Swing();
            Vector3 forward = transform.forward;
            int count = Physics.OverlapSphereNonAlloc(transform.position, sweepRadius, hits, heroesMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Vector3 to = Flat(hits[i].transform.position - transform.position);
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(forward, to) > sweepAngle * 0.5f) continue;
                Hit(hits[i], sweepDamage, sweepKnockback);
            }

            AttackLanded?.Invoke(VarkasAttack.Sweep);
            yield return new WaitForSeconds(sweepRecover);
            FinishAttack();
        }

        private IEnumerator LanceRoutine(Health target)
        {
            Vector3 direction = Flat(target.transform.position - transform.position);
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            direction.Normalize();
            Face(transform.position + direction);
            if (lungeVfx != null) lungeVfx.Aim(transform.position + direction * lanceLength);
            anim.SetBool(LungingHash, true);
            anim.SetTrigger(LanceHash);
            Windup();
            if (lungeVfx == null) telegraph = Telegraph.Line(transform.position, direction, lanceLength, lanceWidth, lanceWindup); // con el modelo, el aviso es el de Kevin
            yield return WaitWhileNotInterrupted(lanceWindup);
            telegraph = null;

            Swing();
            Vector3 center = transform.position + direction * (lanceLength * 0.5f) + Vector3.up;
            yield return LungeForward(direction);
            anim.SetBool(LungingHash, false);
            anim.SetTrigger(PlantHash);
            anim.SetBool(StuckHash, true);
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(lanceWidth * 0.5f, 1.2f, lanceLength * 0.5f), hits,
                Quaternion.LookRotation(direction), heroesMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Una pared o el Muro de roca detiene la lanzada.
                if (Blocked(hits[i].transform.position)) continue;
                Hit(hits[i], lanceDamage, 3f);
            }

            AttackLanded?.Invoke(VarkasAttack.Lance);
            lanceReadyAt = Time.time + lanceCooldown + lanceStuck;

            // Queda clavado: quieto y recibiendo más daño.
            stuck = true;
            yield return new WaitForSeconds(lanceStuck);
            stuck = false;
            anim.SetBool(StuckHash, false);
            FinishAttack();
        }

        /// <summary>
        /// La embestida de la Lanzada: el clip de Kevin corre en el sitio y a Varkas lo mueve el código. La punta entra en el suelo unos
        /// 2 m más allá de donde se detiene el objeto (docs/ARTE_Y_AUDIO.md), así que recorre la línea menos ese tramo.
        /// </summary>
        private IEnumerator LungeForward(Vector3 direction)
        {
            float distance = Mathf.Max(0f, lanceLength - lungeTipReach);
            float travelled = 0f;
            while (travelled < distance && !soldier.IsDead)
            {
                float step = Mathf.Min(lungeSpeed * Time.deltaTime, distance - travelled);
                Vector3 before = transform.position;
                if (agent.enabled && agent.isOnNavMesh) agent.Move(direction * step);
                if (Flat(transform.position - before).magnitude < step * 0.3f && step > 0.01f) break; // borde del NavMesh
                travelled += step;
                yield return null;
            }
        }

        private IEnumerator SilenceRoutine()
        {
            anim.SetTrigger(SilenceHash);
            Shout();
            bardSilenced = false;

            if (silenceVfx != null && anim.Has(SilenceHash))
            {
                // Con el modelo de Kevin el aviso y el efecto son su anillo: lo da el clip a los 0,53 s (evento OnSilence) y crece hasta el
                // radio en silenceExpand segundos. El silencio le llega a cada uno cuando el anillo lo alcanza, no antes.
                for (float waited = 0f; silenceVfx.Radius <= 0f && waited < 1.2f; waited += Time.deltaTime)
                {
                    if (Interrupted()) { AbortAttack(); yield break; }
                    yield return null;
                }

                Vector3 ringCentre = silenceVfx.Radius > 0f ? silenceVfx.Centre : transform.position;
                for (float t = 0f; t < silenceExpand; t += Time.deltaTime)
                {
                    if (Interrupted()) { AbortAttack(); yield break; }
                    SilenceWithin(ringCentre, silenceRadius * Mathf.Clamp01(t / silenceExpand));
                    yield return null;
                }

                SilenceWithin(ringCentre, silenceRadius);
            }
            else
            {
                telegraph = Telegraph.Ring(transform.position, silenceRadius, silenceExpand);
                yield return WaitWhileNotInterrupted(silenceExpand);
                telegraph = null;
                SilenceWithin(transform.position, silenceRadius);
            }

            AttackLanded?.Invoke(VarkasAttack.Silence);
            silenceReadyAt = Time.time + silenceCooldown;
            yield return new WaitForSeconds(0.5f);
            FinishAttack();
        }

        /// <summary>El anillo llega a todos los que están dentro de este radio y no tienen un muro de roca de por medio.</summary>
        private void SilenceWithin(Vector3 centre, float radius)
        {
            Health bard = HeroTargets.Bard;
            if (!bardSilenced && HeroTargets.IsAlive(bard) && Flat(bard.transform.position - centre).magnitude <= radius && !Blocked(bard.transform.position))
            {
                SongBuff song = bard.GetComponent<SongBuff>();
                if (song != null) song.Silence(silenceSeconds);
                bardSilenced = true;
            }

            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.IsDown) continue;
                if (Flat(brain.transform.position - centre).magnitude > radius || Blocked(brain.transform.position)) continue;
                var caster = brain.GetComponent<CompanionAbilityCaster>();
                if (caster != null) caster.Cancel();
            }
        }

        private bool Interrupted() => soldier.IsDead || soldier.State == EnemySoldier.SoldierState.Stunned;

        private IEnumerator LeapRoutine(Health target)
        {
            Vector3 landing = target.transform.position;
            if (NavMesh.SamplePosition(landing, out NavMeshHit hit, 3f, NavMesh.AllAreas)) landing = hit.position;
            Face(landing);
            if (leapVfx != null) leapVfx.Aim(landing);
            anim.SetTrigger(LeapHash);
            Windup();
            if (leapVfx == null) telegraph = Telegraph.Circle(landing, leapRadius, leapWindup); // con el modelo, el aviso es el de Kevin

            // Con el modelo de Kevin la altura va en el clip: se agacha, despega y cae justo cuando se llena el aviso (leapWindup);
            // el código solo lo desplaza por el suelo durante el vuelo. Sin modelo animado, espera el aviso y salta en arco.
            bool animated = anim.Has(LeapHash);
            float flight = animated ? Mathf.Min(leapTime, leapWindup) : leapTime;
            yield return WaitWhileNotInterrupted(leapWindup - (animated ? flight : 0f));
            telegraph = null;

            // El NavMeshAgent se apaga mientras vuela.
            Vector3 start = transform.position;
            agent.enabled = false;
            for (float t = 0f; t < flight; t += Time.deltaTime)
            {
                float k = t / flight;
                Vector3 p = Vector3.Lerp(start, landing, k);
                if (!animated) p.y += 2.5f * 4f * k * (1f - k);
                transform.position = p;
                yield return null;
            }

            transform.position = landing;
            agent.enabled = true;
            if (agent.isOnNavMesh) agent.Warp(landing);

            Swing();
            int count = Physics.OverlapSphereNonAlloc(landing, leapRadius, hits, heroesMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Hit(hits[i], leapDamage, 6f);
            AttackLanded?.Invoke(VarkasAttack.Leap);
            leapReadyAt = Time.time + leapCooldown;
            yield return new WaitForSeconds(0.5f);
            FinishAttack();
        }

        // Espera un tiempo, y se corta si lo aturden o muere (un aturdimiento cancela el ataque).
        private IEnumerator WaitWhileNotInterrupted(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (soldier.IsDead || soldier.State == EnemySoldier.SoldierState.Stunned)
                {
                    AbortAttack();
                    yield break;
                }

                yield return null;
            }
        }

        private void Hit(Collider collider, float damage, float knockback)
        {
            IDamageable hero = collider.GetComponentInParent<IDamageable>();
            if (hero == null || hero.IsDead) return;
            Vector3 direction = Flat(hero.Transform.position - transform.position);
            hero.TakeDamage(DamageInfo.Create(damage, gameObject, health.Team, hero.Transform.position + Vector3.up, direction, knockback, true, true));
        }

        private void FinishAttack()
        {
            CurrentAttack = VarkasAttack.None;
            routine = null;
            attackTimer = attackInterval;
            Release();
        }

        /// <param name="flinch">
        /// Si cancelan un ataque en curso (aturdimiento...), la animación no se entera sola y seguiría con su aviso del suelo: se corta con la
        /// reacción al golpe. El cambio de fase no lo hace: su rugido ya interrumpe la animación.
        /// </param>
        private void AbortAttack(bool flinch = true)
        {
            if (flinch && CurrentAttack != VarkasAttack.None && isActiveAndEnabled && !soldier.IsDead) anim.SetTrigger(HitHash);
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (telegraph != null) telegraph.Cancel();
            telegraph = null;
            stuck = false;
            anim.SetBool(LungingHash, false);
            anim.SetBool(StuckHash, false);
            if (!agent.enabled && !soldier.IsDead) agent.enabled = true;
            if (CurrentAttack != VarkasAttack.None) attackTimer = attackInterval;
            CurrentAttack = VarkasAttack.None;
            Release();
        }

        private void Hold()
        {
            if (holding) return;
            holding = true;
            soldier.AddHold();
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        private void Release()
        {
            if (!holding) return;
            holding = false;
            soldier.RemoveHold();
            if (agent.enabled && agent.isOnNavMesh && !soldier.IsDead) agent.isStopped = false;
        }

        // ---------------------------------------------------------------- Fases, caída y sonidos

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (Phase == 1 && !health.IsDead && health.Normalized <= phase2At) EnterPhase2();
        }

        private void EnterPhase2()
        {
            Phase = 2;
            anim.SetTrigger(PhaseChangeHash);
            Shout();
            if (phaseChangePause > 0f)
            {
                AbortAttack(false); // el clip del rugido ya interrumpió su animación: que el ataque no siga por su cuenta
                EndPhasePause();
                phaseRoutine = StartCoroutine(PhasePause());
            }

            LevelFlow flow = FindFirstObjectByType<LevelFlow>();
            if (flow != null) flow.Announce(phase2Text);
            PhaseChanged?.Invoke(2);
            AnyPhaseChanged?.Invoke(this, 2);
        }

        // Quieto mientras ruge: sin andar ni empezar otro ataque hasta que pase la pausa.
        private IEnumerator PhasePause()
        {
            phasePausing = true;
            Hold();
            for (float t = 0f; t < phaseChangePause; t += Time.deltaTime)
            {
                if (soldier.IsDead) break;
                yield return null;
            }

            phaseRoutine = null;
            phasePausing = false;
            attackTimer = Mathf.Max(attackTimer, 0.5f);
            Release();
        }

        private void EndPhasePause()
        {
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            phaseRoutine = null;
            if (!phasePausing) return;
            phasePausing = false;
            Release();
        }

        private void OnSoldierDied(EnemySoldier s)
        {
            AbortAttack();
            EndPhasePause();
            Defeated?.Invoke(this);
            AnyDefeated?.Invoke(this);
        }

        private void Windup()
        {
            if (sounds != null && !sounds.windup.IsEmpty) SfxPlayer.Play(sounds.windup);
        }

        private void Swing()
        {
            if (sounds != null && !sounds.swing.IsEmpty) SfxPlayer.Play(sounds.swing);
        }

        private void Shout()
        {
            if (sounds != null && !sounds.spawn.IsEmpty) SfxPlayer.Play(sounds.spawn); // Teniente_Grito
        }

        private void Face(Vector3 point)
        {
            Vector3 direction = Flat(point - transform.position);
            if (direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(direction);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, sweepRadius);
            Gizmos.color = new Color(0.8f, 0.4f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, silenceRadius);
        }
    }
}
