#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Dialogue;
using TheLastBeat.Enemies;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Prueba del guion del capítulo 1 en el nivel de verdad (tareas 60 y 124), con los diálogos encendidos: lleva al caballero
    /// de disparador en disparador (T_Puerta, mercado, granero, patio, T_Puente, plaza), mata a los enemigos cada 3,5 s con el
    /// grupo invulnerable y pasa las líneas solas (DialogueRunner.AutoAdvance). Comprueba qué escenas suenan y en qué orden, los letreros del
    /// granero y, si los aldeanos trancan la puerta de los brutos, que los brutos se queden detrás y el puente se abra.
    /// Camino con la variable de entorno GUION_CAMINO: directo (sin granero, por defecto), cruzar (granero y cruzar el puente)
    /// o ayudar (granero y quedarse a ayudar a los aldeanos). Resultado en Logs/guion_probe_{camino}.txt; cierra Unity con 0
    /// si todo pasó. Comando: -executeMethod TheLastBeat.DebugTools.GuionProbe.Run (sin -quit, con pantalla). Solo en el editor.
    /// </summary>
    public class GuionProbe : MonoBehaviour
    {
        private const float KillEvery = 3.5f;
        private const float GateX = 12f; // Barricada_Brutos
        private readonly StringBuilder report = new StringBuilder();
        private readonly StringBuilder errors = new StringBuilder();
        private readonly List<string> scenes = new List<string>();
        private readonly List<string> messages = new List<string>();
        private int failures, errorCount;
        private string camino = "directo";
        private float started, dialogueSince = -1f;

        private Nivel1Director director;
        private LevelFlow flow;
        private PlayerController knight;

        private string ReportPath => $"Logs/guion_probe_{camino}.txt";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Nivel1_v2.unity", OpenSceneMode.Single);
            new GameObject("Guion_Probe").AddComponent<GuionProbe>();
            EditorApplication.EnterPlaymode();
        }

        private void Awake()
        {
            string env = System.Environment.GetEnvironmentVariable("GUION_CAMINO");
            if (env == "cruzar" || env == "ayudar") camino = env;
            Application.logMessageReceived += OnLog;
            DialogueRunner.SceneStarted += OnScene;
            DialogueRunner.AutoAdvance = true;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            DialogueRunner.SceneStarted -= OnScene;
            DialogueRunner.AutoAdvance = false;
            if (flow != null) flow.Message -= OnMessage;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errorCount++;
            if (errors.Length < 3000) errors.AppendLine("  " + type + ": " + condition);
        }

        private readonly Dictionary<string, bool> cameraOnAtScene = new Dictionary<string, bool>();

        private void OnScene(string id)
        {
            scenes.Add($"{id}@{Time.realtimeSinceStartup - started:0}s");
            if (id == "llegada" || id == "teniente") cameraOnAtScene[id] = CameraOn(id == "llegada" ? "camaraLlegada" : "camaraTeniente");
            if (id == "teniente")
            {
                varkasInShot = VarkasInView();
                if (camino == "directo") StartCoroutine(SnapTeniente());
            }
        }

        private bool varkasInShot;

        // Varkas ya salió y está dentro de lo que muestra la cámara (Kevin, 9/12: en la toma del ayuntamiento no se le veía).
        private static bool VarkasInView()
        {
            Camera cam = Camera.main;
            if (cam == null || Enemies.Boss.Varkas.Active.Count == 0) return false;
            // Su centro tiene que caer dentro de la imagen y por encima del cuadro de diálogo (ocupa el 30 % de abajo).
            Vector3 v = cam.WorldToViewportPoint(Enemies.Boss.Varkas.Active[0].transform.position + Vector3.up);
            return v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.32f && v.y < 0.95f;
        }

        // La primera línea se escribe letra a letra: se deja quieta 2 s (sin pasarla) para que la captura muestre el texto.
        private static IEnumerator SnapTeniente()
        {
            DialogueRunner.AutoAdvance = false;
            yield return new WaitForSecondsRealtime(2f);
            CapturasProbe.Save("Logs/toma_teniente.jpg");
            DialogueRunner.AutoAdvance = true;
        }

        // Tarea 125: la toma del director (campo privado) está encendida.
        private bool CameraOn(string field)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var cam = typeof(Nivel1Director).GetField(field, flags)?.GetValue(director) as Component;
            return cam != null && cam.gameObject.activeSelf;
        }

        private bool InputOn()
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var map = typeof(PlayerInputReader).GetField("map", flags)?.GetValue(knight.GetComponent<PlayerInputReader>()) as UnityEngine.InputSystem.InputActionMap;
            return map != null && map.enabled;
        }

        private bool ShotOk(string id, string field) => cameraOnAtScene.TryGetValue(id, out bool on) && on && !CameraOn(field) && InputOn();
        private void OnMessage(string text) => messages.Add(text);

        private bool Played(string id) => scenes.Exists(s => s.StartsWith(id + "@", StringComparison.Ordinal));
        private bool Said(string text) => messages.Exists(m => m == text);

        // Vigila que nada se quede trabado: la prueba entera y, sobre todo, un diálogo abierto (el juego queda en pausa).
        private void Update()
        {
            if (started <= 0f) return;
            if (Time.realtimeSinceStartup - started > 900f) Finish("la prueba no terminó a tiempo");
            if (!DialogueRunner.IsPlaying) dialogueSince = -1f;
            else if (dialogueSince < 0f) dialogueSince = Time.realtimeSinceStartup;
            else if (Time.realtimeSinceStartup - dialogueSince > 30f) Finish("un diálogo quedó abierto más de 30 s");
        }

        private IEnumerator Start()
        {
            started = Time.realtimeSinceStartup;
            report.AppendLine($"Camino: {camino}");
            yield return null;
            director = FindFirstObjectByType<Nivel1Director>();
            flow = FindFirstObjectByType<LevelFlow>();
            knight = FindFirstObjectByType<PlayerController>();
            flow.Message += OnMessage;
            knight.GetComponent<Health>().Invulnerable = true;
            foreach (CompanionBrain brain in CompanionBrain.All)
                if (brain != null && brain.TryGetComponent(out Health h)) h.Invulnerable = true;
            FindFirstObjectByType<BardCompanion>().Health.Invulnerable = true;
            bool granero = camino != "directo";

            // 1. Llegada, en la puerta.
            yield return new WaitForSeconds(1f);
            Check(!Played("llegada"), "llegada no suena antes de llegar a la puerta");
            yield return GoTo("T_Puerta");
            yield return WaitScene("llegada", 15f);
            Check(Played("llegada"), "llegada suena al pisar T_Puerta, cuando ya se fue el letrero de entrada");
            yield return WaitDialogues();
            Check(ShotOk("llegada", "camaraLlegada"), "la toma de los estandartes está puesta al abrir llegada; al terminar vuelven la cámara y el control");

            // 2. Mercado.
            yield return GoTo("T_Mercado");
            yield return Fight(() => director.ArenaMercado.IsCleared, null);
            Check(director.ArenaMercado.IsCleared, "se limpia el mercado");
            yield return WaitScene("mercado_fin", 10f);
            Check(Played("mercado_fin"), "mercado_fin suena al caer la última horda del mercado");
            yield return WaitDialogues();

            // 3. Granero (desvío opcional).
            if (granero)
            {
                yield return GoTo("T_Refugio");
                yield return WaitScene("descubrimiento", 10f);
                Check(Played("descubrimiento"), "descubrimiento suena en el granero");
                yield return WaitDialogues();
            }

            // 4. Patio.
            yield return GoTo("T_Patio");
            yield return Fight(() => director.ArenaPatio.IsCleared, granero ? IsBrute : null);
            Check(director.ArenaPatio.IsCleared, "se limpia el patio" + (granero ? " (sin esperar a los brutos trancados)" : ""));
            DistantHits gromHits = FindFirstObjectByType<DistantHits>();
            yield return new WaitForSecondsRealtime(0.5f);
            Check(gromHits != null && gromHits.IsPlaying, "con el puente abierto suenan los golpes de Gromm desde PuntoTanque");
            Barricade bridgeGate = FindBarricade("Barricada_Patio_N");
            Barricade bruteGate = FindBarricade("Barricada_Brutos");
            if (granero)
            {
                float until = Time.realtimeSinceStartup + 20f;
                while (!Said("Puente libre. Puedes cruzar o ayudar a los aldeanos") && Time.realtimeSinceStartup < until) yield return null;
                Check(Said("Los aldeanos de Retumbar entretienen a parte del ejército") && Said("Puente libre. Puedes cruzar o ayudar a los aldeanos"),
                    "salen los dos letreros del granero");
                yield return new WaitForSeconds(3f);
                (int brutes, float minX) = Brutes();
                Check(brutes > 0 && minX > GateX, $"los brutos esperan detrás de la puerta trancada ({brutes} vivos, x mínima {minX:0.0})");
                Check(bruteGate != null && bruteGate.IsClosed && bridgeGate != null && !bridgeGate.IsClosed,
                    "la puerta de los brutos sigue cerrada y el puente ya está abierto");
                int pushing = VillagersAtGate();
                Check(pushing == 4, $"los 4 aldeanos sujetan la puerta ({pushing} en su puesto)");
                if (pushing < 4) report.AppendLine("   aldeanos: " + DescribeGateVillagers());
            }
            else
            {
                Check(!Said("Los aldeanos de Retumbar entretienen a parte del ejército") && !Said("Puente libre. Puedes cruzar o ayudar a los aldeanos"),
                    "sin granero no salen los letreros del granero");
                Check(bridgeGate != null && !bridgeGate.IsClosed && bruteGate != null && !bruteGate.IsClosed, "sin granero se abren la puerta de los brutos y el puente");
            }

            if (camino == "ayudar")
            {
                yield return GoTo(new Vector3(9f, 0f, 6f));
                WaveSpawner bruteSpawner = director.ArenaPatio.Spawners[1];
                yield return Fight(() => bruteSpawner.IsFinished, null);
                Check(bruteGate != null && !bruteGate.IsClosed && bruteSpawner.IsFinished, "al acercarse a la puerta los aldeanos la sueltan y caen los brutos");
                yield return WaitScene("aldeanos_despedida", 10f);
                Check(Played("aldeanos_despedida"), "aldeanos_despedida suena al caer los brutos");
                yield return WaitDialogues();
            }

            // Puente.
            yield return GoTo("T_Puente");
            yield return WaitScene("puente", 10f);
            Check(Played("puente"), "puente suena al pisar T_Puente");
            yield return WaitDialogues();
            if (camino == "cruzar")
            {
                yield return new WaitForSeconds(2f);
                (int brutes, float minX) = Brutes();
                Check(brutes > 0 && minX > GateX, $"al cruzar, los brutos siguen trancados ({brutes} vivos, x mínima {minX:0.0})");
            }

            // 5. Plaza: rescate de Gromm.
            yield return GoTo("T_Plaza");
            yield return Fight(() => director.ArenaRescate.IsCleared, camino == "cruzar" ? IsBrute : null);
            Check(director.ArenaRescate.IsCleared, "se limpia el rescate");
            Check(gromHits != null && !gromHits.IsPlaying, "los golpes lejanos callan al empezar el rescate");
            yield return WaitScene("teniente", 30f);
            Check(Played("revelacion") == !granero, granero ? "con granero no suena revelacion" : "sin granero suena revelacion");
            Check(Played("union_tanque") && Played("teniente"), "union_tanque y teniente suenan tras el rescate");
            yield return WaitDialogues();
            Check(ShotOk("teniente", "camaraTeniente"), "la toma del ayuntamiento está puesta al abrir teniente; al terminar vuelven la cámara y el control");
            Check(varkasInShot, "Varkas ya salió y se le ve en la toma del ayuntamiento al abrir teniente, por encima del cuadro de diálogo");

            // Gromm ya está unido: se le pide un Temblor para oír su aviso y su golpe (en una pelea tan corta su IA puede no usarlo).
            CompanionSounds grommSounds = null;
            foreach (CompanionSounds cs in FindObjectsByType<CompanionSounds>(FindObjectsSortMode.None))
                if (cs.GetComponentInChildren<Companions.Brasa.FireballAbility>(true) == null) grommSounds = cs;
            CompanionAbilityCaster grommCaster = grommSounds != null ? grommSounds.GetComponentInChildren<CompanionAbilityCaster>(true) : null;
            int before = grommSounds != null ? grommSounds.PlayedCount : 0;
            bool quake = false;
            if (grommCaster != null)
            {
                grommCaster.ResetCooldowns();
                quake = grommCaster.TryUse(0, grommCaster.transform.position + grommCaster.transform.forward * 2f);
            }

            yield return new WaitForSecondsRealtime(2.5f);
            Check(quake && grommSounds.PlayedCount >= before + 2,
                $"la habilidad de Gromm suena al cargarla y al soltarla ({(grommSounds != null ? grommSounds.PlayedCount - before : 0)} sonidos)");

            // 6. Varkas y 7. final. Antes de matar se deja pelear 15 s, para que Gromm (ya unido) use sus habilidades.
            yield return Fight(() => flow.State == GameState.Victory || director.ArenaTeniente.IsCleared, camino == "cruzar" ? IsBrute : null, 15f);
            float end = Time.realtimeSinceStartup + 90f;
            while (flow.State != GameState.Victory && Time.realtimeSinceStartup < end) yield return null;
            Check(Played("teniente_cae") && Played("cierre"), "teniente_cae al caer Varkas y cierre en el final");
            Check(flow.State == GameState.Victory, $"el nivel termina en victoria (estado {flow.State})");

            var sounds = new List<string>();
            int brasaSounds = 0;
            foreach (CompanionSounds cs in FindObjectsByType<CompanionSounds>(FindObjectsSortMode.None))
            {
                sounds.Add($"{cs.name} {cs.PlayedCount}");
                if (cs.GetComponentInChildren<Companions.Brasa.FireballAbility>(true) != null) brasaSounds += cs.PlayedCount;
            }

            Check(brasaSounds > 0, $"las habilidades de Brasa suenan en la pelea ({string.Join(", ", sounds)})");

            var expected = new List<string> { "llegada", "mercado_fin" };
            if (granero) expected.Add("descubrimiento");
            if (camino == "ayudar") expected.Add("aldeanos_despedida");
            expected.Add("puente");
            if (!granero) expected.Add("revelacion");
            expected.AddRange(new[] { "union_tanque", "teniente", "teniente_cae", "cierre" });
            var ids = scenes.ConvertAll(s => s.Substring(0, s.IndexOf('@')));
            Check(string.Join(",", ids) == string.Join(",", expected), "las escenas suenan en el orden del guion");
            report.AppendLine("Escenas: " + string.Join(" → ", scenes));
            report.AppendLine($"Tiempo de la prueba: {Time.realtimeSinceStartup - started:0} s");
            Finish(null);
        }

        // ---------------------------------------------------------------- Ayudas

        // Los brutos trancados: detrás de la puerta del patio (x > 12, al sur del río). Los del rescate y del teniente no.
        private static bool IsBrute(EnemySoldier e) =>
            e.GetComponent<BruteAttack>() != null && e.transform.position.x > GateX - 0.5f && e.transform.position.z < 16f;

        private (int count, float minX) Brutes()
        {
            int n = 0;
            float minX = float.MaxValue;
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead || !e.isActiveAndEnabled || e.GetComponent<BruteAttack>() == null) continue;
                n++;
                minX = Mathf.Min(minX, e.transform.position.x);
            }

            return (n, n > 0 ? minX : 0f);
        }

        private int VillagerAt(Vector3 p)
        {
            int n = 0;
            foreach (VillagerPlaceholder v in FindObjectsByType<VillagerPlaceholder>(FindObjectsSortMode.None))
            {
                Vector3 d = v.transform.position - p;
                d.y = 0f;
                if (d.magnitude < 1.5f) n++;
            }

            return n;
        }

        private int VillagersAtGate()
        {
            int n = 0;
            for (int i = 1; i <= 4; i++)
            {
                GameObject spot = GameObject.Find($"Aldeanos_Puerta_{i}");
                if (spot != null && VillagerAt(spot.transform.position) > 0) n++;
            }

            return n;
        }

        private string DescribeGateVillagers()
        {
            var field = typeof(Nivel1Director).GetField("aldeanos", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var list = field?.GetValue(director) as VillagerPlaceholder[];
            if (list == null) return "sin lista";
            var parts = new List<string>();
            for (int i = 0; i < Mathf.Min(4, list.Length); i++)
            {
                VillagerPlaceholder v = list[i];
                if (v == null) { parts.Add("null"); continue; }
                var agent = v.GetComponent<NavMeshAgent>();
                string nav = agent == null ? "sin agente" : !agent.enabled ? "agente apagado" :
                    $"en NavMesh {agent.isOnNavMesh}, destino {agent.destination:F0}, quedan {(agent.isOnNavMesh ? agent.remainingDistance : -1f):0.0} m, path {agent.pathStatus}";
                parts.Add($"{v.name} en {v.transform.position:F1} ({nav})");
            }

            return string.Join(" | ", parts);
        }

        private static Barricade FindBarricade(string name)
        {
            foreach (Barricade b in FindObjectsByType<Barricade>(FindObjectsSortMode.None))
                if (b.name == name) return b;
            return null;
        }

        private IEnumerator GoTo(string trigger)
        {
            GameObject t = GameObject.Find(trigger);
            Check(t != null, $"existe {trigger}");
            if (t != null) yield return GoTo(t.transform.position);
        }

        // Lleva al caballero (y a los compañeros que lo siguen) a un punto del NavMesh.
        private IEnumerator GoTo(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 6f, NavMesh.AllAreas)) point = hit.position;
            var controller = knight.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            knight.transform.position = point;
            if (controller != null) controller.enabled = true;
            yield return null;
            foreach (CompanionBrain brain in CompanionBrain.All)
                if (brain != null && !brain.IsDown && !brain.Paused) brain.TeleportToLeader();
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private IEnumerator Fight(Func<bool> done, Func<EnemySoldier, bool> spare, float firstKill = KillEvery)
        {
            float end = Time.realtimeSinceStartup + 240f, nextKill = Time.time + firstKill;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                if (Time.time >= nextKill)
                {
                    foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
                    {
                        if (e.IsDead || (spare != null && spare(e))) continue;
                        e.Health.SetMaxHealth(1f, true);
                        e.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, e.transform.position, Vector3.zero));
                    }

                    nextKill = Time.time + KillEvery;
                }

                yield return null;
            }
        }

        private IEnumerator WaitScene(string id, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!Played(id) && Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator WaitDialogues()
        {
            float end = Time.realtimeSinceStartup + 60f;
            while (DialogueRunner.IsPlaying && Time.realtimeSinceStartup < end) yield return null;
            yield return null;
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "OK    " : "FALLA ") + what);
            if (!ok) failures++;
        }

        private bool finished;

        private void Finish(string timeout)
        {
            if (finished) return;
            finished = true;
            if (timeout != null) report.AppendLine("FALLA " + timeout + " · escenas: " + string.Join(" → ", scenes));
            report.AppendLine($"Errores en la consola: {errorCount}");
            if (errors.Length > 0) report.Append(errors);
            bool ok = timeout == null && failures == 0 && errorCount == 0;
            report.AppendLine(ok ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS, {errorCount} ERRORES");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
#endif
