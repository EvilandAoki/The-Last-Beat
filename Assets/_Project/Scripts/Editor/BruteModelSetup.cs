using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta el demonio bruto (tareas 44, 46 y 47) como prefab de modelo, sin código de juego:
    ///  1. Importa Bruto.fbx (esqueleto de Mixamo) como Humanoid, sus clips y las texturas, y crea los materiales URP.
    ///  2. Crea Bruto.controller con la convención de los enemigos (Speed, Attack, Hit y Die) más la Arremetida:
    ///     Charge, Charging, Crash y Stunned. El clip Smash lleva el evento OnHit cuando la maza toca el suelo y el
    ///     clip Crash, el evento OnCrash cuando choca contra el muro.
    ///  3. Guarda Prefabs/Modelos/Bruto.prefab: modelo, Animator, maza en la mano derecha, BruteAttackVisual y los
    ///     efectos de sus ataques (BruteVfxSetup).
    /// El prefab de juego del bruto (tarea 56) lo lleva como hijo "Modelo": así arte y código no editan el mismo prefab.
    ///
    /// Menú: The Last Beat > Arte > Bruto. Es repetible: rehace todo y conserva los GUID del controller, los
    /// materiales y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class BruteModelSetup
    {
        private const string Tag = "BruteModelSetup";
        private const string Title = "Bruto";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Bruto";
        private const string ModelPath = Root + "/Bruto.fbx";                  // pose T de Mixamo, con skin (cabeza corregida en Blender)
        private const string BodyTexturePath = Root + "/Bruto_Color.jpg";
        private const string BodyMaterialPath = Root + "/Bruto.mat";
        private const string MacePath = Root + "/Maza.fbx";                    // empuñadura en el origen, cabeza hacia +Y
        private const string MaceTexturePath = Root + "/Maza_Color.jpg";
        private const string MaceMaterialPath = Root + "/Maza.mat";
        private const string ControllerPath = Root + "/Bruto.controller";

        // Todos los clips salen de Blender, sobre el esqueleto de Mixamo del bruto.
        private const string ClipFolder = Root + "/Clips";
        private const string IdlePath = ClipFolder + "/Bruto@Idle.fbx";                  // Mixamo: Standing Idle, con la maza apoyada en el suelo
        private const string WalkPath = ClipFolder + "/Bruto@Walk.fbx";                  // Mixamo: Standing Walk Forward
        private const string RunPath = ClipFolder + "/Bruto@Run.fbx";                    // Mixamo: Standing Run Forward (un trote pesado)
        private const string HitPath = ClipFolder + "/Bruto@Hit.fbx";                    // Mixamo: Standing React Large Gut
        private const string DeathPath = ClipFolder + "/Bruto@Death.fbx";                // Mixamo: Standing Death Forward 02
        private const string SmashPath = ClipFolder + "/Bruto@Smash.fbx";                // Mazazo, según el video de referencia
        private const string ChargeWindupPath = ClipFolder + "/Bruto@ChargeWindup.fbx";  // Arremetida: se agacha y raspa el suelo
        private const string ChargePath = ClipFolder + "/Bruto@Charge.fbx";              // Arremetida: carrera en bucle
        private const string CrashPath = ClipFolder + "/Bruto@Crash.fbx";                // Arremetida: choque y rebote
        private const string StunnedPath = ClipFolder + "/Bruto@Stunned.fbx";            // aturdido, en bucle

        private const string PrefabName = "Bruto";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        // Smash dura 2,40 s (72 cuadros a 30 fps): levanta la maza, la sostiene y a los 1,20 s toca el suelo. Ahí va
        // el evento OnHit. Después queda clavado y la saca: otros 1,20 s.
        private const float SmashLength = 72f / 30f;
        private const float SmashHitTime = 36f / 30f;

        // Tabla de #42. Mazazo: aviso de 1,2 s y 1,2 s de recuperación. La velocidad del estado se calcula para que
        // el golpe caiga en ese tiempo; como el clip es mitad aviso y mitad recuperación, las dos cambian a la vez.
        private const float SmashWindup = 1.2f;

        // Arremetida: aviso de 1 s (lo que dura ChargeWindup) y carrera. "Charge" avanza 2,29 m por ciclo de 0,53 s,
        // o sea 4,30 m/s: se ajusta la velocidad del estado para que los pies no patinen a la velocidad a la que la
        // IA mueve al bruto: BruteAttack.chargeSpeed de Bruto.prefab, 7 m/s, como en Test_47_Personajes. Si cambia, se cambian las dos.
        private const float ChargeWindupLength = 30f / 30f;
        private const float ChargeWarning = 1f;
        private const float ChargeClipSpeed = 4.3f;
        internal const float ChargeMoveSpeed = 7f;

        // Crash dura 0,60 s (18 cuadros): a los 0,10 s golpea el muro. Ahí va el evento OnCrash.
        private const float CrashLength = 18f / 30f;
        private const float CrashHitTime = 3f / 30f;

        // "Walk" avanza a 1,29 m/s y "Run" a 3,12 m/s. Camina mientras va despacio y trota a partir de RunFrom
        // (Speed es la velocidad del agente entre su máxima). El trote se ajusta para que los pies no patinen a la
        // velocidad máxima del NavMeshAgent del bruto; si la tarea 56 usa otra, se cambia aquí.
        private const float WalkClipSpeed = 1.29f;
        private const float RunClipSpeed = 3.12f;
        private const float MoveSpeed = 2.24f;
        private const float RunFrom = 0.7f;
        private const float WalkBelow = 0.6f;

        private const float HitSpeed = 1.3f;
        private const int TextureSize = 1024;
        private const int WeaponTextureSize = 512;

        // ---------- Montaje (medido en Blender sobre el esqueleto) ----------

        private const string MaceSocketName = "MazaSocket";
        private const string MaceName = "Maza";
        private const string MaceHeadName = "CabezaMaza";
        private static readonly string[] OwnObjects = { MaceSocketName };

        // La maza se coloca respecto a la mano derecha, con tres ejes que salen de sus huesos: a = muñeca -> nudillo
        // del índice, b = muñeca -> base del pulgar (perpendicular a "a") y n = el tercero. Así no depende de la pose
        // en que Unity importe el modelo.
        private static readonly Vector3 MaceGrip = new Vector3(0.1704f, 0.0434f, -0.0445f);   // empuñadura, en metros sobre (a, b, n)
        private static readonly Vector3 MaceAxis = new Vector3(-0.1273f, 0.7156f, 0.6868f);   // hacia la cabeza de la maza
        private static readonly Vector3 MaceFront = new Vector3(0.5959f, 0.6087f, -0.5238f);  // el +Z de Maza.fbx

        // De la empuñadura al centro de la cabeza, a lo largo del mango.
        private const float MaceHeadDistance = 0.77f;

        // ---------- Escena de prueba ----------
        private const int TestSlot = 3;            // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 100f;        // de perfil: la Arremetida y sus efectos salen hacia la derecha
        private const float TestLaneZ = 3f;        // una fila por detrás, para que su carrera no se cruce con las flechas del arquero
        private const float TestLabelHeight = 2.9f;
        private const float TestChargeDistance = 6f;   // lo que corre en la escena de prueba hasta el muro (en el juego son 10 m)
        private const float TestBodyFront = 1f;        // del centro del bruto a su hombro en el instante del choque
        private const string TestWallName = "MuroDePrueba";
        private static readonly Vector3 TestWallSize = new Vector3(3.2f, 2.8f, 0.8f);

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Bruto: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo del bruto quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        /// <summary>
        /// Deja al bruto del juego como el de Test_47 sin reimportar clips ni rehacer el prefab: en Enemies/Bruto.prefab la Arremetida a
        /// ChargeMoveSpeed y el Mazazo con el radio de su efecto, y el estado Charge del controller a esa velocidad. Repetible.
        /// Comando: -executeMethod TheLastBeat.EditorTools.BruteModelSetup.PatchCombatValues
        /// </summary>
        [MenuItem(MenuRoot + "Bruto: carga y Mazazo como en Test_47")]
        public static void PatchCombatValues()
        {
            const string gamePrefab = "Assets/_Project/Prefabs/Enemies/Bruto.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(gamePrefab);
            try
            {
                var attack = root.GetComponent<TheLastBeat.Enemies.BruteAttack>();
                if (attack == null)
                {
                    Debug.LogError($"[{Tag}] {gamePrefab} no tiene BruteAttack.");
                    return;
                }

                SetupUtils.SetFloat(attack, "chargeSpeed", ChargeMoveSpeed);
                SetupUtils.SetFloat(attack, "smashRadius", BruteVfxSetup.SmashRadius);
                PrefabUtility.SaveAsPrefabAsset(root, gamePrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[{Tag}] No existe {ControllerPath}.");
                return;
            }

            float speed = Mathf.Clamp(ChargeMoveSpeed / ChargeClipSpeed, 0.5f, 2.5f);
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
                if (child.state.name == "Charge") child.state.speed = speed;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Bruto: Arremetida a {ChargeMoveSpeed:0} m/s (estado Charge x{speed:0.00}) y Mazazo de {BruteVfxSetup.SmashRadius:0.0} m.");
        }

        [MenuItem(MenuRoot + "Bruto: verlo en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Bruto: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Bruto", PreviewSteps())) return;

            GameObject instance = SetupUtils.FindRoot(PrefabName);
            if (instance == null) return;

            // Su fila, la etiqueta por encima de los cuernos, la carrera de prueba y el muro contra el que choca.
            instance.transform.position += new Vector3(0f, 0f, TestLaneZ);
            ModelAnimationPreview preview = instance.GetComponent<ModelAnimationPreview>();
            if (preview != null) SetupUtils.SetFloat(preview, "labelHeight", TestLabelHeight);

            BruteChargePreview charge = instance.GetComponent<BruteChargePreview>();
            if (charge == null) charge = instance.AddComponent<BruteChargePreview>();
            SetupUtils.Set(charge, "animator", instance.GetComponent<Animator>());
            SetupUtils.Set(charge, "brute", instance.GetComponent<BruteAttackVisual>());
            SetupUtils.SetFloat(charge, "chargeSpeed", ChargeMoveSpeed);
            SetupUtils.SetFloat(charge, "distance", TestChargeDistance);

            // Aquí el carril de aviso llega solo hasta el muro; en el prefab marca los 10 m de la tabla.
            BruteChargeVfx chargeVfx = instance.GetComponentInChildren<BruteChargeVfx>(true);
            if (chargeVfx != null) SetupUtils.SetFloat(chargeVfx, "distance", TestChargeDistance + TestBodyFront);

            GameObject wall = SetupUtils.FindRoot(TestWallName);
            if (wall == null)
            {
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = TestWallName;
            }

            Vector3 forward = instance.transform.forward;
            float toWall = TestChargeDistance + TestBodyFront + TestWallSize.z * 0.5f;
            wall.transform.SetPositionAndRotation(
                instance.transform.position + forward * toWall + Vector3.up * (TestWallSize.y * 0.5f),
                instance.transform.rotation);
            wall.transform.localScale = TestWallSize;

            SetupUtils.SaveScene();
            Selection.activeGameObject = instance;
            Debug.Log($"[{Tag}] Bruto en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 2.5f),
                ModelSetupUtils.Step("Walk · caminar", ModelAnimationPreview.StepKind.Float, "Speed", 0.4f, 2.5f),
                ModelSetupUtils.Step("Run · trotar", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("Attack · Mazazo (golpea a los 1,20 s y se recupera otros 1,20 s)", ModelAnimationPreview.StepKind.Trigger, "Attack", 0f, 3.2f),
                ModelSetupUtils.Step("Charge · Arremetida", ModelAnimationPreview.StepKind.Bool, "Charging", 1f, 0.05f),
                ModelSetupUtils.Step("Charge · Arremetida (aviso de 1 s, corre, choca y queda aturdido 2 s)", ModelAnimationPreview.StepKind.Trigger, "Charge", 0f, 5.4f),
                ModelSetupUtils.Step("Hit · recibe un golpe", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.7f),
                ModelSetupUtils.Step("Die · muere", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 3.6f),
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

            if (!ModelSetupUtils.ImportHumanoid(Tag, ModelPath)) return false;

            ModelSetupUtils.ConfigureTexture(BodyTexturePath, TextureSize);
            ModelSetupUtils.ConfigureTexture(MaceTexturePath, WeaponTextureSize);

            GameObject maceAsset = ModelSetupUtils.ImportStatic(Tag, MacePath);
            if (maceAsset == null) return false;

            Material bodyMaterial = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, BodyTexturePath, BodyMaterialPath, 0.15f);
            Material maceMaterial = ModelSetupUtils.TexturedMaterial(Tag, MacePath, MaceTexturePath, MaceMaterialPath, 0.3f);
            if (bodyMaterial == null || maceMaterial == null) return false;

            // Los remaps de material reimportan los modelos: la maza y el avatar se leen después.
            maceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MacePath);
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);
            if (avatar == null)
            {
                Debug.LogError($"[{Tag}] {ModelPath} se quedó sin avatar tras reimportar.");
                return false;
            }

            AnimationClip idle = ModelSetupUtils.ImportBlenderClip(Tag, IdlePath, avatar, new ModelSetupUtils.ClipSpec("Idle", true, true));
            AnimationClip walk = ModelSetupUtils.ImportBlenderClip(Tag, WalkPath, avatar, new ModelSetupUtils.ClipSpec("Walk", true, false));
            AnimationClip run = ModelSetupUtils.ImportBlenderClip(Tag, RunPath, avatar, new ModelSetupUtils.ClipSpec("Run", true, false));
            AnimationClip hit = ModelSetupUtils.ImportBlenderClip(Tag, HitPath, avatar, new ModelSetupUtils.ClipSpec("Hit", false, true));
            AnimationClip death = ModelSetupUtils.ImportBlenderClip(Tag, DeathPath, avatar, new ModelSetupUtils.ClipSpec("Death", false, true));
            AnimationClip smash = ModelSetupUtils.ImportBlenderClip(Tag, SmashPath, avatar,
                new ModelSetupUtils.ClipSpec("Smash", false, true, "OnHit", SmashHitTime / SmashLength));
            AnimationClip chargeWindup = ModelSetupUtils.ImportBlenderClip(Tag, ChargeWindupPath, avatar, new ModelSetupUtils.ClipSpec("ChargeWindup", false, true));
            AnimationClip charge = ModelSetupUtils.ImportBlenderClip(Tag, ChargePath, avatar, new ModelSetupUtils.ClipSpec("Charge", true, false));
            AnimationClip crash = ModelSetupUtils.ImportBlenderClip(Tag, CrashPath, avatar,
                new ModelSetupUtils.ClipSpec("Crash", false, true, "OnCrash", CrashHitTime / CrashLength));
            AnimationClip stunned = ModelSetupUtils.ImportBlenderClip(Tag, StunnedPath, avatar, new ModelSetupUtils.ClipSpec("Stunned", true, true));
            if (idle == null || walk == null || run == null || hit == null || death == null || smash == null ||
                chargeWindup == null || charge == null || crash == null || stunned == null)
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Walk, Run, Hit, Death, Smash, ChargeWindup, Charge, Crash o Stunned): no se monta el bruto.");
                return false;
            }

            AnimatorController controller = BuildController(idle, walk, run, hit, death, smash, chargeWindup, charge, crash, stunned);
            GameObject prefab = BuildPrefab(avatar, controller, bodyMaterial, maceAsset, maceMaterial);
            return prefab != null;
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip hit,
            AnimationClip death, AnimationClip smash, AnimationClip chargeWindup, AnimationClip charge, AnimationClip crash, AnimationClip stunned)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);       // 0 a 1: velocidad del agente entre su máxima
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);    // Mazazo
            controller.AddParameter("Charge", AnimatorControllerParameterType.Trigger);    // Arremetida: empieza el aviso y después corre
            controller.AddParameter("Charging", AnimatorControllerParameterType.Bool);     // false: deja de correr y vuelve al reposo
            controller.AddParameter("Crash", AnimatorControllerParameterType.Trigger);     // choca contra un muro
            controller.AddParameter("Stunned", AnimatorControllerParameterType.Bool);      // true: aturdido hasta que vuelva a false
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState idleState = machine.AddState("Idle", new Vector3(250f, 0f, 0f));
            idleState.motion = idle;
            AnimatorState walkState = machine.AddState("Walk", new Vector3(250f, 120f, 0f));
            walkState.motion = walk;
            walkState.speed = Mathf.Clamp(MoveSpeed * 0.55f / WalkClipSpeed, 0.6f, 1.6f);
            AnimatorState runState = machine.AddState("Run", new Vector3(250f, 240f, 0f));
            runState.motion = run;
            runState.speed = Mathf.Clamp(MoveSpeed / RunClipSpeed, 0.5f, 2f);
            machine.defaultState = idleState;

            ModelSetupUtils.Link(idleState, walkState).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, idleState).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, runState, 0.2f).AddCondition(AnimatorConditionMode.Greater, RunFrom, "Speed");
            ModelSetupUtils.Link(runState, walkState, 0.2f).AddCondition(AnimatorConditionMode.Less, WalkBelow, "Speed");

            // El orden importa: si dos triggers coinciden en el mismo cuadro, gana la transición añadida primero.
            // Morir no tiene salida: el pool hace Rebind cuando el bruto vuelve a salir.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Die", death, 1f, null, false, false, new Vector3(560f, 300f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit", hit, HitSpeed, null, true, true, new Vector3(560f, 180f, 0f));

            // Choque: al terminar pasa solo a aturdido, donde se queda mientras Stunned sea true.
            AnimatorState crashState = ModelSetupUtils.AddTriggeredState(machine, idleState, "Crash", crash, 1f,
                BruteAttackVisual.CrashTag, false, false, new Vector3(820f, -180f, 0f));
            AnimatorState stunnedState = machine.AddState("Stunned", new Vector3(820f, -60f, 0f));
            stunnedState.motion = stunned;
            stunnedState.tag = BruteAttackVisual.StunnedTag;

            AnimatorStateTransition crashToStunned = crashState.AddTransition(stunnedState);
            crashToStunned.hasExitTime = true;
            crashToStunned.exitTime = 0.92f;
            crashToStunned.hasFixedDuration = true;
            crashToStunned.duration = 0.05f;
            ModelSetupUtils.Link(stunnedState, idleState, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Stunned");

            AnimatorState attackState = ModelSetupUtils.AddTriggeredState(machine, idleState, "Attack", smash, SmashHitTime / SmashWindup,
                BruteAttackVisual.SmashTag, false, true, new Vector3(560f, 60f, 0f));

            // Arremetida: el trigger Charge entra al aviso desde cualquier estado; al terminar el aviso corre en
            // bucle hasta que Charging pase a false (fin de la carrera) o llegue el trigger Crash (muro).
            AnimatorState windupState = machine.AddState("ChargeWindup", new Vector3(560f, -60f, 0f));
            windupState.motion = chargeWindup;
            windupState.speed = ChargeWindupLength / ChargeWarning;
            windupState.tag = BruteAttackVisual.ChargeWindupTag;

            AnimatorStateTransition toWindup = machine.AddAnyStateTransition(windupState);
            toWindup.AddCondition(AnimatorConditionMode.If, 0f, "Charge");
            toWindup.hasExitTime = false;
            toWindup.hasFixedDuration = true;
            toWindup.duration = 0.06f;
            toWindup.canTransitionToSelf = false;

            AnimatorState chargeState = machine.AddState("Charge", new Vector3(560f, -180f, 0f));
            chargeState.motion = charge;
            chargeState.speed = Mathf.Clamp(ChargeMoveSpeed / ChargeClipSpeed, 0.5f, 2.5f);
            chargeState.tag = BruteAttackVisual.ChargeTag;

            AnimatorStateTransition windupToCharge = windupState.AddTransition(chargeState);
            windupToCharge.hasExitTime = true;
            windupToCharge.exitTime = 0.94f;
            windupToCharge.hasFixedDuration = true;
            windupToCharge.duration = 0.06f;
            ModelSetupUtils.Link(chargeState, idleState, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");

            // Aturdido por otra causa (el Temblor de Gromm): con Stunned = true entra desde cualquier estado menos
            // el choque, que llega solo, y la muerte.
            foreach (AnimatorState state in new[] { idleState, walkState, runState, attackState, windupState, chargeState })
                ModelSetupUtils.Link(state, stunnedState, 0.15f).AddCondition(AnimatorConditionMode.If, 0f, "Stunned");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material bodyMaterial,
            GameObject maceAsset, Material maceMaterial)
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
                    if (skin.sharedMaterial != bodyMaterial) skin.sharedMaterial = bodyMaterial;

                if (!MountMace(root.transform, animator, maceAsset, maceMaterial, out Transform maceHead))
                    return null;

                BruteAttackVisual visual = root.GetComponent<BruteAttackVisual>();
                if (visual == null) visual = root.AddComponent<BruteAttackVisual>();
                var serialized = new SerializedObject(visual);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("maceHead").objectReferenceValue = maceHead;
                serialized.FindProperty("smashHitAt").floatValue = SmashHitTime / SmashLength;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Los efectos de los dos ataques (K4). Si algo les falta, el modelo queda montado igual.
                if (!BruteVfxSetup.Mount(root))
                    Debug.LogWarning($"[{Tag}] El bruto quedó montado sin efectos: revisa el error de BruteVfxSetup en la consola.");

                int triangles = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0)
                                + root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Bruto montado en {PrefabPath}: {triangles} triángulos entre el cuerpo, la maza y los planos de los efectos; " +
                          $"{ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto; cabeza a {(head != null ? head.position.y : 0f):F2} m y " +
                          $"mano derecha a {(rightHand != null ? rightHand.position.y : 0f):F2} m. " +
                          $"Animator: {ControllerPath} (Speed, Attack, Charge, Charging, Crash, Stunned, Hit y Die).");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Maza en la mano derecha, con la empuñadura en el hueco del puño y el mango saliendo por el lado del pulgar,
        /// y el anclaje del centro de su cabeza (para la estela y para saber dónde cae el golpe).
        /// </summary>
        private static bool MountMace(Transform root, Animator animator, GameObject maceAsset, Material maceMaterial, out Transform maceHead)
        {
            maceHead = null;

            Transform hand = ModelSetupUtils.FindDeep(root, ":RightHand");
            if (hand == null) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform index = ModelSetupUtils.FindDeep(root, ":RightHandIndex1");
            Transform thumb = ModelSetupUtils.FindDeep(root, ":RightHandThumb1");
            if (hand == null || index == null || thumb == null)
            {
                Debug.LogError($"[{Tag}] No encuentro los huesos de la mano derecha (RightHand, RightHandIndex1 y RightHandThumb1).");
                return false;
            }

            Vector3 a = (index.position - hand.position).normalized;
            Vector3 toThumb = thumb.position - hand.position;
            Vector3 b = (toThumb - a * Vector3.Dot(toThumb, a)).normalized;
            Vector3 n = Vector3.Cross(b, a);
            Vector3 grip = hand.position + a * MaceGrip.x + b * MaceGrip.y + n * MaceGrip.z;
            Vector3 toHead = (a * MaceAxis.x + b * MaceAxis.y + n * MaceAxis.z).normalized;
            Vector3 front = (a * MaceFront.x + b * MaceFront.y + n * MaceFront.z).normalized;

            // En Maza.fbx la cabeza va por +Y: el socket se orienta igual y la maza entra sin girar.
            Transform socket = new GameObject(MaceSocketName).transform;
            socket.SetPositionAndRotation(grip, Quaternion.LookRotation(front, toHead));
            socket.SetParent(hand, true);

            var mace = (GameObject)PrefabUtility.InstantiatePrefab(maceAsset, socket);
            mace.name = MaceName;
            mace.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(mace, maceMaterial);

            maceHead = ModelSetupUtils.AddAnchor(socket, MaceHeadName, new Vector3(0f, MaceHeadDistance, 0f));
            return true;
        }
    }
}
