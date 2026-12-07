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
    /// Monta a Varkas (tareas 44, 46 y 47) como prefab de modelo, sin código de juego:
    ///  1. Importa Varkas.fbx (esqueleto de Mixamo, con la capa como segunda malla), sus clips y las texturas, y
    ///     crea los materiales URP. Va como Generic, no como Humanoid: todos sus clips se hicieron para él en Blender
    ///     y así cada hueso se mueve tal como se animó, los 15 de la capa incluidos. Con Humanoid la alabarda daba
    ///     tirones (ver ModelSetupUtils.ImportGeneric).
    ///  2. Crea Varkas.controller con la convención de los enemigos (Speed, Attack, Hit y Die) más sus ataques:
    ///     Attack es el Barrido; Lunge, Lunging, Plant y Stuck manejan la Lanzada; Silence, Leap y PhaseChange son
    ///     la Orden de silencio, el Salto y el cambio de fase. Cada clip lleva su evento en el instante que importa.
    ///  3. Guarda Prefabs/Modelos/Varkas.prefab: modelo, Animator, alabarda en la mano derecha, VarkasAttackVisual y
    ///     los efectos de sus ataques (VarkasVfxSetup).
    /// El prefab de juego de Varkas lo lleva como hijo "Modelo": así arte y código no editan el mismo prefab.
    ///
    /// Menú: The Last Beat > Arte > Varkas. Es repetible: rehace todo y conserva los GUID del controller, los
    /// materiales y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class VarkasModelSetup
    {
        private const string Tag = "VarkasModelSetup";
        private const string Title = "Varkas";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Varkas";
        private const string ModelPath = Root + "/Varkas.fbx";                 // pose T de Mixamo, con skin: cuerpo y capa
        private const string BodyTexturePath = Root + "/Varkas_Color.jpg";
        private const string BodyMaterialPath = Root + "/Varkas.mat";
        private const string CapeTexturePath = Root + "/Capa_Color.jpg";
        private const string CapeMaterialPath = Root + "/Capa.mat";
        private const string HalberdPath = Root + "/Alabarda.fbx";             // agarre en el origen, punta hacia +Y, filo hacia +Z
        private const string HalberdTexturePath = Root + "/Alabarda_Color.jpg";
        private const string HalberdMaterialPath = Root + "/Alabarda.mat";
        private const string ControllerPath = Root + "/Varkas.controller";

        // Todos los clips salen de Blender, sobre el esqueleto de Mixamo de Varkas, con la capa ya simulada.
        private const string ClipFolder = Root + "/Clips";

        // Cada Varkas@clip.fbx trae las dos mallas, como el modelo: así tiene las mismas rutas de huesos que Varkas.fbx
        // (Armature/mixamorig:Hips/...) y cada curva encuentra el suyo. Walk y Run vienen en el sitio; los demás clips
        // llevan dentro el avance con el que se animaron (LungePlant adelanta el cuerpo 1,3 m y LungeRecover lo devuelve).
        private const string PrefabName = "Varkas";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        // Barrido (Sweep, 66 cuadros a 30 fps): carga a su derecha y a los 0,90 s la hoja cruza el frente. Ahí va el
        // evento OnSweepHit. La hoja se mueve entre los cuadros 24 y 31. Tabla de #42: aviso de 0,9 s.
        private const float SweepLength = 66f / 30f;
        private const float SweepFromTime = 24f / 30f;
        private const float SweepHitTime = 27f / 30f;
        private const float SweepToTime = 31f / 30f;
        private const float SweepWarning = 0.9f;

        // Lanzada: aviso de 1 s (lo que dura LungeWindup), embestida en bucle mientras Lunging sea true, y al llegar
        // se clava: en LungePlant (18 cuadros) la punta entra en el suelo a los 0,10 s (evento OnPlant).
        private const float LungeWindupLength = 30f / 30f;
        private const float LungeWarning = 1f;
        private const float LungePlantLength = 18f / 30f;
        private const float LungePlantHitTime = 3f / 30f;

        // Orden de silencio (Silence, 84 cuadros): la da a los 0,53 s (evento OnSilence) y la sostiene 1,5 s.
        private const float SilenceLength = 84f / 30f;
        private const float SilenceFromTime = 16f / 30f;
        private const float SilenceToTime = 61f / 30f;

        // Salto (Leap, 78 cuadros): despega a los 0,50 s y cae a los 1,20 s (evento OnLand). Tabla de #42: aviso de 1,2 s.
        private const float LeapLength = 78f / 30f;
        private const float LeapOffTime = 15f / 30f;
        private const float LeapLandTime = 36f / 30f;
        private const float LeapWarning = 1.2f;

        // Cambio de fase (PhaseChange, 60 cuadros): golpea el suelo con la contera a los 0,73 s (evento OnPhaseSlam).
        private const float PhaseLength = 60f / 30f;
        private const float PhaseSlamTime = 22f / 30f;

        // "Walk" avanza a 1,31 m/s y "Run" a 3,17 m/s. Camina mientras va despacio y trota a partir de RunFrom
        // (Speed es la velocidad del agente entre su máxima). El trote se ajusta para que los pies no patinen a la
        // velocidad máxima del NavMeshAgent de Varkas; si su tarea usa otra, se cambia aquí.
        private const float WalkClipSpeed = 1.31f;
        private const float RunClipSpeed = 3.17f;
        private const float MoveSpeed = 3f;
        private const float RunFrom = 0.7f;
        private const float WalkBelow = 0.6f;

        private const float HitSpeed = 1.3f;
        private const int TextureSize = 1024;
        private const int SmallTextureSize = 512;

        // ---------- Montaje ----------

        private const string HalberdSocketName = "AlabardaSocket";
        private const string HalberdName = "Alabarda";
        private const string BladeName = "Hoja";
        private const string BladeTipName = "Punta";
        private const string CapeName = "Capa";                 // la malla de la capa dentro de Varkas.fbx
        private const string CapeBonePrefix = "Cape_";          // sus 15 huesos, hijos de Spine2
        private static readonly string[] OwnObjects = { HalberdSocketName };

        // La alabarda se coloca con tres huesos de ayuda que el modelo trae en la mano derecha: el centro del agarre,
        // un punto hacia la hoja y otro hacia donde mira el filo. Así no depende de la pose en que Unity lo importe.
        private const string GripBone = "Alabarda_Agarre";
        private const string GripTipBone = "Alabarda_Punta";
        private const string GripFrontBone = "Alabarda_Frente";

        // Del agarre a la punta y al centro de la hoja del hacha, a lo largo del asta; y de ahí al filo.
        private const float TipDistance = 1.1f;
        private const float BladeDistance = 0.6f;
        private const float BladeOffset = 0.18f;

        // ---------- Escena de prueba ----------
        private const int TestSlot = 4;             // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 100f;         // de perfil: la Lanzada y el Salto salen hacia la derecha
        private const float TestLaneZ = 6.5f;       // dos filas por detrás, para que su Lanzada no se cruce con la Arremetida del bruto
        private const float TestLabelHeight = 3.3f;
        private const float TestLungeDistance = 4.5f;   // lo que recorre en la escena de prueba (en el juego, 7 m: la línea mide 9)
        private const float LungeTipAhead = 2f;         // de donde se detiene el objeto a donde se clava la punta

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Varkas: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo de Varkas quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Varkas: verlo en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Varkas: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Varkas", PreviewSteps())) return;

            GameObject instance = SetupUtils.FindRoot(PrefabName);
            if (instance == null) return;

            // Su fila, la etiqueta por encima de los cuernos y el componente que lo mueve en la Lanzada y el Salto.
            instance.transform.position += new Vector3(0f, 0f, TestLaneZ);
            ModelAnimationPreview preview = instance.GetComponent<ModelAnimationPreview>();
            if (preview != null) SetupUtils.SetFloat(preview, "labelHeight", TestLabelHeight);

            VarkasLungeVfx lungeVfx = instance.GetComponentInChildren<VarkasLungeVfx>(true);
            VarkasLeapVfx leapVfx = instance.GetComponentInChildren<VarkasLeapVfx>(true);

            VarkasAttackPreview mover = instance.GetComponent<VarkasAttackPreview>();
            if (mover == null) mover = instance.AddComponent<VarkasAttackPreview>();
            SetupUtils.Set(mover, "animator", instance.GetComponent<Animator>());
            SetupUtils.Set(mover, "varkas", instance.GetComponent<VarkasAttackVisual>());
            SetupUtils.Set(mover, "lunge", lungeVfx);
            SetupUtils.Set(mover, "leap", leapVfx);
            SetupUtils.SetFloat(mover, "lungeDistance", TestLungeDistance);

            // Aquí la línea de aviso llega solo hasta donde se clava; en el prefab marca los 9 m de la tabla.
            if (lungeVfx != null) SetupUtils.SetFloat(lungeVfx, "distance", TestLungeDistance + LungeTipAhead);

            SetupUtils.SaveScene();
            Selection.activeGameObject = instance;
            Debug.Log($"[{Tag}] Varkas en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 3f),
                ModelSetupUtils.Step("Walk · caminar", ModelAnimationPreview.StepKind.Float, "Speed", 0.4f, 2.5f),
                ModelSetupUtils.Step("Run · trotar", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("Attack · Barrido (la hoja cruza a los 0,90 s)", ModelAnimationPreview.StepKind.Trigger, "Attack", 0f, 3f),
                ModelSetupUtils.Step("Lunge · Lanzada", ModelAnimationPreview.StepKind.Bool, "Lunging", 1f, 0.05f),
                ModelSetupUtils.Step("Lunge · Lanzada (aviso de 1 s, embiste, queda clavado 1,5 s y la arranca)", ModelAnimationPreview.StepKind.Trigger, "Lunge", 0f, 5.2f),
                ModelSetupUtils.Step("Silence · Orden de silencio (el anillo crece 1,5 s)", ModelAnimationPreview.StepKind.Trigger, "Silence", 0f, 3.6f),
                ModelSetupUtils.Step("Leap · Salto (cae a los 1,20 s)", ModelAnimationPreview.StepKind.Trigger, "Leap", 0f, 3.6f),
                ModelSetupUtils.Step("PhaseChange · cambio de fase", ModelAnimationPreview.StepKind.Trigger, "PhaseChange", 0f, 2.8f),
                ModelSetupUtils.Step("Hit · recibe un golpe de frente", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.7f),
                ModelSetupUtils.Step("Hit2 · recibe un golpe por la derecha", ModelAnimationPreview.StepKind.Trigger, "Hit2", 0f, 1.8f),
                ModelSetupUtils.Step("Die · muere (cae hacia atrás)", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 4.8f),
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
            ModelSetupUtils.ConfigureTexture(CapeTexturePath, SmallTextureSize);
            ModelSetupUtils.ConfigureTexture(HalberdTexturePath, SmallTextureSize);

            GameObject halberdAsset = ModelSetupUtils.ImportStatic(Tag, HalberdPath);
            if (halberdAsset == null) return false;

            // El material del cuerpo se reparte a todo el modelo; el de la capa se pone después, en su malla. Por eso
            // se crea sin modelo: la ruta de la textura no tiene importador de modelos y no remapea nada.
            Material bodyMaterial = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, BodyTexturePath, BodyMaterialPath, 0.15f);
            Material capeMaterial = ModelSetupUtils.TexturedMaterial(Tag, CapeTexturePath, CapeTexturePath, CapeMaterialPath, 0.05f);
            Material halberdMaterial = ModelSetupUtils.TexturedMaterial(Tag, HalberdPath, HalberdTexturePath, HalberdMaterialPath, 0.35f);
            if (bodyMaterial == null || capeMaterial == null || halberdMaterial == null) return false;

            // Los remaps de material reimportan los modelos: la alabarda y el avatar se leen después. El avatar de un
            // modelo Generic solo acompaña al Animator; si Unity no lo crea, los clips se reproducen igual.
            halberdAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HalberdPath);
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);

            AnimationClip idle = Clip("Idle", true);
            AnimationClip walk = Clip("Walk", true);
            AnimationClip run = Clip("Run", true);
            AnimationClip hit = Clip("Hit", false);
            AnimationClip hit2 = Clip("Hit2", false);
            AnimationClip death = Clip("Death", false);
            AnimationClip sweep = Clip("Sweep", false, "OnSweepHit", SweepHitTime / SweepLength);
            AnimationClip lungeWindup = Clip("LungeWindup", false);
            AnimationClip lunge = Clip("Lunge", true);
            AnimationClip lungePlant = Clip("LungePlant", false, "OnPlant", LungePlantHitTime / LungePlantLength);
            AnimationClip stuck = Clip("Stuck", true);
            AnimationClip lungeRecover = Clip("LungeRecover", false);
            AnimationClip silence = Clip("Silence", false, "OnSilence", SilenceFromTime / SilenceLength);
            AnimationClip leap = Clip("Leap", false, "OnLand", LeapLandTime / LeapLength);
            AnimationClip phaseChange = Clip("PhaseChange", false, "OnPhaseSlam", PhaseSlamTime / PhaseLength);

            AnimationClip[] all = { idle, walk, run, hit, hit2, death, sweep, lungeWindup, lunge, lungePlant, stuck, lungeRecover, silence, leap, phaseChange };
            if (all.Any(clip => clip == null))
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Walk, Run, Hit, Hit2, Death, Sweep, LungeWindup, Lunge, LungePlant, " +
                               "Stuck, LungeRecover, Silence, Leap o PhaseChange): no se monta a Varkas.");
                return false;
            }

            AnimatorController controller = BuildController(idle, walk, run, hit, hit2, death, sweep, lungeWindup, lunge, lungePlant, stuck,
                lungeRecover, silence, leap, phaseChange);
            GameObject prefab = BuildPrefab(avatar, controller, bodyMaterial, capeMaterial, halberdAsset, halberdMaterial);
            return prefab != null;
        }

        /// <summary>Importa Clips/Varkas@nombre.fbx tal como viene de Blender (ModelSetupUtils.ImportGenericClip).</summary>
        private static AnimationClip Clip(string name, bool loop, string eventName = null, float eventTime = -1f)
        {
            return ModelSetupUtils.ImportGenericClip(Tag, ClipFolder + "/Varkas@" + name + ".fbx",
                new ModelSetupUtils.ClipSpec(name, loop, true, eventName, eventTime));
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip hit,
            AnimationClip hit2, AnimationClip death, AnimationClip sweep, AnimationClip lungeWindup, AnimationClip lunge, AnimationClip lungePlant,
            AnimationClip stuck, AnimationClip lungeRecover, AnimationClip silence, AnimationClip leap, AnimationClip phaseChange)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);          // 0 a 1: velocidad del agente entre su máxima
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);       // Barrido
            controller.AddParameter("Lunge", AnimatorControllerParameterType.Trigger);        // Lanzada: empieza el aviso y después embiste
            controller.AddParameter("Lunging", AnimatorControllerParameterType.Bool);         // false: deja de embestir y vuelve al reposo
            controller.AddParameter("Plant", AnimatorControllerParameterType.Trigger);        // llegó al final de la línea: se clava
            controller.AddParameter("Stuck", AnimatorControllerParameterType.Bool);           // true: clavado hasta que vuelva a false
            controller.AddParameter("Silence", AnimatorControllerParameterType.Trigger);      // Orden de silencio
            controller.AddParameter("Leap", AnimatorControllerParameterType.Trigger);         // Salto
            controller.AddParameter("PhaseChange", AnimatorControllerParameterType.Trigger);  // cambio de fase
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit2", AnimatorControllerParameterType.Trigger);         // el mismo golpe, recibido por la derecha
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState idleState = machine.AddState("Idle", new Vector3(250f, 0f, 0f));
            idleState.motion = idle;
            AnimatorState walkState = machine.AddState("Walk", new Vector3(250f, 120f, 0f));
            walkState.motion = walk;
            walkState.speed = Mathf.Clamp(MoveSpeed * 0.45f / WalkClipSpeed, 0.6f, 1.6f);
            AnimatorState runState = machine.AddState("Run", new Vector3(250f, 240f, 0f));
            runState.motion = run;
            runState.speed = Mathf.Clamp(MoveSpeed / RunClipSpeed, 0.5f, 2f);
            machine.defaultState = idleState;

            ModelSetupUtils.Link(idleState, walkState).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, idleState).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            ModelSetupUtils.Link(walkState, runState, 0.2f).AddCondition(AnimatorConditionMode.Greater, RunFrom, "Speed");
            ModelSetupUtils.Link(runState, walkState, 0.2f).AddCondition(AnimatorConditionMode.Less, WalkBelow, "Speed");

            // El orden importa: si dos triggers coinciden en el mismo cuadro, gana la transición añadida primero.
            // Morir no tiene salida.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Die", death, 1f, null, false, false, new Vector3(560f, 420f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "PhaseChange", phaseChange, 1f, VarkasAttackVisual.PhaseChangeTag, false, true, new Vector3(560f, 300f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit", hit, HitSpeed, null, true, true, new Vector3(560f, 180f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit2", hit2, HitSpeed, null, true, true, new Vector3(800f, 180f, 0f));

            // Lanzada, final: el trigger Plant clava la alabarda; al terminar pasa solo a "clavado", donde tira de ella
            // mientras Stuck sea true, y después la arranca y vuelve al reposo.
            AnimatorState plantState = ModelSetupUtils.AddTriggeredState(machine, idleState, "Plant", lungePlant, 1f,
                VarkasAttackVisual.LungePlantTag, false, false, new Vector3(1060f, -180f, 0f));
            AnimatorState stuckState = machine.AddState("Stuck", new Vector3(1060f, -60f, 0f));
            stuckState.motion = stuck;
            stuckState.tag = VarkasAttackVisual.StuckTag;
            AnimatorState recoverState = machine.AddState("LungeRecover", new Vector3(1060f, 60f, 0f));
            recoverState.motion = lungeRecover;
            recoverState.tag = VarkasAttackVisual.LungeRecoverTag;

            Chain(plantState, stuckState, 0.95f, 0.04f);
            ModelSetupUtils.Link(stuckState, recoverState, 0.08f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Stuck");
            Chain(recoverState, idleState, 0.9f, 0.1f);

            // Los avisos están hechos a la medida de la tabla: con la velocidad en 1 el golpe cae en su tiempo. Si la
            // tabla cambia, se toca la constante de arriba y la velocidad del estado se ajusta sola.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Attack", sweep, SweepHitTime / SweepWarning,
                VarkasAttackVisual.SweepTag, false, true, new Vector3(560f, 60f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Silence", silence, 1f,
                VarkasAttackVisual.SilenceTag, false, true, new Vector3(800f, 60f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Leap", leap, LeapLandTime / LeapWarning,
                VarkasAttackVisual.LeapTag, false, true, new Vector3(800f, -60f, 0f));

            // Lanzada, principio: el trigger Lunge entra al aviso desde cualquier estado; al terminar embiste en bucle
            // hasta que llegue el trigger Plant (final de la línea) o Lunging pase a false (se cancela).
            AnimatorState windupState = machine.AddState("LungeWindup", new Vector3(560f, -60f, 0f));
            windupState.motion = lungeWindup;
            windupState.speed = LungeWindupLength / LungeWarning;
            windupState.tag = VarkasAttackVisual.LungeWindupTag;

            AnimatorStateTransition toWindup = machine.AddAnyStateTransition(windupState);
            toWindup.AddCondition(AnimatorConditionMode.If, 0f, "Lunge");
            toWindup.hasExitTime = false;
            toWindup.hasFixedDuration = true;
            toWindup.duration = 0.06f;
            toWindup.canTransitionToSelf = false;

            AnimatorState lungeState = machine.AddState("Lunge", new Vector3(560f, -180f, 0f));
            lungeState.motion = lunge;
            lungeState.tag = VarkasAttackVisual.LungeTag;

            Chain(windupState, lungeState, 0.95f, 0.04f);
            ModelSetupUtils.Link(lungeState, idleState, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Lunging");

            AddMovementExits(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        // Estados de ataque que se pueden interrumpir andando, y desde qué parte de su clip (justo después del golpe).
        // Sin esto el Animator solo los deja por tiempo, cerca del final del clip, y pasa por Idle: el código suelta antes a Varkas
        // (Barrido: el clip dura 2,2 s y el ataque acaba a los 1,4 s) y se movía sin animar los pies.
        private static (string state, float exitTime)[] MovementExits => new[]
        {
            ("Attack", SweepToTime / SweepLength),
            ("Silence", SilenceToTime / SilenceLength),
            ("Leap", (LeapLandTime + 0.15f) / LeapLength),
            ("LungeRecover", 0.5f),
            ("PhaseChange", (PhaseSlamTime + 0.3f) / PhaseLength),
        };

        /// <summary>Estos estados pasan a Walk (y de ahí a Run) en cuanto hay velocidad, desde su exitTime. Va antes de la salida a Idle.</summary>
        private static int AddMovementExits(AnimatorStateMachine machine)
        {
            AnimatorState walk = null;
            foreach (ChildAnimatorState child in machine.states)
                if (child.state.name == "Walk") walk = child.state;
            if (walk == null) return 0;

            int added = 0;
            foreach ((string name, float exitTime) in MovementExits)
            {
                AnimatorState state = null;
                foreach (ChildAnimatorState child in machine.states)
                    if (child.state.name == name) state = child.state;
                if (state == null) continue;

                bool exists = false;
                foreach (AnimatorStateTransition existing in state.transitions) exists |= existing.destinationState == walk;
                if (exists) continue; // ya está (se puede repetir)

                AnimatorStateTransition transition = state.AddTransition(walk);
                transition.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                transition.hasExitTime = true;
                transition.exitTime = Mathf.Clamp01(exitTime);
                transition.hasFixedDuration = true;
                transition.duration = 0.12f;

                // Primero ésta: el Animator toma la primera transición que se cumple.
                var ordered = new System.Collections.Generic.List<AnimatorStateTransition> { transition };
                foreach (AnimatorStateTransition other in state.transitions) if (other != transition) ordered.Add(other);
                state.transitions = ordered.ToArray();
                added++;
            }

            return added;
        }

        /// <summary>
        /// Arregla el Varkas.controller que ya existe (sin reimportar clips ni rehacer el prefab): sus ataques se interrumpen andando.
        /// Comando: -executeMethod TheLastBeat.EditorTools.VarkasModelSetup.PatchMovementExits
        /// </summary>
        [MenuItem(MenuRoot + "Varkas: arreglar que al atacar se quede sin andar")]
        public static void PatchMovementExits()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[{Tag}] No existe {ControllerPath}.");
                return;
            }

            int added = AddMovementExits(controller.layers[0].stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] {ControllerPath}: {added} estados de ataque ya se interrumpen andando (Speed > 0,1).");
        }

        /// <summary>Paso automático de un estado al siguiente cuando su clip llega a esa parte.</summary>
        private static void Chain(AnimatorState source, AnimatorState next, float exitTime, float duration)
        {
            AnimatorStateTransition transition = source.AddTransition(next);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.hasFixedDuration = true;
            transition.duration = duration;
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material bodyMaterial, Material capeMaterial,
            GameObject halberdAsset, Material halberdMaterial)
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

                bool capeFound = false;
                foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    bool isCape = skin.name == CapeName;
                    capeFound |= isCape;
                    Material wanted = isCape ? capeMaterial : bodyMaterial;
                    if (skin.sharedMaterial != wanted) skin.sharedMaterial = wanted;
                    // El Salto sube el cuerpo 2 m y la capa vuela lejos del hueso raíz: sin esto podrían dejar de dibujarse.
                    skin.updateWhenOffscreen = true;
                }

                if (!capeFound) Debug.LogWarning($"[{Tag}] {ModelPath} no trae la malla \"{CapeName}\": Varkas queda sin capa.");

                if (!MountHalberd(root.transform, animator, halberdAsset, halberdMaterial, out Transform blade, out Transform bladeTip))
                    return null;

                VarkasAttackVisual visual = root.GetComponent<VarkasAttackVisual>();
                if (visual == null) visual = root.AddComponent<VarkasAttackVisual>();
                var serialized = new SerializedObject(visual);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("blade").objectReferenceValue = blade;
                serialized.FindProperty("bladeTip").objectReferenceValue = bladeTip;
                serialized.FindProperty("sweepFrom").floatValue = SweepFromTime / SweepLength;
                serialized.FindProperty("sweepHitAt").floatValue = SweepHitTime / SweepLength;
                serialized.FindProperty("sweepTo").floatValue = SweepToTime / SweepLength;
                serialized.FindProperty("silenceFrom").floatValue = SilenceFromTime / SilenceLength;
                serialized.FindProperty("silenceTo").floatValue = SilenceToTime / SilenceLength;
                serialized.FindProperty("leapOffAt").floatValue = LeapOffTime / LeapLength;
                serialized.FindProperty("leapLandAt").floatValue = LeapLandTime / LeapLength;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Los efectos de sus ataques (K4). Si algo les falta, el modelo queda montado igual.
                if (!VarkasVfxSetup.Mount(root))
                    Debug.LogWarning($"[{Tag}] Varkas quedó montado sin efectos: revisa el error de VarkasVfxSetup en la consola.");

                int triangles = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0)
                                + root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                int capeBones = root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith(CapeBonePrefix));
                Transform head = ModelSetupUtils.FindDeep(root.transform, ":Head");

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Varkas montado en {PrefabPath}: {triangles} triángulos entre el cuerpo, la capa, la alabarda y los planos de los efectos; " +
                          $"{ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto; cabeza a {(head != null ? head.position.y : 0f):F2} m; " +
                          $"{capeBones} huesos de capa. Animator: {ControllerPath} (Speed, Attack, Lunge, Lunging, Plant, Stuck, Silence, Leap, PhaseChange, Hit, Hit2 y Die).");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Alabarda en la mano derecha, en el punto y con la orientación que marcan los tres huesos de ayuda del
        /// modelo, y los anclajes de la hoja del hacha (para la estela) y de la punta (para saber dónde se clava).
        /// </summary>
        private static bool MountHalberd(Transform root, Animator animator, GameObject halberdAsset, Material halberdMaterial,
            out Transform blade, out Transform bladeTip)
        {
            blade = null;
            bladeTip = null;

            Transform hand = ModelSetupUtils.FindDeep(root, ":RightHand");
            Transform grip = ModelSetupUtils.FindDeep(root, GripBone);
            Transform gripTip = ModelSetupUtils.FindDeep(root, GripTipBone);
            Transform gripFront = ModelSetupUtils.FindDeep(root, GripFrontBone);
            if (hand == null || grip == null || gripTip == null || gripFront == null)
            {
                Debug.LogError($"[{Tag}] No encuentro la mano derecha o sus huesos de ayuda ({GripBone}, {GripTipBone} y {GripFrontBone}): ¿es el Varkas.fbx nuevo?");
                return false;
            }

            Vector3 toTip = (gripTip.position - grip.position).normalized;
            Vector3 toFront = gripFront.position - grip.position;
            Vector3 front = (toFront - toTip * Vector3.Dot(toFront, toTip)).normalized;

            // En Alabarda.fbx la punta va por +Y y el filo por +Z: el socket se orienta igual y la alabarda entra sin girar.
            Transform socket = new GameObject(HalberdSocketName).transform;
            socket.SetPositionAndRotation(grip.position, Quaternion.LookRotation(front, toTip));
            socket.SetParent(hand, true);

            var halberd = (GameObject)PrefabUtility.InstantiatePrefab(halberdAsset, socket);
            halberd.name = HalberdName;
            halberd.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(halberd, halberdMaterial);

            blade = ModelSetupUtils.AddAnchor(socket, BladeName, new Vector3(0f, BladeDistance, BladeOffset));
            bladeTip = ModelSetupUtils.AddAnchor(socket, BladeTipName, new Vector3(0f, TipDistance, 0f));
            return true;
        }
    }
}
