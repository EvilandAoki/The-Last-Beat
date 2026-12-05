#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Simulación de la pelea contra Varkas para el balance (tarea 67): el grupo completo (caballero, Lira, Brasa y Gromm) contra Varkas solo, repetida
    /// varias veces con tres comportamientos del jugador, y los resultados en Logs/fase2_balance.md:
    ///  · pasivo: el caballero no hace nada (mide cuánto hace la IA sola: «la IA aliada ayuda sin jugar sola»);
    ///  · ataca: el caballero va hacia Varkas y le pega sin mirar sus avisos;
    ///  · esquiva: igual, pero sale del área de cada aviso de Varkas (Barrido: se aleja; Lanzada: se aparta de lado), como lo haría quien aprende sus avisos.
    /// Pierde el grupo si cae el caballero o Lira (la regla de #42); si pasan 90 s sin ganar nadie, cuenta como tiempo agotado.
    /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunBalance (con pantalla). BAL_RUNS = repeticiones por modo (4 por defecto).
    /// Solo existe en el editor. Es un modelo simple: sirve para comparar y para encontrar extremos, no sustituye las pruebas con personas.
    /// </summary>
    public class BalanceProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/fase2_balance.md";
        private enum Mode { Pasivo, Ataca, Esquiva }

        private sealed class Result
        {
            public Mode mode;
            public string outcome;       // victoria, derrota, tiempo agotado
            public float seconds;
            public int phase;
            public float varkasHpLeft;   // fracción
            public float knightHp, bardHp, brasaHp, grommHp; // fracción al final
            public bool knightDown, bardDown, brasaDown, grommDown;
            public int attacks;
        }

        private readonly List<Result> results = new List<Result>();
        private Keyboard keyboard;
        private PlayerController knight;
        private BardCompanion bard;
        private BrasaCompanion brasa;
        private GrommCompanion gromm;
        private Health knightHealth;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1f);
            int runs = int.TryParse(System.Environment.GetEnvironmentVariable("BAL_RUNS"), out int n) ? Mathf.Clamp(n, 1, 20) : 4;

            knight = FindFirstObjectByType<PlayerController>();
            bard = FindFirstObjectByType<BardCompanion>();
            brasa = FindFirstObjectByType<BrasaCompanion>();
            gromm = FindFirstObjectByType<GrommCompanion>();
            knightHealth = knight.GetComponent<Health>();
            gromm.enabled = true;
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = true;

            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 2f; // las peleas van al doble de velocidad para que la simulación no dure una hora

            foreach (Mode mode in new[] { Mode.Pasivo, Mode.Ataca, Mode.Esquiva })
                for (int i = 0; i < runs; i++)
                    yield return Fight(mode);

            Time.timeScale = 1f;
            Write(runs);
            EditorApplication.Exit(0);
        }

        private IEnumerator Fight(Mode mode)
        {
            // Reinicio del grupo en el centro de la arena.
            KillEverything();
            yield return new WaitForSeconds(1.2f);
            Vector3 center = new Vector3(0f, 0f, 0f);
            knight.Respawn(center, Quaternion.identity);
            bard.Revive(center + new Vector3(-2f, 0f, -3f));
            brasa.Brain.Revive(center + new Vector3(3f, 0f, -4f));
            gromm.Revive(center + new Vector3(-3f, 0f, -3f));
            foreach (var caster in FindObjectsByType<CompanionAbilityCaster>(FindObjectsSortMode.None)) caster.ResetCooldowns();
            yield return new WaitForSeconds(2f);

            // Varkas aparece a 12 m.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");
            Vector3 at = knight.transform.position + new Vector3(0f, 0f, 12f);
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, Quaternion.identity);
            Varkas varkas = go.GetComponent<Varkas>();
            ApplyVariant(varkas);
            int attacks = 0;
            varkas.AttackStarted += _ => attacks++;

            float start = Time.time;
            float lastGiro = -99f;
            string outcome = "tiempo agotado";
            while (Time.time - start < 90f)
            {
                if (varkas.Health.IsDead) { outcome = "victoria"; break; }
                if (knightHealth.IsDead || bard.IsDead) { outcome = "derrota"; break; }
                Press(mode, varkas, ref lastGiro);
                yield return new WaitForSeconds(0.1f);
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            results.Add(new Result
            {
                mode = mode, outcome = outcome, seconds = Time.time - start, phase = varkas.Phase, attacks = attacks,
                varkasHpLeft = varkas.Normalized, knightHp = knightHealth.Normalized, bardHp = bard.Health.Normalized,
                brasaHp = brasa.Health.Normalized, grommHp = gromm.Health.Normalized,
                knightDown = knightHealth.IsDead, bardDown = bard.IsDead, brasaDown = brasa.IsDown, grommDown = gromm.Brain.IsDown,
            });
        }

        // BAL_VARIANT="hp=1000,intervalo=2,lanzada=18,salto=22,barrido=16,lira=110" cambia los valores de la pelea sin tocar los assets, para comparar combinaciones.
        // Claves: hp (vida de Varkas), intervalo, barrido, lanzada, salto (daños de Varkas) y lira (vida máxima de Lira).
        private static readonly Dictionary<string, string> FieldOf = new Dictionary<string, string>
        {
            { "intervalo", "attackInterval" }, { "barrido", "sweepDamage" }, { "lanzada", "lanceDamage" }, { "salto", "leapDamage" },
        };

        private string variantText = string.Empty;

        private void ApplyVariant(Varkas varkas)
        {
            variantText = System.Environment.GetEnvironmentVariable("BAL_VARIANT") ?? string.Empty;
            foreach (string pair in variantText.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = pair.Split('=');
                if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value)) continue;
                if (kv[0] == "hp") varkas.Health.SetMaxHealth(value, true);
                else if (kv[0] == "lira") bard.Health.SetMaxHealth(value, true);
                else if (FieldOf.TryGetValue(kv[0], out string field))
                    typeof(Varkas).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(varkas, value);
            }
        }

        // El caballero según el modo: se acerca, pega y (en esquiva) sale del área de cada aviso.
        private void Press(Mode mode, Varkas varkas, ref float lastGiro)
        {
            var keys = new List<Key>(4);
            if (mode != Mode.Pasivo && !knightHealth.IsDead)
            {
                Vector3 to = varkas.transform.position - knight.transform.position;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 dir = dist > 0.01f ? to / dist : Vector3.forward;

                Vector3 move = Vector3.zero;
                bool attack = false;
                if (mode == Mode.Esquiva && varkas.IsAttacking && !varkas.IsStuck)
                {
                    switch (varkas.CurrentAttack)
                    {
                        case VarkasAttack.Sweep:
                            if (dist < 5.6f) move = -dir; // sale de la media luna
                            break;
                        case VarkasAttack.Lance:
                            move = Vector3.Cross(dir, Vector3.up); // se aparta de la línea
                            break;
                        case VarkasAttack.Silence:
                        case VarkasAttack.Leap:
                            if (dist > 2.4f) move = dir;
                            else attack = true;
                            break;
                    }
                }
                else if (dist > 2.1f) move = dir;
                else attack = true;

                if (move.z > 0.3f) keys.Add(Key.W);
                if (move.z < -0.3f) keys.Add(Key.S);
                if (move.x > 0.3f) keys.Add(Key.D);
                if (move.x < -0.3f) keys.Add(Key.A);
                if (attack)
                {
                    keys.Add(Key.J);
                    if (Time.time - lastGiro > 9f && dist < 3f) { keys.Add(Key.E); lastGiro = Time.time; }
                }
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        private static void KillEverything()
        {
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                e.Health.SetMaxHealth(1f, true);
                e.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, e.transform.position, Vector3.zero));
            }
        }

        private void Write(int runs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Balance de la pelea contra Varkas (simulación)");
            sb.AppendLine();
            sb.AppendLine($"Variante: {(string.IsNullOrEmpty(variantText) ? "valores actuales" : variantText)}");
            sb.AppendLine();
            sb.AppendLine($"Generada el {System.DateTime.Now:yyyy-MM-dd HH:mm}. {runs} peleas por modo, a doble velocidad, Varkas solo contra Aldren (200), Lira, Brasa (90) y Gromm (400). " +
                          "Pierde el grupo si cae el caballero o Lira; 90 s sin ganar nadie es «tiempo agotado».");
            sb.AppendLine();
            sb.AppendLine("| Modo | Victorias | Derrotas | Tiempo agotado | Duración media (s) | Llega a fase 2 | Vida que le queda a Varkas (media) | Caballero cae | Lira cae | Brasa cae | Gromm cae | Ataques de Varkas |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Mode mode in new[] { Mode.Pasivo, Mode.Ataca, Mode.Esquiva })
            {
                var r = results.Where(x => x.mode == mode).ToList();
                if (r.Count == 0) continue;
                int wins = r.Count(x => x.outcome == "victoria"), losses = r.Count(x => x.outcome == "derrota"), timeouts = r.Count(x => x.outcome == "tiempo agotado");
                sb.AppendLine($"| {mode} | {wins}/{r.Count} | {losses} | {timeouts} | {r.Average(x => x.seconds):0} | {r.Count(x => x.phase >= 2)}/{r.Count} | {r.Average(x => x.varkasHpLeft) * 100:0} % | " +
                              $"{r.Count(x => x.knightDown)} | {r.Count(x => x.bardDown)} | {r.Count(x => x.brasaDown)} | {r.Count(x => x.grommDown)} | {r.Average(x => x.attacks):0.0} |");
            }

            sb.AppendLine();
            sb.AppendLine("## Peleas una por una");
            sb.AppendLine("| Modo | Resultado | Duración (s) | Fase | Vida de Varkas | Aldren | Lira | Brasa | Gromm |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (Result x in results)
                sb.AppendLine($"| {x.mode} | {x.outcome} | {x.seconds:0} | {x.phase} | {x.varkasHpLeft * 100:0} % | {(x.knightDown ? "cae" : $"{x.knightHp * 100:0} %")} | {(x.bardDown ? "cae" : $"{x.bardHp * 100:0} %")} | {(x.brasaDown ? "cae" : $"{x.brasaHp * 100:0} %")} | {(x.grommDown ? "cae" : $"{x.grommHp * 100:0} %")} |");
            System.IO.File.WriteAllText(ReportPath, sb.ToString());
        }
    }
}
#endif
