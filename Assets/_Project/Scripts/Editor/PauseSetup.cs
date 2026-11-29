using TheLastBeat.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Menú de pausa (tarea 64). Menú The Last Beat/Menús/Añadir menú de pausa a Pueblo y Test_Combo: pone el objeto
    /// "Pausa" con PauseMenuUI en las dos escenas de juego. Encuentra solo a LevelFlow y al lector de entrada.
    /// Es repetible. El tema y el volumen salen de Arte > 5. Crear tema de UI.
    /// </summary>
    public static class PauseSetup
    {
        private const string Tag = "PauseSetup";
        private const string RootName = "Pausa";
        private const string TestScenePath = "Assets/_Project/Scenes/Test_Combo.unity";

        [MenuItem("The Last Beat/Menús/Añadir menú de pausa a Pueblo y Test_Combo (tarea 64)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            int done = 0;
            foreach (string path in new[] { SetupUtils.PuebloPath, TestScenePath })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogWarning($"[{Tag}] No existe {path}.");
                    continue;
                }

                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GameObject root = SetupUtils.GetOrCreateRoot(RootName);
                SetupUtils.GetOrAdd<PauseMenuUI>(root);
                SetupUtils.SaveScene();
                done++;
            }

            Debug.Log($"[{Tag}] Pausa añadida en {done} escena(s). Prueba con Esc en Play.");
        }
    }
}
