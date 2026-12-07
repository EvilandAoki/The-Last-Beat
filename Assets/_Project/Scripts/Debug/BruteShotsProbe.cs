#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Enemies;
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
    /// Para mirar al bruto del juego: fuerza la Arremetida y el Mazazo en Test_Fase2, apunta en cada instante en qué va la animación y qué
    /// efectos hay encendidos, y guarda fotos con una cámara cenital como la del juego. No comprueba nada.
    /// Escribe Logs/bruto_fotos/. Comando: -batchmode -executeMethod TheLastBeat.DebugTools.BruteShotsProbe.Run (sin -quit ni -nographics).
    /// </summary>
    public class BruteShotsProbe : MonoBehaviour
    {
        private const string ScenePath = "Assets/_Project/Scenes/Test_Fase2.unity";
        private const string Folder = "Logs/bruto_fotos";
        private readonly StringBuilder report = new StringBuilder();

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("BrutoFotos_Probe").AddComponent<BruteShotsProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None)) brain.gameObject.SetActive(false);
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            Health target = knight.GetComponent<Health>();

            yield return Attack(target, BruteAction.Charge, 8f, "carga", new[] { 0.9f, 1.3f, 1.8f, 2.3f, 2.5f, 2.8f, 3.2f });
            target.Heal(target.MaxHealth);
            yield return new WaitForSeconds(1.5f);
            yield return Attack(target, BruteAction.Smash, 2.5f, "mazazo", new[] { 0.4f, 1.0f, 1.25f, 1.45f, 2.0f });

            File.WriteAllText(Folder + "/informe.txt", report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 200f) return;
            File.WriteAllText(Folder + "/informe.txt", report + "TIEMPO AGOTADO\n");
            EditorApplication.Exit(1);
        }

        private IEnumerator Attack(Health target, BruteAction action, float distance, string name, float[] moments)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Bruto.prefab");
            Vector3 at = target.transform.position + new Vector3(0f, 0f, distance);
            GameObject go = Instantiate(prefab, at, Quaternion.LookRotation(Vector3.back));
            go.GetComponent<EnemySoldier>().ResetForSpawn(at, Quaternion.LookRotation(Vector3.back));
            var brute = go.GetComponent<BruteAttack>();
            brute.AutoAttack = false;
            Animator animator = go.GetComponentInChildren<Animator>();
            var visual = go.GetComponentInChildren<BruteAttackVisual>(true);
            yield return new WaitForSeconds(0.6f);

            float t0 = Time.time;
            float landed = -1f, runFrom = -1f;
            brute.ActionLanded += _ => landed = Time.time - t0;
            if (visual != null) visual.SmashLanded += () => report.AppendLine($"   t={Time.time - t0:0.00} evento OnHit del clip (la maza toca el suelo)");
            Vector3 start = go.transform.position;
            report.AppendLine($"=== {name.ToUpperInvariant()} ===");
            brute.DebugForce(action, target);

            int next = 0;
            Vector3 last = start;
            BrutePhase lastPhase = BrutePhase.None;
            while (next < moments.Length)
            {
                yield return null; // en batchmode WaitForEndOfFrame no llega nunca
                float t = Time.time - t0;
                float moved = Vector3.Distance(go.transform.position, last);
                if (runFrom < 0f && moved > 0.02f) runFrom = t;
                last = go.transform.position;
                if (visual != null && visual.Phase != lastPhase)
                {
                    lastPhase = visual.Phase;
                    report.AppendLine($"   t={t:0.00} la animación pasa a {lastPhase}");
                }

                if (t < moments[next]) continue;
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                report.AppendLine($"   t={t:0.00} FOTO {name}_{next}: fase {(visual != null ? visual.Phase.ToString() : "?")}, velocidad del estado x{info.speed:0.00}, recorrido {Vector3.Distance(start, go.transform.position):0.0} m; encendido: {Active()}");
                Shot($"{name}_{next}", Vector3.Lerp(start, target.transform.position, 0.5f));
                next++;
            }

            report.AppendLine($"   el código mueve al bruto desde t={runFrom:0.00} (-1: no se mueve); ActionLanded (fin de la carrera o golpe) en t={landed:0.00}");
            Destroy(go);
        }

        // Efectos encendidos ahora: partículas emitiendo, líneas y mallas de avisos o efectos.
        private static string Active()
        {
            var list = new System.Collections.Generic.SortedSet<string>();
            foreach (ParticleSystem p in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (p.isEmitting || p.particleCount > 0) list.Add(Path(p.transform));
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                string path = Path(r.transform);
                if (path.Contains("VFX") || path.Contains("Aviso") || path.Contains("Telegraph") || r is LineRenderer || r is TrailRenderer) list.Add(path);
            }

            if (Telegraph.ActiveCount > 0) list.Add($"[aviso genérico x{Telegraph.ActiveCount}]");
            return list.Count == 0 ? "nada" : string.Join(", ", list);
        }

        private static string Path(Transform t) => t.parent == null ? t.name : t.parent.name + "/" + t.name;

        private static void Shot(string name, Vector3 look)
        {
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.position = look + new Vector3(0f, 13f, -10f);
            go.transform.LookAt(look);
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"{Folder}/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Destroy(tex);
            Destroy(rt);
            Destroy(go);
        }
    }
}
#endif
