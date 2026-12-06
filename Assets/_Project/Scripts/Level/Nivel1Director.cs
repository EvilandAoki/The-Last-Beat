using System;
using System.Collections;
using TheLastBeat.Audio;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using TheLastBeat.Dialogue;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Director del Nivel 1 v2 (el rescate del pueblo demonio). Encadena los 7 pasos del documento de diseño:
    ///  1 llegada · 2 mercado (arena B) · 3 descubrimiento · 4 patio (arena D, con brutos) · 5 se une el tanque (arena F1)
    ///  · 6 teniente corrupto (arena F2) · 7 vuelve la música (final en la tarima).
    /// Los ZoneTrigger llaman a los métodos On...Entered (conectados por el editor). Los textos son provisionales: los
    /// reescribe el director de historia, por eso están todos aquí como campos.
    /// Con LevelFlow.useEncounters, el director le dice qué spawner está activo y le pide la victoria.
    /// Los aldeanos y el tanque nunca son enemigos: los soldados del ejército del rey son los únicos Team.Demons.
    /// </summary>
    public class Nivel1Director : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private LevelFlow flow;
        [SerializeField] private PlayerController knight;
        [SerializeField] private BardCompanion bard;
        [Tooltip("El demonio tanque definitivo (Gromm). Si está asignado, manda sobre el provisional.")]
        [SerializeField] private GrommCompanion gromm;
        [Tooltip("El tanque provisional (cápsula). Solo se usa si no hay Gromm.")]
        [SerializeField] private TankPlaceholder tank;

        [Header("Arenas")]
        [SerializeField] private ArenaEncounter arenaMercado;
        [SerializeField] private ArenaEncounter arenaPatio;
        [SerializeField] private ArenaEncounter arenaRescate;
        [SerializeField] private ArenaEncounter arenaTeniente;

        [Header("Final (paso 7)")]
        [SerializeField] private Transform puntoBardo;
        [SerializeField] private Transform puntoTanqueFinal;
        [SerializeField] private Transform[] publico = new Transform[0];
        [SerializeField] private VillagerPlaceholder[] aldeanos = new VillagerPlaceholder[0];
        [Tooltip("Dónde aparecen los aldeanos al salir a la plaza (las entradas de los callejones).")]
        [SerializeField] private Transform[] entradasAldeanos = new Transform[0];
        [Tooltip("Cámara del final. Empieza apagada; al encenderla toma el mando (más reciente con la misma prioridad).")]
        [SerializeField] private CinemachineCamera camaraFinal;
        [SerializeField, Min(0.5f)] private float arrivalTimeout = 6f;
        [SerializeField, Min(0f)] private float villagerStagger = 0.3f;
        [SerializeField, Min(0f)] private float finaleHold = 6f;
        [Tooltip("Pausa entre que el tanque se une y sale el teniente.")]
        [SerializeField, Min(0f)] private float lieutenantDelay = 3f;

        [Header("Textos provisionales (los reescribe Kevin)")]
        [SerializeField] private string mercadoClearedText = "¡Horda superada! Sigue la calle";
        [SerializeField] private string refugioText1 = "Hay gente escondida en el granero...";
        [SerializeField] private string refugioText2 = "¡Son demonios! El ejército del rey está atacando a su propio pueblo.";
        [SerializeField] private string brutosText = "¡Brutos!";
        [SerializeField] private string rescateText = "¡Un demonio del pueblo defiende la plaza solo! ¡Ayúdenlo!";
        [SerializeField] private string tankJoinsText = "¿Ustedes… pelean por nosotros? Entonces mis puños son suyos.";
        [SerializeField] private string lieutenantText = "¡El teniente corrupto sale del ayuntamiento!";
        [SerializeField] private string finaleText = "¡El pueblo vuelve a sonar!";
        [SerializeField] private string debtText = "Le debo la vida a mi pueblo… y a ustedes. Desde hoy, peleo a su lado.";
        [SerializeField] private string tankFellText = "El demonio tanque cayó";
        [SerializeField, Min(0.5f)] private float messageGap = 3.5f;
        [Header("Diálogos (docs/DIALOGOS.md, tarea 59)")]
        [Tooltip("Llegada, descubrimiento, unión del tanque, teniente y cierre se cuentan con el sistema de diálogos. " +
                 "Si una escena no existe, sale el texto provisional de arriba.")]
        [SerializeField] private bool dialogos = true;

        private bool finaleStarted;
        private bool refugioSeen;

        /// <summary>Empieza el final: el punto 4 (Volume de URP, saturación, luz) se conecta aquí.</summary>
        public event Action FinaleStarted;

        public ArenaEncounter ArenaMercado => arenaMercado;
        public ArenaEncounter ArenaPatio => arenaPatio;
        public ArenaEncounter ArenaRescate => arenaRescate;
        public ArenaEncounter ArenaTeniente => arenaTeniente;
        /// <summary>El compañero que se rescata: Gromm, o el tanque provisional si todavía no está Gromm en la escena.</summary>
        public IRescuedCompanion Tank => Companion;

        private IRescuedCompanion Companion
        {
            get
            {
                if (gromm != null) return gromm;
                if (tank != null) return tank;
                return null;
            }
        }

        private void Awake()
        {
            if (flow == null) flow = FindFirstObjectByType<LevelFlow>();
            if (knight == null) knight = FindFirstObjectByType<PlayerController>();
            if (bard == null) bard = FindFirstObjectByType<BardCompanion>();
            if (gromm == null) gromm = FindFirstObjectByType<GrommCompanion>();
            if (gromm == null && tank == null) tank = FindFirstObjectByType<TankPlaceholder>();
        }

        private void OnEnable()
        {
            Hook(arenaMercado, true);
            Hook(arenaPatio, true);
            Hook(arenaRescate, true);
            Hook(arenaTeniente, true);
            if (arenaMercado != null) arenaMercado.Cleared += OnMercadoCleared;
            if (arenaPatio != null) arenaPatio.InnerGateOpened += OnPatioGate;
            if (arenaRescate != null) arenaRescate.Cleared += OnRescateCleared;
            if (arenaTeniente != null) arenaTeniente.Cleared += OnTenienteCleared;
            IRescuedCompanion companion = Companion;
            if (companion != null) companion.Fell += OnTankFell;
        }

        private void OnDisable()
        {
            Hook(arenaMercado, false);
            Hook(arenaPatio, false);
            Hook(arenaRescate, false);
            Hook(arenaTeniente, false);
            if (arenaMercado != null) arenaMercado.Cleared -= OnMercadoCleared;
            if (arenaPatio != null) arenaPatio.InnerGateOpened -= OnPatioGate;
            if (arenaRescate != null) arenaRescate.Cleared -= OnRescateCleared;
            if (arenaTeniente != null) arenaTeniente.Cleared -= OnTenienteCleared;
            IRescuedCompanion companion = Companion;
            if (companion != null) companion.Fell -= OnTankFell;
        }

        // Cada arena avisa al LevelFlow de su spawner activo y el director anuncia el nombre de cada horda.
        private void Hook(ArenaEncounter arena, bool on)
        {
            if (arena == null) return;
            if (on)
            {
                arena.SpawnerChanged += OnSpawnerChanged;
                foreach (WaveSpawner s in arena.Spawners) if (s != null) s.OnWaveStarted += OnWaveStarted;
            }
            else
            {
                arena.SpawnerChanged -= OnSpawnerChanged;
                foreach (WaveSpawner s in arena.Spawners) if (s != null) s.OnWaveStarted -= OnWaveStarted;
            }
        }

        private void OnSpawnerChanged(WaveSpawner spawner)
        {
            if (flow != null) flow.SetActiveSpawner(spawner);
        }

        private void OnWaveStarted(int index, Wave wave)
        {
            if (wave != null && !string.IsNullOrEmpty(wave.name)) Say(wave.name);
        }

        // ---------------------------------------------------------------- Triggers (ZoneTrigger → UnityEvent)

        /// <summary>Paso 2. La canción empieza y sale la primera horda.</summary>
        public void OnMercadoEntered()
        {
            if (flow != null) flow.StartCombat();
            if (arenaMercado != null) arenaMercado.Begin();
        }

        /// <summary>Paso 3. Descubrimiento: los escondidos también son demonios.</summary>
        public void OnRefugioEntered()
        {
            if (refugioSeen) return;
            refugioSeen = true;
            StartCoroutine(RefugioMessages());
        }

        /// <summary>Paso 4. Solo si la arena del mercado terminó.</summary>
        public void OnPatioEntered()
        {
            if (arenaMercado != null && !arenaMercado.IsCleared) return;
            if (arenaPatio != null) arenaPatio.Begin();
        }

        /// <summary>Paso 5. Solo si el patio terminó. Se rescata al tanque.</summary>
        public void OnPlazaEntered()
        {
            if (arenaPatio != null && !arenaPatio.IsCleared) return;
            Say(rescateText);
            if (arenaRescate != null) arenaRescate.Begin();
        }

        // ---------------------------------------------------------------- Pasos

        private void OnMercadoCleared() => Say(mercadoClearedText);

        // Paso 1: diálogo de llegada, cuando ya se fue el letrero de entrada de LevelFlow ("El pueblo está en silencio...").
        private IEnumerator Start()
        {
            // Antes del rescate Gromm defiende su punto (no baja de 1 de vida) en lugar de seguir al caballero.
            // (Gromm nace como parte del grupo para las pruebas, así que se le ordena defender sin mirar si ya está unido.)
            if (gromm != null) gromm.StartDefending();

            yield return new WaitForSeconds(4f);
            yield return Dialogo("llegada");
        }

        private bool HayDialogo(string id) => dialogos && DialogueRunner.Has(id);

        /// <summary>Reproduce la escena de docs/DIALOGOS.md (si existe) y espera a que termine.</summary>
        private IEnumerator Dialogo(string id, bool restoreInput = true)
        {
            if (HayDialogo(id)) yield return DialogueRunner.Play(id, restoreInput);
        }

        private IEnumerator RefugioMessages()
        {
            if (HayDialogo("descubrimiento"))
            {
                yield return Dialogo("descubrimiento");
                yield break;
            }
            Say(refugioText1);
            yield return new WaitForSeconds(messageGap);
            Say(refugioText2);
        }

        private void OnPatioGate(int index) => Say(brutosText);

        private void OnRescateCleared()
        {
            IRescuedCompanion companion = Companion;
            if (companion != null && knight != null) companion.Join(knight.transform);
            StartCoroutine(TankJoinsThenLieutenant());
        }

        private IEnumerator TankJoinsThenLieutenant()
        {
            if (HayDialogo("union_tanque")) yield return Dialogo("union_tanque");
            else Say(tankJoinsText);
            yield return StartLieutenant();
        }

        private IEnumerator StartLieutenant()
        {
            yield return new WaitForSeconds(lieutenantDelay);
            if (HayDialogo("teniente")) yield return Dialogo("teniente");
            else Say(lieutenantText);
            // TODO el teniente camina primero a (-9, 41) antes de atacar: hace falta un destino inicial en EnemySoldier.
            if (arenaTeniente != null) arenaTeniente.Begin();
        }

        private void OnTenienteCleared()
        {
            if (!finaleStarted) StartCoroutine(Finale());
        }

        private void OnTankFell()
        {
            Say(tankFellText); // el nivel sigue, sin derrota
        }

        // ---------------------------------------------------------------- Final (paso 7)

        private IEnumerator Finale()
        {
            finaleStarted = true;
            FinaleStarted?.Invoke();

            PlayerInputReader input = knight != null ? knight.GetComponent<PlayerInputReader>() : null;
            if (input != null) input.SetGameplayEnabled(false);

            // La cámara pasa a la tarima.
            if (camaraFinal != null) camaraFinal.gameObject.SetActive(true);

            // La bardo camina a su punto en la tarima.
            NavMeshAgent bardAgent = bard != null ? bard.GetComponent<NavMeshAgent>() : null;
            if (bard != null && !bard.IsDead && puntoBardo != null)
            {
                bard.AddMoveLock();
                if (bardAgent != null && bardAgent.enabled && bardAgent.isOnNavMesh)
                {
                    bardAgent.isStopped = false;
                    bardAgent.SetDestination(puntoBardo.position);
                }
            }

            // El tanque camina a su sitio junto a los escalones.
            IRescuedCompanion companion = Companion;
            if (companion != null && puntoTanqueFinal != null) companion.MoveTo(puntoTanqueFinal.position);

            // Los aldeanos salen de los callejones, escalonados, y se reúnen frente a la tarima.
            Vector3 lookAt = puntoBardo != null ? puntoBardo.position + Vector3.up : Vector3.zero;
            for (int i = 0; i < aldeanos.Length && i < publico.Length; i++)
            {
                if (aldeanos[i] == null || publico[i] == null) continue;
                aldeanos[i].LookTarget = lookAt;
                Transform entrance = entradasAldeanos.Length > 0 ? entradasAldeanos[i % entradasAldeanos.Length] : null;
                aldeanos[i].WarpAndGo(entrance != null ? entrance.position : publico[i].position, publico[i].position);
                yield return new WaitForSeconds(villagerStagger);
            }

            Say(finaleText);

            // Esperan a que lleguen; si no llegan a tiempo, se colocan a la fuerza.
            float waited = 0f;
            while (waited < arrivalTimeout && !(BardArrived(bardAgent) && (companion == null || companion.HasArrived)))
            {
                waited += Time.deltaTime;
                yield return null;
            }

            if (bardAgent != null && puntoBardo != null && bard != null && !bard.IsDead && !BardArrived(bardAgent))
                bardAgent.Warp(puntoBardo.position);
            if (companion != null && puntoTanqueFinal != null && !companion.HasArrived) companion.Warp(puntoTanqueFinal.position);
            if (puntoBardo != null && bard != null) bard.transform.rotation = Quaternion.LookRotation(Vector3.back);

            // Los aldeanos celebran sobre un tiempo de la canción: así las palmas de unos y otros caen a la vez. Los que aún
            // caminan empiezan al detenerse (el trigger Celebrate espera a que su velocidad baje).
            yield return NextBeat(1f);
            foreach (VillagerPlaceholder villager in aldeanos)
                if (villager != null) villager.Celebrate();

            yield return new WaitForSeconds(2f);
            if (HayDialogo("cierre")) yield return Dialogo("cierre", false); // el final ya apagó el control
            else Say(debtText);
            yield return new WaitForSeconds(finaleHold);
            if (flow != null) flow.Win();
        }

        /// <summary>Espera al siguiente tiempo de MusicLayerController (o, sin música, hasta timeout segundos).</summary>
        private IEnumerator NextBeat(float timeout)
        {
            MusicLayerController music = FindFirstObjectByType<MusicLayerController>();
            if (music == null || !music.IsPlaying)
            {
                yield return new WaitForSeconds(timeout);
                yield break;
            }

            bool arrived = false;
            void OnBeat(int _) => arrived = true;
            music.Beat += OnBeat;
            float waited = 0f;
            while (!arrived && waited < timeout)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            music.Beat -= OnBeat;
        }

        private bool BardArrived(NavMeshAgent agent)
        {
            if (agent == null || puntoBardo == null || !agent.enabled || !agent.isOnNavMesh) return true;
            Vector3 d = puntoBardo.position - agent.transform.position;
            d.y = 0f;
            return d.magnitude < 0.8f;
        }

        // ---------------------------------------------------------------- Depuración (Nivel1DebugJump)

        /// <summary>
        /// Da por superadas las arenas anteriores y deja el estado como si se hubieran jugado.
        /// paso: 0 = inicio (A), 1 = mercado (B), 2 = patio (D), 3 = rescate (F1), 4 = teniente (F2).
        /// </summary>
        public void DebugPrepare(int paso)
        {
            if (paso >= 2 && arenaMercado != null) arenaMercado.MarkCleared();
            if (paso >= 3 && arenaPatio != null) arenaPatio.MarkCleared();
            if (paso >= 4 && arenaRescate != null)
            {
                arenaRescate.MarkCleared();
                IRescuedCompanion companion = Companion;
                if (companion != null && knight != null) companion.Join(knight.transform);
            }

            if (paso >= 1 && flow != null) flow.StartCombat();
        }

        /// <summary>El salto a F2 arranca la arena del teniente (con el tanque ya unido).</summary>
        public void DebugStartLieutenant()
        {
            Say(lieutenantText);
            if (arenaTeniente != null) arenaTeniente.Begin();
        }

        private void Say(string text)
        {
            if (flow != null) flow.Announce(text);
        }
    }
}
