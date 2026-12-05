using TheLastBeat.Companions;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.DebugTools;
using TheLastBeat.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Integra a Gromm, Brasa y Varkas en Nivel1_v2 SIN regenerar la escena (tarea 60): "Nivel v2 > 1. Construir" borra Generado y con
    /// él el vestido del kit. Este menú solo cambia lo necesario y es repetible:
    ///  · el tanque provisional (cápsula) se reemplaza por el prefab de Gromm, en el mismo sitio y apuntando al mismo lado,
    ///    y el Nivel1Director pasa a usarlo (queda defendiendo su punto hasta el rescate);
    ///  · Brasa entra en la escena junto a la bardo, desde el inicio;
    ///  · Varkas no necesita nada: ya está en Teniente.prefab, que es el del pool de la arena F2.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        /// <summary>
        /// Abre Nivel1_v2, pone la prueba de punta a punta (Nivel1V2Probe) y entra en Play. Resultado en Logs/nivel1_probe.txt.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Nivel1V2Builder.RunLevelProbe (con pantalla).
        /// </summary>
        public static void RunLevelProbe()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("Nivel1_Probe").AddComponent<Nivel1V2Probe>();
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("The Last Beat/Nivel v2/Integrar Brasa, Gromm y Varkas (sin regenerar)")]
        public static void IntegrateCompanions()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var director = SetupUtils.FindInScene<Nivel1Director>();
            if (director == null)
            {
                Debug.LogError($"[{Tag}] La escena no tiene Nivel1Director. Corre antes 1. Construir escena.");
                return;
            }

            // 1. Gromm en lugar del tanque provisional.
            string tankNote;
            var gromm = SetupUtils.FindInScene<GrommCompanion>();
            if (gromm != null) tankNote = "Gromm ya estaba";
            else
            {
                var old = SetupUtils.FindInScene<TankPlaceholder>();
                Transform parent = old != null ? old.transform.parent : SetupUtils.FindRoot("Nivel1_v2")?.transform;
                if (parent == null) parent = director.transform;
                GrommCompanion created = BuildTank(parent);
                if (created == null) return;
                if (old != null)
                {
                    created.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
                    Object.DestroyImmediate(old.gameObject);
                }

                SetupUtils.Set(director, "gromm", created);
                SetupUtils.Set(director, "tank", null);
                tankNote = "tanque provisional reemplazado por Gromm";
            }

            // 2. Brasa junto a la bardo.
            string brasaNote;
            if (SetupUtils.FindInScene<BrasaCompanion>() != null) brasaNote = "Brasa ya estaba";
            else
            {
                Transform parent = director.transform.parent != null ? director.transform.parent : director.transform;
                GameObject brasa = BuildBrasa(parent);
                if (brasa == null) return;
                brasaNote = "Brasa puesta en " + brasa.transform.position;
            }

            EditorUtility.SetDirty(director);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Integración: {tankNote}; {brasaNote}. Varkas ya va en Teniente.prefab. " +
                      "Siguiente: The Last Beat > Nivel v2 > 3. Validar nivel.");
        }
    }
}
