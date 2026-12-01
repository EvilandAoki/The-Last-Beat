using System.IO;
using System.Linq;
using TheLastBeat.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta "pueblo apagado y pueblo vivo" (tarea 49) en Nivel1_v2: dos perfiles de Volume, dos Volumes globales y
    /// PuebloColor, que los cruza cuando empieza el final. Deja la cámara con el posprocesado activado. Repetible.
    /// </summary>
    public static class PuebloColorSetup
    {
        private const string Tag = "PuebloColor";
        private const string Folder = "Assets/_Project/Art/Environment/Pueblo/Volumes";
        private const string ApagadoPath = Folder + "/Pueblo_Apagado.asset";
        private const string VivoPath = Folder + "/Pueblo_Vivo.asset";

        [MenuItem("The Last Beat/Nivel v2/Volumen del pueblo (apagado y vivo)")]
        public static void Setup()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            VolumeProfile apagado = Profile(ApagadoPath, p =>
            {
                // Pueblo en silencio: casi sin color, un poco más oscuro y frío, con viñeta.
                var color = p.Add<ColorAdjustments>(true);
                color.saturation.Override(-65f);
                color.postExposure.Override(-0.3f);
                color.contrast.Override(-8f);
                color.colorFilter.Override(new Color(0.88f, 0.92f, 1f));
                var vignette = p.Add<Vignette>(true);
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.45f);
            });
            VolumeProfile vivo = Profile(VivoPath, p =>
            {
                // Pueblo liberado: a todo color, cálido y con brillo en las antorchas y los faroles.
                var color = p.Add<ColorAdjustments>(true);
                color.saturation.Override(10f);
                color.postExposure.Override(0.1f);
                color.contrast.Override(8f);
                color.colorFilter.Override(new Color(1f, 0.96f, 0.88f));
                var bloom = p.Add<Bloom>(true);
                bloom.intensity.Override(0.6f);
                bloom.threshold.Override(1f);
            });

            var scene = EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            var old = Object.FindAnyObjectByType<PuebloColor>(FindObjectsInactive.Include);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("PuebloColor");
            var parent = GameObject.Find("Nivel1_v2");
            if (parent != null) root.transform.SetParent(parent.transform, false);
            Volume a = AddVolume(root.transform, "Volume_Apagado", apagado, 10f, 1f);
            Volume v = AddVolume(root.transform, "Volume_Vivo", vivo, 11f, 0f);
            var color2 = root.AddComponent<PuebloColor>();
            var so = new SerializedObject(color2);
            so.FindProperty("apagado").objectReferenceValue = a;
            so.FindProperty("vivo").objectReferenceValue = v;
            so.FindProperty("director").objectReferenceValue = Object.FindAnyObjectByType<Nivel1Director>(FindObjectsInactive.Include);
            so.ApplyModifiedPropertiesWithoutUndo();

            int cameras = 0;
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (!data.renderPostProcessing) { data.renderPostProcessing = true; cameras++; }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[{Tag}] Listo: Volume apagado (peso 1) y vivo (peso 0); se cruzan en 4 s con Nivel1Director.FinaleStarted. " +
                      $"Posprocesado activado en {cameras} cámara(s).");
        }

        private static VolumeProfile Profile(string path, System.Action<VolumeProfile> fill)
        {
            SetupUtils.EnsureFolder(Folder);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            foreach (VolumeComponent c in profile.components.ToArray())
            {
                profile.Remove(c.GetType());
                Object.DestroyImmediate(c, true);
            }
            fill(profile);
            foreach (VolumeComponent c in profile.components)
                if (!AssetDatabase.IsSubAsset(c)) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Volume AddVolume(Transform parent, string name, VolumeProfile profile, float priority, float weight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = weight;
            volume.sharedProfile = profile;
            return volume;
        }

        /// <summary>Fotos de la plaza con el pueblo apagado y vivo (Logs/KitRenders), para comparar sin abrir el editor.</summary>
        [MenuItem("The Last Beat/Nivel v2/Fotos del pueblo apagado y vivo (Logs/KitRenders)")]
        public static void Photos()
        {
            string outDir = System.Environment.GetEnvironmentVariable("KIT_RENDER_DIR") ?? "Logs/KitRenders";
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            var color = Object.FindAnyObjectByType<PuebloColor>();
            if (color == null) { Debug.LogError($"[{Tag}] Corre primero 'Volumen del pueblo'."); return; }
            var camGo = new GameObject("CamaraFotos");
            var cam = camGo.AddComponent<Camera>();
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.65f, 0.75f);
            Vector3 dir = Quaternion.Euler(55f, 0f, 0f) * Vector3.forward;
            cam.transform.position = new Vector3(0f, 0f, 30f) - dir * 60f;
            cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            cam.fieldOfView = 40f;
            cam.farClipPlane = 300f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            foreach (var (name, mix) in new[] { ("Pueblo_Apagado", 0f), ("Pueblo_Vivo", 1f) })
            {
                color.Aplicar(mix);
                VolumeManager.instance.Update(cam.transform, ~0);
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
            Debug.Log($"[{Tag}] Fotos en {outDir} (la escena no se guarda).");
        }
    }
}
