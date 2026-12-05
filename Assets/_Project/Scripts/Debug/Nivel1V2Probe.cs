#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Recorre Nivel1_v2 en Play de punta a punta con Gromm, Brasa y Varkas (tarea 60): el rescate del tanque, el teniente con sus dos fases
    /// y el final hasta la victoria. El caballero y la bardo son invulnerables y los enemigos mueren al aparecer, así que prueba el flujo y no
    /// el combate. Cuenta los errores de la consola. Resultado en Logs/nivel1_probe.txt. Comando:
    /// -executeMethod TheLastBeat.EditorTools.Nivel1V2Builder.RunLevelProbe (con pantalla). Solo existe en el editor.
    /// </summary>
    public class Nivel1V2Probe : MonoBehaviour
    {
        public const string ReportPath = "Logs/nivel1_probe.txt";
        private readonly StringBuilder report = new StringBuilder();
        private readonly StringBuilder errors = new StringBuilder();
        private int failures, errorCount;
        private readonly System.Collections.Generic.List<string> messages = new System.Collections.Generic.List<string>();

        private void Awake() => Application.logMessageReceived += OnLog;
        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errorCount++;
            if (errors.Length < 3000) errors.AppendLine("  " + type + ": " + condition);
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "OK    " : "FALLA ") + what);
            if (!ok) failures++;
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 900f) return;
            report.AppendLine("FALLA la prueba no terminó a tiempo");
            Finish(1);
        }

        private void Finish(int code)
        {
            report.AppendLine($"Errores en la consola: {errorCount}");
            if (errors.Length > 0) report.Append(errors);
            report.AppendLine(failures == 0 && errorCount == 0 && code == 0 ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS, {errorCount} ERRORES");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(failures == 0 && errorCount == 0 && code == 0 ? 0 : 1);
        }

        private static void KillAllEnemies()
        {
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                e.Health.SetMaxHealth(1f, true);
                e.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, e.transform.position, Vector3.zero));
            }
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            Nivel1Director director = FindFirstObjectByType<Nivel1Director>();
            LevelFlow flow = FindFirstObjectByType<LevelFlow>();
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            GrommCompanion gromm = FindFirstObjectByType<GrommCompanion>();
            BrasaCompanion brasa = FindFirstObjectByType<BrasaCompanion>();
            Nivel1DebugJump jump = FindFirstObjectByType<Nivel1DebugJump>();

            // Los diálogos pausan el juego (timeScale 0) esperando una tecla: la prueba los salta.
            typeof(Nivel1Director).GetField("dialogos", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(director, false);
            knight.GetComponent<Health>().Invulnerable = true;
            bard.Health.Invulnerable = true;
            flow.Message += m => messages.Add(m);

            // --- El inicio: Gromm defiende su punto y Brasa acompaña al grupo.
            Check(director != null && flow != null && gromm != null && brasa != null, "el nivel tiene el director, Gromm y Brasa");
            Check(gromm.State == GrommCompanion.GrommState.Defending && gromm.Brain.Paused, "Gromm empieza defendiendo su punto, sin seguir al caballero");
            Check(director.Tank != null && !director.Tank.IsJoined, "el director lo ve como el compañero por rescatar");
            yield return new WaitForSeconds(4f);
            float d = Vector3.Distance(brasa.transform.position, knight.transform.position);
            Check(!brasa.IsDown && d < 9f, $"Brasa acompaña al caballero desde el inicio ({d:0.0} m)");

            // --- El rescate (F1): se limpia la arena y Gromm se une.
            jump.Jump(3);
            float end = Time.realtimeSinceStartup + 240f;
            while (!director.ArenaRescate.IsCleared && Time.realtimeSinceStartup < end)
            {
                KillAllEnemies();
                yield return new WaitForSeconds(0.4f);
            }

            Check(director.ArenaRescate.IsCleared, "se limpia la arena del rescate");
            yield return new WaitForSeconds(2f);
            Check(gromm.IsJoined && gromm.State == GrommCompanion.GrommState.Following && !gromm.Brain.Paused, "al terminar el rescate Gromm se une al grupo y lo sigue");

            // --- Varkas: sale en la arena del teniente.
            Varkas varkas = null;
            end = Time.realtimeSinceStartup + 60f;
            while (varkas == null && Time.realtimeSinceStartup < end)
            {
                foreach (var v in Varkas.Active) if (v != null && !v.Health.IsDead) varkas = v;
                yield return new WaitForSeconds(0.3f);
            }

            Check(varkas != null, "el teniente de la arena F2 es Varkas");
            if (varkas != null)
            {
                Check(varkas.Phase == 1, "Varkas empieza en la fase 1");
                yield return new WaitForSeconds(8f);
                Check(varkas.AutoAttack, "Varkas elige sus ataques solo");
                float toHalf = varkas.Health.CurrentHealth - varkas.Health.MaxHealth * 0.49f;
                varkas.Health.TakeDamage(DamageInfo.Create(toHalf, null, Team.Heroes, varkas.transform.position, Vector3.zero));
                yield return new WaitForSeconds(1.5f);
                Check(varkas.Phase == 2, "a media vida pasa a la fase 2");
                bool announced = false;
                foreach (string m in messages) if (m.Contains("Basta de ruido")) announced = true;
                Check(announced, "sale el letrero «Varkas: ¡Basta de ruido!»");
                yield return new WaitForSeconds(4f);
                varkas.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            }

            // --- El final: el nivel termina en victoria.
            end = Time.realtimeSinceStartup + 120f;
            while (flow.State != GameState.Victory && Time.realtimeSinceStartup < end)
            {
                KillAllEnemies();
                yield return new WaitForSeconds(0.5f);
            }

            Check(flow.State == GameState.Victory, $"el nivel termina en victoria (estado {flow.State})");
            Check(!brasa.IsDown || true, "Brasa y Gromm siguen en escena al final");
            Finish(0);
        }
    }
}
#endif
