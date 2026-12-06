using System.IO;
using TheLastBeat.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Fotos del soldado, el arquero y el bruto en el mercado de Nivel1_v2, con sus avisos (tareas 55 y 56): una con la cámara del
    /// juego y otra de cerca. Menú The Last Beat > Enemigos > Fotos; salen en Logs/EnemigosRenders (o en ENEMIGOS_RENDER_DIR).
    /// No guarda la escena.
    /// </summary>
    public static class EnemyPreview
    {
        [MenuItem("The Last Beat/Enemigos/Fotos de soldado, arquero y bruto")]
        public static void Render()
        {
            if (!SetupUtils.NotPlaying("Enemigos")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Nivel1_v2.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();
            string dir = System.Environment.GetEnvironmentVariable("ENEMIGOS_RENDER_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs/EnemigosRenders";
            Directory.CreateDirectory(dir);

            var focus = new Vector3(0f, 0.02f, -33f);
            Place("Soldado", focus + new Vector3(-3f, 0f, 0f), 160f);
            Place("Arquero", focus + new Vector3(0f, 0f, 0.5f), 200f);
            Place("Bruto", focus + new Vector3(3.5f, 0f, 0f), 180f);
            TelegraphShape line = Telegraph.Line(focus + new Vector3(0f, 0f, 0.1f), Vector3.back, 7f, 0.6f, 0.8f);
            line.Preview(0.55f);
            TelegraphShape smash = Telegraph.Circle(focus + new Vector3(3.5f, 0f, -1.4f), 2.2f, 1.2f);
            smash.Preview(0.7f);

            Shot(dir, "1_camara_del_juego", focus + new Vector3(0f, 12f, -8f), Quaternion.Euler(55f, 0f, 0f), 40f);
            Shot(dir, "2_de_cerca", focus + new Vector3(0f, 3f, -6.5f), Quaternion.Euler(18f, 0f, 0f), 45f);
            Debug.Log($"[Enemigos] Fotos en {Path.GetFullPath(dir)}");
        }

        private static void Place(string name, Vector3 at, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/{name}.prefab");
            if (prefab == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }

        private static void Shot(string dir, string name, Vector3 position, Quaternion rotation, float fov)
        {
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.SetPositionAndRotation(position, rotation);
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
        }
    }
}
