using System;
using System.Collections;
using System.Collections.Generic;
using TheLastBeat.Audio;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using TheLastBeat.Dialogue;

namespace TheLastBeat.Level
{
    /// <summary>
    /// Director del Nivel 1 v2 (el rescate del pueblo demonio). Encadena los 7 pasos del documento de diseño:
    ///  1 llegada · 2 mercado (arena B) · 3 descubrimiento · 4 patio (arena D, con brutos) · 5 se une el tanque (arena F1)
    ///  · 6 teniente corrupto (arena F2) · 7 vuelve la música (final en la tarima).
    /// Los ZoneTrigger llaman a los métodos On...Entered (conectados por el editor). Los textos son provisionales: los
    /// reescribe el director de historia, por eso están todos aquí como campos.
    /// Guion del capítulo 1 (tarea 60): llegada en la puerta (T_Puerta), mercado_fin, puente (T_Puente), revelacion antes de
    /// union_tanque si el grupo no pasó por el granero, y teniente_cae al caer Varkas, antes de que la cámara vaya a la tarima.
    /// Granero (tarea 124): si el grupo pasó por él, los aldeanos trancan la puerta de los brutos y el patio abre el puente sin
    /// esperarlos; quien se acerca a la puerta se queda a ayudar (salen los brutos y, al caer, aldeanos_despedida).
    /// Cámaras (tarea 125): antes de llegada y de teniente, una toma corta (los estandartes de la puerta, el portón del
    /// ayuntamiento) que se puede saltar; el diálogo se abre con la cámara ya puesta y al terminar vuelve el control.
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

        [Header("Granero (tarea 124)")]
        [Tooltip("Spawner de la arena del patio que trancan los aldeanos si el grupo pasó por el granero (el de los brutos).")]
        [SerializeField, Min(0)] private int patioHeldSpawner = 1;
        [Tooltip("Dónde sujetan los aldeanos la puerta de los brutos, mirando hacia ella. Van los primeros de la lista de aldeanos, uno por punto.")]
        [SerializeField] private Transform[] puestosPuerta = new Transform[0];
        [Tooltip("Donde el desvío del granero sale a la calle, sobre el NavMesh conectado al patio: de ahí parten hacia la puerta y ahí vuelven tras la despedida.")]
        [SerializeField] private Transform salidaGranero;
        [Tooltip("A esta distancia de los aldeanos de la puerta, con el puente ya abierto, el grupo se queda a ayudarlos.")]
        [SerializeField, Min(1f)] private float ayudarRadius = 4f;

        [Header("Cámaras del guion (tarea 125)")]
        [Tooltip("Toma alta de la puerta con los estandartes del rey, antes de llegada. Empieza apagada, como CamaraFinal.")]
        [SerializeField] private CinemachineCamera camaraLlegada;
        [Tooltip("Toma del portón del ayuntamiento antes del diálogo teniente. Empieza apagada.")]
        [SerializeField] private CinemachineCamera camaraTeniente;
        [Tooltip("Segundos de cada toma antes de su diálogo. Espacio, Enter o el botón sur del mando la saltan.")]
        [SerializeField, Min(0f)] private float tomaSeconds = 3f;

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
        [SerializeField] private string aldeanosHoldText = "Los aldeanos de Retumbar entretienen a parte del ejército";
        [SerializeField] private string bridgeFreeText = "Puente libre. Puedes cruzar o ayudar a los aldeanos";
        [SerializeField, Min(0.5f)] private float messageGap = 3.5f;
        [Header("Diálogos (docs/DIALOGOS.md, tarea 59)")]
        [Tooltip("Llegada, descubrimiento, unión del tanque, teniente y cierre se cuentan con el sistema de diálogos. " +
                 "Si una escena no existe, sale el texto provisional de arriba.")]
        [SerializeField] private bool dialogos = true;

        private const float IntroSeconds = 4f; // lo que tarda en irse el letrero de entrada de LevelFlow

        private bool finaleStarted;
        private bool refugioSeen;
        private bool llegadaSeen, puenteSeen;
        private bool graneroHolding;   // los aldeanos trancan la puerta de los brutos (tarea 124)
        private bool varkasDefeated, tenienteCaeSonando;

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
            if (arenaPatio != null) arenaPatio.Cleared += OnPatioCleared;
            Varkas.AnyDefeated += OnVarkasDefeated;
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
            if (arenaPatio != null) arenaPatio.Cleared -= OnPatioCleared;
            Varkas.AnyDefeated -= OnVarkasDefeated;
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

