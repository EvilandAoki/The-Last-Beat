using System.Collections.Generic;
using TheLastBeat.Characters;
using TheLastBeat.Enemies;
using TheLastBeat.Feedback;
using TheLastBeat.Feedback;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Pone los modelos de la línea C (Prefabs/Modelos/*) en los prefabs de juego de la fase 2: Brasa y Gromm (hijo «Modelo»),
    /// y el arquero, el bruto y el teniente de Varkas (variantes del soldado: el soldado heredado se apaga y el modelo nuevo entra
    /// como hijo «Modelo»). Se puede repetir las veces que haga falta. No toca el arte de Kevin: solo los prefabs de juego.
    ///
    /// Los anclajes de efectos que el código busca por nombre (Anclaje_PuntaBaculo para la Chispa) se cuelgan del punto del modelo
    /// (el cristal del báculo), así que la chispa sale de donde está el cristal en cada cuadro.
    /// </summary>
    public static class Fase2ModelIntegration
    {
        private const string Tag = "Fase2ModelIntegration";
        private const string ModelsFolder = "Assets/_Project/Prefabs/Modelos";
        private const string ModelChild = "Modelo";
        private const string SoldierChild = "Modelo_Soldado";

        [MenuItem("The Last Beat/Fase 2/12. Montar los modelos de Kevin en los prefabs de juego")]
        public static void MountAll()
        {
            bool ok = true;

            ok &= MountCompanion("Assets/_Project/Prefabs/Heroes/Brasa.prefab", "Brasa", new Dictionary<string, string>
            {
                { "Anclaje_PuntaBaculo", "Cristal" },
            }, headHeight: 2.0f);

            ok &= MountCompanion("Assets/_Project/Prefabs/Heroes/Gromm.prefab", "Gromm", new Dictionary<string, string>
            {
                { "Anclaje_PunoIzq", "PunoIzq" },
                { "Anclaje_PunoDer", "PunoDer" },
            }, headHeight: 2.6f);

            ok &= MountEnemy("Assets/_Project/Prefabs/Enemies/Arquero.prefab", "Arquero", "Arco");
            ok &= MountEnemy("Assets/_Project/Prefabs/Enemies/Bruto.prefab", "Bruto", "Maza");
            ok &= MountEnemy("Assets/_Project/Prefabs/Enemies/Teniente.prefab", "Varkas", null);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(ok ? $"[{Tag}] Modelos montados en Brasa, Gromm, Arquero, Bruto y Teniente (Varkas)."
                         : $"[{Tag}] Algún modelo no se pudo montar: mira los errores de arriba.");
        }

        /// <summary>
        /// Registra en Build Profiles el recorrido del juego: menú, prólogo, nivel y epílogo. Sin el prólogo, Jugar falla con
        /// «La escena 'Prologo' no está en Build Profiles». Repetible: no duplica ni toca las demás escenas que ya estén.
        /// </summary>
        [MenuItem("The Last Beat/Fase 2/13. Registrar las escenas del juego en Build Profiles")]
        public static void RegisterGameScenes()
        {
            string[] flow =
            {
                "Assets/_Project/Scenes/MainMenu.unity", "Assets/_Project/Scenes/Prologo.unity",
                "Assets/_Project/Scenes/Nivel1_v2.unity", "Assets/_Project/Scenes/Epilogo.unity"
            };
            for (int i = 0; i < flow.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(flow[i]) == null) { Debug.LogError($"[{Tag}] Falta la escena {flow[i]}."); continue; }
                SetupUtils.EnsureInBuild(flow[i], i);
            }

            var names = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes) names.Add((scene.enabled ? "" : "(apagada) ") + System.IO.Path.GetFileNameWithoutExtension(scene.path));
            Debug.Log($"[{Tag}] Build Profiles: {string.Join(" > ", names)}");
        }

        // ---------------------------------------------------------------- Brasa y Gromm

        private static bool MountCompanion(string gamePath, string modelName, Dictionary<string, string> anchorSockets, float headHeight)
        {
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{modelName}.prefab");
            if (modelPrefab == null) { Debug.LogError($"[{Tag}] Falta {ModelsFolder}/{modelName}.prefab."); return false; }

            GameObject root = PrefabUtility.LoadPrefabContents(gamePath);
            try
            {
                // Los anclajes que ya colgaban de un montaje anterior vuelven a la raíz antes de quitar el modelo viejo.
                foreach (string anchorName in anchorSockets.Keys)
                {
                    Transform anchor = ModelSetupUtils.FindDeep(root.transform, anchorName);
                    if (anchor != null && anchor.parent != root.transform) anchor.SetParent(root.transform, true);
                }

                Transform old = root.transform.Find(ModelChild);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, root.transform);
                model.name = ModelChild;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                model.transform.SetAsFirstSibling();

                foreach (var pair in anchorSockets)
                {
                    Transform anchor = root.transform.Find(pair.Key);
                    Transform socket = ModelSetupUtils.FindDeep(model.transform, pair.Value);
                    if (anchor == null) continue;
                    if (socket == null) { Debug.LogWarning($"[{Tag}] {modelName}: el modelo no trae «{pair.Value}»; «{pair.Key}» se queda en su sitio."); continue; }
                    anchor.SetParent(socket, false);
                    anchor.localPosition = Vector3.zero;
                    anchor.localRotation = Quaternion.identity;
                }

                Transform head = root.transform.Find("Anclaje_Cabeza");
                if (head != null) head.localPosition = new Vector3(0f, headHeight, 0f);

                ConfigureEffects(model);
                ClearHitFlash(root);
                PrefabUtility.SaveAsPrefabAsset(root, gamePath);
                Debug.Log($"[{Tag}] {modelName}: modelo montado en {gamePath}.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- Arquero, bruto y Varkas (variantes del soldado)

        private static bool MountEnemy(string gamePath, string modelName, string provisionalWeapon)
        {
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{modelName}.prefab");
            if (modelPrefab == null) { Debug.LogError($"[{Tag}] Falta {ModelsFolder}/{modelName}.prefab."); return false; }

            GameObject root = PrefabUtility.LoadPrefabContents(gamePath);
            try
            {
                EnemySoldier soldier = root.GetComponent<EnemySoldier>();
                if (soldier == null) { Debug.LogError($"[{Tag}] {gamePath} no tiene EnemySoldier."); return false; }

                // Fuera el montaje anterior de esta misma rutina y apagado el soldado que hereda de Soldado.prefab.
                Transform old = root.transform.Find(ModelChild);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                Transform soldierModel = root.transform.Find(SoldierChild);
                if (soldierModel != null) soldierModel.gameObject.SetActive(false);
                if (provisionalWeapon != null)
                {
                    Transform weapon = root.transform.Find(provisionalWeapon);
                    if (weapon != null) weapon.gameObject.SetActive(false);
                }

                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, root.transform);
                model.name = ModelChild;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                // El prefab de juego lleva escala (bruto 1,5; teniente 1,3): el modelo de Kevin ya viene a su tamaño, así que la anula.
                Vector3 s = root.transform.localScale;
                model.transform.localScale = new Vector3(Safe(1f / s.x), Safe(1f / s.y), Safe(1f / s.z));

                Animator animator = model.GetComponent<Animator>();
                if (root.GetComponent<InheritedModelCleanup>() == null) root.AddComponent<InheritedModelCleanup>();
                SerializedObject soldierObject = new SerializedObject(soldier);
                SerializedProperty animatorProperty = soldierObject.FindProperty("animator");
                if (animatorProperty != null) animatorProperty.objectReferenceValue = animator;
                soldierObject.ApplyModifiedPropertiesWithoutUndo();

                CharacterAnimationBridge bridge = root.GetComponent<CharacterAnimationBridge>();
                if (bridge != null)
                {
                    var bridgeObject = new SerializedObject(bridge);
                    SerializedProperty bridgeAnimator = bridgeObject.FindProperty("animator");
                    if (bridgeAnimator != null) bridgeAnimator.objectReferenceValue = animator;
                    bridgeObject.ApplyModifiedPropertiesWithoutUndo();
                }

                ConfigureEffects(model);
                ClearHitFlash(root);
                PrefabUtility.SaveAsPrefabAsset(root, gamePath);
                Debug.Log($"[{Tag}] {modelName}: modelo montado en {gamePath} (escala del modelo {model.transform.localScale}).");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Los efectos de Kevin vienen listos para verse solos en Test_47_Personajes. En el juego el código les dice dónde apuntar
        /// (los componentes de cada personaje) y los avisos del suelo los dibuja A1 (Telegraph), así que se apagan los suyos.
        /// Son cambios del prefab de juego sobre su instancia del modelo: el prefab de Kevin no se toca.
        /// </summary>
        private static void ConfigureEffects(GameObject model)
        {
            // Avisos del suelo que ya dibuja A1.
            SetFlag<BruteSmashVfx>(model, "drawWarning", false);
            SetFlag<BruteChargeVfx>(model, "drawWarning", false);
            SetFlag<VarkasSweepVfx>(model, "drawWarning", false);
            SetFlag<VarkasLungeVfx>(model, "drawWarning", false);
            SetFlag<VarkasLeapVfx>(model, "drawWarning", false);

            // La marca de provocados la pone el código (Mark), no la animación.
            SetFlag<GrommTauntMarkVfx>(model, "playWithAnimation", false);

            // El arquero conserva la flecha, el aviso y la lluvia de A1/Alejandro: los efectos de Kevin quedan quietos.
            SetFlag<ArcherAimedShotVfx>(model, "playWithAnimation", false);
            SetFlag<ArcherArrowRainVfx>(model, "playWithAnimation", false);
            SetFlag<ArcherArrowRainVfx>(model, "drawRing", false);
        }

        private static void SetFlag<T>(GameObject model, string field, bool value) where T : Component
        {
            foreach (T component in model.GetComponentsInChildren<T>(true))
            {
                var serialized = new SerializedObject(component);
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) { Debug.LogWarning($"[{Tag}] {typeof(T).Name} no tiene el campo «{field}»."); continue; }
                property.boolValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static float Safe(float v) => float.IsInfinity(v) || float.IsNaN(v) ? 1f : v;

        /// <summary>El destello al recibir daño busca solo las mallas cuando su lista está vacía.</summary>
        private static void ClearHitFlash(GameObject root)
        {
            HitFlash flash = root.GetComponent<HitFlash>();
            if (flash == null) return;
            var flashObject = new SerializedObject(flash);
            SerializedProperty list = flashObject.FindProperty("renderers");
            if (list == null) return;
            list.arraySize = 0;
            flashObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
