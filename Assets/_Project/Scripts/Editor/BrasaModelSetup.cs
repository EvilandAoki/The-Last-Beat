using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta a Brasa, la bruja de fuego (tareas 43, 46 y 47), como prefab de modelo, sin código de juego:
    ///  1. Importa Brasa.fbx (esqueleto de Mixamo más los huesos del sombrero, el báculo, las mangas y la falda), sus
    ///     clips y las texturas, y crea los materiales URP. Va como Generic, igual que Varkas: sus clips se ajustaron
    ///     hueso a hueso en Blender para que nada atraviese la bata ni el sombrero, y así Unity los reproduce tal
    ///     como se revisaron (ver ModelSetupUtils.ImportGeneric).
    ///  2. Crea Brasa.controller con la convención de los héroes (Speed, Hit y Die, como la bardo) más un trigger por
    ///     hechizo: Spark (Chispa), Fireball (Bola de fuego) y FireCurtain (Cortina de fuego). La Bola y la Cortina
    ///     tienen dos estados, el casteo y el lanzamiento, y el parámetro CastSpeed acelera solo el casteo.
    ///  3. Guarda Prefabs/Modelos/Brasa.prefab: modelo, Animator, báculo en la mano derecha con los anclajes del
    ///     cristal y de la punta, BrasaSpellVisual y los efectos de sus hechizos (BrasaVfxSetup).
    /// El prefab de juego de Brasa lo lleva como hijo "Modelo": así arte y código no editan el mismo prefab.
    ///
    /// Menú: The Last Beat > Arte > Brasa. Es repetible: rehace todo y conserva los GUID del controller, los
    /// materiales y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class BrasaModelSetup
    {
        private const string Tag = "BrasaModelSetup";
        private const string Title = "Brasa";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Brasa";
        private const string ModelPath = Root + "/Brasa.fbx";                  // pose de reposo de Mixamo, con skin
        private const string BodyTexturePath = Root + "/Brasa_Color.jpg";
        private const string BodyMaterialPath = Root + "/Brasa.mat";
        private const string StaffPath = Root + "/Baculo.fbx";                 // agarre en el origen, cristal hacia +Y, frente hacia +Z
        private const string StaffTexturePath = Root + "/Baculo_Color.jpg";
        private const string StaffMaterialPath = Root + "/Baculo.mat";
        private const string ControllerPath = Root + "/Brasa.controller";

        // Todos los clips salen de Blender sobre el esqueleto de Brasa. Cada Brasa@clip.fbx trae la malla, como el
        // modelo: así tiene las mismas rutas de huesos que Brasa.fbx y cada curva encuentra el suyo. Walk y Run vienen
        // en el sitio; los demás llevan dentro el movimiento con el que se animaron (al morir cae 0,85 m hacia atrás).
        private const string ClipFolder = Root + "/Clips";

        private const string PrefabName = "Brasa";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        private const float Fps = 30f;

        // Chispa (Spark, 33 cuadros): apunta con el báculo y a los 0,43 s sale del cristal (evento OnSparkFire).
        // Tabla de #42: sin casteo, una cada 1,2 s; el clip entero dura 1,1 s.
        private const int SparkFrames = 33;
        private const int SparkFireFrame = 13;

        // Bola de fuego (Fireball, 81 cuadros; "Standing 2H Magic Attack 01" de Mixamo adaptado): sube el báculo, lo
        // sostiene en alto hasta el cuadro 32 y lanza en el 36 (evento OnFireballThrow). La toma se parte en el 32:
        // lo de antes es el casteo (estado FireballCast) y lo de después el lanzamiento (FireballThrow).
        // Tabla de #42: casteo de 1,5 s.
        private const int FireballFrames = 81;
        private const int FireballCutFrame = 32;
        private const int FireballThrowFrame = 36;
        private const float FireballCastTime = 1.5f;

        // Cortina de fuego (FireCurtain, 98 cuadros; "Standing 2H Magic Area Attack 02" de Mixamo adaptado): reúne el
        // fuego delante del pecho hasta el cuadro 49 y abre los brazos en el 53 (evento OnCurtainRaise). Se parte en
        // el 49: casteo (CurtainCast) y lanzamiento (CurtainRaise). Tabla de #42: casteo de 1 s. El clip tarda 1,77 s
        // en llegar ahí, así que el casteo va casi al doble de su velocidad; el lanzamiento va a la suya.
        private const int CurtainFrames = 98;
        private const int CurtainCutFrame = 49;
        private const int CurtainRaiseFrame = 53;
        private const float CurtainCastTime = 1f;

        // Speed es la velocidad del NavMeshAgent en m/s, como en la bardo (BardAnimator). "Walk" avanza a 1,07 m/s y
        // "Run" a 2,59 m/s: camina por debajo de RunFrom y corre por encima. El trote se acelera para acercarse a la
        // velocidad con la que sigue al grupo (la de la bardo, 5,5 m/s) sin pasar de RunSpeedLimit: más rápido, los
        // pasos se ven atropellados. Si su prefab de juego usa otra velocidad, se cambia MoveSpeed.
        private const float RunClipSpeed = 2.59f;
        private const float MoveSpeed = 5.5f;
        private const float RunSpeedLimit = 1.4f;
        private const float RunFrom = 1.8f;
        private const float WalkBelow = 1.5f;

        private const float HitSpeed = 1.2f;
        private const float ReturnBlend = 0.15f;      // mezcla con la que los lanzamientos vuelven al reposo
        private const int TextureSize = 1024;
        private const int SmallTextureSize = 512;

        /// <summary>Multiplica la velocidad de los dos estados de casteo. Vale 1; con la canción de Lira, 1,4.</summary>
        internal const string CastSpeedParameter = "CastSpeed";

        // ---------- Montaje ----------

        private const string StaffSocketName = "BaculoSocket";
        private const string StaffName = "BaculoModelo";
        private const string CrystalName = "Cristal";
        private const string StaffTopName = "Punta";
        private static readonly string[] OwnObjects = { StaffSocketName };

        // El báculo cuelga de su propio hueso, hijo de la mano derecha: en los clips ese hueso se desliza por el puño
        // (la Chispa) o se suelta de la mano (la muerte), y el báculo va con él. Tres huesos de ayuda, hijos suyos,
        // dicen cómo se sienta: el centro del agarre, un punto hacia el cristal y otro hacia el frente.
        private const string StaffBone = "Baculo";
        private const string GripBone = "Baculo_Agarre";
        private const string GripTipBone = "Baculo_Punta";
        private const string GripFrontBone = "Baculo_Frente";

        // Del agarre al centro del cristal y al extremo de arriba, a lo largo del báculo.
        private const float CrystalDistance = 0.74f;
        private const float TopDistance = 0.9f;

        // ---------- Escena de prueba ----------
        private const int TestSlot = 0;              // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 100f;          // de perfil: los hechizos salen hacia la derecha
        private const float TestLaneZ = -3f;         // una fila por delante, para que sus hechizos no se crucen con las flechas del arquero
        private const float TestLabelHeight = 2.5f;

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Brasa: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo de Brasa quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Brasa: verla en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Brasa: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Brasa", PreviewSteps())) return;

            GameObject instance = SetupUtils.FindRoot(PrefabName);
            if (instance == null) return;

            // Su fila y la etiqueta por encima del báculo cuando lo levanta.
            instance.transform.position += new Vector3(0f, 0f, TestLaneZ);
            ModelAnimationPreview preview = instance.GetComponent<ModelAnimationPreview>();
            if (preview != null) SetupUtils.SetFloat(preview, "labelHeight", TestLabelHeight);

            SetupUtils.SaveScene();
            Selection.activeGameObject = instance;
            Debug.Log($"[{Tag}] Brasa en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 3f),
                ModelSetupUtils.Step("Walk · caminar", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
                ModelSetupUtils.Step("Run · correr", ModelAnimationPreview.StepKind.Float, "Speed", MoveSpeed, 2.5f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("Spark · Chispa (sale a los 0,43 s)", ModelAnimationPreview.StepKind.Trigger, "Spark", 0f, 1.2f),
                ModelSetupUtils.Step("Spark · Chispa, otra vez", ModelAnimationPreview.StepKind.Trigger, "Spark", 0f, 1.6f),
                ModelSetupUtils.Step("Fireball · Bola de fuego (casteo de 1,5 s y la lanza)", ModelAnimationPreview.StepKind.Trigger, "Fireball", 0f, 3.4f),
                ModelSetupUtils.Step("FireCurtain · Cortina de fuego (casteo de 1 s; arde 5 s)", ModelAnimationPreview.StepKind.Trigger, "FireCurtain", 0f, 6.8f),
                ModelSetupUtils.Step("Fireball · casteo que se corta...", ModelAnimationPreview.StepKind.Trigger, "Fireball", 0f, 0.9f),
                ModelSetupUtils.Step("Hit · ...con un golpe", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.6f),
                ModelSetupUtils.Step("Die · muere (suelta el báculo y se le cae el sombrero)", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 5f),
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
            ModelSetupUtils.ConfigureTexture(StaffTexturePath, SmallTextureSize);

            GameObject staffAsset = ModelSetupUtils.ImportStatic(Tag, StaffPath);
            if (staffAsset == null) return false;

            Material bodyMaterial = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, BodyTexturePath, BodyMaterialPath, 0.1f);
            Material staffMaterial = ModelSetupUtils.TexturedMaterial(Tag, StaffPath, StaffTexturePath, StaffMaterialPath, 0.3f);
            if (bodyMaterial == null || staffMaterial == null) return false;

            // Los remaps de material reimportan los modelos: el báculo y el avatar se leen después. El avatar de un
            // modelo Generic solo acompaña al Animator; si Unity no lo crea, los clips se reproducen igual.
            staffAsset = AssetDatabase.LoadAssetAtPath<GameObject>(StaffPath);
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);

            AnimationClip idle = Clip("Idle", true);
            AnimationClip walk = Clip("Walk", true);
            AnimationClip run = Clip("Run", true);
            AnimationClip hit = Clip("Hit", false);
            AnimationClip death = Clip("Death", false);
            AnimationClip spark = Clip("Spark", false, "OnSparkFire", (float)SparkFireFrame / SparkFrames);

            // La Bola y la Cortina: una toma, dos clips. El evento va en el segundo, a los pocos cuadros de empezar.
            AnimationClip[] fireball = CastAndRelease("Fireball", "FireballCast", "FireballThrow", "OnFireballThrow",
                FireballCutFrame, FireballThrowFrame, FireballFrames);
            AnimationClip[] curtain = CastAndRelease("FireCurtain", "CurtainCast", "CurtainRaise", "OnCurtainRaise",
                CurtainCutFrame, CurtainRaiseFrame, CurtainFrames);

            AnimationClip[] simple = { idle, walk, run, hit, death, spark };
            if (simple.Any(clip => clip == null) || fireball == null || curtain == null)
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Walk, Run, Hit, Death, Spark, Fireball o FireCurtain): no se monta a Brasa.");
                return false;
            }

            AnimatorController controller = BuildController(idle, walk, run, hit, death, spark, fireball[0], fireball[1], curtain[0], curtain[1]);
            GameObject prefab = BuildPrefab(avatar, controller, bodyMaterial, staffAsset, staffMaterial);
            return prefab != null;
        }

        /// <summary>Importa Clips/Brasa@nombre.fbx tal como viene de Blender (ModelSetupUtils.ImportGenericClip).</summary>
        private static AnimationClip Clip(string name, bool loop, string eventName = null, float eventTime = -1f)
        {
            return ModelSetupUtils.ImportGenericClip(Tag, ClipFolder + "/Brasa@" + name + ".fbx",
                new ModelSetupUtils.ClipSpec(name, loop, true, eventName, eventTime));
        }

        /// <summary>
        /// Parte la toma de un hechizo en dos clips: el casteo (del principio al cuadro cutFrame) y el lanzamiento (de
        /// ahí al final), con el evento en el cuadro eventFrame. Devuelve { casteo, lanzamiento }, o null si no salen.
        /// </summary>
        private static AnimationClip[] CastAndRelease(string file, string castName, string releaseName, string eventName,
            int cutFrame, int eventFrame, int frames)
        {
            float eventTime = (float)(eventFrame - cutFrame) / (frames - cutFrame);
            return ModelSetupUtils.ImportGenericClipParts(Tag, ClipFolder + "/Brasa@" + file + ".fbx",
                new ModelSetupUtils.ClipPart(new ModelSetupUtils.ClipSpec(castName, false, true), 0f, cutFrame),
                new ModelSetupUtils.ClipPart(new ModelSetupUtils.ClipSpec(releaseName, false, true, eventName, eventTime), cutFrame));
        }

        /// <summary>Lo que tarda en salir el hechizo una vez que entra al estado de lanzamiento, a velocidad normal.</summary>
        private static float ReleaseLead(int cutFrame, int eventFrame)
        {
            return (eventFrame - cutFrame) / Fps;
        }

        /// <summary>Velocidad del estado de casteo para que el hechizo salga justo al cumplirse el tiempo de la tabla.</summary>
        private static float CastStateSpeed(int cutFrame, int eventFrame, float castTime)
        {
            return cutFrame / Fps / Mathf.Max(0.1f, castTime - ReleaseLead(cutFrame, eventFrame));
        }

        /// <summary>Parte del tiempo de casteo que ocupa el estado de casteo (el resto ya es del de lanzamiento).</summary>
        private static float CastShare(int cutFrame, int eventFrame, float castTime)
        {
            return Mathf.Clamp(1f - ReleaseLead(cutFrame, eventFrame) / Mathf.Max(0.1f, castTime), 0.05f, 1f);
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip hit,
            AnimationClip death, AnimationClip spark, AnimationClip fireballCast, AnimationClip fireballThrow, AnimationClip curtainCast,
            AnimationClip curtainRaise)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);          // velocidad del agente en m/s, como la bardo
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = CastSpeedParameter,                                                    // 1 = el casteo dura lo de la tabla; 1,4 con la canción
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter("Spark", AnimatorControllerParameterType.Trigger);        // Chispa
            controller.AddParameter("Fireball", AnimatorControllerParameterType.Trigger);     // Bola de fuego: casteo y lanzamiento
            controller.AddParameter("FireCurtain", AnimatorControllerParameterType.Trigger);  // Cortina de fuego: casteo y lanzamiento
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

            // El orden importa: si dos triggers coinciden en el mismo cuadro, gana la transición añadida primero.
            // Morir no tiene salida (al revivir, el código hace Rebind). El golpe entra desde cualquier estado, así que
            // corta el hechizo que esté en curso: es el "casteo interrumpido".
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Die", death, 1f, null, false, false, new Vector3(560f, 420f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit", hit, HitSpeed, null, true, true, new Vector3(560f, 300f, 0f));

            AddSpell(machine, idleState, "FireCurtain", "CurtainCast", curtainCast, BrasaSpellVisual.CurtainCastTag,
                CastStateSpeed(CurtainCutFrame, CurtainRaiseFrame, CurtainCastTime),
                "CurtainRaise", curtainRaise, BrasaSpellVisual.CurtainRaiseTag, new Vector3(560f, -60f, 0f));
            AddSpell(machine, idleState, "Fireball", "FireballCast", fireballCast, BrasaSpellVisual.FireballCastTag,
                CastStateSpeed(FireballCutFrame, FireballThrowFrame, FireballCastTime),
                "FireballThrow", fireballThrow, BrasaSpellVisual.FireballThrowTag, new Vector3(560f, 60f, 0f));

            // La Chispa puede repetirse sobre sí misma: si el código la pide antes de que termine, empieza otra.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Spark", spark, 1f, BrasaSpellVisual.SparkTag, true, true, new Vector3(560f, 180f, 0f));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>
        /// Hechizo con casteo: el trigger entra al estado de casteo desde cualquier otro; cuando su clip termina pasa
        /// sin mezcla al de lanzamiento (son tramos seguidos de la misma toma) y de ahí vuelve solo al reposo.
        /// El casteo va a castSpeed, multiplicada por el parámetro CastSpeed; el lanzamiento, a velocidad normal.
        /// </summary>
        private static void AddSpell(AnimatorStateMachine machine, AnimatorState rest, string trigger, string castName, AnimationClip cast,
            string castTag, float castSpeed, string releaseName, AnimationClip release, string releaseTag, Vector3 position)
        {
            AnimatorState castState = machine.AddState(castName, position);
            castState.motion = cast;
            castState.speed = castSpeed;
            castState.speedParameter = CastSpeedParameter;
            castState.speedParameterActive = true;
            castState.tag = castTag;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(castState);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = 0.06f;
            enter.canTransitionToSelf = false;

            AnimatorState releaseState = machine.AddState(releaseName, position + new Vector3(260f, 0f, 0f));
            releaseState.motion = release;
            releaseState.tag = releaseTag;

            AnimatorStateTransition toRelease = castState.AddTransition(releaseState);
            toRelease.hasExitTime = true;
            toRelease.exitTime = 1f;
            toRelease.hasFixedDuration = true;
            toRelease.duration = 0f;

            float seconds = release != null ? release.length : 1f;
            AnimatorStateTransition exit = releaseState.AddTransition(rest);
            exit.hasExitTime = true;
            exit.exitTime = Mathf.Clamp(1f - ReturnBlend / Mathf.Max(ReturnBlend, seconds), 0.5f, 0.98f);
            exit.hasFixedDuration = true;
            exit.duration = ReturnBlend;
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material bodyMaterial, GameObject staffAsset,
            Material staffMaterial)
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
                    // Al morir cae lejos del hueso raíz y el sombrero sale volando: sin esto podrían dejar de dibujarse.
                    skin.updateWhenOffscreen = true;
                }

                if (!MountStaff(root.transform, staffAsset, staffMaterial, out Transform crystal, out Transform staffTop))
                    return null;

                BrasaSpellVisual visual = root.GetComponent<BrasaSpellVisual>();
                if (visual == null) visual = root.AddComponent<BrasaSpellVisual>();
                var serialized = new SerializedObject(visual);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("crystal").objectReferenceValue = crystal;
                serialized.FindProperty("staffTop").objectReferenceValue = staffTop;
                serialized.FindProperty("sparkFireAt").floatValue = (float)SparkFireFrame / SparkFrames;
                serialized.FindProperty("fireballCastShare").floatValue = CastShare(FireballCutFrame, FireballThrowFrame, FireballCastTime);
                serialized.FindProperty("fireballThrowAt").floatValue = (float)(FireballThrowFrame - FireballCutFrame) / (FireballFrames - FireballCutFrame);
                serialized.FindProperty("curtainCastShare").floatValue = CastShare(CurtainCutFrame, CurtainRaiseFrame, CurtainCastTime);
                serialized.FindProperty("curtainRaiseAt").floatValue = (float)(CurtainRaiseFrame - CurtainCutFrame) / (CurtainFrames - CurtainCutFrame);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Los efectos de sus hechizos (#63). Si algo les falta, el modelo queda montado igual.
                if (!BrasaVfxSetup.Mount(root))
                    Debug.LogWarning($"[{Tag}] Brasa quedó montada sin efectos: revisa el error de BrasaVfxSetup en la consola.");

                int triangles = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0)
                                + root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                Transform head = ModelSetupUtils.FindDeep(root.transform, ":Head");

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Brasa montada en {PrefabPath}: {triangles} triángulos entre el cuerpo, el báculo y los planos de los efectos; " +
                          $"{ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto con el sombrero; cabeza a {(head != null ? head.position.y : 0f):F2} m; " +
                          $"cristal a {crystal.position.y:F2} m en la pose del modelo. Animator: {ControllerPath} (Speed, {CastSpeedParameter}, Spark, Fireball, FireCurtain, Hit y Die). " +
                          $"Casteos: Bola de fuego a x{CastStateSpeed(FireballCutFrame, FireballThrowFrame, FireballCastTime):F2} y " +
                          $"Cortina de fuego a x{CastStateSpeed(CurtainCutFrame, CurtainRaiseFrame, CurtainCastTime):F2}.");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Báculo en su hueso, en el punto y con la orientación que marcan los tres huesos de ayuda del modelo, y los
        /// anclajes del cristal (de donde salen la Chispa y la Bola de fuego) y del extremo de arriba.
        /// </summary>
        private static bool MountStaff(Transform root, GameObject staffAsset, Material staffMaterial, out Transform crystal, out Transform staffTop)
        {
            crystal = null;
            staffTop = null;

            Transform staffBone = ModelSetupUtils.FindDeep(root, StaffBone);
            Transform grip = ModelSetupUtils.FindDeep(root, GripBone);
            Transform gripTip = ModelSetupUtils.FindDeep(root, GripTipBone);
            Transform gripFront = ModelSetupUtils.FindDeep(root, GripFrontBone);
            if (staffBone == null || grip == null || gripTip == null || gripFront == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el hueso del báculo ({StaffBone}) o sus huesos de ayuda ({GripBone}, {GripTipBone} y {GripFrontBone}): ¿es el Brasa.fbx nuevo?");
                return false;
            }

            Vector3 toTip = (gripTip.position - grip.position).normalized;
            Vector3 toFront = gripFront.position - grip.position;
            Vector3 front = (toFront - toTip * Vector3.Dot(toFront, toTip)).normalized;

            // En Baculo.fbx el cristal va por +Y y el frente por +Z: el socket se orienta igual y el báculo entra sin
            // girar. Cuelga del hueso del báculo, no de la mano: así se desliza por el puño o se suelta con él.
            Transform socket = new GameObject(StaffSocketName).transform;
            socket.SetPositionAndRotation(grip.position, Quaternion.LookRotation(front, toTip));
            socket.SetParent(staffBone, true);

            var staff = (GameObject)PrefabUtility.InstantiatePrefab(staffAsset, socket);
            staff.name = StaffName;
            staff.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(staff, staffMaterial);

            crystal = ModelSetupUtils.AddAnchor(socket, CrystalName, new Vector3(0f, CrystalDistance, 0f));
            staffTop = ModelSetupUtils.AddAnchor(socket, StaffTopName, new Vector3(0f, TopDistance, 0f));
            return true;
        }
    }
}
