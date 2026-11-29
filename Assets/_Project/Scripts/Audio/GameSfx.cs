using System;
using System.Collections;
using System.Collections.Generic;
using TheLastBeat.Abilities;
using TheLastBeat.Buffs;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEngine;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Conecta los efectos de sonido de la tarea 31 con los eventos del juego (tarea 32), según el mapa de
    /// Tools/Audio/README.md y sin tocar el código de los héroes:
    ///  - Golpe del combo al empezar (PlayerCombat.StepStarted): los pasos 0 y 1 son débiles y los demás, fuertes.
    ///  - Impacto en un demonio, venga del combo o de una habilidad (EnemySoldier.AnyDamaged), y su muerte (AnyDied).
    ///  - Giro, su explosión al terminar y Embestida (AbilityCaster.Cast). La explosión no tiene evento propio: suena
    ///    spinDuration + explosionDelay segundos después del Giro, con los valores del asset de la habilidad.
    ///  - Daño al caballero (Health.Damaged) y canción interrumpida (SongBuff.OnInterrupted, también con golpes repetidos).
    ///  - Bardo: la Nota (al salir y al acertar), el Golpe de bajo (carga y golpe), la Pista de baile (al abrirse y
    ///    cerrarse), cada curación, y su daño y su muerte.
    ///  - Caballero, además: muerte, esquiva, potenciación que entra y sale, y habilidad lista.
    ///  - Soldados: aparecen, preparan el golpe y lo lanzan.
    ///  - Nivel: empieza una horda, horda superada, victoria y derrota.
    /// Todo pasa por SfxPlayer, con variantes y variación de tono. Va en el objeto Audio de la escena.
    /// </summary>
    public class GameSfx : MonoBehaviour
    {
        [Header("Héroes (vacío = se buscan en la escena)")]
        [SerializeField] private PlayerController knight;
        [SerializeField] private BardCompanion bard;
        [Tooltip("Primer paso del combo que suena como golpe fuerte (Heavy1).")]
        [SerializeField, Min(0)] private int firstHeavyStep = 2;

        [Header("Caballero")]
        [SerializeField] private SfxCue comboLight = new SfxCue();
        [SerializeField] private SfxCue comboHeavy = new SfxCue();
        [SerializeField] private SfxCue spin = new SfxCue();
        [SerializeField] private SfxCue spinExplosion = new SfxCue();
        [SerializeField] private SfxCue charge = new SfxCue();
        [SerializeField] private SfxCue knightHurt = new SfxCue();

        [Header("Demonios")]
        [SerializeField] private SfxCue impactLight = new SfxCue();
        [SerializeField] private SfxCue impactHeavy = new SfxCue();
        [SerializeField] private SfxCue soldierDeath = new SfxCue();

        [Header("Bardo")]
        [SerializeField] private SfxCue songInterrupted = new SfxCue();
        [SerializeField] private SfxCue bardNote = new SfxCue();
        [SerializeField] private SfxCue noteImpact = new SfxCue();
        [SerializeField] private SfxCue bassCharge = new SfxCue();
        [SerializeField] private SfxCue bassBoom = new SfxCue();
        [SerializeField] private SfxCue danceFloorOpen = new SfxCue();
        [SerializeField] private SfxCue danceFloorClose = new SfxCue();
        [SerializeField] private SfxCue healTick = new SfxCue { volume = 0.6f };
        [SerializeField] private SfxCue bardHurt = new SfxCue();
        [SerializeField] private SfxCue bardDeath = new SfxCue();

        [Header("Caballero: estado")]
        [SerializeField] private SfxCue knightDeath = new SfxCue { pitchVariation = 0f };
        [SerializeField] private SfxCue dodge = new SfxCue { pitchVariation = 0.06f };
        [SerializeField] private SfxCue buffOn = new SfxCue { pitchVariation = 0f, minInterval = 0.5f };
        [SerializeField] private SfxCue buffOff = new SfxCue { pitchVariation = 0f, minInterval = 0.5f };
        [SerializeField] private SfxCue abilityReady = new SfxCue { pitchVariation = 0f };

        [Header("Soldados")]
        [SerializeField] private SfxCue soldierSpawn = new SfxCue { volume = 0.7f, pitchVariation = 0.08f, minInterval = 0.1f };
        [SerializeField] private SfxCue soldierWindup = new SfxCue { volume = 0.7f, pitchVariation = 0.08f, minInterval = 0.12f };
        [SerializeField] private SfxCue soldierSwing = new SfxCue { volume = 0.7f, pitchVariation = 0.08f, minInterval = 0.08f };

        [Header("Nivel")]
        [SerializeField] private SfxCue waveStart = new SfxCue { pitchVariation = 0f };
        [SerializeField] private SfxCue waveCleared = new SfxCue { pitchVariation = 0f };
        [SerializeField] private SfxCue victory = new SfxCue { pitchVariation = 0f };
        [SerializeField] private SfxCue defeat = new SfxCue { pitchVariation = 0f };

        private BuffReceiver knightBuffs;
        private KnightAutoDodge knightDodge;
        private LevelFlow flow;
        private WaveSpawner spawner;
        private PlayerCombat combat;
        private AbilityCaster caster;
        private Health knightHealth;
        private SongBuff song;
        private Coroutine pendingExplosion;
        private Health bardHealth;
        private BardBasicAttack bardAttack;
        private BassDropAbility bassDrop;
        private DanceFloorAbility danceFloor;

        private void Awake()
        {
            if (knight == null) knight = FindFirstObjectByType<PlayerController>();
            if (bard == null) bard = FindFirstObjectByType<BardCompanion>();
            if (knight != null)
            {
                combat = knight.GetComponent<PlayerCombat>();
                caster = knight.GetComponent<AbilityCaster>();
                knightHealth = knight.GetComponent<Health>();
                knightBuffs = knight.GetComponent<BuffReceiver>();
                knightDodge = knight.GetComponent<KnightAutoDodge>();
            }

            flow = FindFirstObjectByType<LevelFlow>();
            spawner = flow != null ? flow.Spawner : null;
            if (spawner == null) spawner = FindFirstObjectByType<WaveSpawner>();

            if (bard != null)
            {
                song = bard.GetComponent<SongBuff>();
                bardHealth = bard.GetComponent<Health>();
                bardAttack = bard.GetComponent<BardBasicAttack>();
                bassDrop = bard.GetComponent<BassDropAbility>();
                danceFloor = bard.GetComponent<DanceFloorAbility>();
            }

            SfxCue[] all = { comboLight, comboHeavy, spin, spinExplosion, charge, knightHurt, impactLight, impactHeavy, soldierDeath, songInterrupted,
                bardNote, noteImpact, bassCharge, bassBoom, danceFloorOpen, danceFloorClose, healTick, bardHurt, bardDeath,
                knightDeath, dodge, buffOn, buffOff, abilityReady, soldierSpawn, soldierWindup, soldierSwing,
                waveStart, waveCleared, victory, defeat };
            for (int i = 0; i < all.Length; i++) all[i].Preload();
        }

        private void OnEnable()
        {
            if (combat != null) combat.StepStarted += HandleStep;
            if (caster != null) caster.Cast += HandleCast;
            if (knightHealth != null) knightHealth.Damaged += HandleKnightDamaged;
            if (song != null) song.OnInterrupted += HandleSongInterrupted;
            if (bardHealth != null)
            {
                bardHealth.Damaged += HandleBardDamaged;
                bardHealth.Died += HandleBardDied;
            }

            if (bardAttack != null) bardAttack.Fired += HandleNoteFired;
            if (bassDrop != null)
            {
                bassDrop.Started += HandleBassStarted;
                bassDrop.Dropped += HandleBassDropped;
            }

            if (danceFloor != null)
            {
                danceFloor.Opened += HandleFloorOpened;
                danceFloor.Closed += HandleFloorClosed;
            }

            if (knightHealth != null) knightHealth.Died += HandleKnightDied;
            if (knightDodge != null) knightDodge.Dodged += HandleDodged;
            if (knightBuffs != null) knightBuffs.BuffChanged += HandleBuffChanged;
            if (caster != null) caster.CooldownFinished += HandleAbilityReady;
            if (spawner != null)
            {
                spawner.OnWaveStarted += HandleWaveStarted;
                spawner.OnWaveCleared += HandleWaveCleared;
            }

            if (flow != null) flow.StateChanged += HandleLevelState;
            EnemySoldier.AnySpawned += HandleEnemySpawned;
            EnemySoldier.AnyWindup += HandleEnemyWindup;
            EnemySoldier.AnySwing += HandleEnemySwing;
            CombatEvents.Healed += HandleHealed;
            EnemySoldier.AnyDamaged += HandleEnemyDamaged;
            EnemySoldier.AnyDied += HandleEnemyDied;
        }

        private void OnDisable()
        {
            if (combat != null) combat.StepStarted -= HandleStep;
            if (caster != null) caster.Cast -= HandleCast;
            if (knightHealth != null) knightHealth.Damaged -= HandleKnightDamaged;
            if (song != null) song.OnInterrupted -= HandleSongInterrupted;
            if (bardHealth != null)
            {
                bardHealth.Damaged -= HandleBardDamaged;
                bardHealth.Died -= HandleBardDied;
            }

            if (bardAttack != null) bardAttack.Fired -= HandleNoteFired;
            if (bassDrop != null)
            {
                bassDrop.Started -= HandleBassStarted;
                bassDrop.Dropped -= HandleBassDropped;
            }

            if (danceFloor != null)
            {
                danceFloor.Opened -= HandleFloorOpened;
                danceFloor.Closed -= HandleFloorClosed;
            }

            if (knightHealth != null) knightHealth.Died -= HandleKnightDied;
            if (knightDodge != null) knightDodge.Dodged -= HandleDodged;
            if (knightBuffs != null) knightBuffs.BuffChanged -= HandleBuffChanged;
            if (caster != null) caster.CooldownFinished -= HandleAbilityReady;
            if (spawner != null)
            {
                spawner.OnWaveStarted -= HandleWaveStarted;
                spawner.OnWaveCleared -= HandleWaveCleared;
            }

            if (flow != null) flow.StateChanged -= HandleLevelState;
            EnemySoldier.AnySpawned -= HandleEnemySpawned;
            EnemySoldier.AnyWindup -= HandleEnemyWindup;
            EnemySoldier.AnySwing -= HandleEnemySwing;
            CombatEvents.Healed -= HandleHealed;
            EnemySoldier.AnyDamaged -= HandleEnemyDamaged;
            EnemySoldier.AnyDied -= HandleEnemyDied;
            pendingExplosion = null;
        }

        private void HandleStep(int step) => SfxPlayer.Play(step >= firstHeavyStep ? comboHeavy : comboLight);

        private void HandleCast(int slot, AbilityData ability)
        {
            var spinData = ability as SpinAbilityData;
            if (spinData != null)
            {
                SfxPlayer.Play(spin);
                if (pendingExplosion != null) StopCoroutine(pendingExplosion);
                pendingExplosion = StartCoroutine(ExplosionAfter(spinData.spinDuration + spinData.explosionDelay));
                return;
            }

            if (ability is ChargeAbilityData) SfxPlayer.Play(charge);
        }

        private IEnumerator ExplosionAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            pendingExplosion = null;
            if (knightHealth == null || !knightHealth.IsDead) SfxPlayer.Play(spinExplosion);
        }

        // En el golpe mortal suena solo la muerte.
        private void HandleKnightDamaged(Health health, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) SfxPlayer.Play(knightHurt);
        }

        private void HandleKnightDied(Health health, DamageInfo info) => SfxPlayer.Play(knightDeath);
        private void HandleDodged(DamageInfo info) => SfxPlayer.Play(dodge);
        private void HandleBuffChanged(bool buffed) => SfxPlayer.Play(buffed ? buffOn : buffOff);
        private void HandleAbilityReady(int slot) => SfxPlayer.Play(abilityReady);
        private void HandleEnemySpawned(EnemySoldier soldier) => SfxPlayer.Play(ForEnemy(soldier, s => s.spawn, soldierSpawn));
        private void HandleEnemyWindup(EnemySoldier soldier) => SfxPlayer.Play(ForEnemy(soldier, s => s.windup, soldierWindup));
        private void HandleEnemySwing(EnemySoldier soldier) => SfxPlayer.Play(ForEnemy(soldier, s => s.swing, soldierSwing));
        private void HandleWaveStarted(int index, Wave wave) => SfxPlayer.Play(waveStart);

        // La última horda no suena como "superada": enseguida llega la victoria.
        private void HandleWaveCleared(int index)
        {
            if (index < spawner.WaveCount - 1) SfxPlayer.Play(waveCleared);
        }

        private void HandleLevelState(GameState state)
        {
            if (state == GameState.Victory) SfxPlayer.Play(victory);
            else if (state == GameState.Defeat) SfxPlayer.Play(defeat);
        }
        private void HandleEnemyDamaged(EnemySoldier soldier, DamageInfo info) =>
            SfxPlayer.Play(info.Quiet ? noteImpact : info.IsHeavy ? impactHeavy : impactLight);
        private void HandleEnemyDied(EnemySoldier soldier) => SfxPlayer.Play(ForEnemy(soldier, s => s.death, soldierDeath));

        // Tarea 62: el sonido propio del enemigo (EnemySounds en su prefab) o, si no tiene, el genérico del soldado.
        // Los enemigos de un mismo prefab comparten un solo SfxCue (por su primer clip): así el intervalo mínimo y el
        // "no repetir la variante anterior" valen para toda la horda y no para cada demonio por separado.
        private readonly Dictionary<AudioClip, SfxCue> enemyCues = new Dictionary<AudioClip, SfxCue>();

        private SfxCue ForEnemy(EnemySoldier soldier, Func<EnemySounds, SfxCue> field, SfxCue fallback)
        {
            EnemySounds sounds = soldier != null ? soldier.GetComponent<EnemySounds>() : null;
            SfxCue cue = sounds != null ? field(sounds) : null;
            if (cue == null || cue.IsEmpty || cue.clips[0] == null) return fallback;
            if (!enemyCues.TryGetValue(cue.clips[0], out SfxCue shared))
            {
                enemyCues[cue.clips[0]] = shared = cue;
                shared.Preload();
            }
            return shared;
        }
        private void HandleSongInterrupted(bool restarted) => SfxPlayer.Play(songInterrupted);
        private void HandleBardDamaged(Health health, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) SfxPlayer.Play(bardHurt);
        }
        private void HandleBardDied(Health health, DamageInfo info) => SfxPlayer.Play(bardDeath);
        private void HandleNoteFired(Vector3 origin, Vector3 direction, float range, float speed) => SfxPlayer.Play(bardNote);
        private void HandleBassStarted(BardAbility ability) => SfxPlayer.Play(bassCharge);
        private void HandleBassDropped(Vector3 center, float radius) => SfxPlayer.Play(bassBoom);
        private void HandleFloorOpened(Vector3 center, float radius, float seconds) => SfxPlayer.Play(danceFloorOpen);
        private void HandleFloorClosed() => SfxPlayer.Play(danceFloorClose);
        private void HandleHealed(Health target, float amount) => SfxPlayer.Play(healTick);
    }
}
