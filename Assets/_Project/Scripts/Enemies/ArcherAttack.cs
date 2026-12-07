using System;
using System.Collections;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Core;
using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Enemies
{
    public enum ArcherAction { None, Aim, Rain, Retreat }

    /// <summary>
    /// Demonio arquero (tarea 55): enemigo a distancia y con poca vida. Va en Arquero.prefab junto al EnemySoldier, que le da el
    /// movimiento, la muerte, el pool y los efectos de estado; el arquero pone sus ataques (como Varkas, SuppressOwnAttacks) y se
    /// detiene a distancia de tiro (attackRange del soldado).
    ///
    ///  Flecha apuntada: apunta 0,8 s con una línea en el suelo y dispara en esa dirección; 12 de daño, alcance 14 m. La flecha se
    ///                   clava en las paredes y en el Muro de roca de Gromm, que se entera del disparo por GrommAI.BroadcastThreat.
    ///  Lluvia de flechas: marca un círculo de 2,5 m bajo su blanco y las flechas caen a los 1,2 s.
    ///  Huida:           si un héroe se le acerca a 4 m, se aleja un momento por el NavMesh antes de volver a disparar.
    ///
    /// Blanco: el que lo provocó (Gromm), si no Lira, si no Brasa (o la compañera a distancia más cercana) y si no el más cercano;
    /// siempre con línea de tiro limpia. Un aturdimiento cancela el ataque en curso y su aviso. Como cualquier golpe corta la
    /// canción, las hordas no sacan más de 3 a la vez (tarea 58). Valores en docs/DISENO_COMBATE.md.
    /// Sonidos: EnemySounds del prefab (windup = Flecha_Aviso, swing = Flecha_Disparo) e impact (Flecha_Impacto).
    /// Animator (opcional, los de Arquero.controller): Speed, Attack (apuntar y soltar, a los 0,8 s) y SkyShot (Lluvia). Al huir se da la vuelta y corre (Speed); el Retreat del controller (caminar de espaldas a 1 m/s) no se usa: patinaba. Efectos de la línea C: ArrowTrail, ArrowImpact y ArrowRain.
    /// </summary>
    [RequireComponent(typeof(EnemySoldier), typeof(NavMeshAgent), typeof(Health))]
    public class ArcherAttack : MonoBehaviour
    {
        [Header("Flecha apuntada")]
        [SerializeField, Min(1f)] private float range = 14f;
        [SerializeField, Min(0.1f)] private float aimTime = 0.8f;
        [SerializeField, Min(0f)] private float arrowDamage = 12f;
        [SerializeField, Min(1f)] private float arrowSpeed = 24f;
        [Tooltip("Ancho de la línea de aviso; la flecha toca lo que entre en ella.")]
        [SerializeField, Min(0.1f)] private float aimWidth = 0.6f;
        [Tooltip("Segundos entre dos disparos.")]
        [SerializeField, Min(0f)] private float shotCooldown = 2.2f;

        [Header("Lluvia de flechas")]
        [SerializeField, Min(0.5f)] private float rainRadius = 2.5f;
        [Tooltip("Segundos de aviso antes de que caigan las flechas.")]
        [SerializeField, Min(0.3f)] private float rainDelay = 1.2f;
        [SerializeField, Min(0f)] private float rainDamage = 14f;
        [SerializeField, Min(0f)] private float rainCooldown = 9f;
        [Tooltip("Flechas que se ven caer (solo visual).")]
        [SerializeField, Range(0, 12)] private int rainArrows = 7;

        [Header("Huida")]
        [Tooltip("Si un héroe se acerca a menos de esto, se aleja.")]
        [SerializeField, Min(0.5f)] private float fleeRadius = 4f;
        [SerializeField, Min(0.1f)] private float fleeTime = 1.2f;
        [SerializeField, Min(0.5f)] private float fleeSpeedMultiplier = 1.15f;
        [Tooltip("Segundos después de huir antes de poder huir otra vez: le da tiempo de disparar.")]
        [SerializeField, Min(0f)] private float fleeCooldown = 1.5f;

        [Header("Sonido")]
        [Tooltip("Flecha que se clava (Flecha_Impacto).")]
        [SerializeField] private SfxCue impact = new SfxCue();

        private const float ArrowHeight = 1.3f;
        private const float RainFallTime = 0.25f;

        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int RainHash = Animator.StringToHash("SkyShot");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int HitHash = Animator.StringToHash("Hit");

        private readonly Collider[] hits = new Collider[12];
        private readonly IDamageable[] struck = new IDamageable[12];

        private EnemySoldier soldier;
        private NavMeshAgent agent;
        private Health health;
        private StatusEffects status;
        private KnockbackReceiver knockback;
        private EnemySounds sounds;
        private AnimatorParams anim;
        // Efectos del modelo de Kevin (opcionales). Se buscan en Awake, antes de que se suelten a la raíz de la escena.
        private ArcherBowVisual bowVisual;
        private ArcherAimedShotVfx aimedVfx;
        private ArcherArrowRainVfx rainVfx;
        private int heroesMask, obstacleMask;

        private Coroutine routine;
        private TelegraphShape telegraph;
        private bool holding;
        private float shotReadyAt, rainReadyAt, fleeReadyAt, nextActionAt;

        /// <summary>Lo que está haciendo ahora.</summary>
        public ArcherAction Current { get; private set; }
        public bool IsBusy => Current != ArcherAction.None;
        public float Range => range;
        public float FleeRadius => fleeRadius;

        /// <summary>Si es falso no elige ataques ni huye solo (pruebas y cinemáticas); DebugForce sigue funcionando.</summary>
        public bool AutoAttack { get; set; } = true;

        /// <summary>Empezó a apuntar, a preparar la lluvia o a huir (para efectos y sonidos de otras líneas).</summary>
        public event Action<ArcherAction> ActionStarted;
        /// <summary>Soltó la flecha o cayó la lluvia.</summary>
        public event Action<ArcherAction> ActionLanded;

        private void Awake()
        {
            soldier = GetComponent<EnemySoldier>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            status = GetComponent<StatusEffects>();
            knockback = GetComponent<KnockbackReceiver>();
            sounds = GetComponent<EnemySounds>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
            bowVisual = GetComponentInChildren<ArcherBowVisual>(true);
            aimedVfx = GetComponentInChildren<ArcherAimedShotVfx>(true);
            rainVfx = GetComponentInChildren<ArcherArrowRainVfx>(true);
            heroesMask = GameLayers.HeroesMask;
            obstacleMask = GameLayers.ObstacleMask;
            soldier.SuppressOwnAttacks = true;
            Telegraph.Prewarm(4);
            EnemyArrow.Prewarm(6 + rainArrows);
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
            shotReadyAt = now + UnityEngine.Random.Range(0.6f, 1.4f); // que una horda no dispare toda a la vez
            rainReadyAt = now + UnityEngine.Random.Range(3f, 6f);
            fleeReadyAt = now;
            nextActionAt = now;
        }

        // ---------------------------------------------------------------- Decidir

        private void Update()
        {
            if (soldier.IsDead) return;
            bool stunned = soldier.State == EnemySoldier.SoldierState.Stunned;
            if (IsBusy && stunned) Abort(); // el Temblor de Gromm o un golpe pesado cortan lo que hacía
            if (IsBusy || stunned || !AutoAttack) return;
            if (knockback != null && knockback.IsBeingPushed) return;

            float now = Time.time;
            if (now >= fleeReadyAt)
            {
                Health threat = NearestHero(fleeRadius);
                if (threat != null)
                {
                    Begin(ArcherAction.Retreat, RetreatRoutine(threat));
                    return;
                }
            }

            if (now < nextActionAt) return;
            Health target = PickTarget();
            if (target == null) return;
            if (now >= rainReadyAt) Begin(ArcherAction.Rain, RainRoutine(target));
            else if (now >= shotReadyAt) Begin(ArcherAction.Aim, AimRoutine(target));
        }

        /// <summary>Blanco con línea de tiro: el que lo provocó, Lira, la compañera a distancia más cercana o el más cercano.</summary>
        public Health PickTarget()
        {
            Health taunt = status != null ? status.TauntTarget : null;
            if (taunt != null) return CanShoot(taunt) ? taunt : null; // provocado: solo puede ir por Gromm

            Health bard = HeroTargets.Bard;
            if (CanShoot(bard)) return bard;

            Health best = null;
            float bestDistance = float.MaxValue;
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain brain = all[i];
                if (brain == null || brain.IsDown || brain.Role == null || brain.Role.behavior == CompanionRole.Behavior.Tank) continue;
                float d = FlatDistance(brain.transform.position);
                if (d < bestDistance && CanShoot(brain.Health))
                {
                    best = brain.Health;
                    bestDistance = d;
                }
            }

            if (best != null) return best;
            if (CanShoot(soldier.Target)) return soldier.Target;
            Health nearest = HeroTargets.FindBest(transform.position, 0f);
            return CanShoot(nearest) ? nearest : null;
        }

        private bool CanShoot(Health target)
        {
            if (!HeroTargets.IsAlive(target) || FlatDistance(target.transform.position) > range) return false;
            Vector3 eye = transform.position + Vector3.up * ArrowHeight;
            return !Physics.Linecast(eye, target.transform.position + Vector3.up, obstacleMask, QueryTriggerInteraction.Ignore);
        }

        private Health NearestHero(float radius)
        {
            Health nearest = null;
            float best = radius;
            Consider(HeroTargets.Knight, ref nearest, ref best);
            Consider(HeroTargets.Bard, ref nearest, ref best);
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsDown) Consider(all[i].Health, ref nearest, ref best);
            return nearest;
        }

        private void Consider(Health hero, ref Health nearest, ref float best)
        {
            if (!HeroTargets.IsAlive(hero)) return;
            float d = FlatDistance(hero.transform.position);
            if (d >= best) return;
            nearest = hero;
            best = d;
        }

        // ---------------------------------------------------------------- Ejecutar

        /// <summary>Lanza una acción ya, ignorando las recargas (pruebas y director del nivel). Para huir, target es de quién huye.</summary>
        public void DebugForce(ArcherAction action, Health target)
        {
            Abort();
            if (target == null) return;
            switch (action)
            {
                case ArcherAction.Aim: Begin(action, AimRoutine(target)); break;
                case ArcherAction.Rain: Begin(action, RainRoutine(target)); break;
                case ArcherAction.Retreat: Begin(action, RetreatRoutine(target)); break;
            }
        }

        private void Begin(ArcherAction action, IEnumerator body)
        {
            Abort();
            Current = action;
            Hold();
            routine = StartCoroutine(body);
            ActionStarted?.Invoke(action);
        }

        private IEnumerator AimRoutine(Health target)
        {
            Vector3 direction = Flat(target.transform.position - transform.position);
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
            Face(direction);
            anim.SetTrigger(AttackHash); // el clip de Kevin ya incluye apuntar y soltar (a los 0,8 s = aimTime)
            Play(sounds != null ? sounds.windup : null);

            // La línea llega hasta donde llegaría la flecha: se corta en la primera pared.
            float length = range;
            Vector3 eye = transform.position + Vector3.up * ArrowHeight;
            if (Physics.Raycast(eye, direction, out RaycastHit wall, range, obstacleMask, QueryTriggerInteraction.Ignore)) length = wall.distance;
            // Con el modelo de Kevin el aviso es su línea de apuntado (se afina y se enciende hasta soltar); sin él, la línea genérica.
            if (aimedVfx != null) aimedVfx.Aim(target.transform.position);
            else telegraph = Telegraph.Line(transform.position + direction * 0.4f, direction, Mathf.Max(0.5f, length - 0.4f), aimWidth, aimTime);
            GrommAI.BroadcastThreat(transform.position, target); // Gromm puede levantar el muro mientras apunta
            yield return Wait(aimTime);
            telegraph = null;

            Play(sounds != null ? sounds.swing : null);
            Vector3 origin = eye + direction * 0.6f;
            // Con el modelo de Kevin la flecha que se ve es la suya (estela y chispas); la de aquí solo hace el daño.
            EnemyArrow.Fire(origin, direction, arrowSpeed, range, aimWidth * 0.5f, arrowDamage, gameObject, health.Team, impact, aimedVfx == null);
            if (aimedVfx != null)
            {
                Transform spawn = bowVisual != null ? bowVisual.ArrowSpawn : null;
                Vector3 end = EnemyArrow.Preview(origin, direction, range, aimWidth * 0.5f, health.Team);
                aimedVfx.Fire(spawn != null ? spawn.position : origin, end, arrowSpeed);
            }

            shotReadyAt = Time.time + shotCooldown;
            ActionLanded?.Invoke(ArcherAction.Aim);
            yield return new WaitForSeconds(0.25f);
            Finish(0.2f);
        }

        private IEnumerator RainRoutine(Health target)
        {
            Vector3 center = target.transform.position;
            if (NavMesh.SamplePosition(center, out NavMeshHit onMesh, 2f, NavMesh.AllAreas)) center = onMesh.position;
            Face(center - transform.position);
            anim.SetTrigger(RainHash);
            Play(sounds != null ? sounds.windup : null);
            // Con el modelo de Kevin el aviso es su aro, que crece y se queda encendido hasta que caen las flechas.
            if (rainVfx != null) rainVfx.Play(center, rainRadius, rainDelay);
            else telegraph = Telegraph.Circle(center, rainRadius, rainDelay);
            yield return Wait(rainDelay - RainFallTime);

            // Las flechas se ven caer en el último momento; el daño llega cuando se llena el aviso. Con el modelo de Kevin las dibuja su efecto.
            for (int i = 0; rainVfx == null && i < rainArrows; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * (rainRadius * 0.85f);
                var landing = new Vector3(center.x + offset.x, center.y + 0.3f, center.z + offset.y);
                EnemyArrow.Drop(landing + new Vector3(0f, 7f, -1.5f), landing, RainFallTime);
            }

            Play(sounds != null ? sounds.swing : null);
            yield return Wait(RainFallTime);
            telegraph = null;

            int count = Physics.OverlapSphereNonAlloc(center + Vector3.up, rainRadius + 0.5f, hits, heroesMask, QueryTriggerInteraction.Ignore);
            int struckCount = 0;
            for (int i = 0; i < count; i++)
            {
                IDamageable hero = hits[i].GetComponentInParent<IDamageable>();
                if (hero == null || hero.IsDead || Array.IndexOf(struck, hero, 0, struckCount) >= 0) continue;
                Vector3 to = Flat(hero.Transform.position - center);
                if (to.magnitude > rainRadius) continue; // solo los que quedaron dentro del círculo
                struck[struckCount++] = hero;
                hero.TakeDamage(DamageInfo.Create(rainDamage, gameObject, health.Team, hero.Transform.position + Vector3.up, Vector3.down));
            }

            Array.Clear(struck, 0, struckCount);
            if (rainVfx == null) Vfx.Play(VfxKind.ArrowRain, center);
            Play(impact);
            rainReadyAt = Time.time + rainCooldown;
            shotReadyAt = Mathf.Max(shotReadyAt, Time.time + 0.8f);
            ActionLanded?.Invoke(ArcherAction.Rain);
            Finish(0.3f);
        }

        private IEnumerator RetreatRoutine(Health threat)
        {
            float until = Time.time + fleeTime;
            float safe = fleeRadius + 2.5f;
            while (Time.time < until && HeroTargets.IsAlive(threat))
            {
                Vector3 away = Flat(transform.position - threat.transform.position);
                if (away.sqrMagnitude >= safe * safe) break;
                Vector3 direction = ClearDirection(away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward);
                if (direction == Vector3.zero) break; // acorralado: se queda y pelea
                bool pushed = knockback != null && knockback.IsBeingPushed;
                if (!pushed && agent.enabled && agent.isOnNavMesh)
                {
                    Vector3 before = transform.position;
                    agent.Move(direction * (agent.speed * fleeSpeedMultiplier * Time.deltaTime));
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 720f * Time.deltaTime);
                    // Huye dándose la vuelta y corriendo. agent.Move no cambia agent.velocity, así que el Speed que escribe EnemySoldier se
                    // queda en 0 y se deslizaría en reposo: aquí se pone lo que de verdad se movió (la corrutina corre después de su Update).
                    if (Time.deltaTime > 0f && soldier.BaseSpeed > 0f)
                        anim.SetFloat(SpeedHash, Flat(transform.position - before).magnitude / (Time.deltaTime * soldier.BaseSpeed));
                }

                yield return null;
            }

            fleeReadyAt = Time.time + fleeCooldown;
            Finish(0f);
        }

        // La primera dirección libre en el NavMesh, empezando por la que se aleja del héroe y abriéndose hacia los lados.
        private Vector3 ClearDirection(Vector3 away)
        {
            for (int i = 0; i < 7; i++)
            {
                float angle = (i + 1) / 2 * 45f * (i % 2 == 0 ? 1f : -1f);
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * away;
                if (!NavMesh.Raycast(transform.position, transform.position + direction * 1.5f, out _, NavMesh.AllAreas)) return direction;
            }

            return Vector3.zero;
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
            Current = ArcherAction.None;
            routine = null;
            nextActionAt = Time.time + pause;
            Release();
        }

        private void Abort()
        {
            // Si cancelan un disparo (aturdimiento...), la animación no se entera sola y seguiría apuntando con su línea de aviso:
            // se corta con la reacción al golpe.
            bool shooting = Current == ArcherAction.Aim || Current == ArcherAction.Rain;
            if (shooting && isActiveAndEnabled && !soldier.IsDead) anim.SetTrigger(HitHash);
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (Current == ArcherAction.Rain && rainVfx != null) rainVfx.Cancel(); // la lluvia que no llegó a caer tampoco se ve
            if (telegraph != null) telegraph.Cancel();
            telegraph = null;
            if (Current != ArcherAction.None) nextActionAt = Time.time + 0.6f;
            Current = ArcherAction.None;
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
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, range);
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, fleeRadius);
        }
    }
}
