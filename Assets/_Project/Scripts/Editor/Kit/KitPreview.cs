using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools.Kit
{
    /// <summary>
    /// Fotos de revisión del kit: renderiza cada prefab de casas y props en vista isométrica (como las hojas de
    /// docs/arte/casas y docs/arte/props) y las guarda en Logs/KitRenders (fuera de Git), para compararlas con la
    /// referencia sin abrir el editor. Menú: The Last Beat > Kit > 7. Fotos de revisión.
    /// </summary>
    public static class KitPreview
    {
        /// <summary>Fotos del nivel vestido: vista general y tres zonas, con una cámara inclinada como la del juego.</summary>
        [MenuItem("The Last Beat/Kit/8. Fotos del nivel vestido (Logs/KitRenders)")]
        public static void RenderLevel()
        {
            string outDir = System.Environment.GetEnvironmentVariable("KIT_RENDER_DIR") ?? "Logs/KitRenders";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            var camGo = new GameObject("CamaraFotos");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.65f, 0.75f);
            cam.orthographic = true;
            var rt = new RenderTexture(1280, 960, 24);
            cam.targetTexture = rt;
            var shots = new (string name, Vector3 center, float size)[]
            {
                ("Nivel_General", new Vector3(0f, 0f, 6f), 62f),
                ("Nivel_Mercado", new Vector3(0f, 0f, -28f), 16f),
                ("Nivel_Patio", new Vector3(0f, 0f, 4f), 16f),
                ("Nivel_Plaza", new Vector3(0f, 0f, 44f), 18f),
            };
            foreach (var (name, center, size) in shots)
            {
                Vector3 dir = Quaternion.Euler(55f, 0f, 0f) * Vector3.forward;
                cam.transform.position = center - dir * 150f;
                cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                cam.orthographicSize = size;
                cam.farClipPlane = 400f;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Debug.Log($"[Kit] Fotos del nivel en {outDir} (la escena no se guarda).");
        }

        [MenuItem("The Last Beat/Kit/7. Fotos de revisión (Logs/KitRenders)")]
        public static void RenderAll()
        {
            string outDir = System.Environment.GetEnvironmentVariable("KIT_RENDER_DIR") ?? "Logs/KitRenders";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lightGo = new GameObject("Sol");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            var camGo = new GameObject("Camara");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.8f, 0.76f);
            cam.orthographic = true;
            var rt = new RenderTexture(720, 540, 24);
            cam.targetTexture = rt;

            int n = 0;
            foreach (string folder in new[] { "Assets/_Project/Prefabs/Environment/Casas", "Assets/_Project/Prefabs/Environment/Props" })
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    Renderer[] rs = inst.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
                    if (rs.Length == 0) { Object.DestroyImmediate(inst); continue; }
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    // Vista isométrica desde el frente-derecha y arriba (la fachada +Z queda a la vista).
                    Vector3 dir = Quaternion.Euler(35f, 225f, 0f) * Vector3.forward;
                    cam.transform.position = b.center - dir * (b.extents.magnitude * 3f + 5f);
                    cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    cam.orthographicSize = b.extents.magnitude * 0.62f + 0.2f;
                    cam.nearClipPlane = 0.1f;
                    cam.farClipPlane = b.extents.magnitude * 8f + 20f;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, prefab.name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    Object.DestroyImmediate(inst);
                    n++;
                }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Debug.Log($"[Kit] Fotos de revisión: {n} en {outDir}.");
        }
    }
}
