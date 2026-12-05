#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Player;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Cuánta memoria asigna cada habilidad la primera y la segunda vez que se usa (tarea 66): lanza una a una las de Brasa, las de Gromm y los ataques de Varkas,
    /// sin enemigos ni IA de por medio, y mide los bytes asignados en los 1,5 s siguientes (ProfilerRecorder «GC Allocated In Frame»). La diferencia entre la
    /// primera y la segunda vez es lo que se «calienta» (pools, mallas y materiales que se crean al primer uso). Resultado en Logs/fase2_allocs.md.
    /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunAllocs (con pantalla). Solo existe en el editor.
    /// </summary>
    public class AllocProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/fase2_allocs.md";
        private ProfilerRecorder gc;
        private readonly StringBuilder report = new StringBuilder();
        private bool measuring;
        private long sum, max;

        private IEnumerator Start()
        {
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return new WaitForSeconds(3f);

            foreach (var a in FindObjectsByType<BrasaAI>(FindObjectsSortMode.None)) a.enabled = false;
            foreach (var a in FindObjectsByType<GrommAI>(FindObjectsSortMode.None)) a.enabled = false;
            foreach (var a in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) a.AutoCast = false;
            foreach (var g in FindObjectsByType<GrommCompanion>(FindObjectsSortMode.None)) g.enabled = true;

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BrasaCompanion brasa = FindFirstObjectByType<BrasaCompanion>();
            GrommCompanion gromm = FindFirstObjectByType<GrommCompanion>();
            var brasaCaster = brasa.GetComponent<CompanionAbilityCaster>();
            var grommCaster = gromm.GetComponent<CompanionAbilityCaster>();

            report.AppendLine("# Memoria que asigna cada habilidad (fase 2)");
            report.AppendLine();
            report.AppendLine($"Generada el {System.DateTime.Now:yyyy-MM-dd HH:mm}. Bytes asignados en los 1,5 s siguientes a cada uso (suma y frame más alto). Sin enemigos ni IA; GPU: {SystemInfo.graphicsDeviceName}.");
            report.AppendLine();
            report.AppendLine("| Habilidad | 1.ª vez: suma | 1.ª vez: frame máx. | 2.ª vez: suma | 2.ª vez: frame máx. | 3.ª vez: suma |");
            report.AppendLine("|---|---|---|---|---|---|");

            // Reposo: lo que asigna el juego sin hacer nada (la línea base).
            yield return Measure("(reposo, sin hacer nada)", () => { }, 3);

            Vector3 ahead = knight.transform.position + new Vector3(0f, 0f, 7f);
            yield return Measure("Brasa · Chispa", () => { brasaCaster.ResetCooldowns(); brasaCaster.TryUse(0, ahead + Vector3.up); }, 3);
            yield return Measure("Brasa · Bola de fuego", () => { brasaCaster.ResetCooldowns(); brasaCaster.TryUse(1, ahead); }, 3, 3.5f);
            yield return Measure("Brasa · Cortina de fuego", () => { brasaCaster.ResetCooldowns(); brasaCaster.TryUse(2, ahead); }, 3, 3f);
            yield return Measure("Gromm · Temblor", () => { grommCaster.ResetCooldowns(); grommCaster.TryUse(0, gromm.transform.position); }, 3);
            yield return Measure("Gromm · Muro de roca", () => { grommCaster.ResetCooldowns(); grommCaster.TryUse(1, gromm.transform.position + new Vector3(0f, 0f, 4f)); }, 3, 3.5f);

            // Varkas: cada ataque forzado, sin que elija solo.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");
            Vector3 at = knight.transform.position + new Vector3(8f, 0f, 4f);
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, Quaternion.identity);
            Varkas varkas = go.GetComponent<Varkas>();
            varkas.AutoAttack = false;
            yield return new WaitForSeconds(1f);
            foreach (VarkasAttack attack in new[] { VarkasAttack.Sweep, VarkasAttack.Lance, VarkasAttack.Silence, VarkasAttack.Leap })
            {
                VarkasAttack captured = attack;
                yield return Measure("Varkas · " + captured, () => varkas.DebugForceAttack(captured, knight.GetComponent<TheLastBeat.Combat.Health>()), 3, 4f);
                varkas.transform.position = at;
                var agent = varkas.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent.enabled && agent.isOnNavMesh) agent.Warp(at);
            }

            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (!measuring || !gc.Valid) return;
            long v = gc.LastValue;
            sum += v;
            if (v > max) max = v;
        }

        // Ejecuta la acción 'times' veces (con una pausa entre una y otra) y anota lo que se asignó en la ventana de cada una.
        private IEnumerator Measure(string name, System.Action action, int times, float window = 1.5f)
        {
            var sums = new List<long>();
            var maxes = new List<long>();
            for (int i = 0; i < times; i++)
            {
                sum = 0;
                max = 0;
                action();
                measuring = true;
                yield return new WaitForSeconds(window);
                measuring = false;
                sums.Add(sum);
                maxes.Add(max);
                yield return new WaitForSeconds(0.7f);
            }

            string Kb(long b) => $"{b / 1024f:0.0} KB";
            report.AppendLine($"| {name} | {Kb(sums[0])} | {Kb(maxes[0])} | {(sums.Count > 1 ? Kb(sums[1]) : "-")} | {(maxes.Count > 1 ? Kb(maxes[1]) : "-")} | {(sums.Count > 2 ? Kb(sums[2]) : "-")} |");
        }
    }
}
#endif
