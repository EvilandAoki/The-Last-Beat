#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Tiempos y gestos de la bardo (#120): la Nota, el Golpe de bajo y la Pista de baile. Apunta cuándo avisa BardActionMoments y cuándo
    /// ocurre cada efecto, la altura de los pies y la cadera en cada instante, y guarda una secuencia de fotos de cada gesto.
    /// Escribe Logs/bardo/. Comando: -batchmode -executeMethod TheLastBeat.DebugTools.BardTimingProbe.Run (sin -quit).
    /// </summary>
    public class BardTimingProbe : MonoBehaviour
    {
        private const string Folder = "Logs/bardo";
        private readonly StringBuilder report = new StringBuilder();
        private BardCompanion bard;
        private Transform leftFoot, rightFoot, hips;
        private float t0;
        private readonly StringBuilder trace = new StringBuilder();

        private static AnimatorStateInfo Info(Animator animator)
        {
            foreach (string layer in new[] { "Ataque", "Habilidades" })
            {
                int i = animator.GetLayerIndex(layer);
                if (animator.IsInTransition(i) && Action(animator.GetNextAnimatorStateInfo(i))) return animator.GetNextAnimatorStateInfo(i);
                if (Action(animator.GetCurrentAnimatorStateInfo(i))) return animator.GetCurrentAnimatorStateInfo(i);
            }

            return default;
        }

        private static bool Action(AnimatorStateInfo s) => s.IsName("Note") || s.IsName("BassDrop") || s.IsName("DanceFloor");

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Test_Fase2.unity", OpenSceneMode.Single);
            new GameObject("Bardo_Probe").AddComponent<BardTimingProbe>();
            EditorApplication.EnterPlaymode();
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            Time.captureDeltaTime = 1f / 60f;
            yield return new WaitForSeconds(1f);
            foreach (CompanionBrain brain in FindObjectsByType<CompanionBrain>(FindObjectsSortMode.None))
                if (brain.GetComponent<BardCompanion>() == null) brain.gameObject.SetActive(false);
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.enabled = false;
            bard = FindFirstObjectByType<BardCompanion>();
            bard.AddMoveLock();
            Animator animator = bard.GetComponentInChildren<Animator>();
            // En batchmode ninguna cámara dibuja sola: con CullUpdateTransforms los huesos solo se moverían a ratos y las medidas mentirían.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("LeftFoot")) leftFoot = t;
                if (t.name.EndsWith("RightFoot")) rightFoot = t;
                if (t.name.EndsWith("Hips")) hips = t;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Soldado.prefab");
            Vector3 at = bard.transform.position + bard.transform.forward * 2.5f;
            var dummy = Instantiate(prefab, at, Quaternion.identity).GetComponent<EnemySoldier>();
            dummy.ResetForSpawn(at, Quaternion.LookRotation(-bard.transform.forward));
            dummy.SuppressOwnAttacks = true;
            dummy.AddHold();
            dummy.Health.SetMaxHealth(100000f, true);
            dummy.Health.Damaged += (h, info) => report.AppendLine($"   t={Time.time - t0:0.00} DAÑO {info.Amount:0} al soldado");

            var moments = bard.GetComponent<BardActionMoments>();
            moments.Started += a => report.AppendLine($"   t={Time.time - t0:0.00} empieza la animación de {a}");
            // Se lee dentro del propio aviso (LateUpdate, con el Animator ya avanzado): es la pose que se ve cuando sale el efecto.
            moments.Hit += a =>
            {
                report.AppendLine($"   t={Time.time - t0:0.00} INSTANTE de {a}: pie izq {leftFoot.position.y - bard.transform.position.y:0.00}, pie der {rightFoot.position.y - bard.transform.position.y:0.00}, cadera {hips.position.y - bard.transform.position.y:0.00}");
                Shot("instante_" + a, bard.transform);
            };
            var note = bard.GetComponent<BardBasicAttack>();
            note.Fired += (from, dir, speed, range) => report.AppendLine($"   t={Time.time - t0:0.00} sale la nota (altura {from.y - bard.transform.position.y:0.00} m)");
            var caster = bard.GetComponent<BardAbilityCaster>();
            var bass = bard.GetComponent<BassDropAbility>();
            var floor = bard.GetComponent<DanceFloorAbility>();
            if (bass != null) bass.Dropped += (c, r) => report.AppendLine($"   t={Time.time - t0:0.00} sale la onda del Golpe de bajo (radio {r:0.0} m)");
            if (floor != null) floor.Opened += (c, r, s) => report.AppendLine($"   t={Time.time - t0:0.00} se abre la pista (radio {r:0.0} m)");
            yield return new WaitForSeconds(0.5f);

            yield return Act("nota", 0.8f, 0.04f, () => note.TryAttack(dummy.transform));
            yield return Act("golpe_de_bajo", 1.3f, 0.07f, () => Use(caster, bass));
            yield return Act("pista_de_baile", 1.5f, 0.08f, () => Use(caster, floor));

            File.WriteAllText(Folder + "/informe.txt", report.ToString());
            File.WriteAllText(Folder + "/cuadros.csv", trace.ToString());
            EditorApplication.Exit(0);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < 220f) return;
            File.WriteAllText(Folder + "/informe.txt", report + "TIEMPO AGOTADO\n");
            EditorApplication.Exit(1);
        }

        private static bool Use(BardAbilityCaster caster, BardAbility ability)
        {
            for (int i = 0; i < 4; i++)
                if (caster.GetAbility(i) == ability && ability != null) return caster.TryUse(i);
            return false;
        }

        private IEnumerator Act(string name, float seconds, float every, System.Func<bool> start)
        {
            yield return new WaitForSeconds(1.2f);
            report.AppendLine($"=== {name} ===");
            float floorY = bard.transform.position.y;
            t0 = Time.time;
            report.AppendLine($"   lanzada: {start()}");
            float next = 0f;
            for (float t = 0f; t < seconds; t = Time.time - t0)
            {
                yield return null;
                t = Time.time - t0;
                // Cuadro a cuadro: altura de los pies y la cadera y, en la capa de la acción, la fracción del clip.
                AnimatorStateInfo info = Info(bard.GetComponentInChildren<Animator>());
                trace.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1:0.000};{2:0.000};{3:0.000};{4:0.000};{5:0.000}",
                    name, t, leftFoot.position.y - floorY, rightFoot.position.y - floorY, hips.position.y - floorY, info.normalizedTime));
                if (t < next) continue;
                next = t + every;
                report.AppendLine($"      t={t:0.00} pie izq {leftFoot.position.y - floorY:0.00}  pie der {rightFoot.position.y - floorY:0.00}  cadera {hips.position.y - floorY:0.00}");
                Shot($"{name}_{(int)Mathf.Round(t * 100f):000}", bard.transform);
            }
        }

        // Tres cuartos desde delante, para ver las manos, el laúd y los pies.
        private static void Shot(string name, Transform who)
        {
            Vector3 look = who.position + Vector3.up * 0.95f;
            var go = new GameObject("CamaraFoto");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 32f;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.transform.position = look + (who.forward + who.right * 0.9f).normalized * 5f + Vector3.up * 1.1f;
            go.transform.LookAt(look);
            var rt = new RenderTexture(420, 360, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(420, 360, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 420, 360), 0, 0);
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
