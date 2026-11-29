using System.Collections.Generic;
using System.Linq;
using TheLastBeat.Audio;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Feedback;
using TheLastBeat.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Instala el combate de la bardo y sus extras (traídos del repositorio de Kevin). Menú: The Last Beat/Bardo/Instalar combate.
    ///  1. Bard.controller: triggers Note, BassDrop y DanceFloor; capa "Ataque" (tren superior) y capa "Habilidades"
    ///     (cuerpo completo), con los clips de Art/Models/Bard/Clips retargeteados a nuestro modelo (Humanoid).
    ///  2. Bardo.prefab: la Nota, las dos habilidades, la IA de combate y sus efectos (BardVfxSetup).
    ///  3. Destello al recibir daño (héroes en rojo, soldado en blanco), pasos, latido del aura y sonido de botones.
    ///  4. Vuelve a montar el audio en Pueblo para asignar los sonidos de la bardo (AudioSetup).
    /// Requiere "Instalar modelo 3D". Es repetible: no duplica componentes ni capas.
    /// </summary>
    public static class BardCombatSetup
    {
        private const string Tag = "BardCombatSetup";
        private const string ModelFolder = "Assets/_Project/Art/Models/Bard";
        private const string ClipFolder = ModelFolder + "/Clips";
        private const string ControllerPath = ModelFolder + "/Bard.controller";
        private const string DataFolder = "Assets/_Project/ScriptableObjects/Abilities/Bard";
        private const string BardPrefabPath = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string KnightPrefabPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string SoldierPrefabPath = "Assets/_Project/Prefabs/Enemies/Soldado.prefab";
        private const string AuraPrefabPath = "Assets/_Project/VFX/Prefabs/VFX_AuraCancion.prefab";
        private const string ThemePath = "Assets/_Project/Resources/UiTheme.asset";
        private const string SfxFolder = "Assets/_Project/Audio/SFX/";

        private const string PlayLayer = "Tocar";           // lo sube BardAnimator mientras canta y se mueve
        private const string AttackLayer = "Ataque";        // los mismos nombres que lee BardActionMoments
        private const string AbilityLayer = "Habilidades";
        private const string RestState = "Sin accion";
        private const float BlendIn = 0.06f;
        private const float BlendOut = 0.12f;
        private const float NoteSpeed = 1f;
        private const float BassDropSpeed = 1.2f;
        private const float DanceFloorSpeed = 1f;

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

        /// <summary>Controller y prefab de la bardo. Lo llama también "Instalar modelo 3D", que rehace ambos.</summary>
        internal static bool InstallBard()
        {
            AnimationClip note = LoadClip("Bard@Note", "Note");
            AnimationClip bassDrop = LoadClip("Bard@BassDrop", "BassDrop");
            AnimationClip danceFloor = LoadClip("Bard@DanceFloor", "DanceFloor");
            var bassData = AssetDatabase.LoadAssetAtPath<BassDropAbilityData>(DataFolder + "/Ability_GolpeDeBajo.asset");
            var floorData = AssetDatabase.LoadAssetAtPath<DanceFloorAbilityData>(DataFolder + "/Ability_PistaDeBaile.asset");
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(ClipFolder + "/Bard_UpperBody.mask");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

            if (note == null || bassDrop == null || danceFloor == null || bassData == null || floorData == null ||
                mask == null || controller == null || AssetDatabase.LoadAssetAtPath<GameObject>(BardPrefabPath) == null)
            {
                Debug.LogError($"[{Tag}] Faltan clips, datos, máscara, Bard.controller o Bardo.prefab. Revisa {ClipFolder} y {DataFolder}.");
                return false;
            }

            SetupController(controller, mask, note, bassDrop, danceFloor);

            bool mounted = false;
            EditPrefab(BardPrefabPath, root => mounted = SetupPrefab(root, bassData, floorData));
            return mounted;
        }

        // ---------------------------------------------------------------- Animator

        private static void SetupController(AnimatorController controller, AvatarMask mask,
            AnimationClip note, AnimationClip bassDrop, AnimationClip danceFloor)
        {
            foreach (string trigger in new[] { "Note", "BassDrop", "DanceFloor" })
                if (controller.parameters.All(p => p.name != trigger))
                    controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

            // Las capas se rehacen en cada ejecución.
            for (int i = controller.layers.Length - 1; i > 0; i--)
                if (controller.layers[i].name == PlayLayer || controller.layers[i].name == AttackLayer ||
                    controller.layers[i].name == AbilityLayer)
                    controller.RemoveLayer(i);

            // Tocar mientras camina o huye: el mismo clip Sing de la capa base, solo en el tren superior. Va antes que
            // las capas de ataque para que la Nota y las habilidades lo tapen.
            Motion sing = controller.layers[0].stateMachine.states
                .Where(s => s.state.name == "Sing").Select(s => s.state.motion).FirstOrDefault();
            if (sing != null)
            {
                AnimatorStateMachine play = AddLayer(controller, PlayLayer, mask, 0f);
                AnimatorState playing = play.AddState("Sing");
                playing.motion = sing;
                play.defaultState = playing;
            }
            else Debug.LogWarning($"[{Tag}] Bard.controller no tiene el estado Sing: no se crea la capa {PlayLayer}.");

            AnimatorStateMachine attack = AddRestLayer(controller, AttackLayer, mask);
            AddAction(attack, "Note", note, NoteSpeed);

            AnimatorStateMachine ability = AddRestLayer(controller, AbilityLayer, null);
            AddAction(ability, "BassDrop", bassDrop, BassDropSpeed);
            AddAction(ability, "DanceFloor", danceFloor, DanceFloorSpeed);

            EditorUtility.SetDirty(controller);
        }

        private static AnimatorStateMachine AddRestLayer(AnimatorController controller, string name, AvatarMask mask)
        {
            AnimatorStateMachine machine = AddLayer(controller, name, mask, 1f);
            machine.defaultState = machine.AddState(RestState); // vacío: deja ver las capas de abajo
            return machine;
        }

        private static AnimatorStateMachine AddLayer(AnimatorController controller, string name, AvatarMask mask, float weight)
        {
            var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(machine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = name,
                defaultWeight = weight,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = mask,
                stateMachine = machine,
            });
            return machine;
        }

        /// <summary>Entra desde cualquier estado con el trigger del mismo nombre y vuelve solo al estado vacío.</summary>
        private static void AddAction(AnimatorStateMachine machine, string name, AnimationClip clip, float speed)
        {
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            state.speed = speed;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, name);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = BlendIn;
            enter.canTransitionToSelf = true;

            float seconds = clip.length / speed;
            AnimatorStateTransition exit = state.AddTransition(machine.defaultState);
            exit.hasExitTime = true;
            exit.exitTime = Mathf.Clamp01(1f - BlendOut / Mathf.Max(BlendOut, seconds));
            exit.hasFixedDuration = true;
            exit.duration = BlendOut;
        }

        private static AnimationClip LoadClip(string file, string clip)
        {
            string path = $"{ClipFolder}/{file}.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == clip);
        }

        // ---------------------------------------------------------------- Prefab

        private static bool SetupPrefab(GameObject bard, BassDropAbilityData bassData, DanceFloorAbilityData floorData)
        {
            var companion = bard.GetComponent<BardCompanion>();
            Animator animator = bard.GetComponentInChildren<Animator>(true);
            if (companion == null || animator == null)
            {
                Debug.LogError($"[{Tag}] Bardo.prefab no tiene BardCompanion o Animator. Ejecuta antes The Last Beat > Bardo > Instalar modelo 3D.");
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

            return BardVfxSetup.Mount(bard, animator, moments);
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
