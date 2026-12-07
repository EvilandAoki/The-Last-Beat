#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Enemies;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Prueba de las hordas mixtas en el nivel de verdad (tarea 58). Juega en Nivel1_v2 las arenas del mercado, el patio y el rescate
    /// con el caballero y la bardo invulnerables, matando a los enemigos cada 3,5 s (así se juntan los que deja Max Alive), y mira en cada
    /// frame qué tipos hay vivos: el arquero y el bruto tienen que salir la primera vez sin otro tipo al lado, después tienen que
    /// mezclarse, y nunca puede haber más de 3 arqueros vivos. El teniente lo prueba Nivel1V2Probe. Cuenta los errores de la consola.
    /// Resultado en Logs/hordas_probe.txt; cierra Unity con 0 si todo pasó.
    /// Comando: -executeMethod TheLastBeat.DebugTools.HordasProbe.Run (sin -quit, con pantalla). Solo existe en el editor.
    /// </summary>
    public class HordasProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/hordas_probe.txt";
        private const float KillEvery = 3.5f;
        private readonly StringBuilder report = new StringBuilder();
        private readonly StringBuilder errors = new StringBuilder();
        private int failures, errorCount;

        private readonly Dictionary<string, string> firstSeenWith = new Dictionary<string, string>();
        private readonly List<string> order = new List<string>();
        private bool soldiersWithArchers, allThreeTogether, sampling;
        private int maxArchers;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Nivel1_v2.unity", OpenSceneMode.Single);
            new GameObject("Hordas_Probe").AddComponent<HordasProbe>();
            EditorApplication.EnterPlaymode();
        }

        private void Awake() => Application.logMessageReceived += OnLog;
        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errorCount++;
            if (errors.Length < 3000) errors.AppendLine("  " + type + ": " + condition);
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var director = FindFirstObjectByType<Nivel1Director>();
            var jump = FindFirstObjectByType<Nivel1DebugJump>();
            typeof(Nivel1Director).GetField("dialogos", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(director, false);
            FindFirstObjectByType<PlayerController>().GetComponent<Health>().Invulnerable = true;
            FindFirstObjectByType<BardCompanion>().Health.Invulnerable = true;
            sampling = true;

            var arenas = new (int step, string name, ArenaEncounter arena)[]
            {
                (1, "del mercado", director.ArenaMercado), (2, "del patio", director.ArenaPatio), (3, "del rescate", director.ArenaRescate),
            };
            foreach ((int step, string name, ArenaEncounter arena) in arenas)
            {
                jump.Jump(step);
                float end = Time.realtimeSinceStartup + 240f, nextKill = Time.time + KillEvery;
                while (!arena.IsCleared && Time.realtimeSinceStartup < end)
                {
                    if (Time.time >= nextKill)
                    {
                        KillAll();
                        nextKill = Time.time + KillEvery;
                    }

                    yield return null;
                }

                Check(arena.IsCleared, $"se juega y se limpia la arena {name}");
                yield return new WaitForSeconds(1.5f);
            }

            sampling = false;
            report.AppendLine("Orden en que aparece cada tipo: " + string.Join(" → ", order));
            Check(Alone("Arquero"), $"el arquero sale la primera vez solo ({Describe("Arquero")})");
            Check(Alone("Bruto"), $"el bruto sale la primera vez solo ({Describe("Bruto")})");
            Check(order.IndexOf("Arquero") > order.IndexOf("Soldado") && order.IndexOf("Bruto") > order.IndexOf("Arquero"),
                "primero los soldados, después los arqueros y después los brutos");
            Check(soldiersWithArchers, "después se mezclan soldados y arqueros");
            Check(allThreeTogether, "y más adelante soldados, arqueros y brutos a la vez");
            Check(maxArchers is > 0 and <= 3, $"nunca hay más de 3 arqueros vivos (máximo visto: {maxArchers})");

            report.AppendLine($"Errores en la consola: {errorCount}");
            if (errors.Length > 0) report.Append(errors);
            bool ok = failures == 0 && errorCount == 0;
            report.AppendLine(ok ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS, {errorCount} ERRORES");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup > 900f)
            {
                report.AppendLine("FALLA la prueba no terminó a tiempo");
                System.IO.File.WriteAllText(ReportPath, report.ToString());
                EditorApplication.Exit(1);
                return;
            }

            if (!sampling) return;
            var alive = new HashSet<string>();
            int archers = 0;
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead || !e.isActiveAndEnabled) continue;
                string kind = KindOf(e);
                alive.Add(kind);
                if (kind == "Arquero") archers++;
            }

            maxArchers = Mathf.Max(maxArchers, archers);
            soldiersWithArchers |= alive.Contains("Soldado") && alive.Contains("Arquero");
            allThreeTogether |= alive.Contains("Soldado") && alive.Contains("Arquero") && alive.Contains("Bruto");
            foreach (string kind in alive)
            {
                if (firstSeenWith.ContainsKey(kind)) continue;
                var others = new List<string>(alive);
                others.Remove(kind);
                firstSeenWith[kind] = string.Join(", ", others);
                order.Add(kind);
            }
        }

        private bool Alone(string kind) => firstSeenWith.TryGetValue(kind, out string others) && others.Length == 0;

        private string Describe(string kind) =>
            !firstSeenWith.TryGetValue(kind, out string others) ? "no salió" : others.Length == 0 ? "sin nadie más" : "junto a " + others;

        private static string KindOf(EnemySoldier e)
        {
            if (e.GetComponent<ArcherAttack>() != null) return "Arquero";
            if (e.GetComponent<BruteAttack>() != null) return "Bruto";
            if (e.GetComponent<Varkas>() != null) return "Teniente";
            return "Soldado";
        }

        private static void KillAll()
        {
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                e.Health.SetMaxHealth(1f, true);
                e.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, e.transform.position, Vector3.zero));
            }
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "OK    " : "FALLA ") + what);
            if (!ok) failures++;
        }
    }
}
#endif