        /// <summary>Paso 1. Llegada a la puerta del pueblo (T_Puerta), bajo los estandartes del rey.</summary>
        public void OnPuertaEntered()
        {
            if (llegadaSeen) return;
            llegadaSeen = true;
            StartCoroutine(Llegada());
        }

        /// <summary>Paso 4. Al llegar al puente (T_Puente), ya abierto: se oyen los golpes de Gromm al otro lado.</summary>
        public void OnPuenteEntered()
        {
            if (puenteSeen || (arenaPatio != null && !arenaPatio.IsCleared)) return;
            puenteSeen = true;
            StartCoroutine(Dialogo("puente"));
        }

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
            if (arenaPatio == null || arenaPatio.IsStarted) return;
            if (refugioSeen) StartCoroutine(SendVillagersToGate());
            arenaPatio.Begin();
        }

        /// <summary>Paso 5. Solo si el patio terminó. Se rescata al tanque.</summary>
        public void OnPlazaEntered()
        {
            if (arenaPatio != null && !arenaPatio.IsCleared) return;
            Say(rescateText);
            if (arenaRescate != null) arenaRescate.Begin();
        }

        // ---------------------------------------------------------------- Pasos

        private void OnMercadoCleared() => StartCoroutine(MercadoFin());

        private IEnumerator MercadoFin()
        {
            yield return Dialogo("mercado_fin");
            Say(mercadoClearedText); // y el letrero dice adónde seguir
        }

        private void Start()
        {
            // Antes del rescate Gromm defiende su punto (no baja de 1 de vida) en lugar de seguir al caballero.
            // (Gromm nace como parte del grupo para las pruebas, así que se le ordena defender sin mirar si ya está unido.)
            if (gromm != null) gromm.StartDefending();
        }

        // Paso 1: diálogo de llegada, cuando ya se fue el letrero de entrada de LevelFlow («Capítulo 1 · El silencio de Retumbar»).
        private IEnumerator Llegada()
        {
            while (Time.timeSinceLevelLoad < IntroSeconds) yield return null;
            yield return Toma(camaraLlegada, "llegada");
        }

        // Tarea 125: sin control, la cámara va a su toma y se queda tomaSeconds (o hasta que el jugador la salta); el diálogo se
        // abre con la cámara ya puesta, porque pausa el juego y con él la cámara. Al terminar vuelven la cámara del jugador y el control.
        private IEnumerator Toma(CinemachineCamera cam, string dialogo)
        {
            if (cam == null)
            {
                yield return Dialogo(dialogo);
                yield break;
            }

            PlayerInputReader input = knight != null ? knight.GetComponent<PlayerInputReader>() : null;
            if (input != null) input.SetGameplayEnabled(false);
            cam.gameObject.SetActive(true);
            float until = Time.time + tomaSeconds;
            yield return null; // que una tecla que ya estaba pulsada no salte la toma
            while (Time.time < until && !SkipPressed()) yield return null;
            yield return Dialogo(dialogo, false);
            cam.gameObject.SetActive(false);
            if (input != null && !finaleStarted) input.SetGameplayEnabled(true);
        }

        private static bool SkipPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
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

        // ---------------------------------------------------------------- Granero (tarea 124)

        // El grupo pasó por el granero: los aldeanos salen y trancan la puerta de los brutos, y el patio abre el puente sin
        // esperar a los brutos, que se quedan detrás de la puerta.
        private IEnumerator SendVillagersToGate()
        {
            int count = Mathf.Min(puestosPuerta.Length, aldeanos.Length);
            if (count == 0 || arenaPatio == null) yield break;
            arenaPatio.Hold(patioHeldSpawner);
            graneroHolding = arenaPatio.IsHeld(patioHeldSpawner);
            if (!graneroHolding) yield break;

            var walking = new List<VillagerPlaceholder>(count);
            for (int i = 0; i < count; i++)
            {
                VillagerPlaceholder villager = aldeanos[i];
                Transform spot = puestosPuerta[i];
                if (villager == null || spot == null) continue;
                villager.LookTarget = spot.position + spot.forward * 2f;
                villager.WarpAndGo(salidaGranero != null ? salidaGranero.position : spot.position, spot.position);
                walking.Add(villager);
                yield return new WaitForSeconds(villagerStagger);
            }

            // Cada uno empieza a empujar al llegar a su puesto.
            while (graneroHolding && walking.Count > 0)
            {
                for (int i = walking.Count - 1; i >= 0; i--)
                {
                    if (!walking[i].Arrived) continue;
                    walking[i].SetPushing(true);
                    walking.RemoveAt(i);
                }

                yield return null;
            }
        }

        private void OnPatioCleared()
        {
            if (graneroHolding) StartCoroutine(GraneroChoice());
        }

        // Puente abierto con los brutos trancados: los dos letreros del granero y, después, el grupo elige. Cruzar es seguir
        // (OnPuenteEntered) y los brutos se quedan detrás de la puerta; acercarse a los aldeanos es quedarse a ayudarlos.
        private IEnumerator GraneroChoice()
        {
            yield return new WaitForSeconds(1.5f);
            Say(aldeanosHoldText);
            yield return new WaitForSeconds(messageGap);
            Say(bridgeFreeText);

            Vector3 gate = GateCenter();
            while (graneroHolding && (arenaRescate == null || !arenaRescate.IsStarted))
            {
                if (knight != null && FlatDistance(knight.transform.position, gate) <= ayudarRadius)
                {
                    yield return HelpVillagers();
                    yield break;
                }

                yield return null;
            }
        }

        // Los aldeanos sueltan la puerta y se apartan, salen los brutos y, cuando caen todos, se despiden y vuelven al granero.
        private IEnumerator HelpVillagers()
        {
            graneroHolding = false;
            int count = Mathf.Min(puestosPuerta.Length, aldeanos.Length);
            for (int i = 0; i < count; i++)
            {
                if (aldeanos[i] == null || puestosPuerta[i] == null) continue;
                aldeanos[i].SetPushing(false);
                aldeanos[i].GoTo(puestosPuerta[i].position - puestosPuerta[i].forward * 4f);
            }

            arenaPatio.Release(patioHeldSpawner); // InnerGateOpened: «Rompen la puerta del patio lateral»
            WaveSpawner brutes = patioHeldSpawner < arenaPatio.Spawners.Count ? arenaPatio.Spawners[patioHeldSpawner] : null;
            while (brutes != null && !brutes.IsFinished) yield return null;
            if (arenaRescate != null && arenaRescate.IsStarted) yield break; // ya se fueron a la plaza

            yield return Dialogo("aldeanos_despedida");
            for (int i = 0; i < count; i++)
                if (aldeanos[i] != null && salidaGranero != null) aldeanos[i].GoTo(salidaGranero.position);
        }

        private Vector3 GateCenter()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Transform spot in puestosPuerta)
            {
                if (spot == null) continue;
                sum += spot.position;
                n++;
            }

            return n > 0 ? sum / n : transform.position;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }

        private void OnRescateCleared()
        {
            IRescuedCompanion companion = Companion;
            if (companion != null && knight != null) companion.Join(knight.transform);
            StartCoroutine(TankJoinsThenLieutenant());
        }

        private IEnumerator TankJoinsThenLieutenant()
        {
            // Quien no pasó por el granero no sabe todavía quién es el demonio de la plaza.
            if (!refugioSeen) yield return Dialogo("revelacion");
            if (HayDialogo("union_tanque")) yield return Dialogo("union_tanque");
            else Say(tankJoinsText);
            yield return StartLieutenant();
        }

        private IEnumerator StartLieutenant()
        {
            yield return new WaitForSeconds(lieutenantDelay);
            // Varkas sale del ayuntamiento al empezar la toma, así ya se le ve en el portón cuando se abre teniente (Kevin, 9/12).
            if (arenaTeniente != null) arenaTeniente.Begin();
            yield return Toma(camaraTeniente, "teniente");
            if (!HayDialogo("teniente")) Say(lieutenantText);
        }

        private void OnTenienteCleared()
        {
            if (!finaleStarted) StartCoroutine(Finale());
        }

        // Paso 6: al caer Varkas, aunque queden soldados (el diálogo pausa el juego). El final espera a que termine.
        private void OnVarkasDefeated(Varkas varkas)
        {
            if (varkasDefeated) return;
            varkasDefeated = true;
            tenienteCaeSonando = true;
            StartCoroutine(TenienteCae());
        }

        private IEnumerator TenienteCae()
        {
            yield return Dialogo("teniente_cae");
            tenienteCaeSonando = false;
        }

        private void OnTankFell()
        {
            Say(tankFellText); // el nivel sigue, sin derrota
        }

        // ---------------------------------------------------------------- Final (paso 7)

        private IEnumerator Finale()
        {
            finaleStarted = true;
            // La arena y Varkas avisan de la misma muerte en orden incierto: un frame para que llegue Defeated, y teniente_cae
            // va antes de que la cámara vaya a la tarima.
            yield return null;
            while (tenienteCaeSonando) yield return null;
            graneroHolding = false;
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
                aldeanos[i].SetPushing(false); // los que sujetaban la puerta de los brutos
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
