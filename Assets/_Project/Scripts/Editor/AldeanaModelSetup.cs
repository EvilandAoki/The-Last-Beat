using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta a la aldeana (tareas 45, 46 y 47) como prefab de modelo, sin código de juego:
    ///  1. Importa Aldeana.fbx (esqueleto de Mixamo reparado en Blender: 22 huesos, sin dedos), sus clips y las tres
    ///     texturas, y crea un material URP por variante de color. Va como Generic, igual que Gromm, Brasa y Varkas:
    ///     los clips se ajustaron hueso a hueso en Blender y así Unity los reproduce tal como se revisaron.
    ///  2. Crea Aldeana.controller con los parámetros que ya escribe VillagerPlaceholder: Speed (de 0 a 1), Cower y
    ///     Push (bool) y Celebrate (trigger). Añade tres floats que maneja VillagerLook: cuál de las tres
    ///     celebraciones hace y desde qué punto del ciclo arrancan sus animaciones.
    ///  3. Guarda Prefabs/Modelos/Aldeano.prefab: modelo, Animator, el anclaje Anclaje_Cabeza y VillagerLook, que
    ///     reparte los tres colores y las tres celebraciones entre las copias. Sin colliders.
    /// El nivel lo instancia como hijo "Modelo" de cada aldeano (Nivel1V2Builder.TryModelo).
    ///
    /// Menú: The Last Beat > Arte > Aldeana. Es repetible: rehace todo y conserva los GUID del controller, los
    /// materiales y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class AldeanaModelSetup
    {
        private const string Tag = "AldeanaModelSetup";
        private const string Title = "Aldeana";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Aldeana";
        private const string ModelPath = Root + "/Aldeana.fbx";                // pose de reposo, con skin
        private const string ControllerPath = Root + "/Aldeana.controller";

        // Las variantes comparten malla, esqueleto y UV; solo cambia la textura. La primera es la del modelo.
        private static readonly string[] VariantNames = { "roja", "verde", "amarilla" };
        private static readonly string[] TexturePaths = { Root + "/Aldeana_Color.jpg", Root + "/Aldeana_Color_Verde.jpg", Root + "/Aldeana_Color_Amarilla.jpg" };
        private static readonly string[] MaterialPaths = { Root + "/Aldeana.mat", Root + "/Aldeana_Verde.mat", Root + "/Aldeana_Amarilla.mat" };

        // Todos los clips salen de Blender sobre el esqueleto de la aldeana. Cada Aldeana@clip.fbx trae la malla, como
        // el modelo: así tiene las mismas rutas de huesos que Aldeana.fbx. Walk, Run y PushWalk vienen en el sitio.
        private const string ClipFolder = Root + "/Clips";

        // El nombre del prefab lo fija el nivel (docs/INTEGRACION.md): Prefabs/Modelos/Aldeano.prefab.
        private const string PrefabName = "Aldeano";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        // Speed llega de 0 a 1: la velocidad del NavMeshAgent entre su velocidad máxima (VillagerPlaceholder.speed,
        // 3,5 m/s). "Walk" avanza a 0,95 m/s y "Run" a 3,00 m/s. El árbol de mezcla pone cada clip en la velocidad a
        // la que sus pies no patinan y acelera la carrera para que llegue a los 3,5 m/s. Si el aldeano cambia de
        // velocidad máxima, se cambia AgentSpeed.
        private const float AgentSpeed = 3.5f;
        private const float WalkClipSpeed = 0.954f;
        private const float RunClipSpeed = 2.998f;
        private const float PushWalkClipSpeed = 0.587f;
        private const float WalkAt = WalkClipSpeed / AgentSpeed;
        private const float RunRate = AgentSpeed / RunClipSpeed;
        private const float PushWalkAt = PushWalkClipSpeed / AgentSpeed;

        /// <summary>Por encima de este Speed se considera que camina: sale de la celebración y no entra en ella.</summary>
        private const float MovingAbove = 0.1f;

        private const float CowerBlend = 0.35f;        // lo que tarda en agacharse y en levantarse
        private const float PushBlend = 0.3f;
        private const float CelebrateBlend = 0.25f;

        private const float HeadAnchorHeight = 1.95f;  // mide 1,64 m: los iconos de estado quedan sobre los cuernos
        private const int TextureSize = 1024;
        private const float Smoothness = 0.05f;

        // ---------- Escena de prueba ----------
        private const int TestSlot = 5;                // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 150f;            // casi de frente a la cámara
        private const float TestLabelHeight = 2.5f;
        private const string GreenCopyName = "Aldeano_Verde";
        private const string YellowCopyName = "Aldeano_Amarilla";

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Aldeana: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo de la aldeana quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones y sus tres colores?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Aldeana: verla en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Aldeana: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Aldeana", PreviewSteps())) return;

            GameObject instance = SetupUtils.FindRoot(PrefabName);
            if (instance == null) return;

            // La de la pasarela es la roja. La etiqueta, por encima de las manos cuando celebra.
            SetLook(instance, 0, -1, false);
            ModelAnimationPreview preview = instance.GetComponent<ModelAnimationPreview>();
            if (preview != null) SetupUtils.SetFloat(preview, "labelHeight", TestLabelHeight);

            // Las otras dos variantes, detrás y a los lados, celebrando sin parar: cada una con su color y su celebración.
            PlaceCopy(prefab, instance.transform, GreenCopyName, new Vector3(-1.3f, 0f, 1.6f), 1, 1);
            PlaceCopy(prefab, instance.transform, YellowCopyName, new Vector3(1.3f, 0f, 1.6f), 2, 2);

            SetupUtils.SaveScene();
            Selection.activeGameObject = instance;
            Debug.Log($"[{Tag}] Aldeana en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta. " +
                      "La roja recorre las animaciones; la verde y la amarilla celebran sin parar.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            const string celebration = VillagerLook.CelebrationParameter;
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 3f),
                ModelSetupUtils.Step("Walk · caminar (0,95 m/s)", ModelAnimationPreview.StepKind.Float, "Speed", WalkAt, 3f),
                ModelSetupUtils.Step("Run · correr (3,5 m/s)", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 3f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("Cower · agachada con miedo", ModelAnimationPreview.StepKind.Bool, "Cower", 1f, 5f),
                ModelSetupUtils.Step("Cower · se levanta", ModelAnimationPreview.StepKind.Bool, "Cower", 0f, 1.5f),
                ModelSetupUtils.Step("Push · sujeta o empuja (un empujón cada 2 tiempos)", ModelAnimationPreview.StepKind.Bool, "Push", 1f, 4.3f),
                ModelSetupUtils.Step("Push · empuja caminando", ModelAnimationPreview.StepKind.Float, "Speed", PushWalkAt, 3.6f),
                ModelSetupUtils.Step("Push · suelta", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 0.05f),
                ModelSetupUtils.Step("Push · suelta", ModelAnimationPreview.StepKind.Bool, "Push", 0f, 1.2f),
                ModelSetupUtils.Step("Celebrate · celebración 1: vítores", ModelAnimationPreview.StepKind.Float, celebration, 0f, 0.05f),
                ModelSetupUtils.Step("Celebrate · celebración 1: vítores", ModelAnimationPreview.StepKind.Trigger, VillagerLook.CelebrateParameter, 0f, 6.2f),
                ModelSetupUtils.Step("Celebrate · celebración 2: palmas, una por tiempo", ModelAnimationPreview.StepKind.Float, celebration, 1f, 0.05f),
                ModelSetupUtils.Step("Celebrate · celebración 2: palmas, una por tiempo", ModelAnimationPreview.StepKind.Trigger, VillagerLook.CelebrateParameter, 0f, 4.2f),
                ModelSetupUtils.Step("Celebrate · celebración 3: mano al aire", ModelAnimationPreview.StepKind.Float, celebration, 2f, 0.05f),
                ModelSetupUtils.Step("Celebrate · celebración 3: mano al aire", ModelAnimationPreview.StepKind.Trigger, VillagerLook.CelebrateParameter, 0f, 4.2f),
                ModelSetupUtils.Step("Al caminar deja de celebrar", ModelAnimationPreview.StepKind.Float, "Speed", WalkAt, 2f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1f),
            };
        }

        /// <summary>Otra copia del prefab en la escena de prueba, con su color y su celebración fijos y celebrando desde el principio.</summary>
        private static void PlaceCopy(GameObject prefab, Transform main, string name, Vector3 offset, int variant, int celebration)
        {
            GameObject previous = SetupUtils.FindRoot(name);
            if (previous != null) Object.DestroyImmediate(previous);

            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, main.gameObject.scene);
            copy.name = name;
            copy.transform.SetPositionAndRotation(main.position + offset, main.rotation);
            SetLook(copy, variant, celebration, true);
        }

        private static void SetLook(GameObject instance, int variant, int celebration, bool celebrateOnStart)
        {
            VillagerLook look = instance.GetComponent<VillagerLook>();
            if (look == null) return;
            var serialized = new SerializedObject(look);
            serialized.FindProperty("variant").intValue = variant;
            serialized.FindProperty("celebration").intValue = celebration;
            serialized.FindProperty("celebrateOnStart").boolValue = celebrateOnStart;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // En el editor se ve ya con su color, sin esperar al Play.
            Material[] materials = MaterialPaths.Select(path => AssetDatabase.LoadAssetAtPath<Material>(path)).ToArray();
            if (variant < 0 || variant >= materials.Length || materials[variant] == null) return;
            foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.sharedMaterial = materials[variant];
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

            foreach (string texture in TexturePaths) ModelSetupUtils.ConfigureTexture(texture, TextureSize);

            // El primero es el material del modelo: TexturedMaterial lo deja además como sustituto del que trae el FBX.
            var materials = new Material[TexturePaths.Length];
            materials[0] = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, TexturePaths[0], MaterialPaths[0], Smoothness);
            for (int i = 1; i < materials.Length; i++) materials[i] = VariantMaterial(TexturePaths[i], MaterialPaths[i]);
            if (materials.Any(material => material == null)) return false;
            AssetDatabase.SaveAssets();

            // El remap de material reimporta el modelo: el avatar se lee después. El avatar de un modelo Generic solo
            // acompaña al Animator; si Unity no lo crea, los clips se reproducen igual.
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);

            AnimationClip idle = Clip("Idle");
            AnimationClip walk = Clip("Walk");
            AnimationClip run = Clip("Run");
            AnimationClip cower = Clip("Cower");
            AnimationClip push = Clip("Push");
            AnimationClip pushWalk = Clip("PushWalk");
            AnimationClip[] celebrations = { Clip("Celebrate1"), Clip("Celebrate2"), Clip("Celebrate3") };

            AnimationClip[] simple = { idle, walk, run, cower, push, pushWalk };
            if (simple.Any(clip => clip == null) || celebrations.Any(clip => clip == null))
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Walk, Run, Cower, Push, PushWalk, Celebrate1, Celebrate2 o Celebrate3): no se monta a la aldeana.");
                return false;
            }

            AnimatorController controller = BuildController(idle, walk, run, cower, push, pushWalk, celebrations);
            GameObject prefab = BuildPrefab(avatar, controller, materials);
            return prefab != null;
        }

        /// <summary>Importa Clips/Aldeana@nombre.fbx tal como viene de Blender (ModelSetupUtils.ImportGenericClip). Todos son bucles.</summary>
        private static AnimationClip Clip(string name)
        {
            return ModelSetupUtils.ImportGenericClip(Tag, ClipFolder + "/Aldeana@" + name + ".fbx", new ModelSetupUtils.ClipSpec(name, true, true));
        }

        /// <summary>
        /// Material URP Lit de una variante de color. Como ModelSetupUtils.TexturedMaterial, pero sin tocar el FBX:
        /// el modelo se queda con el material de la primera variante.
        /// </summary>
        private static Material VariantMaterial(string texturePath, string materialPath)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                Debug.LogError($"[{Tag}] Falta la textura {texturePath}.");
                return null;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el shader Universal Render Pipeline/Lit.");
                return null;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", Smoothness);
            // Los tres colores se dibujan muchas veces en el final del nivel: con instancing van en menos lotes.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip cower,
            AnimationClip push, AnimationClip pushWalk, AnimationClip[] celebrations)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            RemoveOldBlendTrees();

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);          // de 0 a 1: velocidad del agente entre la máxima
            controller.AddParameter("Cower", AnimatorControllerParameterType.Bool);           // agachada con miedo
            controller.AddParameter("Push", AnimatorControllerParameterType.Bool);            // sujeta o empuja
            controller.AddParameter(VillagerLook.CelebrateParameter, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(VillagerLook.CelebrationParameter, AnimatorControllerParameterType.Float);   // 0, 1 o 2: cuál de las tres
            controller.AddParameter(VillagerLook.CycleOffsetParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(VillagerLook.BeatOffsetParameter, AnimatorControllerParameterType.Float);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            // Reposo, andar y carrera en un árbol de mezcla sobre Speed: cada clip va en la velocidad a la que sus
            // pies no patinan, y la carrera se acelera para llegar a la velocidad máxima del agente.
            BlendTree moveTree;
            AnimatorState move = controller.CreateBlendTreeInController("Locomotion", out moveTree);
            SetUpTree(moveTree, "Speed");
            moveTree.AddChild(idle, 0f);
            moveTree.AddChild(walk, WalkAt);
            moveTree.AddChild(run, 1f);
            SetTimeScale(moveTree, 2, RunRate);
            UseOffset(move, VillagerLook.CycleOffsetParameter);
            machine.defaultState = move;

            // El orden importa: si dos condiciones coinciden en el mismo cuadro, gana la transición añadida primero.
            // Agachada: entra desde cualquier estado mientras Cower sea true y vuelve al reposo cuando pasa a false.
            AnimatorState cowerState = machine.AddState("Cower", new Vector3(560f, 60f, 0f));
            cowerState.motion = cower;
            UseOffset(cowerState, VillagerLook.CycleOffsetParameter);
            AnimatorStateTransition toCower = FromAny(machine, cowerState, CowerBlend, false);
            toCower.AddCondition(AnimatorConditionMode.If, 0f, "Cower");
            ModelSetupUtils.Link(cowerState, move, CowerBlend).AddCondition(AnimatorConditionMode.IfNot, 0f, "Cower");

            // Empujar: quieta, con los pies plantados; si además avanza, el clip que empuja caminando.
            BlendTree pushTree;
            AnimatorState pushState = controller.CreateBlendTreeInController("Push", out pushTree);
            SetUpTree(pushTree, "Speed");
            pushTree.AddChild(push, 0f);
            pushTree.AddChild(pushWalk, PushWalkAt);
            AnimatorStateTransition toPush = FromAny(machine, pushState, PushBlend, false);
            toPush.AddCondition(AnimatorConditionMode.If, 0f, "Push");
            toPush.AddCondition(AnimatorConditionMode.IfNot, 0f, "Cower");
            ModelSetupUtils.Link(pushState, move, PushBlend).AddCondition(AnimatorConditionMode.IfNot, 0f, "Push");

            // Celebrar: tres bucles; el float Celebration (que pone VillagerLook) elige cuál. Entra con el trigger
            // cuando está quieta (si llega mientras camina, espera a que se detenga) y sale al echar a andar.
            for (int i = 0; i < celebrations.Length; i++)
            {
                AnimatorState state = machine.AddState("Celebrate" + (i + 1), new Vector3(560f + 260f * i, 300f, 0f));
                state.motion = celebrations[i];
                UseOffset(state, VillagerLook.BeatOffsetParameter);

                AnimatorStateTransition enter = FromAny(machine, state, CelebrateBlend, true);
                enter.AddCondition(AnimatorConditionMode.If, 0f, VillagerLook.CelebrateParameter);
                if (i > 0) enter.AddCondition(AnimatorConditionMode.Greater, i - 0.5f, VillagerLook.CelebrationParameter);
                if (i < celebrations.Length - 1) enter.AddCondition(AnimatorConditionMode.Less, i + 0.5f, VillagerLook.CelebrationParameter);
                enter.AddCondition(AnimatorConditionMode.Less, MovingAbove, "Speed");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Cower");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Push");

                ModelSetupUtils.Link(state, move, CelebrateBlend).AddCondition(AnimatorConditionMode.Greater, MovingAbove, "Speed");
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>
        /// Los árboles de mezcla se guardan dentro del controller y EmptyController no los borra al quitar sus estados:
        /// sin esto, cada vez que se rehace quedaría uno más, suelto.
        /// </summary>
        private static void RemoveOldBlendTrees()
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                var tree = asset as BlendTree;
                if (tree == null) continue;
                AssetDatabase.RemoveObjectFromAsset(tree);
                Object.DestroyImmediate(tree, true);
            }
        }

        private static void SetUpTree(BlendTree tree, string parameter)
        {
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
        }

        private static void SetTimeScale(BlendTree tree, int child, float timeScale)
        {
            ChildMotion[] children = tree.children;
            if (child < 0 || child >= children.Length) return;
            children[child].timeScale = timeScale;
            tree.children = children;
        }

        /// <summary>El estado empieza en el punto del ciclo que diga ese float (de 0 a 1).</summary>
        private static void UseOffset(AnimatorState state, string parameter)
        {
            state.cycleOffsetParameter = parameter;
            state.cycleOffsetParameterActive = true;
        }

        private static AnimatorStateTransition FromAny(AnimatorStateMachine machine, AnimatorState state, float duration, bool canRepeat)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.canTransitionToSelf = canRepeat;
            return transition;
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material[] materials)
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
                ModelSetupUtils.DestroyNamed(root.transform, StatusEffectVfx.AnchorName);
                foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);

                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                SkinnedMeshRenderer body = null;
                foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (body == null) body = skin;
                    if (skin.sharedMaterial != materials[0]) skin.sharedMaterial = materials[0];
                    // Agachada y empujando se aleja de la pose con la que Unity calculó su caja: sin esto podría dejar de dibujarse en el borde de la pantalla.
                    skin.updateWhenOffscreen = true;
                }

                if (body == null)
                {
                    Debug.LogError($"[{Tag}] {ModelPath} no trae malla con esqueleto: ¿es el Aldeana.fbx de la carpeta Animaciones?");
                    return null;
                }

                // Donde StatusEffectVfx pone los iconos de estado. Hijo de la raíz, a altura fija: no cabecea con ella.
                ModelSetupUtils.AddAnchor(root.transform, StatusEffectVfx.AnchorName, new Vector3(0f, HeadAnchorHeight, 0f));

                VillagerLook look = root.GetComponent<VillagerLook>();
                if (look == null) look = root.AddComponent<VillagerLook>();
                var serialized = new SerializedObject(look);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("body").objectReferenceValue = body;
                SerializedProperty list = serialized.FindProperty("variants");
                list.arraySize = materials.Length;
                for (int i = 0; i < materials.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
                serialized.FindProperty("variant").intValue = -1;
                serialized.FindProperty("celebration").intValue = -1;
                serialized.FindProperty("celebrateOnStart").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                int triangles = body.sharedMesh != null ? body.sharedMesh.triangles.Length / 3 : 0;
                int bones = body.bones != null ? body.bones.Length : 0;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Aldeana montada en {PrefabPath}: {triangles} triángulos, {bones} huesos, {ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto; " +
                          $"{materials.Length} variantes de color ({string.Join(", ", VariantNames)}). Animator: {ControllerPath} (Speed de 0 a 1, Cower, Push y " +
                          $"{VillagerLook.CelebrateParameter}; {VillagerLook.CelebrationParameter}, {VillagerLook.CycleOffsetParameter} y {VillagerLook.BeatOffsetParameter} los pone VillagerLook). " +
                          $"Camina a Speed {WalkAt:F2} y corre a 1, con la carrera a {RunRate:F2}x.");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }
    }
}
