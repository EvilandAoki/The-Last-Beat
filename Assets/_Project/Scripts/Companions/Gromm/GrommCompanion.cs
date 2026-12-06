using System;
using TheLastBeat.Audio;
using TheLastBeat.Buffs;
using TheLastBeat.Combat;
using TheLastBeat.Core;
using TheLastBeat.Enemies;
using TheLastBeat.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>
    /// Gromm, el demonio tanque (tarea 53): aguanta, provoca y controla, con poco daño. Reemplaza al TankPlaceholder con su
    /// misma API para el nivel (Join, MoveTo, Warp, HasArrived, IsJoined, Fell), así que el director del nivel lo usa igual.
    ///
    ///  · Defending (antes del rescate): se queda en su punto, los soldados lo atacan y da un golpe en área cada 1,5 s. No
    ///    puede morir (su vida no baja de 1) y al 15 % se arrodilla sin dejar de golpear. Es lo mismo que hacía el provisional.
    ///  · Following (tras Join): lo mueve CompanionBrain con el rol tanque (se interpone entre los enemigos y Lira o Brasa).
    ///    GrommAI decide el Temblor y el Muro de roca. Ya puede morir: queda fuera de combate (Fell), sin derrota.
    ///  · Golpe de compás (básico): cada dos tiempos de la canción, 15 de daño en 2,5 m y provoca a los golpeados 3 s. Si
    ///    Lira no canta, no pega. Los tiempos salen de MusicLayerController.Beat (o de un metrónomo si no hay música).
    ///  · Cutscene: lo manda el director en el final (MoveTo / Warp).
    ///
    /// Animator (opcional, solo se escriben los parámetros que el controller tenga; son los de Gromm.controller de la línea C):
    /// Speed (float, m/s), Kneeling (bool), Hit, Die, BeatStrike (golpe de compás), Quake y RockWall (triggers). En el golpe de
    /// compás el puño cae 0,43 s después del trigger, así que el trigger sale ese tiempo antes del daño. Anclajes de los efectos:
    /// PunoIzq y PunoDer del modelo.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(CompanionBrain))]
    public class GrommCompanion : MonoBehaviour, IDamageFilter, IRescuedCompanion
    {
        public enum GrommState { Defending, Following, Cutscene, Down }

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int KneelHash = Animator.StringToHash("Kneeling");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int BeatHash = Animator.StringToHash("BeatStrike");

        [Header("Inicio")]
        [SerializeField] private GrommState startState = GrommState.Following;

        [Header("Golpe de compás (básico)")]
        [SerializeField, Min(0f)] private float beatDamage = 15f;
        [SerializeField, Min(0.5f)] private float beatRadius = 2.5f;
        [Tooltip("Cada cuántos tiempos de la canción golpea.")]
        [SerializeField, Min(1)] private int beatsPerStrike = 2;
        [Tooltip("Segundos que provoca a los enemigos golpeados.")]
        [SerializeField, Min(0f)] private float tauntSeconds = 3f;
        [SerializeField, Min(0f)] private float beatKnockback = 3f;
        [Tooltip("Si es verdadero, solo pega cuando Lira canta y lo potencia (como pide el diseño).")]
        [SerializeField] private bool requireSong = true;
        [Tooltip("Si no hay MusicLayerController, marca el compás con este metrónomo.")]
        [SerializeField, Min(30f)] private float fallbackBpm = 120f;

        [Header("Defensa (antes del rescate)")]
        [SerializeField, Min(0.5f)] private float defendRadius = 2.5f;
        [SerializeField, Min(0.2f)] private float defendInterval = 1.5f;
        [SerializeField, Min(0f)] private float defendDamage = 25f;
        [SerializeField, Min(0f)] private float defendKnockback = 5f;
        [Tooltip("Si su vida baja de este porcentaje se arrodilla (sin dejar de golpear).")]
        [SerializeField, Range(0f, 1f)] private float kneelAt = 0.15f;
        [SerializeField, Min(0.1f)] private float cutsceneSpeed = 4.5f;

        [Header("Animación")]
        [Tooltip("Segundos entre el trigger BeatStrike y el instante en que el puño toca el suelo (GrommModelSetup.BeatStrikeLead). Solo cuenta si el modelo trae el parámetro.")]
        [SerializeField, Range(0f, 1f)] private float strikeLead = 0.43f;

        private CompanionBrain brain;
        private NavMeshAgent agent;
        private Health health;
        private BuffReceiver buffs;
        private MusicLayerController music;
        private AnimatorParams anim;
        private LayerMask enemyMask;
        private Vector3 baseScale;
        private bool kneeling;
        private float strikeTimer;
        private int beatCounter;
        private float metronome;
        private float lastBeatTime = -1f;
        private float beatInterval;
        private float cueAt = -1f;      // cuándo disparar el trigger del próximo golpe de compás
        private bool cueFired;          // el trigger de este golpe ya salió
        private float defendHitAt = -1f; // cuándo cae el puño del golpe de defensa
        private Feedback.GrommSlamVfx beatVfx;      // el Golpe de compás del modelo de Kevin (opcional)
        private Feedback.GrommTauntMarkVfx tauntVfx; // la marca sobre los provocados (opcional)
        private readonly Collider[] hits = new Collider[32];

        public GrommState State { get; private set; }
        public bool IsJoined => State == GrommState.Following || State == GrommState.Cutscene || State == GrommState.Down;
        public Health Health => health;
        public CompanionBrain Brain => brain;

        /// <summary>Si es verdadero, el Golpe de compás solo sale cuando Lira canta y lo potencia.</summary>
        public bool RequireSong
        {
            get => requireSong;
            set => requireSong = value;
        }

        /// <summary>Cayó después de unirse al grupo (el nivel sigue, sin derrota).</summary>
        public event Action Fell;
        /// <summary>Dio un golpe de compás (para sonido y efectos).</summary>
        public event Action BeatStruck;

        private void Awake()
        {
            brain = GetComponent<CompanionBrain>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            buffs = GetComponent<BuffReceiver>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
            foreach (Feedback.GrommSlamVfx slam in GetComponentsInChildren<Feedback.GrommSlamVfx>(true)) // antes de que se suelten a la raíz
                if (slam.name == "GolpeDeCompas") beatVfx = slam;
            tauntVfx = GetComponentInChildren<Feedback.GrommTauntMarkVfx>(true);
            if (beatVfx != null) beatVfx.Radius = beatRadius;
            enemyMask = GameLayers.EnemyMask;
            baseScale = transform.localScale;
            State = startState;
            brain.Paused = State != GrommState.Following;
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            brain.Fell += OnBrainFell;
            music = FindFirstObjectByType<MusicLayerController>();
            if (music != null) music.Beat += OnMusicBeat;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            brain.Fell -= OnBrainFell;
            if (music != null) music.Beat -= OnMusicBeat;
        }

        // ---------------------------------------------------------------- API para el nivel

        /// <summary>Pasa de defender la plaza a seguir al caballero. Desde aquí ya puede morir.</summary>
        public void Join(Transform leader)
        {
            if (State == GrommState.Down) return;
            if (leader != null) brain.SetLeader(leader);
            Kneel(false);
            State = GrommState.Following;
            health.Heal(health.MaxHealth * 0.5f);
            brain.Paused = false;
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
        }

        /// <summary>Lo levanta (reinicio del nivel o de una prueba): vida llena y a seguir al caballero.</summary>
        public void Revive(Vector3 position)
        {
            Kneel(false);
            State = GrommState.Following;
            brain.Paused = false;
            brain.Revive(position);
        }

        /// <summary>Vuelve a defender su punto, como antes del rescate (el director del nivel lo pone así al empezar).</summary>
        public void StartDefending()
        {
            State = GrommState.Defending;
            brain.Paused = true;
            Kneel(false);
        }

        /// <summary>Camina a un punto sin hacer nada más (el final del nivel).</summary>
        public void MoveTo(Vector3 point)
        {
            if (State == GrommState.Down) return;
            State = GrommState.Cutscene;
            brain.Paused = true;
            Kneel(false);
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = cutsceneSpeed;
            agent.stoppingDistance = 0.1f;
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

        // ---------------------------------------------------------------- Defender (IDamageFilter)

        /// <summary>Mientras defiende, ningún golpe lo deja por debajo de 1 de vida.</summary>
        public bool Filter(ref DamageInfo info)
        {
            if (IsJoined) return true;
            float allowed = health.CurrentHealth - 1f;
            if (allowed <= 0f) return false;
            if (info.Amount > allowed) info.Amount = allowed;
            return true;
        }

        private void Update()
        {
            if (State == GrommState.Down || health.IsDead) return;
            strikeTimer -= Time.deltaTime;

            if (anim.IsValid && agent.enabled)
                anim.SetFloat(SpeedHash, agent.velocity.magnitude, 0.1f, Time.deltaTime);

            if (State == GrommState.Defending)
            {
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                TryDefendStrike();
            }

            if (cueAt >= 0f && Time.time >= cueAt) FireBeatCue();

            if (State == GrommState.Following && music == null) TickMetronome();
        }

        private void TryDefendStrike()
        {
            if (defendHitAt >= 0f)
            {
                if (Time.time >= defendHitAt) { defendHitAt = -1f; DefendHit(); }
                return;
            }

            if (strikeTimer > 0f || CountEnemies() == 0) return;
            strikeTimer = defendInterval;
            if (!anim.Has(BeatHash)) { DefendHit(); return; }
            anim.SetTrigger(BeatHash);
            defendHitAt = Time.time + strikeLead; // el daño cae cuando el puño toca el suelo
        }

        private void DefendHit()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, defendRadius, hits, enemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead) continue;
                Vector3 direction = enemy.transform.position - transform.position;
                direction.y = 0f;
                enemy.TakeDamage(DamageInfo.Create(defendDamage, gameObject, health.Team, enemy.transform.position + Vector3.up,
                    direction, defendKnockback, true, true));
            }
        }

        private int CountEnemies()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, State == GrommState.Defending ? defendRadius : beatRadius, hits, enemyMask, QueryTriggerInteraction.Ignore);
            int alive = 0;
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy != null && !enemy.IsDead) alive++;
            }

            return alive;
        }

        // ---------------------------------------------------------------- Golpe de compás

        private void OnMusicBeat(int beatInBar) => RegisterBeat();

        private void TickMetronome()
        {
            metronome += Time.deltaTime;
            float interval = 60f / fallbackBpm;
            while (metronome >= interval)
            {
                metronome -= interval;
                RegisterBeat();
            }
        }

        private void RegisterBeat()
        {
            float now = Time.time;
            float gap = lastBeatTime >= 0f ? now - lastBeatTime : 0f;
            beatInterval = gap > 0.2f && gap < 2f ? gap : 60f / fallbackBpm;
            lastBeatTime = now;

            if (State != GrommState.Following || health.IsDead) return;
            beatCounter++;

            // El puño tarda strikeLead en caer: el trigger sale ese tiempo antes del próximo tiempo de golpe.
            if (anim.Has(BeatHash) && (beatCounter + 1) % beatsPerStrike == 0 && CanStrike()) cueAt = now + Mathf.Max(0.01f, beatInterval - strikeLead);

            if (beatCounter % beatsPerStrike != 0) return;
            if (!CanStrike()) { cueAt = -1f; cueFired = false; return; }
            BeatStrike();
        }

        private bool CanStrike() => !(requireSong && (buffs == null || !buffs.IsBuffed)) && !brain.IsStunned;

        private void FireBeatCue()
        {
            cueAt = -1f;
            if (State != GrommState.Following || health.IsDead || brain.IsStunned || CountEnemies() == 0) return;
            anim.SetTrigger(BeatHash);
            cueFired = true;
        }

        private void BeatStrike()
        {
            float multiplier = buffs != null ? buffs.DamageMultiplier : 1f;
            int count = Physics.OverlapSphereNonAlloc(transform.position, beatRadius, hits, enemyMask, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead) continue;
                any = true;
                Vector3 direction = enemy.transform.position - transform.position;
                direction.y = 0f;
                enemy.TakeDamage(DamageInfo.Create(beatDamage * multiplier, gameObject, health.Team,
                    enemy.transform.position + Vector3.up, direction, beatKnockback, true, false));

                // Provoca: el enemigo golpeado solo puede ir por Gromm unos segundos.
                StatusEffects effects = enemy.GetComponent<StatusEffects>();
                if (effects != null && !enemy.IsDead)
                {
                    effects.Taunt(health, tauntSeconds);
                    if (tauntVfx != null) tauntVfx.Mark(enemy.transform, tauntSeconds);
                }
            }

            if (!any) { cueFired = false; return; }
            if (!cueFired) anim.SetTrigger(BeatHash); // sin aviso previo (el primer golpe o un modelo sin adelanto)
            cueFired = false;
            if (beatVfx == null) Vfx.Play(VfxKind.BeatWave, transform.position + Vector3.up * 0.05f, beatRadius);
            BeatStruck?.Invoke();
        }

        // ---------------------------------------------------------------- Caída y animación

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) anim.SetTrigger(HitHash);
            if (State == GrommState.Defending && !kneeling && health.Normalized <= kneelAt) Kneel(true);
        }

        private void OnBrainFell(CompanionBrain b)
        {
            State = GrommState.Down;
            anim.SetTrigger(DieHash);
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

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.9f, 0.5f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, beatRadius);
        }
    }
}
