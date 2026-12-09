#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Dialogue;
using TheLastBeat.Enemies;
using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Saca las capturas del README (docs/capturas/*.jpg, 1920 × 1080, con la interfaz) jugando el juego de verdad: el menú, el
    /// prólogo, la llegada con su toma y el diálogo, un combate en el mercado, Varkas y el final con las aldeanas. Renderiza la
    /// cámara principal en una textura con los Canvas pasados a ScreenSpaceCamera (así el tamaño no depende de la ventana).
    /// Comando: -executeMethod TheLastBeat.DebugTools.CapturasProbe.Run (sin -quit, con pantalla). Solo existe en el editor.
    /// </summary>
    public class CapturasProbe : MonoBehaviour
    {
        private const int Width = 1920, Height = 1080;
        private const string Folder = "docs/capturas/";
        private readonly StringBuilder report = new StringBuilder();
        private int errorCount;
        private bool finale;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            new GameObject("Capturas_Probe").AddComponent<CapturasProbe>();
            EditorApplication.EnterPlaymode();
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += OnLog;
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            errorCount++;
            if (report.Length < 3000) report.AppendLine("  " + type + ": " + condition);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup > 600f) Done("no terminó a tiempo");
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(3f);
            yield return Capture("menu");

            SceneManager.LoadScene("Prologo");
            yield return new WaitForSecondsRealtime(4f);
            yield return Capture("prologo");

            SceneManager.LoadScene("Nivel1_v2");
            yield return new WaitForSecondsRealtime(2f);
            var director = FindFirstObjectByType<Nivel1Director>();
            var jump = FindFirstObjectByType<Nivel1DebugJump>();
            var knight = FindFirstObjectByType<PlayerController>();
            knight.GetComponent<Health>().Invulnerable = true;
            FindFirstObjectByType<BardCompanion>().Health.Invulnerable = true;
            foreach (CompanionBrain brain in CompanionBrain.All)
                if (brain != null && brain.TryGetComponent(out Health h)) h.Invulnerable = true;
            director.FinaleStarted += () => finale = true;

            // La llegada: la toma de los estandartes con el diálogo abierto.
            Teleport(knight, GameObject.Find("T_Puerta").transform.position);
            float until = Time.realtimeSinceStartup + 20f;
            while (!DialogueRunner.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(2.5f); // que se escriba la primera línea
            yield return Capture("llegada");
            DialogueRunner.AutoAdvance = true;
            while (DialogueRunner.IsPlaying) yield return null;
            typeof(Nivel1Director).GetField("dialogos", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(director, false);

            // Combate en el mercado.
            // (el salto deja al caballero en la entrada y la muralla tapa la cámara: se lo lleva al centro del mercado con el grupo)
            jump.Jump(1);
            yield return new WaitForSeconds(0.5f);
            Teleport(knight, new Vector3(0f, 0f, -33f));
            yield return null;
            foreach (CompanionBrain brain in CompanionBrain.All)
                if (brain != null && !brain.IsDown && !brain.Paused) brain.TeleportToLeader();
            yield return new WaitForSeconds(6f);
            yield return Capture("combate");

            // Varkas.
            KillAll();
            jump.Jump(4);
            yield return new WaitForSeconds(8f);
            yield return Capture("varkas");

            // El final: caen todos y las aldeanas salen a celebrar.
            until = Time.realtimeSinceStartup + 120f;
            while (!finale && Time.realtimeSinceStartup < until)
            {
                KillAll();
                yield return new WaitForSeconds(1.5f);
            }

            yield return new WaitForSeconds(6f);
            yield return Capture("final");
            DialogueRunner.AutoAdvance = false;
            Done(null);
        }

        private static void Teleport(PlayerController knight, Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 6f, NavMesh.AllAreas)) point = hit.position;
            var controller = knight.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            knight.transform.position = point;
            if (controller != null) controller.enabled = true;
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

        // La cámara principal en una textura de 1920 × 1080, con los Canvas de pantalla pasados a esa cámara mientras dura.
        private IEnumerator Capture(string name)
        {
            yield return null;
            Camera cam = Camera.main;
            if (cam == null)
            {
                report.AppendLine($"FALLA {name}: no hay cámara principal");
                yield break;
            }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (!canvases[i].isRootCanvas || modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f; // mismo plano: los ordena su sortingOrder
            }

            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = previous;
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvases[i].renderMode != modes[i]) canvases[i].renderMode = modes[i];

            System.IO.File.WriteAllBytes(Folder + name + ".jpg", tex.EncodeToJPG(88));
            report.AppendLine($"OK    {name}.jpg");
            Destroy(tex);
            rt.Release();
        }

        private void Done(string problem)
        {
            if (problem != null) report.AppendLine("FALLA " + problem);
            report.AppendLine($"Errores en la consola: {errorCount}");
            System.IO.File.WriteAllText("Logs/capturas_probe.txt", report.ToString());
            EditorApplication.Exit(problem == null ? 0 : 1);
        }
    }
}
#endif
