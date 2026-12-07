using System;
using System.Collections;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Core;
using TheLastBeat.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Enemies
{
    public enum BruteAction { None, Smash, Charge }

    /// <summary>
    /// Demonio bruto (tarea 56): lento y con mucha vida. Va en Bruto.prefab junto al EnemySoldier, que le da el movimiento, la
    /// muerte, el pool y los efectos de estado; el bruto pone sus ataques (como Varkas, SuppressOwnAttacks). No se tambalea con los
    /// golpes pesados del caballero (heavyHitStun 0 en el prefab): solo el aturdimiento (Temblor, choque) le corta un ataque.
    ///
    ///  Mazazo:     círculo delante de él con 1,2 s de aviso; 25 de daño, empuja y, como todo golpe que interrumpe, corta la
    ///              canción de Lira y el casteo de Brasa. Después queda 1,2 s recuperándose: es el momento de pegarle.
    ///  Arremetida: línea de 1 s de aviso y carrera de 10 m en línea recta que arrolla a los héroes (20 de daño). Si choca con una
    ///              pared o con el Muro de roca de Gromm queda aturdido 2 s. Gromm se entera por GrommAI.BroadcastThreat.
    ///
    /// Blanco: el que lo provocó (Gromm) y si no el del soldado (Lira si está cerca, si no el más cercano). Valores en
    /// docs/DISENO_COMBATE.md. Sonidos: EnemySounds del prefab (Bruto_Aviso, Bruto_Golpe). Animator (opcional, los de Bruto.controller): Speed, Attack
    /// (Mazazo), Charge con Charging (carrera), Crash (choque) y Stunned (bool, mientras dure el aturdimiento). Efectos de la línea C: SmashImpact, ChargeDust y ChargeCrash.
    /// </summary>
    [RequireComponent(typeof(EnemySoldier), typeof(NavMeshAgent), typeof(Health))]
    public class BruteAttack : MonoBehaviour
    {
        [Header("Mazazo")]
        [SerializeField, Min(0.5f)] private float smashRadius = 3.5f; // el del efecto de Kevin en Test_47: aviso y daño miden lo mismo
        [Tooltip("Distancia hacia delante del centro del círculo.")]
        [SerializeField, Min(0f)] private float smashForward = 1.4f;
        [Tooltip("Empieza el Mazazo si su blanco está a menos de esto.")]
        [SerializeField, Min(0.5f)] private float smashReach = 2.8f;
        [SerializeField, Min(0.1f)] private float smashWindup = 1.2f;
        [SerializeField, Min(0f)] private float smashDamage = 25f;
        [SerializeField, Min(0f)] private float smashKnockback = 6f;
        [Tooltip("Segundos quieto después del Mazazo.")]
        [SerializeField, Min(0f)] private float smashRecover = 1.2f;
        [SerializeField, Min(0f)] private float smashCooldown = 1.5f;

        [Header("Arremetida")]
        [SerializeField, Min(1f)] private float chargeLength = 10f;
        [SerializeField, Min(0.3f)] private float chargeWidth = 1.6f;
        [Tooltip("La usa si su blanco está entre esta distancia y el largo de la carrera.")]
        [SerializeField, Min(0f)] private float chargeMinDistance = 4.5f;
        [SerializeField, Min(0.1f)] private float chargeWindup = 1f;
        [SerializeField, Min(1f)] private float chargeSpeed = 7f; // la de la animación de Kevin (Test_47): si cambia, también BruteModelSetup.ChargeMoveSpeed
        [SerializeField, Min(0f)] private float chargeDamage = 20f;
        [SerializeField, Min(0f)] private float chargeKnockback = 7f;
        [Tooltip("Segundos aturdido si choca con una pared o con el Muro de roca.")]
        [SerializeField, Min(0f)] private float crashStun = 2f;
        [SerializeField, Min(0f)] private float chargeRecover = 0.6f;
        [SerializeField, Min(0f)] private float chargeCooldown = 8f;

        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int ChargeHash = Animator.StringToHash("Charge");
        private static readonly int ChargingHash = Animator.StringToHash("Charging");
        private static readonly int CrashHash = Animator.StringToHash("Crash");
        private static readonly int StunnedHash = Animator.StringToHash("Stunned");

        private readonly Collider[] hits = new Collider[12];
        private readonly IDamageable[] struck = new IDamageable[12];

        private EnemySoldier soldier;
        private NavMeshAgent agent;
        private Health health;
        private StatusEffects status;
        private KnockbackReceiver knockback;
        private EnemySounds sounds;
        private AnimatorParams anim;
        private int heroesMask, obstacleMask;

        private Coroutine routine;
        private TelegraphShape telegraph;
        private PooledEffect dust;
        private bool holding;
        private float smashReadyAt, chargeReadyAt, nextActionAt;

        public BruteAction Current { get; private set; }
        public bool IsBusy => Current != BruteAction.None;
        /// <summary>true mientras se recupera del Mazazo (el momento de pegarle).</summary>
        public bool IsRecovering { get; private set; }

        /// <summary>Si es falso no elige ataques solo (pruebas y cinemáticas); DebugForce sigue funcionando.</summary>
        public bool AutoAttack { get; set; } = true;

        /// <summary>Empezó a preparar un ataque (para efectos y sonidos de otras líneas).</summary>
        public event Action<BruteAction> ActionStarted;
        /// <summary>Soltó el Mazazo o terminó la carrera.</summary>
        public event Action<BruteAction> ActionLanded;
        /// <summary>La Arremetida chocó con una pared o con el Muro de roca y quedó aturdido.</summary>
        public event Action<BruteAttack> Crashed;

        private void Awake()
        {
            soldier = GetComponent<EnemySoldier>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            status = GetComponent<StatusEffects>();
            knockback = GetComponent<KnockbackReceiver>();
            sounds = GetComponent<EnemySounds>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
            smashVfx = GetComponentInChildren<Feedback.BruteSmashVfx>(true); // antes de que los efectos se suelten a la raíz
            chargeVfx = GetComponentInChildren<Feedback.BruteChargeVfx>(true);
            heroesMask = GameLayers.HeroesMask;
            obstacleMask = GameLayers.ObstacleMask;
            soldier.SuppressOwnAttacks = true;
            Telegraph.Prewarm(4);
        }

        private void OnEnable() => soldier.Respawned += OnRespawned;

        private void OnDisable()
        {
            soldier.Respawned -= OnRespawned;
            Abort();
        }

        private void OnRespawned()
        {
            Abort();
            float now = Time.time;
            smashReadyAt = now + UnityEngine.Random.Range(0.2f, 0.6f);
            chargeReadyAt = now + UnityEngine.Random.Range(1.5f, 3f); // que no arremeta nada más salir de la puerta
            nextActionAt = now;
        }

        // ---------------------------------------------------------------- Decidir

        private void Update()
        {
            if (soldier.IsDead) return;
            bool stunned = soldier.State == EnemySoldier.SoldierState.Stunned;
            if (stunned != stunPlaying) { stunPlaying = stunned; anim.SetBool(StunnedHash, stunned); } // Stunned es un bool: dura lo que el aturdimiento
            if (IsBusy && stunned) Abort(); // el Temblor de Gromm corta el Mazazo o la carrera
            if (IsBusy || stunned || !AutoAttack || Time.time < nextActionAt) return;
            if (knockback != null && knockback.IsBeingPushed) return;

            Health target = PickTarget();
            if (target == null) return;
            float d = FlatDistance(target.transform.position);
            float now = Time.time;
            if (now >= smashReadyAt && d <= smashReach) Begin(BruteAction.Smash, SmashRoutine(target));
            else if (now >= chargeReadyAt && d >= chargeMinDistance && d <= chargeLength - 0.5f && ClearPath(target))
                Begin(BruteAction.Charge, ChargeRoutine(target));
        }

        /// <summary>Su blanco: el que lo provocó (Gromm) o, si no, el que persigue el soldado.</summary>
        public Health PickTarget()
        {
            Health taunt = status != null ? status.TauntTarget : null;
            if (taunt != null) return taunt;
            if (HeroTargets.IsAlive(soldier.Target)) return soldier.Target;
            return HeroTargets.FindBest(transform.position, 6f);
        }

        private bool ClearPath(Health target) =>
            !Physics.Linecast(transform.position + Vector3.up, target.transform.position + Vector3.up, obstacleMask, QueryTriggerInteraction.Ignore);

        // ---------------------------------------------------------------- Ejecutar

        /// <summary>Lanza un ataque ya, ignorando recargas y distancias (pruebas y director del nivel).</summary>
        public void DebugForce(BruteAction action, Health target)
        {
            Abort();
            if (target == null) return;
            if (action == BruteAction.Smash) Begin(action, SmashRoutine(target));
            else if (action == BruteAction.Charge) Begin(action, ChargeRoutine(target));
        }

        private void Begin(BruteAction action, IEnumerator body)
        {
            Abort();
            Current = action;
            Hold();
            routine = StartCoroutine(body);
            ActionStarted?.Invoke(action);
        }

        private IEnumerator SmashRoutine(Health target)
        {
            Face(target.transform.position - transform.position);
            anim.SetTrigger(AttackHash);
            Play(sounds != null ? sounds.windup : null);
            Vector3 center = transform.position + transform.forward * smashForward;
            if (smashVfx != null) { smashVfx.Radius = smashRadius; smashVfx.Aim(center); } // el golpe sale con el evento OnHit del clip
            if (smashVfx == null) telegraph = Telegraph.Circle(center, smashRadius, smashWindup); // con el modelo, el aviso es el de Kevin
            yield return Wait(smashWindup);
            telegraph = null;

            Play(sounds != null ? sounds.swing : null);
            if (smashVfx == null) Vfx.Play(VfxKind.SmashImpact, center);
            int count = Physics.OverlapSphereNonAlloc(center + Vector3.up * 0.5f, smashRadius + 0.5f, hits, heroesMask, QueryTriggerInteraction.Ignore);
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                IDamageable hero = hits[i].GetComponentInParent<IDamageable>();
                if (hero == null || hero.IsDead || Array.IndexOf(struck, hero, 0, n) >= 0) continue;
                Vector3 away = Flat(hero.Transform.position - center);
                if (away.magnitude > smashRadius) continue; // solo los que quedaron dentro del círculo
                struck[n++] = hero;
                Vector3 push = away.sqrMagnitude > 0.01f ? away : transform.forward;
                hero.TakeDamage(DamageInfo.Create(smashDamage, gameObject, health.Team, hero.Transform.position + Vector3.up, push,
                    smashKnockback, true, true));
            }

            Array.Clear(struck, 0, n);
            ActionLanded?.Invoke(BruteAction.Smash);

            // Recuperación: quieto con la maza en el suelo.
            IsRecovering = true;
            yield return Wait(smashRecover);
            IsRecovering = false;
            smashReadyAt = Time.time + smashCooldown;
            Finish(0f);
        }

        private bool stunPlaying;
        private Feedback.BruteSmashVfx smashVfx;   // los efectos del modelo de Kevin (opcionales)
        private Feedback.BruteChargeVfx chargeVfx;

        private IEnumerator ChargeRoutine(Health target)
        {
            Vector3 direction = Flat(target.transform.position - transform.position);
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
            Face(direction);
            anim.SetBool(ChargingHash, true);
            anim.SetTrigger(ChargeHash);
            Play(sounds != null ? sounds.windup : null);
            if (chargeVfx != null) { chargeVfx.Distance = chargeLength; chargeVfx.Aim(transform.position + direction * chargeLength); }
            if (chargeVfx == null) telegraph = Telegraph.Line(transform.position, direction, chargeLength, chargeWidth, chargeWindup); // con el modelo, el aviso es el de Kevin
            GrommAI.BroadcastThreat(transform.position, target); // Gromm puede ponerle un muro delante
            yield return Wait(chargeWindup);
            telegraph = null;

            // La carrera: en línea recta por el NavMesh, arrollando a los héroes una vez cada uno.
            if (chargeVfx == null) dust = Vfx.Follow(VfxKind.ChargeDust, transform, Vector3.zero);
            float travelled = 0f;
            int n = 0;
            bool crashed = false;
            float bodyRadius = Mathf.Max(0.5f, agent.radius * transform.lossyScale.x);
            while (travelled < chargeLength)
            {
                if (soldier.IsDead) break;
                float step = Mathf.Min(chargeSpeed * Time.deltaTime, chargeLength - travelled);
                if (HitsWall(direction, step + 0.2f, bodyRadius))
                {
                    crashed = true;
                    break;
                }

                Vector3 before = transform.position;
                if (agent.enabled && agent.isOnNavMesh) agent.Move(direction * step);
                float moved = Flat(transform.position - before).magnitude;
                travelled += step;
                n = Trample(n, direction);
                if (moved < step * 0.3f && step > 0.01f)
                {
                    crashed = true; // el borde del NavMesh: una casa o el río
                    break;
                }

                yield return null;
            }

            Vfx.Stop(ref dust);
            Array.Clear(struck, 0, n);
            ActionLanded?.Invoke(BruteAction.Charge);
            chargeReadyAt = Time.time + chargeCooldown;

            if (crashed && !soldier.IsDead)
            {
                Play(sounds != null ? sounds.swing : null);
                if (chargeVfx != null) chargeVfx.PlayCrash(transform.position + direction * bodyRadius, -direction);
                else Vfx.Play(VfxKind.ChargeCrash, transform.position + direction * bodyRadius + Vector3.up);
                anim.SetBool(ChargingHash, false);
                anim.SetTrigger(CrashHash); // el choque pasa solo a aturdido; Stunned lo escribe Update mientras dure el aturdimiento
                Finish(0f);
                soldier.Stun(crashStun);
                Crashed?.Invoke(this);
                yield break;
            }

            anim.SetBool(ChargingHash, false);
            yield return Wait(chargeRecover);
            Finish(0.3f);
        }

        // Una pared, una casa o el Muro de roca delante, a la altura del pecho (así el suelo, también en capa Ground, no cuenta).
        private bool HitsWall(Vector3 direction, float distance, float radius) =>
            Physics.SphereCast(transform.position + Vector3.up * 1.2f, radius * 0.8f, direction, out _, distance, obstacleMask,
                QueryTriggerInteraction.Ignore);

        private int Trample(int n, Vector3 direction)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, chargeWidth * 0.6f, hits, heroesMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable hero = hits[i].GetComponentInParent<IDamageable>();
                if (hero == null || hero.IsDead || n >= struck.Length || Array.IndexOf(struck, hero, 0, n) >= 0) continue;
                struck[n++] = hero;
                // Lo aparta hacia un lado de la carrera, no hacia delante: así no lo arrastra los 10 m.
                Vector3 side = Vector3.Cross(Vector3.up, direction);
                if (Vector3.Dot(hero.Transform.position - transform.position, side) < 0f) side = -side;
                hero.TakeDamage(DamageInfo.Create(chargeDamage, gameObject, health.Team, hero.Transform.position + Vector3.up,
                    (side + direction * 0.5f).normalized, chargeKnockback, true, true));
            }

            return n;
        }

        // Espera un tiempo; si lo aturden o muere, corta el ataque (y su aviso).
        private IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (soldier.IsDead || soldier.State == EnemySoldier.SoldierState.Stunned)
                {
                    Abort();
                    yield break;
                }

                yield return null;
            }
        }

        private void Finish(float pause)
        {
            Current = BruteAction.None;
            IsRecovering = false;
            routine = null;
            nextActionAt = Time.time + pause;
            Release();
        }

        private void Abort()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (telegraph != null) telegraph.Cancel();
            telegraph = null;
            Vfx.Stop(ref dust);
            anim.SetBool(ChargingHash, false);
            if (Current != BruteAction.None) nextActionAt = Time.time + 0.6f;
            Current = BruteAction.None;
            IsRecovering = false;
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

        private static void Play(SfxCue cue)
        {
            if (cue != null && !cue.IsEmpty) SfxPlayer.Play(cue);
        }

        private void Face(Vector3 direction)
        {
            direction = Flat(direction);
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        private float FlatDistance(Vector3 point) => Flat(point - transform.position).magnitude;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position + transform.forward * smashForward, smashRadius);
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, chargeLength);
        }
    }
}
