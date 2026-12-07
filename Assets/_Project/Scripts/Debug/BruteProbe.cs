#if UNITY_EDITOR
using System.Collections;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Prueba automática del demonio bruto (tarea 56) en Play, sobre Test_Fase2. Escribe Logs/bruto_probe.txt y cierra Unity con
    /// código 0 si todo pasó. Comando: -executeMethod TheLastBeat.DebugTools.BruteProbe.Run (sin -quit). Solo existe en el editor.
    /// </summary>
    public class BruteProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/bruto_probe.txt";
        private const string ScenePath = "Assets/_Project/Scenes/Test_Fase2.unity";
        private readonly StringBuilder report = new StringBuilder();
        private int failures;
        private PlayerController knight;
        private Health k;
        private BardCompanion bard;
        private SongBuff song;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("Bruto_Probe").AddComponent<BruteProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None))
                if (brain.GetComponent<BardCompanion>() == null) brain.gameObject.SetActive(false);
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false;
            knight = FindFirstObjectByType<PlayerController>();
            k = knight.GetComponent<Health>();
            bard = FindFirstObjectByType<BardCompanion>();
            song = bard.GetComponent<SongBuff>();
            bard.AddMoveLock();

            yield return Tests();
            report.AppendLine(failures == 0 ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 240f) return;
            report.AppendLine("FALLA la prueba no terminó a tiempo (¿una excepción? mira la consola)");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(1);
        }

        private IEnumerator Tests()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Bruto.prefab");
            Check(prefab != null && prefab.GetComponent<BruteAttack>() != null, "Bruto.prefab lleva BruteAttack");
            if (prefab == null) yield break;
            Check(prefab.GetComponent<Health>().MaxHealth >= 179f, $"tiene {prefab.GetComponent<Health>().MaxHealth:0} de vida");

            Vector3 kp = knight.transform.position;
            BruteAttack brute = Spawn(prefab, kp + new Vector3(2f, 0f, 0f));
            brute.AutoAttack = false;
            var soldier = brute.GetComponent<EnemySoldier>();
            yield return null;
            Check(soldier.SuppressOwnAttacks, "el soldado no prepara sus propios golpes");

            // --- Mazazo: aviso de 1,2 s, daño, y luego se queda recuperándose.
            song.Interrupt(); // con la canción el caballero esquiva parte de los golpes
            Heal();
            float hp = k.CurrentHealth;
            brute.DebugForce(BruteAction.Smash, k);
            yield return new WaitForSeconds(0.5f);
            Check(brute.Current == BruteAction.Smash && (Telegraph.ActiveCount >= 1 || GroundWarnings.Any()), "el Mazazo marca un círculo delante de él (el de Kevin, o el genérico sin modelo)");
            Check(Mathf.Approximately(k.CurrentHealth, hp), "durante el aviso todavía no hay daño");
            // Un golpe pesado del caballero no lo tambalea: el Mazazo sigue.
            brute.GetComponent<Health>().TakeDamage(DamageInfo.Create(5f, knight.gameObject, Team.Heroes, brute.transform.position, Vector3.right, 0f, true, true));
            yield return null;
            Check(brute.Current == BruteAction.Smash, "un golpe pesado no le corta el Mazazo");
            yield return new WaitForSeconds(0.9f);
            Check(k.CurrentHealth <= hp - 24.9f, $"el Mazazo daña al caballero ({hp:0} a {k.CurrentHealth:0})");
            Check(brute.IsRecovering, "después del golpe se queda recuperándose");
            yield return new WaitForSeconds(1.3f);
            Check(!brute.IsBusy, "la recuperación dura 1,2 s");

            // --- El Mazazo corta la canción de Lira.
            Move(brute.GetComponent<Health>(), bard.transform.position + new Vector3(2f, 0f, 0f));
            yield return null;
            Heal();
            song.ResetSong();
            Check(song.IsSinging, "Lira canta antes del Mazazo");
            brute.DebugForce(BruteAction.Smash, bard.Health);
            yield return new WaitForSeconds(1.4f);
            Check(!song.IsSinging, "el Mazazo le corta la canción");
            yield return new WaitForSeconds(1.2f);

            // --- Y el casteo de Brasa.
            yield return BrasaCast(brute);

            // --- Aturdirlo (Temblor) cancela el Mazazo y su aviso.
            Move(brute.GetComponent<Health>(), kp + new Vector3(2f, 0f, 0f));
            yield return null;
            Heal();
            hp = k.CurrentHealth;
            brute.DebugForce(BruteAction.Smash, k);
            yield return new WaitForSeconds(0.4f);
            soldier.Stun(1.5f);
            yield return new WaitForSeconds(0.4f); // el aviso de Kevin se desvanece en 0,2 s
            Check(!brute.IsBusy && Telegraph.ActiveCount == 0 && !GroundWarnings.Any(), "aturdirlo apaga el aviso del Mazazo");
            yield return new WaitForSeconds(1.6f);
            Check(Mathf.Approximately(k.CurrentHealth, hp), "y no golpea");

            // --- Provocado: va por quien lo provocó.
            var status = brute.GetComponent<StatusEffects>();
            status.Taunt(bard.Health, 3f);
            Check(brute.PickTarget() == bard.Health, "provocado elige a quien lo provocó");
            status.Clear(StatusKind.Taunt);

            // --- Arremetida: línea de aviso, carrera y daño a quien está en la línea.
            song.Interrupt();
            Heal();
            hp = k.CurrentHealth;
            Move(brute.GetComponent<Health>(), kp + new Vector3(0f, 0f, 8f));
            yield return null;
            brute.DebugForce(BruteAction.Charge, k);
            yield return new WaitForSeconds(0.5f);
            Check(brute.Current == BruteAction.Charge && (Telegraph.ActiveCount >= 1 || GroundWarnings.Any()), "la Arremetida marca su línea (la de Kevin, o la genérica sin modelo)");
            yield return new WaitForSeconds(1.5f);
            Check(k.CurrentHealth <= hp - 19.9f, $"la carrera arrolla al caballero ({hp:0} a {k.CurrentHealth:0})");
            Check(Flat(brute.transform.position - (kp + new Vector3(0f, 0f, 8f))) > 7f, "y recorre la línea");
            yield return new WaitForSeconds(1f);

            // --- Si choca con una pared, queda aturdido 2 s.
            bool crashed = false;
            brute.Crashed += _ => crashed = true;
            Vector3 start = kp + new Vector3(0f, 0f, 9f);
            Move(brute.GetComponent<Health>(), start);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Pared_Prueba";
            wall.layer = Core.GameLayers.Ground;
            wall.transform.position = start + new Vector3(0f, 1.5f, -4f);
            wall.transform.localScale = new Vector3(5f, 3f, 0.6f);
            Physics.SyncTransforms();
            yield return null;
            Heal();
            hp = k.CurrentHealth;
            brute.DebugForce(BruteAction.Charge, k);
            yield return new WaitForSeconds(1.5f);
            Check(crashed && status.IsStunned, "choca con la pared y queda aturdido");
            Check(Mathf.Approximately(k.CurrentHealth, hp), "la pared protege al caballero");
            yield return new WaitForSeconds(1.2f);
            Check(status.IsStunned, "sigue aturdido a 1,7 s del choque");
            yield return new WaitForSeconds(1f);
            Check(!status.IsStunned, "y se recupera a los 2 s");
            Destroy(wall);
            yield return null;

            // --- Solo: cerca del caballero da mazazos.
            int smashes = 0;
            brute.ActionLanded += a => { if (a == BruteAction.Smash) smashes++; };
            Move(brute.GetComponent<Health>(), kp + new Vector3(2f, 0f, 0f));
            brute.AutoAttack = true;
            yield return new WaitForSeconds(3f);
            Check(smashes >= 1, $"solo, junto al caballero, da un Mazazo ({smashes} en 3 s)");
            brute.AutoAttack = false;
            yield return new WaitForSeconds(1.5f);

            // --- El Muro de roca de Gromm lo para: choca y queda aturdido.
            yield return GrommWall(brute, status);
        }

        private IEnumerator BrasaCast(BruteAttack brute)
        {
            BrasaCompanion brasa = null;
            foreach (BrasaCompanion b in FindObjectsByType<BrasaCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None)) brasa = b;
            if (brasa == null)
            {
                Check(false, "hay una Brasa en Test_Fase2");
                yield break;
            }

            brasa.gameObject.SetActive(true);
            var ai = brasa.GetComponent<BrasaAI>();
            if (ai != null) ai.enabled = false; // que no castee sola
            yield return null;
            Move(brasa.GetComponent<Health>(), knight.transform.position + new Vector3(-4f, 0f, 4f));
            Move(brute.GetComponent<Health>(), brasa.transform.position + new Vector3(2f, 0f, 0f));
            yield return new WaitForSeconds(0.3f);
            var caster = brasa.GetComponent<CompanionAbilityCaster>();
            brute.DebugForce(BruteAction.Smash, brasa.GetComponent<Health>());
            yield return new WaitForSeconds(0.5f);
            bool casting = caster.TryUse(1, brasa.transform.position + new Vector3(0f, 0f, 6f)) && caster.IsCasting;
            Check(casting, "Brasa empieza a castear la Bola de fuego");
            yield return new WaitForSeconds(0.9f);
            Check(casting && !caster.IsCasting, "el Mazazo le corta el casteo");
            brasa.GetComponent<Health>().Heal(1000f);
            brasa.gameObject.SetActive(false);
            yield return new WaitForSeconds(1.3f);
        }

        private IEnumerator GrommWall(BruteAttack brute, StatusEffects status)
        {
            GrommCompanion gromm = null;
            foreach (GrommCompanion g in FindObjectsByType<GrommCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None)) gromm = g;
            if (gromm == null)
            {
                Check(false, "hay un Gromm en Test_Fase2 para probar el muro");
                yield break;
            }

            gromm.gameObject.SetActive(true);
            gromm.Warp(bard.transform.position + new Vector3(-2f, 0f, 0.5f));
            gromm.Join(knight.transform);
            yield return new WaitForSeconds(1f);
            bool crashed = false;
            brute.Crashed += _ => crashed = true;
            Move(brute.GetComponent<Health>(), bard.transform.position + new Vector3(0f, 0f, 9.5f));
            yield return null;
            Heal();
            float hp = bard.Health.CurrentHealth;
            brute.DebugForce(BruteAction.Charge, bard.Health);
            yield return new WaitForSeconds(2f);
            bool wall = RockWall.Active.Count > 0;
            Check(wall, $"Gromm levanta el Muro de roca ante la Arremetida ({RockWall.Active.Count} muros)");
            Check(!wall || (crashed && Mathf.Approximately(bard.Health.CurrentHealth, hp)),
                $"el bruto choca con el muro y Lira no recibe daño (choque {crashed}, Lira {hp:0} a {bard.Health.CurrentHealth:0})");
            gromm.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Ayudas

        private static BruteAttack Spawn(GameObject prefab, Vector3 at)
        {
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, Quaternion.identity);
            go.GetComponent<Health>().SetMaxHealth(100000f, true); // que no muera con los golpes de prueba
            return go.GetComponent<BruteAttack>();
        }

        private static void Move(Health who, Vector3 to)
        {
            var agent = who.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(to);
            else who.transform.position = to;
        }

        private void Heal()
        {
            bard.Health.Heal(bard.Health.MaxHealth);
            k.Heal(k.MaxHealth);
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "OK    " : "FALLA ") + what);
            if (!ok) failures++;
        }
    }
}
#endif
