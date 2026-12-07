#if UNITY_EDITOR
using System.Collections;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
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
    /// Prueba automática del demonio arquero (tarea 55) y de los avisos (tarea 121) en Play, sobre Test_Fase2. Escribe
    /// Logs/arquero_probe.txt y cierra Unity con código 0 si todo pasó. Comando:
    /// -executeMethod TheLastBeat.DebugTools.ArcherProbe.Run (sin -quit). Solo existe en el editor.
    /// </summary>
    public class ArcherProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/arquero_probe.txt";
        private const string ScenePath = "Assets/_Project/Scenes/Test_Fase2.unity";
        private readonly StringBuilder report = new StringBuilder();
        private int failures;
        private PlayerController knight;
        private BardCompanion bard;
        private SongBuff song;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("Arquero_Probe").AddComponent<ArcherProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1f);
            // Solo el caballero y Lira: los compañeros dispararían o provocarían al arquero y ensuciarían lo medido.
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None))
                if (brain.GetComponent<BardCompanion>() == null) brain.gameObject.SetActive(false);
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false;
            knight = FindFirstObjectByType<PlayerController>();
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
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Arquero.prefab");
            Check(prefab != null && prefab.GetComponent<ArcherAttack>() != null, "existe Arquero.prefab con ArcherAttack");
            if (prefab == null) yield break;
            Check(Mathf.Approximately(prefab.GetComponent<Health>().MaxHealth, 40f), $"tiene 40 de vida ({prefab.GetComponent<Health>().MaxHealth:0})");

            Health lira = bard.Health;
            Vector3 front = lira.transform.position + new Vector3(0f, 0f, 9f);
            ArcherAttack archer = Spawn(prefab, front, Quaternion.LookRotation(Vector3.back));
            archer.AutoAttack = false;
            yield return null;
            Check(archer.GetComponent<EnemySoldier>().SuppressOwnAttacks, "el soldado no prepara sus propios golpes");

            // --- Flecha apuntada: aviso en línea, daño, y todo se apaga después.
            Heal();
            float hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Aim, lira);
            yield return new WaitForSeconds(0.3f);
            Check(archer.Current == ArcherAction.Aim && (Telegraph.ActiveCount >= 1 || GroundWarnings.Any()), "apunta con una línea en el suelo (la de Kevin, o la genérica sin modelo)");
            yield return new WaitForSeconds(1.1f);
            Check(lira.CurrentHealth <= hp - 11.9f, $"la flecha le da a Lira ({hp:0} a {lira.CurrentHealth:0})");
            Check(Telegraph.ActiveCount == 0 && !GroundWarnings.Any() && EnemyArrow.ActiveCount == 0 && !archer.IsBusy, "el aviso y la flecha se apagan");

            // --- Salir de la línea la esquiva.
            Heal();
            hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Aim, lira);
            yield return new WaitForSeconds(0.3f);
            Move(lira, lira.transform.position + new Vector3(3f, 0f, 0f));
            yield return new WaitForSeconds(1.1f);
            Check(Mathf.Approximately(lira.CurrentHealth, hp), "si Lira sale de la línea, la flecha no le da");
            Move(lira, lira.transform.position - new Vector3(3f, 0f, 0f));

            // --- Una pared tapa la línea de tiro y detiene la flecha.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Pared_Prueba";
            wall.layer = Core.GameLayers.Ground;
            wall.transform.position = Vector3.Lerp(archer.transform.position, lira.transform.position, 0.5f) + Vector3.up;
            wall.transform.localScale = new Vector3(6f, 3f, 0.6f);
            Physics.SyncTransforms();
            yield return null;
            Check(archer.PickTarget() != lira, "con una pared en medio no elige a Lira");
            Heal();
            hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Aim, lira);
            yield return new WaitForSeconds(1.4f);
            Check(Mathf.Approximately(lira.CurrentHealth, hp), "la flecha se clava en la pared");
            Destroy(wall);
            yield return null;

            // --- Lluvia de flechas: círculo bajo el blanco, daño al caer, y salir del círculo la esquiva.
            song.Interrupt(); // con la canción el caballero esquiva parte de los golpes
            Health k = knight.GetComponent<Health>();
            Heal();
            float khp = k.CurrentHealth;
            archer.DebugForce(ArcherAction.Rain, k);
            yield return new WaitForSeconds(0.3f);
            Check(archer.Current == ArcherAction.Rain && (Telegraph.ActiveCount >= 1 || GroundWarnings.Any()), "la lluvia marca un círculo bajo su blanco (el aro de Kevin, o el genérico sin modelo)");
            yield return new WaitForSeconds(1.2f);
            Check(k.CurrentHealth < khp - 1f, $"la lluvia daña a quien se queda dentro ({khp:0} a {k.CurrentHealth:0})");
            Heal();
            hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Rain, lira);
            yield return new WaitForSeconds(0.4f);
            Move(lira, lira.transform.position + new Vector3(-4f, 0f, 0f));
            yield return new WaitForSeconds(1.2f);
            Check(Mathf.Approximately(lira.CurrentHealth, hp), "salir del círculo la esquiva");
            Move(lira, lira.transform.position + new Vector3(4f, 0f, 0f));

            // --- Aturdirlo cancela el disparo y su aviso.
            Heal();
            hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Aim, lira);
            yield return new WaitForSeconds(0.3f);
            archer.GetComponent<EnemySoldier>().Stun(1f);
            yield return new WaitForSeconds(0.4f); // la animación sale del disparo con una reacción al golpe, y el aviso de Kevin se apaga
            Check(Telegraph.ActiveCount == 0 && !GroundWarnings.Any() && !archer.IsBusy, "aturdirlo apaga el aviso");
            yield return new WaitForSeconds(1.5f);
            Check(Mathf.Approximately(lira.CurrentHealth, hp), "y no dispara");

            // --- Provocado (Golpe de compás de Gromm): solo apunta al que lo provocó.
            var status = archer.GetComponent<StatusEffects>();
            status.Taunt(k, 3f);
            Check(archer.PickTarget() == k, "provocado elige al caballero aunque Lira esté a tiro");
            status.Clear(StatusKind.Taunt);
            Check(archer.PickTarget() == lira, "sin provocación prefiere a Lira");

            // --- Huye si un héroe se acerca a 4 m.
            Vector3 near = knight.transform.position + new Vector3(2.5f, 0f, 0f);
            Move(archer.GetComponent<Health>(), near);
            yield return null;
            float before = Flat(archer.transform.position - knight.transform.position);
            archer.AutoAttack = true;
            yield return new WaitForSeconds(0.6f);
            // Mientras huye tiene que correr: se mueve con agent.Move, que no cambia agent.velocity.
            Animator legs = archer.GetComponentInChildren<Animator>();
            Vector3 away = Flat3(archer.transform.position - knight.transform.position);
            Check(archer.Current == ArcherAction.Retreat && legs.GetFloat("Speed") > 0.5f && legs.GetCurrentAnimatorStateInfo(0).IsName("Run"),
                $"huye corriendo y no deslizándose (Speed {legs.GetFloat("Speed"):0.00}, en Run: {legs.GetCurrentAnimatorStateInfo(0).IsName("Run")})");
            Check(Vector3.Dot(archer.transform.forward, away.normalized) > 0.5f, "huye de frente, mirando hacia donde corre");
            yield return new WaitForSeconds(0.7f);
            float after = Flat(archer.transform.position - knight.transform.position);
            Check(after > archer.FleeRadius, $"se aleja del caballero ({before:0.0} m a {after:0.0} m)");

            // --- Solo: a distancia de Lira dispara por su cuenta.
            int shots = 0;
            archer.ActionLanded += a => shots++;
            Move(archer.GetComponent<Health>(), lira.transform.position + new Vector3(0f, 0f, 9f));
            yield return new WaitForSeconds(4f);
            Check(shots >= 1, $"solo, a 9 m de Lira, dispara ({shots} en 4 s)");
            archer.AutoAttack = false;

            // --- El Muro de roca de Gromm detiene la flecha (Gromm se entera del disparo por BroadcastThreat).
            yield return GrommWall(archer, lira);

            // --- Pool y memoria: los avisos y las flechas se reutilizan.
            Vector3 p = knight.transform.position + new Vector3(0f, 0f, 20f);
            for (int i = 0; i < 4; i++) Telegraph.Circle(p, 1f, 1f).Cancel(); // calentar
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 40; i++)
            {
                Telegraph.Circle(p, 2.5f, 1.2f).Cancel();
                Telegraph.Line(p, Vector3.forward, 9f, 1f, 1f).Cancel();
                Telegraph.Cone(p, Vector3.right, 4.5f, 180f, 0.9f).Cancel();
                Telegraph.Ring(p, 9f, 1.5f).Cancel();
            }

            long used = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
            Check(used == 0, $"160 avisos seguidos no reservan memoria ({used} bytes)");
            int arrows = FindObjectsByType<EnemyArrow>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Check(arrows <= 13, $"las flechas salen de un pool ({arrows} creadas)");
        }

        private IEnumerator GrommWall(ArcherAttack archer, Health lira)
        {
            GrommCompanion gromm = null;
            foreach (GrommCompanion g in FindObjectsByType<GrommCompanion>(FindObjectsInactive.Include, FindObjectsSortMode.None)) gromm = g;
            if (gromm == null)
            {
                Check(false, "hay un Gromm en Test_Fase2 para probar el muro");
                yield break;
            }

            gromm.gameObject.SetActive(true);
            gromm.Warp(lira.transform.position + new Vector3(-2f, 0f, 0.5f));
            gromm.Join(knight.transform);
            yield return new WaitForSeconds(1f);
            Move(archer.GetComponent<Health>(), lira.transform.position + new Vector3(0f, 0f, 11f));
            yield return null;
            Heal();
            float hp = lira.CurrentHealth;
            archer.DebugForce(ArcherAction.Aim, lira);
            yield return new WaitForSeconds(1.5f);
            bool wall = RockWall.Active.Count > 0;
            Check(wall, $"Gromm levanta el Muro de roca al ver que el arquero apunta a Lira ({RockWall.Active.Count} muros)");
            Check(!wall || Mathf.Approximately(lira.CurrentHealth, hp), $"el muro detiene la flecha (Lira {hp:0} a {lira.CurrentHealth:0})");
            gromm.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Ayudas

        private static ArcherAttack Spawn(GameObject prefab, Vector3 at, Quaternion rotation)
        {
            GameObject go = Instantiate(prefab, at, rotation);
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, rotation);
            return go.GetComponent<ArcherAttack>();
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
            Health k = knight.GetComponent<Health>();
            k.Heal(k.MaxHealth);
        }

        private static Vector3 Flat3(Vector3 v)
        {
            v.y = 0f;
            return v;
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
