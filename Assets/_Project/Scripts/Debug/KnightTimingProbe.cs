#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using TheLastBeat.Abilities;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Enemies;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Tiempos reales de los ataques del caballero (#120): el combo, el Giro y la Embestida contra un soldado inmóvil. Apunta cuándo
    /// llega cada daño, en qué estado va el Animator y a qué altura va la punta más baja del espadón, y guarda fotos.
    /// Escribe Logs/caballero/. Comando: -batchmode -executeMethod TheLastBeat.DebugTools.KnightTimingProbe.Run (sin -quit).
    /// </summary>
    public class KnightTimingProbe : MonoBehaviour
    {
        private const string Folder = "Logs/caballero";
        private static readonly string[] States = { "Idle", "Attack1", "Attack2", "Attack3", "Charge", "Spin", "SpinFinish", "Die" };
        private readonly StringBuilder report = new StringBuilder();

        private PlayerController knight;
        private PlayerCombat combat;
        private AbilityCaster caster;
        private Animator animator;
        private Renderer[] sword;
        private EnemySoldier dummy;
        private float t0;
        private Transform tipOwner;
        private Vector3 tipLocal;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test_Fase2.unity", OpenSceneMode.Single);
            new GameObject("Caballero_Probe").AddComponent<KnightTimingProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            Time.captureDeltaTime = 1f / 60f; // pasos fijos: en batchmode un tirón desplazaría los tiempos
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None)) brain.gameObject.SetActive(false);

            knight = FindFirstObjectByType<PlayerController>();
            combat = knight.GetComponent<PlayerCombat>();
            caster = knight.GetComponent<AbilityCaster>();
            animator = knight.GetComponentInChildren<Animator>();
            // En batchmode ninguna cámara dibuja sola: con CullUpdateTransforms los huesos solo se moverían a ratos y las medidas mentirían.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform socket = Find(animator.transform, "SwordSocket");
            sword = socket != null ? socket.GetComponentsInChildren<MeshRenderer>() : new Renderer[0];
            float far = 0f;
            foreach (Renderer r in sword)
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    float d = (r.transform.TransformPoint(v) - socket.position).magnitude;
                    if (d > far) { far = d; tipOwner = r.transform; tipLocal = v; }
                }
            }

            report.AppendLine(tipOwner != null ? $"punta de la hoja: {tipOwner.name}, a {far:0.00} m de la mano" : "punta de la hoja: la malla no se puede leer, se usa la caja");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Soldado.prefab");
            Vector3 at = knight.transform.position + knight.transform.forward * 1.4f;
            dummy = Instantiate(prefab, at, Quaternion.identity).GetComponent<EnemySoldier>();
            dummy.ResetForSpawn(at, Quaternion.LookRotation(-knight.transform.forward));
            dummy.SuppressOwnAttacks = true;
            dummy.AddHold();
            dummy.Health.SetMaxHealth(100000f, true);
            dummy.Health.Damaged += (h, info) => report.AppendLine($"   t={Time.time - t0:0.00} DAÑO {info.Amount:0}  ({State()})");
            yield return new WaitForSeconds(0.5f);

            yield return Combo();
            yield return Ability("GiroConExplosion", 2.4f, new[] { 0.5f, 1.05f, 1.17f, 1.35f, 1.6f });
            yield return Ability("Embestida", 1.0f, new[] { 0.1f, 0.2f, 0.35f, 0.5f });

            File.WriteAllText(Folder + "/informe.txt", report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 220f) return;
            File.WriteAllText(Folder + "/informe.txt", report + "TIEMPO AGOTADO\n");
            EditorApplication.Exit(1);
        }

        private IEnumerator Combo()
        {
            report.AppendLine("=== COMBO (tres golpes seguidos) ===");
            MethodInfo press = typeof(PlayerCombat).GetMethod("OnLightPressed", BindingFlags.Instance | BindingFlags.NonPublic);
            int pressed = 1;
            System.Action<int> started = step => report.AppendLine($"   t={Time.time - t0:0.00} empieza el golpe {step + 1}");
            combat.StepStarted += started;
            t0 = Time.time;
            press.Invoke(combat, null);
            string last = "";
            for (float t = 0f; t < 2.2f; t = Time.time - t0)
            {
                // El siguiente botón se pulsa hacia el final de cada golpe, como un jugador que encadena.
                if (pressed == 1 && t >= 0.3f) { press.Invoke(combat, null); pressed++; }
                if (pressed == 2 && t >= 0.7f) { press.Invoke(combat, null); pressed++; }
                string now = $"{State()} {(combat.IsAttacking ? "atacando" : "libre")}";
                if (now != last) { last = now; report.AppendLine($"   t={t:0.00} -> {now}"); }
                yield return null;
            }

            combat.StepStarted -= started;
        }

        private IEnumerator Ability(string asset, float seconds, float[] shots)
        {
            yield return new WaitForSeconds(1f);
            int slot = -1;
            for (int i = 0; i < 8; i++)
                if (caster.GetAbility(i) != null && caster.GetAbility(i).name == asset) slot = i;
            report.AppendLine($"=== {asset} ===");
            if (slot < 0) { report.AppendLine("   el caballero no la tiene equipada"); yield break; }

            // El soldado, otra vez delante.
            Vector3 at = knight.transform.position + knight.transform.forward * 1.8f;
            dummy.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(at);
            yield return null;
            Vector3 start = knight.transform.position;
            t0 = Time.time;
            report.AppendLine($"   lanzada: {caster.TryCast(slot)}");
            string last = "";
            int next = 0;
            float lowest = float.MaxValue, lowestAt = 0f;
            Vector3 before = start;
            float stoppedAt = -1f;
            float logAt = 0f;
            for (float t = 0f; t < seconds; t = Time.time - t0)
            {
                yield return null;
                t = Time.time - t0;
                string now = $"{State()} {(caster.IsCasting ? "lanzando" : "libre")}";
                if (now != last) { last = now; report.AppendLine($"   t={t:0.00} -> {now}, a {Flat(knight.transform.position - start):0.0} m del inicio"); }
                float step = Flat(knight.transform.position - before);
                before = knight.transform.position;
                if (step > 0.01f) stoppedAt = t;

                if (State().Contains("SpinFinish") && sword.Length > 0)
                {
                    float low = float.MaxValue;
                    if (tipOwner != null) low = tipOwner.TransformPoint(tipLocal).y - knight.transform.position.y;
                    else foreach (Renderer r in sword) low = Mathf.Min(low, r.bounds.min.y - knight.transform.position.y);
                    if (low < lowest - 0.02f) { lowest = low; lowestAt = t; }
                    if (t >= logAt) { logAt = t + 0.04f; report.AppendLine($"      t={t:0.00} punta del espadón a {low:0.00} m del suelo"); SideShot($"remate_{(int)Mathf.Round(t * 100f):000}", knight.transform); }
                }

                if (next < shots.Length && t >= shots[next]) Shot($"{asset}_{next++}", knight.transform.position);
            }

            report.AppendLine($"   avanzó {Flat(knight.transform.position - start):0.00} m; dejó de moverse en t={stoppedAt:0.00}");
            if (lowest < float.MaxValue) report.AppendLine($"   el espadón llega abajo (se clava) en t={lowestAt:0.00}, a {lowest:0.00} m");
        }

        private string State()
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            string now = Name(info);
            return animator.IsInTransition(0) ? now + ">" + Name(next) : now;
        }

        private static string Name(AnimatorStateInfo info)
        {
            foreach (string s in States) if (info.IsName(s)) return s;
            return "?";
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // De perfil, para ver a qué altura va la hoja.
        private static void SideShot(string name, Transform who)
        {
            Vector3 look = who.position + Vector3.up * 1f;
            Capture(name, look + who.right * 5.5f + Vector3.up * 0.6f, look, 420, 360);
        }

        private static void Shot(string name, Vector3 look) => Capture(name, look + new Vector3(0f, 10f, -8f), look + Vector3.up * 0.8f, 960, 540);

        private static void Capture(string name, Vector3 from, Vector3 look, int width, int height)
        {
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = width > 500 ? 35f : 38f;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.position = from;
            go.transform.LookAt(look);
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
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
