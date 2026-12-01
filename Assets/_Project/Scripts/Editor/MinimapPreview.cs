using System.IO;
using System.Reflection;
using TheLastBeat.Level;
using TheLastBeat.Player;
using TheLastBeat.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Fotos del minimapa sobre el nivel sin darle Play (no guarda la escena): al empezar, con el mercado liberado y en
    /// plena pelea del patio, y con la plaza
    /// fuera de la ventana (flecha en el borde). Van a Logs/MinimapRenders (fuera de Git) o a la carpeta de MINIMAP_RENDER_DIR.
    /// </summary>
    public static class MinimapPreview
    {
        private const string ScenePath = "Assets/_Project/Scenes/Nivel1_v2.unity";

        [MenuItem("The Last Beat/Nivel v2/Fotos del minimapa (Logs/MinimapRenders)")]
        public static void Render()
        {
            string outDir = System.Environment.GetEnvironmentVariable("MINIMAP_RENDER_DIR") ?? "Logs/MinimapRenders";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform knight = Object.FindFirstObjectByType<PlayerController>().transform;
            var hud = new GameObject("Minimapa").AddComponent<MinimapHUD>();
            hud.Initialize();

            var cam = new GameObject("FotoCam").AddComponent<Camera>();
            cam.fieldOfView = 45f;
            var canvas = hud.GetComponentInChildren<Canvas>(true);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);

            void Shot(string name, Vector3 at, float yaw)
            {
                knight.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                cam.transform.position = at + new Vector3(0f, 9f, -9f);
                cam.transform.LookAt(at + Vector3.up);
                hud.Refresh();
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            }

            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            ArenaEncounter Arena(string n) => GameObject.Find(n).GetComponent<ArenaEncounter>();
            void Clear(string n) => typeof(ArenaEncounter).GetField("<IsCleared>k__BackingField", F).SetValue(Arena(n), true);
            void Start(string n) => typeof(ArenaEncounter).GetField("started", F).SetValue(Arena(n), true);

            Shot("minimapa_1_inicio", knight.position, 0f);
            Clear("Arena_B");
            Shot("minimapa_2_mercado_liberado", new Vector3(0f, 0f, -20f), 300f);
            Start("Arena_D");
            Shot("minimapa_3_pelea_patio", new Vector3(0f, 0f, -6f), 0f);
            Clear("Arena_D");
            Shot("minimapa_4_plaza_fuera_de_vista", new Vector3(-4f, 0f, -12f), 90f);

            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[Minimapa] 4 fotos en {outDir}.");
        }
    }
}
