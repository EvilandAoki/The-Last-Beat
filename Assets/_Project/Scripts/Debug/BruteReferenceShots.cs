#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// La referencia para BruteShotsProbe: las mismas fotos del bruto tal como lo muestra Test_47_Personajes (con su pasarela de animaciones).
    /// Escribe Logs/bruto_fotos/ref_*.png. Comando: -batchmode -executeMethod TheLastBeat.DebugTools.BruteReferenceShots.Run (sin -quit).
    /// </summary>
    public class BruteReferenceShots : MonoBehaviour
    {
        private const string Folder = "Logs/bruto_fotos";
        private readonly StringBuilder report = new StringBuilder();

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test_47_Personajes.unity", OpenSceneMode.Single);
            new GameObject("BrutoRef_Probe").AddComponent<BruteReferenceShots>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            yield return null;
            BruteAttackVisual brute = FindFirstObjectByType<BruteAttackVisual>();
            // Fase de la animación y segundos dentro de ella en que se fotografía.
            var wanted = new Dictionary<BrutePhase, float> { { BrutePhase.ChargeWindup, 0.9f }, { BrutePhase.Charge, 0.3f }, { BrutePhase.Smash, 1.25f }, { BrutePhase.Crash, 0.25f } };
            BrutePhase last = BrutePhase.None;
            float since = 0f;
            Vector3 from = brute.transform.position;
            float t0 = Time.time;
            while (wanted.Count > 0 && Time.time - t0 < 90f)
            {
                yield return null;
                if (brute.Phase != last)
                {
                    if (last == BrutePhase.Charge)
                        report.AppendLine($"carga de referencia: {Vector3.Distance(from, brute.transform.position):0.0} m en {Time.time - since:0.00} s = {Vector3.Distance(from, brute.transform.position) / Mathf.Max(0.01f, Time.time - since):0.0} m/s");
                    last = brute.Phase;
                    since = Time.time;
                    from = brute.transform.position;
                }

                if (!wanted.TryGetValue(last, out float at) || Time.time - since < at) continue;
                wanted.Remove(last);
                Animator animator = brute.GetComponent<Animator>();
                report.AppendLine($"ref_{last}: velocidad del estado x{animator.GetCurrentAnimatorStateInfo(0).speed:0.00}");
                Shot("ref_" + last, brute.transform.position);
            }

            File.WriteAllText(Folder + "/referencia.txt", report.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 200f) return;
            File.WriteAllText(Folder + "/referencia.txt", report + "TIEMPO AGOTADO\n");
            EditorApplication.Exit(1);
        }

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
