#if UNITY_EDITOR
using System.Collections;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Enemies;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Feedback;
using TheLastBeat.Player;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Diagnóstico de tiempos entre el código y las animaciones, para mirar con datos y no a ojo: qué estado del Animator hay
    /// cada instante, la velocidad del agente y cuándo llega cada evento. No comprueba nada: escribe Logs/anim_timing.txt.
    ///  · Arquero: después de soltar una flecha, ¿cuándo pasa a andar?
    ///  · Bruto: Mazazo, en qué momento cae la maza (evento OnHit del clip) frente al instante del daño en el código.
    ///  · Varkas: Orden de silencio, anillo de Kevin frente al instante en que el código silencia.
    /// Comando (con pantalla): -executeMethod TheLastBeat.DebugTools.AnimationTimingProbe.Run
    /// </summary>
    public class AnimationTimingProbe : MonoBehaviour
    {
        public const string ReportPath = "Logs/anim_timing.txt";
        private const string ScenePath = "Assets/_Project/Scenes/Test_Fase2.unity";
        private readonly StringBuilder report = new StringBuilder();
        private PlayerController knight;
        private BardCompanion bard;

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("AnimTiming_Probe").AddComponent<AnimationTimingProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None))
                if (brain.GetComponent<BardCompanion>() == null) brain.gameObject.SetActive(false);
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false;
            knight = FindFirstObjectByType<PlayerController>();
            bard = FindFirstObjectByType<BardCompanion>();
            bard.AddMoveLock();

            yield return Archer();
            yield return Brute();
            yield return Lieutenant();

            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 200f) return;
            report.AppendLine("TIEMPO AGOTADO");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(1);
        }

        // ---------------------------------------------------------------- Arquero

        private IEnumerator Archer()
        {
            report.AppendLine("=== ARQUERO: flecha apuntada y luego el blanco se aleja ===");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Arquero.prefab");
            Health lira = bard.Health;
            Vector3 home = lira.transform.position;
            GameObject go = Spawn(prefab, home + new Vector3(0f, 0f, 9f), Quaternion.LookRotation(Vector3.back));
            var archer = go.GetComponent<ArcherAttack>();
            var soldier = go.GetComponent<EnemySoldier>();
            var agent = go.GetComponent<NavMeshAgent>();
            archer.AutoAttack = false;
            Animator animator = go.GetComponentInChildren<Animator>();
            float landedAt = -1f;
            float t0 = Time.time;
            archer.ActionLanded += _ => landedAt = Time.time - t0;
            yield return new WaitForSeconds(0.5f);

            t0 = Time.time;
            archer.DebugForce(ArcherAction.Aim, lira);
            bool moved = false;
            for (float t = 0f; t < 5f; t = Time.time - t0)
            {
                if (!moved && landedAt >= 0f && t >= landedAt + 0.3f)
                {
                    Move(lira, home + new Vector3(0f, 0f, -9f)); // ahora el blanco queda a 18 m: tiene que perseguirlo
                    moved = true;
                    report.AppendLine($"   t={t:0.00}  (el blanco se aleja a 18 m)");
                }

                report.AppendLine($"   t={t:0.00} {State(animator)}  Speed={Param(animator, "Speed"):0.00} Retreat={animator.GetBool("Retreat")}  vel={agent.velocity.magnitude:0.0} detenido={agent.isStopped} retenido={soldier.IsHeld}  accion={archer.Current}");
                yield return null;
            }

            report.AppendLine($"   la flecha salió (ActionLanded) a t={landedAt:0.00}");
            Move(lira, home);
            Destroy(go);
        }

        // ---------------------------------------------------------------- Bruto

        private IEnumerator Brute()
        {
            report.AppendLine();
            report.AppendLine("=== BRUTO: Mazazo ===");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Bruto.prefab");
            Health knightHealth = knight.GetComponent<Health>();
            Vector3 at = knight.transform.position + new Vector3(0f, 0f, 3f);
            GameObject go = Spawn(prefab, at, Quaternion.LookRotation(Vector3.back));
            var brute = go.GetComponent<BruteAttack>();
            brute.AutoAttack = false;
            Animator animator = go.GetComponentInChildren<Animator>();
            var visual = go.GetComponentInChildren<BruteAttackVisual>(true);
            float t0 = Time.time;
            float hitEvent = -1f, landed = -1f, enteredAttack = -1f;
            if (visual != null) visual.SmashLanded += () => hitEvent = Time.time - t0;
            brute.ActionLanded += a => { if (a == BruteAction.Smash) landed = Time.time - t0; };
            yield return new WaitForSeconds(0.5f);

            t0 = Time.time;
            brute.DebugForce(BruteAction.Smash, knightHealth);
            for (float t = 0f; t < 3.2f; t = Time.time - t0)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                if (enteredAttack < 0f && info.IsName("Attack")) enteredAttack = t;
                if (Mathf.Abs(t - 0.5f) < 0.02f || Mathf.Abs(t - 1.0f) < 0.02f || Mathf.Abs(t - 1.2f) < 0.02f || Mathf.Abs(t - 1.5f) < 0.02f || Mathf.Abs(t - 2.4f) < 0.02f)
                    report.AppendLine($"   t={t:0.00} {State(animator)} normalizedTime={info.normalizedTime:0.00} (= {info.normalizedTime * 2.4f / Mathf.Max(0.01f, info.speed):0.00} s de clip)");
                yield return null;
            }

            report.AppendLine($"   el Animator entra en Attack a t={enteredAttack:0.00}");
            report.AppendLine($"   la maza toca el suelo (evento OnHit del clip, lo que dibuja el efecto de Kevin) a t={hitEvent:0.00}");
            report.AppendLine($"   el código aplica el daño (ActionLanded) a t={landed:0.00}   → diferencia = {(hitEvent >= 0f && landed >= 0f ? (hitEvent - landed).ToString("+0.00;-0.00") : "?")} s (positivo: el efecto llega DESPUÉS del daño)");
            Destroy(go);
        }

        // ---------------------------------------------------------------- Teniente

        private IEnumerator Lieutenant()
        {
            report.AppendLine();
            report.AppendLine("=== VARKAS: Orden de silencio ===");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");
            Vector3 at = bard.transform.position + new Vector3(0f, 0f, 6f);
            GameObject go = Spawn(prefab, at, Quaternion.LookRotation(Vector3.back));
            var varkas = go.GetComponent<Varkas>();
            varkas.AutoAttack = false;
            var agent = go.GetComponent<NavMeshAgent>();
            Animator animator = go.GetComponentInChildren<Animator>();
            var visual = go.GetComponentInChildren<VarkasAttackVisual>(true);
            yield return new WaitForSeconds(0.6f);
            VarkasSilenceVfx ring = FindFirstObjectByType<VarkasSilenceVfx>(); // ya soltó su raíz de efectos

            float t0 = Time.time;
            float orderEvent = -1f, applied = -1f, ringAtApplied = -1f, finished = -1f, walkAt = -1f;
            if (visual != null) visual.SilenceStarted += () => orderEvent = Time.time - t0;
            varkas.AttackLanded += a =>
            {
                if (a != VarkasAttack.Silence) return;
                applied = Time.time - t0;
                ringAtApplied = ring != null ? ring.Radius : -1f;
            };

            t0 = Time.time;
            varkas.DebugForceAttack(VarkasAttack.Silence, bard.Health);
            for (float t = 0f; t < 3.6f; t = Time.time - t0)
            {
                if (finished < 0f && !varkas.IsAttacking) finished = t;
                if (walkAt < 0f && animator.GetCurrentAnimatorStateInfo(0).IsName("Walk")) walkAt = t;
                if (ring != null && Mathf.Abs(t % 0.5f) < 0.02f)
                    report.AppendLine($"   t={t:0.00} {State(animator)}  radio del anillo de Kevin={ring.Radius:0.0} m  Speed={Param(animator, "Speed"):0.00} vel={agent.velocity.magnitude:0.0}");
                yield return null;
            }

            report.AppendLine($"   da la orden (evento OnSilence del clip; el anillo de Kevin empieza a crecer) a t={orderEvent:0.00}");
            report.AppendLine($"   el código silencia a Lira y corta los hechizos a t={applied:0.00}; el anillo de Kevin mide entonces {ringAtApplied:0.0} m de 9 (Lira está a 6 m)");
            report.AppendLine($"   el código da el ataque por terminado (suelta al agente) a t={finished:0.00}");
            report.AppendLine($"   el Animator pasa a Walk a t={(walkAt >= 0f ? walkAt.ToString("0.00") : "nunca en la ventana")}");
            Destroy(go);
        }

        // ---------------------------------------------------------------- Ayudas

        private static GameObject Spawn(GameObject prefab, Vector3 at, Quaternion rotation)
        {
            GameObject go = Instantiate(prefab, at, rotation);
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, rotation);
            return go;
        }

        private static void Move(Health who, Vector3 to)
        {
            var agent = who.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(to);
            else who.transform.position = to;
        }

        private static float Param(Animator animator, string name) => animator.GetFloat(name);

        private static string State(Animator animator)
        {
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            string name = clips.Length > 0 ? clips[0].clip.name : "?";
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorClipInfo(0);
                name += " → " + (next.Length > 0 ? next[0].clip.name : "?");
            }

            return name.PadRight(26);
        }
    }
}
#endif
