#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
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

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Fotos de los efectos de estado en Test_Fase2 con una cámara cenital como la del juego: un enemigo de cada tipo aturdido y
    /// ralentizado, y Lira silenciada. Apunta dónde queda cada Anclaje_Cabeza y si el bruto enseña además sus propias estrellas.
    /// Escribe Logs/estados_fotos/. Comando: -batchmode -executeMethod TheLastBeat.DebugTools.StatusShotsProbe.Run (sin -quit).
    /// </summary>
    public class StatusShotsProbe : MonoBehaviour
    {
        private const string Folder = "Logs/estados_fotos";
        private readonly StringBuilder report = new StringBuilder();

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test_Fase2.unity", OpenSceneMode.Single);
            new GameObject("EstadosFotos_Probe").AddComponent<StatusShotsProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None))
                if (brain.GetComponent<BardCompanion>() == null) brain.gameObject.SetActive(false);
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false;
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            bard.AddMoveLock();

            string[] names = { "Soldado", "Arquero", "Bruto", "Teniente" };
            var enemies = new EnemySoldier[names.Length];
            Vector3 row = knight.transform.position + new Vector3(-4.5f, 0f, 6f);
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/{names[i]}.prefab");
                Vector3 at = row + new Vector3(3f * i, 0f, 0f);
                GameObject go = Instantiate(prefab, at, Quaternion.LookRotation(Vector3.back));
                enemies[i] = go.GetComponent<EnemySoldier>();
                enemies[i].ResetForSpawn(at, Quaternion.LookRotation(Vector3.back));
                enemies[i].Health.SetMaxHealth(100000f, true);
                if (go.TryGetComponent(out ArcherAttack archer)) archer.AutoAttack = false;
                if (go.TryGetComponent(out BruteAttack brute)) brute.AutoAttack = false;
                if (go.TryGetComponent(out Varkas varkas)) varkas.AutoAttack = false;
                enemies[i].AddHold(); // que no se muevan de la fila
            }

            yield return new WaitForSeconds(0.5f);
            Anchor("Knight", knight.transform);
            Anchor("Bardo", bard.transform);
            for (int i = 0; i < names.Length; i++) Anchor(names[i], enemies[i].transform);
            Vector3 centre = row + new Vector3(4.5f, 1.2f, 0.3f);

            // Aturdidos, y Lira silenciada.
            foreach (EnemySoldier e in enemies) e.Stun(6f);
            bard.GetComponent<SongBuff>().Silence(6f);
            yield return new WaitForSeconds(1.2f);
            report.AppendLine("estrellas propias del bruto encendidas: " + OwnStars());
            for (int i = 0; i < names.Length; i++) report.AppendLine($"{names[i]}: efectos de estado colgando = {enemies[i].GetComponentsInChildren<PooledEffect>().Length}");
            report.AppendLine($"Lira: efectos colgando = {bard.GetComponentsInChildren<PooledEffect>().Length}");
            Shot("aturdidos", centre, 0.75f);
            Shot("lira_silenciada", bard.transform.position + Vector3.up, 0.45f);

            // Ralentizados.
            yield return new WaitForSeconds(6.5f);
            foreach (EnemySoldier e in enemies) e.GetComponent<StatusEffects>().Slow(0.5f, 5f);
            yield return new WaitForSeconds(1.2f);
            Shot("ralentizados", centre, 0.75f);

            File.WriteAllText(Folder + "/informe.txt", report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 200f) return;
            File.WriteAllText(Folder + "/informe.txt", report + "TIEMPO AGOTADO\n");
            EditorApplication.Exit(1);
        }

        private void Anchor(string name, Transform who)
        {
            int count = 0;
            float height = 0f;
            foreach (Transform t in who.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != StatusEffectVfx.AnchorName) continue;
                count++;
                height = t.position.y - who.position.y;
            }

            report.AppendLine($"{name}: anclas {count}, a {height:0.00} m");
        }

        private static string OwnStars()
        {
            var field = typeof(BruteChargeVfx).GetField("starsRoot", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (BruteChargeVfx vfx in FindObjectsByType<BruteChargeVfx>(FindObjectsSortMode.None))
                if (field.GetValue(vfx) is Transform stars && stars != null && stars.gameObject.activeInHierarchy) return "SÍ (dobles)";
            return "no";
        }

        private static void Shot(string name, Vector3 look, float zoom)
        {
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.position = look + new Vector3(0f, 13f, -10f) * zoom;
            go.transform.LookAt(look);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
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
