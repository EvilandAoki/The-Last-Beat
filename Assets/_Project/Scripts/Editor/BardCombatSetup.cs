using System.Collections.Generic;
using System.Linq;
using TheLastBeat.Audio;
using TheLastBeat.Characters;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Feedback;
using TheLastBeat.UI;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Instala el combate de la bardo y sus extras. Menú: The Last Beat/Bardo/Instalar combate.
    ///  1. Bardo.prefab: la Nota, las dos habilidades, su animación (AbilityAnimationBridge), la IA de combate y sus
    ///     efectos (BardVfxSetup). Los triggers Note,
    ///     BassDrop y DanceFloor y las capas "Ataque" y "Habilidades" ya vienen en Bard.controller (BardModelSetup).
    ///  2. Destello al recibir daño (héroes en rojo, soldado en blanco), pasos, latido del aura y sonido de botones.
    ///  3. Vuelve a montar el audio en Pueblo para asignar los sonidos de la bardo (AudioSetup).
    /// Requiere "Bardo: montar el modelo", que además llama a InstallBard al terminar. Es repetible: no duplica componentes.
    /// </summary>
    public static class BardCombatSetup
    {
        private const string Tag = "BardCombatSetup";
        private const string DataFolder = "Assets/_Project/ScriptableObjects/Abilities/Bard";
        private const string BardPrefabPath = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string KnightPrefabPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string SoldierPrefabPath = "Assets/_Project/Prefabs/Enemies/Soldado.prefab";
        private const string AuraPrefabPath = "Assets/_Project/VFX/Prefabs/VFX_AuraCancion.prefab";
        private const string ThemePath = "Assets/_Project/Resources/UiTheme.asset";
        private const string SfxFolder = "Assets/_Project/Audio/SFX/";

        [MenuItem("The Last Beat/Bardo/Instalar combate")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!InstallBard()) return;

            InstallHitFlash(BardPrefabPath, new Color(1f, 0.2f, 0.2f));
            InstallHitFlash(KnightPrefabPath, new Color(1f, 0.2f, 0.2f));
            InstallHitFlash(SoldierPrefabPath, Color.white);
            InstallFootsteps(BardPrefabPath);
            InstallFootsteps(KnightPrefabPath);
            EditPrefab(AuraPrefabPath, root => GetOrAdd<BeatPulse>(root));
            InstallUiSounds();
            AssetDatabase.SaveAssets();

            AudioSetup.Run();
            Debug.Log($"[{Tag}] Listo: combate de la bardo, efectos, destellos, pasos y sonidos instalados.");
        }

        /// <summary>Conecta en Bardo.prefab la Nota, las habilidades, la IA de combate y los efectos. Lo llama también "Bardo: montar el modelo".</summary>
        internal static bool InstallBard()
        {
            var bassData = AssetDatabase.LoadAssetAtPath<BassDropAbilityData>(DataFolder + "/Ability_GolpeDeBajo.asset");
            var floorData = AssetDatabase.LoadAssetAtPath<DanceFloorAbilityData>(DataFolder + "/Ability_PistaDeBaile.asset");
            if (bassData == null || floorData == null || AssetDatabase.LoadAssetAtPath<GameObject>(BardPrefabPath) == null)
            {
                Debug.LogError($"[{Tag}] Faltan los datos de las habilidades ({DataFolder}) o Bardo.prefab.");
                return false;
            }

            bool mounted = false;
            EditPrefab(BardPrefabPath, root => mounted = SetupPrefab(root, bassData, floorData));
            return mounted;
        }

        // ---------------------------------------------------------------- Animator

        // ---------------------------------------------------------------- Prefab

        private static bool SetupPrefab(GameObject bard, BassDropAbilityData bassData, DanceFloorAbilityData floorData)
        {
            var companion = bard.GetComponent<BardCompanion>();
            Animator animator = bard.GetComponentInChildren<Animator>(true);
            if (companion == null || animator == null)
            {
                Debug.LogError($"[{Tag}] Bardo.prefab no tiene BardCompanion o Animator. Ejecuta antes The Last Beat > Arte > Bardo: montar el modelo.");
                return false;
            }

            var health = bard.GetComponent<Health>();
            BardActionMoments moments = GetOrAdd<BardActionMoments>(bard);
            SetupUtils.Set(moments, "animator", animator);

            BassDropAbility bass = GetOrAdd<BassDropAbility>(bard);
            SetupUtils.Set(bass, "data", bassData);
            SetupUtils.Set(bass, "moments", moments);

            DanceFloorAbility floor = GetOrAdd<DanceFloorAbility>(bard);
            SetupUtils.Set(floor, "data", floorData);
            SetupUtils.Set(floor, "moments", moments);

            BardAbilityCaster caster = GetOrAdd<BardAbilityCaster>(bard);
            SetupUtils.Set(caster, "health", health);
            var serialized = new SerializedObject(caster);
            SerializedProperty slots = serialized.FindProperty("slots");
            slots.arraySize = 2;
            slots.GetArrayElementAtIndex(0).objectReferenceValue = bass;
            slots.GetArrayElementAtIndex(1).objectReferenceValue = floor;
            serialized.ApplyModifiedProperties();

            BardBasicAttack attack = GetOrAdd<BardBasicAttack>(bard);
            SetupUtils.Set(attack, "animator", animator);
            SetupUtils.Set(attack, "moments", moments);
            SetupUtils.Set(attack, "companion", companion);
            SetupUtils.Set(attack, "caster", caster);
            SetupUtils.Set(attack, "health", health);

            BardCombatAI brain = GetOrAdd<BardCombatAI>(bard);
            SetupUtils.Set(brain, "companion", companion);
            SetupUtils.Set(brain, "caster", caster);
            SetupUtils.Set(brain, "attack", attack);
            SetupUtils.Set(brain, "health", health);

            // Los triggers BassDrop y DanceFloor salen cuando empieza cada habilidad. Sin esto la habilidad funciona,
            // pero la bardo no se mueve: BardActionMoments solo lee el Animator, no lo dispara.
            AbilityAnimationBridge animationBridge = GetOrAdd<AbilityAnimationBridge>(bard);
            SetupUtils.Set(animationBridge, "animator", animator);
            var bridgeObject = new SerializedObject(animationBridge);
            SerializedProperty bridgeEntries = bridgeObject.FindProperty("entries");
            bridgeEntries.arraySize = 2;
            SetBridgeEntry(bridgeEntries.GetArrayElementAtIndex(0), bass, "BassDrop");
            SetBridgeEntry(bridgeEntries.GetArrayElementAtIndex(1), floor, "DanceFloor");
            bridgeObject.ApplyModifiedProperties();

            return BardVfxSetup.Mount(bard, animator, moments);
        }

        private static void SetBridgeEntry(SerializedProperty entry, BardAbility ability, string trigger)
        {
            entry.FindPropertyRelative("ability").objectReferenceValue = ability;
            entry.FindPropertyRelative("trigger").stringValue = trigger;
            entry.FindPropertyRelative("finishedTrigger").stringValue = "";
        }

        // ---------------------------------------------------------------- Extras

        private static void InstallHitFlash(string prefabPath, Color color)
        {
            EditPrefab(prefabPath, root =>
            {
                if (root.GetComponent<Health>() == null)
                {
                    Debug.LogWarning($"[{Tag}] {prefabPath} no tiene Health en la raíz: sin destello.");
                    return;
                }

                bool isNew = root.GetComponent<HitFlash>() == null;
                HitFlash flash = GetOrAdd<HitFlash>(root);
                if (!isNew) return; // respeta lo que se haya ajustado a mano
                var serialized = new SerializedObject(flash);
                serialized.FindProperty("flashColor").colorValue = color;
                serialized.ApplyModifiedProperties();
            });
        }

        private static void InstallFootsteps(string prefabPath)
        {
            EditPrefab(prefabPath, root =>
            {
                var serialized = new SerializedObject(GetOrAdd<Footsteps>(root));
                SerializedProperty clips = serialized.FindProperty("steps.clips");
                var found = new List<AudioClip>();
                for (int i = 1; i <= 4; i++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "Footstep_0" + i + ".wav");
                    if (clip != null) found.Add(clip);
                }

                clips.arraySize = found.Count;
                for (int i = 0; i < found.Count; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = found[i];
                serialized.ApplyModifiedProperties();
            });
        }

        private static void InstallUiSounds()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme == null)
            {
                string guid = AssetDatabase.FindAssets("t:UiTheme").FirstOrDefault();
                if (guid != null) theme = AssetDatabase.LoadAssetAtPath<UiTheme>(AssetDatabase.GUIDToAssetPath(guid));
            }

            if (theme == null)
            {
                Debug.LogWarning($"[{Tag}] No encuentro UiTheme: los botones quedan sin sonido.");
                return;
            }

            theme.uiHover = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "UI_Hover.wav");
            theme.uiClick = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "UI_Click.wav");
            EditorUtility.SetDirty(theme);
        }

        // ---------------------------------------------------------------- Utilidades

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning($"[{Tag}] No existe {path}.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Sin Undo: son objetos de un prefab cargado aparte.
        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }
    }
}
