using System.IO;
using TheLastBeat.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Avisos de ataque (tarea 121). Menús The Last Beat > Avisos de ataque:
    ///  1. Crea los cuatro materiales en Resources/Avisos (si ya existen no los toca: la línea C los puede editar).
    ///  2. Saca fotos de los avisos sobre el empedrado, la tierra y el pasto de Nivel1_v2 con la cámara del juego, en
    ///     Logs/AvisosRenders (o en la carpeta de la variable AVISOS_RENDER_DIR). No guarda la escena.
    /// </summary>
    public static class TelegraphSetup
    {
        private const string Tag = "Avisos";
        private const string Folder = "Assets/_Project/Resources/" + Telegraph.ResourcesFolder;
        private const string LevelPath = "Assets/_Project/Scenes/Nivel1_v2.unity";

        [MenuItem("The Last Beat/Avisos de ataque/1. Crear materiales (Resources/Avisos)")]
        public static void CreateMaterials()
        {
            SetupUtils.CreateMaterial($"{Folder}/{Telegraph.AreaMaterialName}.mat", Telegraph.AreaColor, true);
            SetupUtils.CreateMaterial($"{Folder}/{Telegraph.FillMaterialName}.mat", Telegraph.FillColor, true);
            SetupUtils.CreateMaterial($"{Folder}/{Telegraph.EdgeMaterialName}.mat", Telegraph.EdgeColor, true);
            SetupUtils.CreateMaterial($"{Folder}/{Telegraph.FlashMaterialName}.mat", Telegraph.FlashColor, true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Materiales listos en {Folder}.");
        }

        [MenuItem("The Last Beat/Avisos de ataque/2. Fotos en Nivel1_v2 (Logs/AvisosRenders)")]
        public static void RenderPreviews()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateMaterials();
            EditorSceneManager.OpenScene(LevelPath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            string dir = System.Environment.GetEnvironmentVariable("AVISOS_RENDER_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs/AvisosRenders";
            Directory.CreateDirectory(dir);

            // Mercado (empedrado): las cuatro formas con el tamaño de su ataque, a medio llenar.
            Vector3 m = new Vector3(0f, 0.02f, -33f);
            Shot(dir, "1_empedrado_mercado", m,
                 () => Telegraph.Circle(m + new Vector3(-4f, 0f, 2f), 2.5f, 1.2f),                     // Lluvia de flechas
                 () => Telegraph.Line(m + new Vector3(2f, 0f, -3f), new Vector3(0.3f, 0f, 1f), 9f, 0.8f, 0.8f), // Flecha apuntada
                 () => Telegraph.Cone(m + new Vector3(-1f, 0f, -2.5f), new Vector3(-1f, 0f, 0.4f), 4.5f, 180f, 0.9f), // Barrido
                 () => Telegraph.Ring(m + new Vector3(5f, 0f, 3f), 3.5f, 1.5f));                        // Orden de silencio (achicada)

            // Patio de los brutos (tierra): Mazazo y Arremetida.
            Vector3 d = new Vector3(19f, 0.01f, 6f);
            Shot(dir, "2_tierra_patio_brutos", d,
                 () => Telegraph.Circle(d + new Vector3(-3f, 0f, 0.5f), 2.2f, 1.2f),
                 () => Telegraph.Line(d + new Vector3(4f, 0f, -1f), new Vector3(-1f, 0f, 0.15f), 10f, 1.6f, 1f));

            // Borde del patio de los brutos: un círculo y una media luna que salen de la tierra al pasto.
            Vector3 c = new Vector3(25f, 0.01f, 5f);
            Shot(dir, "3_tierra_y_pasto", c,
                 () => Telegraph.Circle(c + new Vector3(1f, 0f, 1f), 2.5f, 1.2f),
                 () => Telegraph.Cone(c + new Vector3(-2.5f, 0f, -2f), new Vector3(1f, 0f, -0.2f), 4.5f, 180f, 0.9f));

            Debug.Log($"[{Tag}] Fotos en {Path.GetFullPath(dir)}");
        }

        private static void Shot(string dir, string name, Vector3 focus, params System.Func<TelegraphShape>[] spawns)
        {
            var shapes = new TelegraphShape[spawns.Length];
            for (int i = 0; i < spawns.Length; i++)
            {
                shapes[i] = spawns[i]();
                shapes[i].Preview(i % 2 == 0 ? 0.6f : 0.35f);
            }

            // La cámara del juego: FOV 40, 55 grados, a (0, 12, -8) del caballero.
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            // Con el posprocesado del juego: el pueblo apagado le quita color a todo, también a los avisos.
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.SetPositionAndRotation(focus + new Vector3(0f, 12f, -8f), Quaternion.Euler(55f, 0f, 0f));
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            foreach (TelegraphShape s in shapes) if (s != null) s.Cancel();
        }
    }
}
