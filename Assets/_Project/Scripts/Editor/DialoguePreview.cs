using System.IO;
using System.Reflection;
using TheLastBeat.Dialogue;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Fotos del cuadro de diálogo (tarea 59) sobre el nivel, sin darle Play: una línea de un personaje con retrato y
    /// otra de uno sin retrato (sale la inicial). Las guarda en Logs/DialogueRenders (fuera de Git) o en la carpeta de
    /// la variable DIALOGUE_RENDER_DIR. No guarda la escena.
    /// </summary>
    public static class DialoguePreview
    {
        private const string ScenePath = "Assets/_Project/Scenes/Nivel1_v2.unity";

        [MenuItem("The Last Beat/Diálogos/Fotos del cuadro de diálogo (Logs/DialogueRenders)")]
        public static void Render()
        {
            DialogueLibrary lib = DialogueLibrary.Load();
            if (lib == null) { Debug.LogError("[Diálogos] Falta la biblioteca: importa docs/DIALOGOS.md primero."); return; }
            string outDir = System.Environment.GetEnvironmentVariable("DIALOGUE_RENDER_DIR") ?? "Logs/DialogueRenders";
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = new GameObject("FotoCam").AddComponent<Camera>();
            var hero = Object.FindFirstObjectByType<PlayerInputReader>();
            Vector3 target = hero != null ? hero.transform.position : Vector3.zero;
            cam.transform.position = target + new Vector3(0f, 9f, -9f);
            cam.transform.LookAt(target + Vector3.up);
            cam.fieldOfView = 45f;

            var runner = new GameObject("DialogueRunner").AddComponent<DialogueRunner>();
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(DialogueRunner).GetMethod("Build", F).Invoke(runner, null);
            var canvas = runner.GetComponentInChildren<Canvas>(true);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            ((GameObject)typeof(DialogueRunner).GetField("panel", F).GetValue(runner)).SetActive(true);
            var body = (Text)typeof(DialogueRunner).GetField("bodyText", F).GetValue(runner);
            ((Text)typeof(DialogueRunner).GetField("hint", F).GetValue(runner)).enabled = true;
            MethodInfo show = typeof(DialogueRunner).GetMethod("ShowSpeaker", F);

            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            int shots = 0;
            foreach (bool withPortrait in new[] { true, false })
            {
                DialogueLibrary.Line line = null;
                foreach (DialogueLibrary.Scene s in lib.scenes)
                {
                    line = s.lines.Find(l => (lib.FindSpeaker(l.speaker)?.portrait != null) == withPortrait);
                    if (line != null) break;
                }
                if (line == null) continue;
                show.Invoke(runner, new object[] { lib.FindSpeaker(line.speaker), line.speaker });
                body.text = line.text;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                string file = Path.Combine(outDir, withPortrait ? "dialogo_con_retrato.png" : "dialogo_sin_retrato.png");
                File.WriteAllBytes(file, tex.EncodeToPNG());
                shots++;
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[Diálogos] {shots} fotos en {outDir}.");
        }
    }
}
