using TheLastBeat.Level;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Pone el modelo de las aldeanas (Prefabs/Modelos/Aldeano.prefab, tarea 45) en los 8 aldeanos de Nivel1_v2 SIN regenerar
    /// la escena: "Nivel v2 > 1. Construir" borra Generado y con él el vestido del kit. Este menú es repetible:
    ///  · quita la cápsula (hijo "Modelo") y los cuernos de cada VillagerPlaceholder y pone el prefab como nuevo hijo "Modelo";
    ///  · no toca el nombre, el orden entre hermanos (VillagerLook elige color y celebración con él), el NavMeshAgent ni al director;
    ///  · los que ya llevan el modelo se saltan.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        [MenuItem("The Last Beat/Nivel v2/Integrar aldeanas (sin regenerar)")]
        public static void IntegrateVillagers()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var villagers = SetupUtils.FindAllInScene<VillagerPlaceholder>();
            if (villagers.Count == 0)
            {
                Debug.LogError($"[{Tag}] La escena no tiene aldeanos. Corre antes 1. Construir escena.");
                return;
            }

            int changed = 0;
            int already = 0;
            foreach (VillagerPlaceholder villager in villagers)
            {
                Transform root = villager.transform;
                if (root.GetComponentInChildren<VillagerLook>(true) != null)
                {
                    already++;
                    continue;
                }

                // La cápsula provisional y sus cuernos.
                foreach (string provisional in new[] { "Modelo", "Cuerno_I", "Cuerno_D" })
                {
                    Transform old = root.Find(provisional);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }

                if (TryModelo("Aldeano", root, villager.gameObject.layer) == null)
                {
                    Debug.LogError($"[{Tag}] Falta {ModelosFolder}/Aldeano.prefab (¿LFS sin bajar?). {root.name} se queda sin modelo.");
                    return;
                }

                root.localScale = Vector3.one; // la cápsula iba a 0,8 / 0,9 / 0,8
                EditorUtility.SetDirty(villager);
                changed++;
            }

            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Aldeanas: {changed} con el modelo nuevo, {already} ya lo tenían. " +
                      "Siguiente: The Last Beat > Nivel v2 > 3. Validar nivel.");
        }
    }
}
