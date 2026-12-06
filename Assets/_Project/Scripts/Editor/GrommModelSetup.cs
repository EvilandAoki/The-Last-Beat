using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta a Gromm, el demonio tanque (tareas 43, 46 y 47), como prefab de modelo, sin código de juego:
    ///  1. Importa Gromm.fbx (esqueleto de Mixamo reparado en Blender, más los dos huesos del taparrabos), sus clips
    ///     y la textura, y crea el material URP. Va como Generic, igual que Brasa y Varkas: los clips se ajustaron
    ///     hueso a hueso en Blender y así Unity los reproduce tal como se revisaron (ModelSetupUtils.ImportGeneric).
    ///  2. Crea Gromm.controller con la convención de los héroes (Speed, Hit y Die, como la bardo) más un trigger
    ///     por ataque: BeatStrike (Golpe de compás, que alterna los puños), Quake (Temblor) y RockWall (Muro de
    ///     roca), y el bool Kneeling para tenerlo arrodillado.
    ///  3. Guarda Prefabs/Modelos/Gromm.prefab: modelo, Animator, anclajes en los nudillos de los dos puños,
    ///     GrommAttackVisual y los efectos de sus ataques (GrommVfxSetup).
    /// El prefab de juego de Gromm lo lleva como hijo "Modelo": así arte y código no editan el mismo prefab.
    ///
    /// Menú: The Last Beat > Arte > Gromm. Es repetible: rehace todo y conserva los GUID del controller, el material
    /// y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class GrommModelSetup
    {
        private const string Tag = "GrommModelSetup";
        private const string Title = "Gromm";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Gromm";
        private const string ModelPath = Root + "/Gromm.fbx";                  // pose de reposo, con skin
        private const string BodyTexturePath = Root + "/Gromm_Color.jpg";
        private const string BodyMaterialPath = Root + "/Gromm.mat";
        private const string ControllerPath = Root + "/Gromm.controller";

        // Todos los clips salen de Blender sobre el esqueleto de Gromm. Cada Gromm@clip.fbx trae la malla, como el
        // modelo: así tiene las mismas rutas de huesos que Gromm.fbx y cada curva encuentra el suyo. Walk y Run vienen
        // en el sitio; los demás llevan dentro el movimiento con el que se animaron (al caer queda 1,3 m atrás).
        private const string ClipFolder = Root + "/Clips";

        private const string PrefabName = "Gromm";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        // Golpe de compás (BeatStrike, 60 cuadros): una toma con los dos golpes, el puño derecho del cuadro 0 al 30 y
        // el izquierdo del 30 al 60. Se parte en dos clips de 1 s, que son dos tiempos de la canción a 120 BPM. En
        // cada uno el puño toca el suelo en el cuadro 13 (evento OnBeatStrike): para que caiga sobre el tiempo, la IA
        // dispara BeatStrike BeatStrikeLead segundos antes.
        private const int StrikeFrames = 30;
        private const int StrikeHitFrame = 13;

        /// <summary>Segundos desde el trigger BeatStrike hasta que el puño toca el suelo.</summary>
        internal const float BeatStrikeLead = StrikeHitFrame / Fps;

        // Temblor (Quake, 84 cuadros): sube los dos puños, los sostiene y los clava en el 36 (evento OnQuake), a los
        // 1,2 s. La tabla de #42 no fija casteo: si hace falta más corto, se sube QuakeSpeed.
        private const int QuakeFrames = 84;
        private const int QuakeHitFrame = 36;
        private const float QuakeSpeed = 1f;

        // Muro de roca (RockWall, 66 cuadros): paso al frente y empuje con las palmas; termina de empujar en el 15
        // (evento OnWallRaise), a los 0,5 s, y sostiene el empuje hasta el 46.
        private const int WallFrames = 66;
        private const int WallPushFrame = 15;

        private const float Fps = 30f;

        // Speed es la velocidad del NavMeshAgent en m/s, como en la bardo (BardAnimator). "Walk" avanza a 1,22 m/s y
        // "Run" a 3,45 m/s: camina por debajo de RunFrom y corre por encima. El trote se acelera hasta la velocidad
        // con la que sigue al grupo (la de TankPlaceholder, 4,5 m/s) sin pasar de RunSpeedLimit. Si su prefab de
        // juego usa otra velocidad, se cambia MoveSpeed.
        private const float RunClipSpeed = 3.45f;
        private const float MoveSpeed = 4.5f;
        private const float RunSpeedLimit = 1.4f;
        private const float RunFrom = 2f;
        private const float WalkBelow = 1.7f;

        private const float HitSpeed = 1.2f;
        private const float KneelBlend = 0.4f;        // lo que tarda en arrodillarse y en levantarse
        private const int TextureSize = 1024;

        /// <summary>Bool del Animator: mientras sea true se queda arrodillado.</summary>
        internal const string KneelingParameter = "Kneeling";

        // ---------- Montaje ----------

        private const string LeftFistName = "PunoIzq";
        private const string RightFistName = "PunoDer";
        private static readonly string[] OwnObjects = { LeftFistName, RightFistName };

        // ---------- Escena de prueba ----------
        private const int TestSlot = 1;              // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 100f;          // de perfil: el muro sale hacia la derecha
        private const float TestLaneZ = -6.5f;       // dos filas por delante: el Temblor (4 m) y el muro no pisan a Brasa
        private const float TestLabelHeight = 3.1f;

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Gromm: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo de Gromm quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Gromm: verlo en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Gromm: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Gromm", PreviewSteps())) return;

            GameObject instance = SetupUtils.FindRoot(PrefabName);
            if (instance == null) return;

            // Su fila y la etiqueta por encima de los puños cuando los levanta.
            instance.transform.position += new Vector3(0f, 0f, TestLaneZ);
            ModelAnimationPreview preview = instance.GetComponent<ModelAnimationPreview>();
            if (preview != null) SetupUtils.SetFloat(preview, "labelHeight", TestLabelHeight);

            SetupUtils.SaveScene();
            Selection.activeGameObject = instance;
            Debug.Log($"[{Tag}] Gromm en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 3f),
                ModelSetupUtils.Step("Walk · caminar", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
                ModelSetupUtils.Step("Run · correr", ModelAnimationPreview.StepKind.Float, "Speed", MoveSpeed, 2.5f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("BeatStrike · Golpe de compás, puño derecho (cae a los 0,43 s)", ModelAnimationPreview.StepKind.Trigger, "BeatStrike", 0f, 1f),
                ModelSetupUtils.Step("BeatStrike · puño izquierdo", ModelAnimationPreview.StepKind.Trigger, "BeatStrike", 0f, 1f),
                ModelSetupUtils.Step("BeatStrike · derecho", ModelAnimationPreview.StepKind.Trigger, "BeatStrike", 0f, 1f),
                ModelSetupUtils.Step("BeatStrike · izquierdo", ModelAnimationPreview.StepKind.Trigger, "BeatStrike", 0f, 1.6f),
                ModelSetupUtils.Step("Quake · Temblor (los clava a los 1,2 s)", ModelAnimationPreview.StepKind.Trigger, "Quake", 0f, 3.4f),
                ModelSetupUtils.Step("RockWall · Muro de roca (sale a los 0,5 s; dura 5 s)", ModelAnimationPreview.StepKind.Trigger, "RockWall", 0f, 6.8f),
                ModelSetupUtils.Step("Quake · Temblor que se corta...", ModelAnimationPreview.StepKind.Trigger, "Quake", 0f, 0.8f),
                ModelSetupUtils.Step("Hit · ...con un golpe", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.6f),
                ModelSetupUtils.Step("Kneeling · arrodillado", ModelAnimationPreview.StepKind.Bool, KneelingParameter, 1f, 3.5f),
                ModelSetupUtils.Step("Kneeling · se levanta", ModelAnimationPreview.StepKind.Bool, KneelingParameter, 0f, 1.5f),
                ModelSetupUtils.Step("Die · cae de espaldas y queda fuera de combate", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 4.5f),
            };
        }

        // ---------------------------------------------------------------- 1. Importación

        private static bool Build()
        {
            if (AssetImporter.GetAtPath(ModelPath) == null)
            {
                EditorUtility.DisplayDialog(Title,
                    "No encuentro " + ModelPath + ".\nRevisa que los archivos estén en esa carpeta y que Unity ya los haya importado.", "Entendido");
                return false;
            }

            if (!ModelSetupUtils.ImportGeneric(Tag, ModelPath)) return false;

            ModelSetupUtils.ConfigureTexture(BodyTexturePath, TextureSize);
            Material bodyMaterial = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, BodyTexturePath, BodyMaterialPath, 0.08f);
            if (bodyMaterial == null) return false;

            // El remap de material reimporta el modelo: el avatar se lee después. El avatar de un modelo Generic solo
            // acompaña al Animator; si Unity no lo crea, los clips se reproducen igual.
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);

            AnimationClip idle = Clip("Idle", true);
            AnimationClip walk = Clip("Walk", true);
            AnimationClip run = Clip("Run", true);
            AnimationClip hit = Clip("Hit", false);
            AnimationClip death = Clip("Death", false);
            AnimationClip kneel = Clip("Kneel", true);
            AnimationClip quake = Clip("Quake", false, "OnQuake", (float)QuakeHitFrame / QuakeFrames);
            AnimationClip wall = Clip("RockWall", false, "OnWallRaise", (float)WallPushFrame / WallFrames);

            // El Golpe de compás: una toma, dos clips, cada uno con su evento.
            float hitTime = (float)StrikeHitFrame / StrikeFrames;
            AnimationClip[] strikes = ModelSetupUtils.ImportGenericClipParts(Tag, ClipFolder + "/Gromm@BeatStrike.fbx",
                new ModelSetupUtils.ClipPart(new ModelSetupUtils.ClipSpec("BeatStrikeR", false, true, "OnBeatStrike", hitTime), 0f, StrikeFrames),
                new ModelSetupUtils.ClipPart(new ModelSetupUtils.ClipSpec("BeatStrikeL", false, true, "OnBeatStrike", hitTime), StrikeFrames));

            AnimationClip[] simple = { idle, walk, run, hit, death, kneel, quake, wall };
            if (simple.Any(clip => clip == null) || strikes == null || strikes.Length < 2 || strikes.Any(clip => clip == null))
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Walk, Run, Hit, Death, Kneel, BeatStrike, Quake o RockWall): no se monta a Gromm.");
                return false;
            }

            AnimatorController controller = BuildController(idle, walk, run, hit, death, kneel, strikes[0], strikes[1], quake, wall);
            GameObject prefab = BuildPrefab(avatar, controller, bodyMaterial);
            return prefab != null;
        }

        /// <summary>Importa Clips/Gromm@nombre.fbx tal como viene de Blender (ModelSetupUtils.ImportGenericClip).</summary>
        private static AnimationClip Clip(string name, bool loop, string eventName = null, float eventTime = -1f)
        {
            return ModelSetupUtils.ImportGenericClip(Tag, ClipFolder + "/Gromm@" + name + ".fbx",
                new ModelSetupUtils.ClipSpec(name, loop, true, eventName, eventTime));
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip hit,
            AnimationClip death, AnimationClip kneel, AnimationClip strikeRight, AnimationClip strikeLeft, AnimationClip quake, AnimationClip wall)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);          // velocidad del agente en m/s, como la bardo
            controller.AddParameter("BeatStrike", AnimatorControllerParameterType.Trigger);   // Golpe de compás
            controller.AddParameter(GrommAttackVisual.LeftFistParameter, AnimatorControllerParameterType.Bool);   // con qué puño sale el próximo
            controller.AddParameter("Quake", AnimatorControllerParameterType.Trigger);        // Temblor
            controller.AddParameter("RockWall", AnimatorControllerParameterType.Trigger);     // Muro de roca
            controller.AddParameter(KneelingParameter, AnimatorControllerParameterType.Bool); // arrodillado
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState idleState = machine.AddState("Idle", new Vector3(250f, 0f, 0f));
            idleState.motion = idle;
            AnimatorState walkState = machine.AddState("Walk", new Vector3(250f, 120f, 0f));
            walkState.motion = walk;
            AnimatorState runState = machine.AddState("Run", new Vector3(250f, 240f, 0f));
            runState.motion = run;
            runState.speed = Mathf.Clamp(MoveSpeed / RunClipSpeed, 0.5f, RunSpeedLimit);
            machine.defaultState = idleState;

            // De cada estado sale primero la transición que salta el paso intermedio: si la velocidad cambia de golpe
            // (arranca a toda carrera o frena en seco), no se queda un instante caminando.
            ModelSetupUtils.Link(idleState, runState, 0.15f).AddCondition(AnimatorConditionMode.Greater, RunFrom, "Speed");
            ModelSetupUtils.Link(idleState, walkState).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, idleState).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, runState, 0.2f).AddCondition(AnimatorConditionMode.Greater, RunFrom, "Speed");
            ModelSetupUtils.Link(runState, idleState, 0.15f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            ModelSetupUtils.Link(runState, walkState, 0.2f).AddCondition(AnimatorConditionMode.Less, WalkBelow, "Speed");

            // El orden importa: si dos condiciones coinciden en el mismo cuadro, gana la transición añadida primero.
            // Caer no tiene salida (al levantarlo, el código hace Rebind). El golpe entra desde cualquier estado, así
            // que corta el ataque que esté en curso.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Die", death, 1f, null, false, false, new Vector3(560f, 420f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit", hit, HitSpeed, null, true, true, new Vector3(560f, 300f, 0f));

            // Arrodillado: entra desde cualquier estado mientras Kneeling sea true y sale al reposo cuando pasa a false.
            // Va antes que los ataques: arrodillado no ataca.
            AnimatorState kneelState = machine.AddState("Kneel", new Vector3(560f, 540f, 0f));
            kneelState.motion = kneel;
            AnimatorStateTransition toKneel = machine.AddAnyStateTransition(kneelState);
            toKneel.AddCondition(AnimatorConditionMode.If, 0f, KneelingParameter);
            toKneel.hasExitTime = false;
            toKneel.hasFixedDuration = true;
            toKneel.duration = KneelBlend;
            toKneel.canTransitionToSelf = false;
            AnimatorStateTransition fromKneel = ModelSetupUtils.Link(kneelState, idleState, KneelBlend);
            fromKneel.AddCondition(AnimatorConditionMode.IfNot, 0f, KneelingParameter);

            ModelSetupUtils.AddTriggeredState(machine, idleState, "RockWall", wall, 1f, GrommAttackVisual.RockWallTag, false, true, new Vector3(560f, -60f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Quake", quake, QuakeSpeed, GrommAttackVisual.QuakeTag, false, true, new Vector3(560f, 60f, 0f));

            // El Golpe de compás tiene dos estados, uno por puño; el bool LeftFist elige cuál. GrommAttackVisual lo va
            // cambiando para que alternen. Cada uno puede cortar al otro: un golpe por segundo, sin pausa.
            AddStrike(machine, idleState, "BeatStrikeR", strikeRight, GrommAttackVisual.BeatStrikeRightTag, false, new Vector3(560f, 180f, 0f));
            AddStrike(machine, idleState, "BeatStrikeL", strikeLeft, GrommAttackVisual.BeatStrikeLeftTag, true, new Vector3(820f, 180f, 0f));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>
        /// Uno de los dos golpes del Golpe de compás: entra con el trigger BeatStrike cuando LeftFist coincide con su
        /// puño y vuelve solo al reposo.
        /// </summary>
        private static void AddStrike(AnimatorStateMachine machine, AnimatorState rest, string name, AnimationClip clip, string tag, bool leftFist,
            Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.motion = clip;
            state.tag = tag;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, "BeatStrike");
            enter.AddCondition(leftFist ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, GrommAttackVisual.LeftFistParameter);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = 0.06f;
            enter.canTransitionToSelf = true;

            const float blendOut = 0.12f;
            float seconds = clip != null ? clip.length : 1f;
            AnimatorStateTransition exit = state.AddTransition(rest);
            exit.hasExitTime = true;
            exit.exitTime = Mathf.Clamp(1f - blendOut / Mathf.Max(blendOut, seconds), 0.5f, 0.98f);
            exit.hasFixedDuration = true;
            exit.duration = blendOut;
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material bodyMaterial)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError($"[{Tag}] No se pudo cargar {ModelPath}.");
                return null;
            }

            SetupUtils.EnsureFolder(ModelSetupUtils.ModelPrefabFolder);

            // Si el prefab ya existe se abre y se rehace por dentro: así las referencias que ya apunten a él siguen valiendo.
            bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = existed ? PrefabUtility.LoadPrefabContents(PrefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            try
            {
                root.name = PrefabName;
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (string own in OwnObjects) ModelSetupUtils.DestroyNamed(root.transform, own);

                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.sharedMaterial != bodyMaterial) skin.sharedMaterial = bodyMaterial;
                    // Al caer queda lejos del hueso raíz: sin esto podría dejar de dibujarse.
                    skin.updateWhenOffscreen = true;
                }

                Transform leftFist = MountFist(root.transform, "LeftHand", "LeftHandIndex1", LeftFistName);
                Transform rightFist = MountFist(root.transform, "RightHand", "RightHandIndex1", RightFistName);
                if (leftFist == null || rightFist == null) return null;

                GrommAttackVisual visual = root.GetComponent<GrommAttackVisual>();
                if (visual == null) visual = root.AddComponent<GrommAttackVisual>();
                var serialized = new SerializedObject(visual);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("leftFist").objectReferenceValue = leftFist;
                serialized.FindProperty("rightFist").objectReferenceValue = rightFist;
                serialized.FindProperty("beatHitAt").floatValue = (float)StrikeHitFrame / StrikeFrames;
                serialized.FindProperty("quakeHitAt").floatValue = (float)QuakeHitFrame / QuakeFrames;
                serialized.FindProperty("wallRaiseAt").floatValue = (float)WallPushFrame / WallFrames;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Los efectos de sus ataques (#63). Si algo les falta, el modelo queda montado igual.
                if (!GrommVfxSetup.Mount(root))
                    Debug.LogWarning($"[{Tag}] Gromm quedó montado sin efectos: revisa el error de GrommVfxSetup en la consola.");

                int triangles = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0)
                                + root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                Transform head = ModelSetupUtils.FindDeep(root.transform, ":Head");

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Gromm montado en {PrefabPath}: {triangles} triángulos entre el cuerpo, el muro y los planos de los efectos; " +
                          $"{ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto con el cuerno; cabeza a {(head != null ? head.position.y : 0f):F2} m; " +
                          $"puños a {leftFist.position.y:F2} m en la pose del modelo. Animator: {ControllerPath} (Speed, BeatStrike, " +
                          $"{GrommAttackVisual.LeftFistParameter}, Quake, RockWall, {KneelingParameter}, Hit y Die). " +
                          $"El puño del Golpe de compás cae {BeatStrikeLead:F2} s después del trigger.");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Anclaje de un puño: hijo de la mano, en los nudillos (donde nace el hueso de los dedos). De ahí salen la
        /// onda del Golpe de compás, el brillo del Temblor y lo que la IA quiera medir desde el puño.
        /// </summary>
        private static Transform MountFist(Transform root, string handBone, string knuckleBone, string anchorName)
        {
            Transform hand = ModelSetupUtils.FindDeep(root, ":" + handBone);
            Transform knuckles = ModelSetupUtils.FindDeep(root, ":" + knuckleBone);
            if (hand == null || knuckles == null)
            {
                Debug.LogError($"[{Tag}] No encuentro los huesos {handBone} y {knuckleBone}: ¿es el Gromm.fbx nuevo?");
                return null;
            }

            Transform anchor = ModelSetupUtils.AddAnchor(hand, anchorName, Vector3.zero);
            anchor.position = knuckles.position;
            return anchor;
        }
    }
}
