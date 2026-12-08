#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies;
using TheLastBeat.Player;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Medición de rendimiento de la fase 2 (tarea 66), para correr en Play sobre Test_Fase2: la horda más grande (30 soldados, brutos y
    /// Varkas) contra los cuatro héroes. Mide tiempo de frame, asignaciones de memoria por frame (GC), draw calls, triángulos y partículas
    /// con ProfilerRecorder, y escribe Logs/fase2_perf.txt. Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunPerf
    /// (variables PERF_SIN_HUD=1 y PERF_SIN_IA=1 apagan el HUD o la IA para encontrar qué asigna memoria). Solo existe en el editor.
    /// PERF_NUEVOS=1 añade al escenario lo que entró después: 3 arqueros (el máximo vivo a la vez, #58), con mucha vida para que
    /// disparen toda la medición, y las 8 aldeanas celebrando a la vista. Sin la variable, el escenario es el de siempre y se compara.
    /// Ojo: en una máquina sin GPU (render por software) el tiempo de frame no representa al PC de la demo; las asignaciones, los draw calls
    /// y los triángulos sí.
    /// </summary>
    public class PerfProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/fase2_perf.txt";

        private ProfilerRecorder gcRecorder, drawCalls, setPass, triangles, vertices;
        private readonly List<float> frameMs = new List<float>(4096);
        private readonly List<long> gcBytes = new List<long>(4096);
        private long maxDraw, maxSetPass, maxTris, maxVerts, sumDraw, sumTris;
        private int maxParticles, maxEnemies, samples;
        private bool newContent;
        private int arrowsAimed, arrowRains, maxVillagers;
        private readonly List<SkinnedMeshRenderer> villagers = new List<SkinnedMeshRenderer>();
        private bool measuring;

        private IEnumerator Start()
        {
            gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            vertices = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");

            yield return new WaitForSeconds(1f);
            bool noHud = System.Environment.GetEnvironmentVariable("PERF_SIN_HUD") == "1";
            bool noAi = System.Environment.GetEnvironmentVariable("PERF_SIN_IA") == "1";
            if (noHud) foreach (var h in FindObjectsByType<TheLastBeat.UI.GameHud>(FindObjectsSortMode.None)) h.gameObject.SetActive(false);
            if (noHud) foreach (var h in FindObjectsByType<TheLastBeat.UI.PartyHud>(FindObjectsSortMode.None)) h.gameObject.SetActive(false);

            // Los cuatro héroes en combate: Brasa y Gromm activos, la bardo con su IA y el caballero atacando con J.
            foreach (var g in FindObjectsByType<GrommCompanion>(FindObjectsSortMode.None)) g.enabled = true;
            if (noAi)
            {
                foreach (var a in FindObjectsByType<BrasaAI>(FindObjectsSortMode.None)) a.enabled = false;
                foreach (var a in FindObjectsByType<GrommAI>(FindObjectsSortMode.None)) a.enabled = false;
                foreach (var a in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) a.AutoCast = false;
            }

            // En batchmode no hay ventana de juego: la cámara renderiza a una textura de 1920x1080 para que el tiempo de frame y los
            // draw calls sean los de verdad.
            var rt = new RenderTexture(1920, 1080, 24);
            Camera.main.targetTexture = rt;

            // PERF_SIN=brasa|gromm|bard apaga solo la IA de ese héroe, para encontrar quién asigna memoria.
            string only = System.Environment.GetEnvironmentVariable("PERF_SIN");
            if (only == "brasa") foreach (var a in FindObjectsByType<BrasaAI>(FindObjectsSortMode.None)) a.enabled = false;
            if (only == "gromm") foreach (var a in FindObjectsByType<GrommAI>(FindObjectsSortMode.None)) a.enabled = false;
            if (only == "bard") foreach (var a in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) a.AutoCast = false;
            if (only == "cerebros") foreach (var b in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None)) b.enabled = false;

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();

            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Soldado.prefab");
            var brute = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Bruto.prefab");
            var lieutenant = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");

            // La horda más grande: 30 soldados y 3 brutos en anillo, y Varkas.
            Spawn(soldier, knight.transform.position, 30, 11f);
            Spawn(brute, knight.transform.position, 3, 13f);
            Spawn(lieutenant, knight.transform.position, 1, 9f);
            newContent = System.Environment.GetEnvironmentVariable("PERF_NUEVOS") == "1";
            if (newContent) SpawnNewContent(knight.transform.position);

            yield return new WaitForSeconds(2f); // calentamiento: el primer frame de cada sistema reserva memoria
            // PERF_RAW=1 graba una captura del Profiler (Logs/perf.raw) para analizar qué componente asigna memoria (Fase2TestSetup.AnalyzeProfile).
            bool raw = System.Environment.GetEnvironmentVariable("PERF_RAW") == "1";
            if (raw)
            {
                UnityEngine.Profiling.Profiler.logFile = "Logs/perf";
                UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                UnityEngine.Profiling.Profiler.enabled = true;
            }

            measuring = true;
            float end = Time.realtimeSinceStartup + 25f;
            float nextHit = 0f;
            float nextSnapshot = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end)
            {
                if (Time.realtimeSinceStartup >= nextSnapshot)
                {
                    nextSnapshot += 6f;
                    measuring = false;
                    Snapshot();
                    yield return null;
                    yield return null; // los frames del recuento no se miden
                    measuring = true;
                }

                if (Time.realtimeSinceStartup >= nextHit)
                {
                    nextHit = Time.realtimeSinceStartup + 0.45f;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                }

                yield return null;
            }

            measuring = false;
            if (raw)
            {
                UnityEngine.Profiling.Profiler.enabled = false;
                UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            }

            Camera.main.targetTexture = null;
            Write(noHud, noAi);
            EditorApplication.Exit(0);
        }

        private static void Spawn(GameObject prefab, Vector3 center, int count, float radius)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) continue;
                GameObject go = Instantiate(prefab, hit.position, Quaternion.identity);
                var s = go.GetComponent<EnemySoldier>();
                if (s != null) s.ResetForSpawn(hit.position, Quaternion.identity);
            }
        }

        private void SpawnNewContent(Vector3 center)
        {
            var archer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Arquero.prefab");
            for (int i = 0; i < 3; i++)
            {
                float angle = (i / 3f + 0.1f) * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 9f;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) continue;
                GameObject go = Instantiate(archer, hit.position, Quaternion.identity);
                var s = go.GetComponent<EnemySoldier>();
                s.ResetForSpawn(hit.position, Quaternion.identity);
                s.Health.SetMaxHealth(100000f, true);
                go.GetComponent<ArcherAttack>().ActionLanded += a =>
                {
                    if (a == ArcherAction.Aim) arrowsAimed++;
                    else if (a == ArcherAction.Rain) arrowRains++;
                };
            }

            // Las aldeanas no tienen colisión ni IA aquí: solo pesan al dibujarse y animarse, como en el final del nivel.
            var villager = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Modelos/Aldeano.prefab");
            for (int i = 0; i < 8; i++)
            {
                Vector3 at = center + new Vector3(-5.25f + 1.5f * i, 0f, 4.5f);
                GameObject go = Instantiate(villager, at, Quaternion.LookRotation(Vector3.back));
                villagers.AddRange(go.GetComponentsInChildren<SkinnedMeshRenderer>());
                var animator = go.GetComponentInChildren<Animator>();
                if (animator != null) animator.SetTrigger("Celebrate");
            }
        }

        private void Update()
        {
            if (!measuring) return;
            frameMs.Add(Time.unscaledDeltaTime * 1000f);
            gcBytes.Add(gcRecorder.Valid ? gcRecorder.LastValue : 0);
            if (drawCalls.Valid) { maxDraw = System.Math.Max(maxDraw, drawCalls.LastValue); sumDraw += drawCalls.LastValue; }
            if (setPass.Valid) maxSetPass = System.Math.Max(maxSetPass, setPass.LastValue);
            if (triangles.Valid) { maxTris = System.Math.Max(maxTris, triangles.LastValue); sumTris += triangles.LastValue; }
            if (vertices.Valid) maxVerts = System.Math.Max(maxVerts, vertices.LastValue);
            samples++;
        }

        // Cuenta partículas y enemigos fuera de la medición: FindObjectsByType reserva memoria y ensuciaría el GC que se mide.
        private void Snapshot()
        {
            int particles = 0;
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) particles += ps.particleCount;
            maxParticles = Mathf.Max(maxParticles, particles);
            int alive = 0;
            foreach (var e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None)) if (!e.IsDead) alive++;
            maxEnemies = Mathf.Max(maxEnemies, alive);
            int seen = 0;
            foreach (SkinnedMeshRenderer v in villagers) if (v != null && v.isVisible) seen++;
            maxVillagers = Mathf.Max(maxVillagers, seen);
        }

        private void Write(bool noHud, bool noAi)
        {
            var sorted = new List<float>(frameMs);
            sorted.Sort();
            float Pct(float p) => sorted.Count == 0 ? 0f : sorted[Mathf.Clamp((int)(sorted.Count * p), 0, sorted.Count - 1)];
            float sum = 0f;
            foreach (float f in frameMs) sum += f;
            int spikes = 0;
            foreach (float f in frameMs) if (f > 33.4f) spikes++;

            long gcTotal = 0, gcMax = 0;
            int gcFrames = 0;
            foreach (long b in gcBytes)
            {
                if (b <= 0) continue;
                gcFrames++;
                gcTotal += b;
                gcMax = System.Math.Max(gcMax, b);
            }

            var sb = new StringBuilder();
            sb.AppendLine($"MEDICIÓN DE RENDIMIENTO (fase 2) · {System.DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}) · variante: HUD {(noHud ? "apagado" : "encendido")}, IA {(noAi ? "apagada" : "encendida")}");
            sb.AppendLine($"Escenario: 30 soldados, 3 brutos y Varkas contra el caballero, Lira, Brasa y Gromm. {frameMs.Count} frames medidos; enemigos vivos como máximo: {maxEnemies}.");
            sb.AppendLine();
            sb.AppendLine($"Tiempo de frame: media {sum / Mathf.Max(1, frameMs.Count):0.0} ms · p95 {Pct(0.95f):0.0} ms · p99 {Pct(0.99f):0.0} ms · máximo {Pct(1f):0.0} ms · frames de más de 33 ms: {spikes}");
            sb.AppendLine($"Memoria (GC) por frame: frames que asignan {gcFrames} de {gcBytes.Count} · total {gcTotal / 1024f:0.0} KB · máximo en un frame {gcMax / 1024f:0.0} KB · media en los que asignan {(gcFrames > 0 ? gcTotal / (float)gcFrames : 0f):0} B");
            var top = new List<KeyValuePair<long, int>>();
            for (int i = 0; i < gcBytes.Count; i++) top.Add(new KeyValuePair<long, int>(gcBytes[i], i));
            top.Sort((x, y) => y.Key.CompareTo(x.Key));
            sb.Append("Los 6 frames que más asignan (KB @ frame, ms de ese frame): ");
            for (int i = 0; i < Mathf.Min(6, top.Count); i++) sb.Append($"{top[i].Key / 1024f:0.0} KB @ {top[i].Value} ({frameMs[top[i].Value]:0.0} ms); ");
            sb.AppendLine();
            int over1k = 0, over10k = 0;
            foreach (long b in gcBytes) { if (b > 1024) over1k++; if (b > 10240) over10k++; }
            sb.AppendLine($"Frames con más de 1 KB: {over1k} · con más de 10 KB: {over10k}");
            sb.AppendLine($"Draw calls: media {(samples > 0 ? sumDraw / (float)samples : 0f):0} · máximo {maxDraw} · SetPass máximo {maxSetPass}");
            sb.AppendLine($"Triángulos: media {(samples > 0 ? sumTris / (float)samples : 0f):0} · máximo {maxTris} · vértices máximo {maxVerts}");
            sb.AppendLine($"Partículas vivas: máximo {maxParticles}");
            if (newContent)
                sb.AppendLine($"Con lo nuevo (PERF_NUEVOS=1): flechas apuntadas disparadas {arrowsAimed}, lluvias {arrowRains}, mallas de aldeana a la vista como máximo {maxVillagers} de {villagers.Count}.");
            System.IO.File.WriteAllText(ReportPath, sb.ToString());
        }
    }
}
#endif
