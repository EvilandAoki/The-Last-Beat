using System.Collections.Generic;
using System.Linq;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta el demonio arquero (tareas 44, 46 y 47) como prefab de modelo, sin código de juego:
    ///  1. Importa Arquero.fbx (esqueleto de Mixamo) como Humanoid, sus clips y las texturas, y crea los materiales URP.
    ///  2. Crea Arquero.controller con la convención de los enemigos: Speed, Attack, Hit y Die, más SkyShot (Lluvia de
    ///     flechas) y Retreat (retroceder). Los clips Shoot y SkyShot llevan el evento OnHit al soltar la flecha.
    ///  3. Guarda Prefabs/Modelos/Arquero.prefab: modelo, Animator, arco en la mano izquierda, carcaj en la espalda,
    ///     cuerda y flecha (ArcherBowVisual), los puntos de anclaje y los efectos de sus ataques (ArcherVfxSetup).
    /// El prefab de juego del arquero (tarea 55) lo lleva como hijo "Modelo": así arte y código no editan el mismo prefab.
    ///
    /// Menú: The Last Beat > Arte > Arquero. Es repetible: rehace todo y conserva los GUID del controller, los
    /// materiales y el prefab. Si cambias un ajuste de aquí arriba, vuelve a ejecutarlo.
    /// </summary>
    public static class ArcherModelSetup
    {
        private const string Tag = "ArcherModelSetup";
        private const string Title = "Arquero";

        // ---------- Archivos ----------
        private const string Root = "Assets/_Project/Art/Models/Arquero";
        private const string ModelPath = Root + "/Arquero.fbx";               // pose T de Mixamo, con skin
        private const string BodyTexturePath = Root + "/Arquero_Color.jpg";
        private const string BodyMaterialPath = Root + "/Arquero.mat";
        private const string BowPath = Root + "/Arco.fbx";
        private const string BowTexturePath = Root + "/Arco_Color.jpg";
        private const string BowMaterialPath = Root + "/Arco.mat";
        private const string QuiverPath = Root + "/Carcaj.fbx";
        private const string QuiverTexturePath = Root + "/Carcaj_Color.jpg";
        private const string QuiverMaterialPath = Root + "/Carcaj.mat";
        private const string ArrowPath = Root + "/Flecha.fbx";
        private const string ArrowTexturePath = Root + "/Flecha_Color.png";
        private const string ArrowMaterialPath = Root + "/Flecha.mat";
        private const string StringMaterialPath = Root + "/ArcoCuerda.mat";
        private const string ControllerPath = Root + "/Arquero.controller";

        private const string ClipFolder = Root + "/Clips";
        private const string IdlePath = ClipFolder + "/Arquero@Idle.fbx";       // Blender: pose de pie del paquete de arco, con respiración
        private const string RunPath = ClipFolder + "/Arquero@Run.fbx";         // Mixamo: Standing Run Forward
        private const string RetreatPath = ClipFolder + "/Arquero@Retreat.fbx"; // Mixamo: Standing Run Back (opcional: si falta, no se crea el estado)
        private const string ShootPath = ClipFolder + "/Arquero@Shoot.fbx";     // Blender: Standing Draw Arrow + Standing Aim Recoil
        private const string SkyShotPath = ClipFolder + "/Arquero@SkyShot.fbx"; // Blender: el mismo disparo apuntando al cielo
        private const string DeathPath = ClipFolder + "/Arquero@Death.fbx";     // Mixamo: Standing Death Right 02

        // Recibir golpe: la reacción del caballero, que al ser Humanoid sirve igual (como hace el soldado).
        private const string HitClipPath = "Assets/_Project/Art/Models/Caballero/Clips/Caballero@HitGut.fbx";
        private const string HitClipName = "HitGut";
        private const string HeroModelPath = "Assets/_Project/Art/Models/Hero/Hero.fbx";

        private const string PrefabName = "Arquero";
        internal const string PrefabPath = ModelSetupUtils.ModelPrefabFolder + "/" + PrefabName + ".prefab";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------

        // Shoot y SkyShot duran 1,30 s (39 cuadros a 30 fps): a los 0,23 s tiene la flecha en la mano, a los 0,40 s
        // la monta en la cuerda y a los 0,80 s la suelta. Ahí va el evento OnHit.
        private const float ShotLength = 39f / 30f;
        private const float ArrowTakenTime = 7f / 30f;
        private const float NockTime = 12f / 30f;
        private const float ReleaseTime = 24f / 30f;

        // Tabla de #42. Flecha apuntada: apunta 0,8 s y suelta. Lluvia de flechas: dispara al cielo con la misma
        // preparación; el aro del suelo aparece al soltar y las flechas caen 1,2 s después (ArcherVfxSetup),
        // como en el video de referencia.
        // La velocidad de cada estado se calcula para que la suelta del clip caiga en ese tiempo.
        private const float AimedShotWindup = 0.8f;
        private const float RainShotWindup = 0.8f;

        // "Standing Run Forward" avanza a 3,83 m/s. Se ajusta la velocidad del estado para que los pies no patinen
        // a la velocidad del NavMeshAgent del arquero; si la tarea 55 usa otra, se cambia aquí.
        private const float RunClipSpeed = 3.83f;
        private const float MoveSpeed = 3.5f;

        private const float HitSpeed = 1.5f;
        private const int TextureSize = 1024;
        private const int WeaponTextureSize = 512;

        // ---------- Montaje (medido en Blender sobre el clip de disparo) ----------

        private const string BowSocketName = "ArcoSocket";
        private const string BowName = "Arco";
        private const string UpperTipName = "PuntaArriba";
        private const string LowerTipName = "PuntaAbajo";
        private const string ArrowSpawnName = "SalidaFlecha";
        private const string StringName = "Cuerda";
        private const string QuiverSocketName = "CarcajSocket";
        private const string QuiverName = "Carcaj";
        private const string StringHandName = "ManoCuerda";
        private const string HandArrowName = "FlechaMano";
        private static readonly string[] OwnObjects = { BowSocketName, QuiverSocketName, StringHandName };

        // El arco se coloca respecto a la palma, con tres ejes que salen de los huesos de la mano izquierda:
        // a = muñeca -> nudillo del dedo medio, b = nudillo del índice -> nudillo del meñique (perpendicular a "a")
        // y n = la normal de la palma. Así no depende de la pose en que Unity importe el modelo.
        private const float BowGripAlongPalm = 0.75f;                                             // empuñadura: de la muñeca al nudillo medio
        private static readonly Vector3 BowUpperLimb = new Vector3(0.1562f, -0.9103f, 0.3833f);   // pala superior, en (a, b, n)
        private static readonly Vector3 BowBack = new Vector3(0.9253f, 0.2707f, 0.2657f);         // lomo del arco: el lado que mira al blanco

        // En el socket del arco: Y = pala superior, Z = hacia el blanco. Las puntas quedan 6,7 cm por detrás de la empuñadura.
        private const float BowTipHeight = 0.5955f;
        private const float BowTipBack = -0.0666f;
        private static readonly Vector3 ArrowSpawnLocal = new Vector3(0.02f, 0.024f, 0.06f);       // por donde pasa la flecha, justo delante de la empuñadura
        private const float StringWidth = 0.012f;
        private static readonly Color StringColor = new Color(0.87f, 0.82f, 0.66f);

        // Punto de la mano derecha que agarra la cuerda: de la muñeca al nudillo del índice.
        private const float StringHandAlongFinger = 0.9f;

        // Carcaj: en la espalda, sobre la correa, con la boca encima del hombro derecho (ahí va la mano a buscar la
        // flecha). En el espacio del modelo: X derecha, Y arriba, Z al frente.
        private static readonly Vector3 QuiverFromChest = new Vector3(0.055f, -0.0059f, -0.1412f); // centro del carcaj respecto al hueso Spine2
        private static readonly Vector3 QuiverMouth = new Vector3(0.539f, 0.8347f, -0.113f);       // hacia dónde apunta la boca
        private static readonly Vector3 QuiverFace = new Vector3(-0.0613f, -0.0949f, -0.9936f);    // la cara con el remate en V mira hacia atrás

        // ---------- Escena de prueba ----------
        private const int TestSlot = 2;       // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas y aldeano
        private const float TestYaw = 100f;   // de perfil: al apuntar se le ve el pecho y los efectos salen hacia la derecha

        private const string MenuRoot = "The Last Beat/Arte/";

        [MenuItem(MenuRoot + "Arquero: montar el modelo (importar + Animator + prefab)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;

            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El modelo del arquero quedó en " + PrefabPath + ".\n\n¿Abrir la escena de prueba para ver sus animaciones?",
                    "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Arquero: verlo en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + PrefabPath + ".\nEjecuta primero \"Arquero: montar el modelo\".", "Entendido");
                return;
            }

            bool hasRetreat = AssetImporter.GetAtPath(RetreatPath) != null;
            if (ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, "Arquero", PreviewSteps(hasRetreat)))
                Debug.Log($"[{Tag}] Arquero en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps(bool hasRetreat)
        {
            var steps = new List<ModelAnimationPreview.Step>
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 2.5f),
                ModelSetupUtils.Step("Run · correr", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
            };

            if (hasRetreat)
            {
                steps.Add(ModelSetupUtils.Step("Retreat · retroceder", ModelAnimationPreview.StepKind.Bool, "Retreat", 1f, 2.5f));
                steps.Add(ModelSetupUtils.Step("Run · correr", ModelAnimationPreview.StepKind.Bool, "Retreat", 0f, 0.6f));
            }

            steps.Add(ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1f));
            steps.Add(ModelSetupUtils.Step("Attack · Flecha apuntada (suelta a los 0,80 s)", ModelAnimationPreview.StepKind.Trigger, "Attack", 0f, 2.2f));
            steps.Add(ModelSetupUtils.Step("SkyShot · Lluvia de flechas (el aro sale al soltar y caen 1,2 s después)", ModelAnimationPreview.StepKind.Trigger, "SkyShot", 0f, 4.4f));
            steps.Add(ModelSetupUtils.Step("Hit · recibe un golpe", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.2f));
            steps.Add(ModelSetupUtils.Step("Die · muere", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 3.2f));
            return steps.ToArray();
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
            ModelSetupUtils.ConfigureTexture(BowTexturePath, WeaponTextureSize);
            ModelSetupUtils.ConfigureTexture(QuiverTexturePath, WeaponTextureSize);
            ModelSetupUtils.ConfigureTexture(ArrowTexturePath, 32, true);

            GameObject bowAsset = ModelSetupUtils.ImportStatic(Tag, BowPath);
            GameObject quiverAsset = ModelSetupUtils.ImportStatic(Tag, QuiverPath);
            GameObject arrowAsset = ModelSetupUtils.ImportStatic(Tag, ArrowPath);
            if (bowAsset == null || quiverAsset == null || arrowAsset == null) return false;

            Material bodyMaterial = ModelSetupUtils.TexturedMaterial(Tag, ModelPath, BodyTexturePath, BodyMaterialPath, 0.15f);
            Material bowMaterial = ModelSetupUtils.TexturedMaterial(Tag, BowPath, BowTexturePath, BowMaterialPath, 0.25f);
            Material quiverMaterial = ModelSetupUtils.TexturedMaterial(Tag, QuiverPath, QuiverTexturePath, QuiverMaterialPath, 0.2f);
            Material arrowMaterial = ModelSetupUtils.TexturedMaterial(Tag, ArrowPath, ArrowTexturePath, ArrowMaterialPath, 0.2f);
            Material stringMaterial = ModelSetupUtils.UnlitColorMaterial(Tag, StringMaterialPath, StringColor);
            if (bodyMaterial == null || bowMaterial == null || quiverMaterial == null || arrowMaterial == null || stringMaterial == null) return false;

            // Los remaps de material reimportan los modelos: las piezas y el avatar se leen después.
            bowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BowPath);
            quiverAsset = AssetDatabase.LoadAssetAtPath<GameObject>(QuiverPath);
            arrowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPath);
            Avatar avatar = ModelSetupUtils.LoadAvatar(ModelPath);
            if (avatar == null)
            {
                Debug.LogError($"[{Tag}] {ModelPath} se quedó sin avatar tras reimportar.");
                return false;
            }

            float release = ReleaseTime / ShotLength;
            AnimationClip idle = ModelSetupUtils.ImportBlenderClip(Tag, IdlePath, avatar, new ModelSetupUtils.ClipSpec("Idle", true, true));
            AnimationClip run = ModelSetupUtils.ImportMixamoClip(Tag, RunPath, avatar, new ModelSetupUtils.ClipSpec("Run", true, false));
            AnimationClip shoot = ModelSetupUtils.ImportBlenderClip(Tag, ShootPath, avatar, new ModelSetupUtils.ClipSpec("Shoot", false, true, "OnHit", release));
            AnimationClip skyShot = ModelSetupUtils.ImportBlenderClip(Tag, SkyShotPath, avatar, new ModelSetupUtils.ClipSpec("SkyShot", false, true, "OnHit", release));
            AnimationClip death = ModelSetupUtils.ImportMixamoClip(Tag, DeathPath, avatar, new ModelSetupUtils.ClipSpec("Death", false, true));
            if (idle == null || run == null || shoot == null || skyShot == null || death == null)
            {
                Debug.LogError($"[{Tag}] Falta algún clip en {ClipFolder} (Idle, Run, Shoot, SkyShot o Death): no se monta el arquero.");
                return false;
            }

            AnimationClip retreat = null;
            if (AssetImporter.GetAtPath(RetreatPath) != null)
                retreat = ModelSetupUtils.ImportMixamoClip(Tag, RetreatPath, avatar, new ModelSetupUtils.ClipSpec("Retreat", true, false));
            else
                Debug.LogWarning($"[{Tag}] Falta {RetreatPath} (Mixamo: Standing Run Back, sin skin). El parámetro Retreat queda creado, pero sin su estado: mientras tanto retrocede con la animación de correr.");

            AnimationClip hit = ModelSetupUtils.LoadSubAsset<AnimationClip>(HitClipPath, HitClipName);
            if (hit == null) hit = ModelSetupUtils.LoadSubAsset<AnimationClip>(HeroModelPath, "Hit");
            if (hit == null) Debug.LogWarning($"[{Tag}] No encuentro la reacción al golpe ({HitClipPath}): el estado Hit queda sin animación.");

            AnimatorController controller = BuildController(idle, run, retreat, shoot, skyShot, hit, death);
            GameObject prefab = BuildPrefab(avatar, controller, bodyMaterial, bowAsset, bowMaterial, quiverAsset, quiverMaterial,
                arrowAsset, arrowMaterial, stringMaterial);
            return prefab != null;
        }

        // ---------------------------------------------------------------- 2. Animator

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip run, AnimationClip retreat,
            AnimationClip shoot, AnimationClip skyShot, AnimationClip hit, AnimationClip death)
        {
            AnimatorController controller = ModelSetupUtils.EmptyController(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);       // 0 a 1: velocidad del agente entre su máxima
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);    // Flecha apuntada
            controller.AddParameter("SkyShot", AnimatorControllerParameterType.Trigger);   // Lluvia de flechas
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Retreat", AnimatorControllerParameterType.Bool);      // true: se mueve de espaldas, mirando al héroe

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState idleState = machine.AddState("Idle", new Vector3(250f, 0f, 0f));
            idleState.motion = idle;
            AnimatorState runState = machine.AddState("Run", new Vector3(250f, 120f, 0f));
            runState.motion = run;
            runState.speed = Mathf.Clamp(MoveSpeed / RunClipSpeed, 0.5f, 2f);
            machine.defaultState = idleState;

            AnimatorStateTransition toRun = ModelSetupUtils.Link(idleState, runState);
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            ModelSetupUtils.Link(runState, idleState).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            if (retreat != null)
            {
                AnimatorState retreatState = machine.AddState("Retreat", new Vector3(250f, 240f, 0f));
                retreatState.motion = retreat;
                toRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Retreat");

                AnimatorStateTransition toRetreat = ModelSetupUtils.Link(idleState, retreatState);
                toRetreat.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                toRetreat.AddCondition(AnimatorConditionMode.If, 0f, "Retreat");
                ModelSetupUtils.Link(runState, retreatState).AddCondition(AnimatorConditionMode.If, 0f, "Retreat");
                ModelSetupUtils.Link(retreatState, runState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Retreat");
                ModelSetupUtils.Link(retreatState, idleState).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            }

            // El orden importa: si dos triggers coinciden en el mismo cuadro, gana la transición añadida primero.
            // Morir no tiene salida: el pool hace Rebind cuando el arquero vuelve a salir.
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Die", death, 1f, null, false, false, new Vector3(560f, 180f, 0f));
            ModelSetupUtils.AddTriggeredState(machine, idleState, "Hit", hit, HitSpeed, null, true, true, new Vector3(560f, 60f, 0f));
            AnimatorState attackState = ModelSetupUtils.AddTriggeredState(machine, idleState, "Attack", shoot, ReleaseTime / AimedShotWindup,
                ArcherBowVisual.ShotTag, false, true, new Vector3(560f, -60f, 0f));
            AnimatorState skyShotState = ModelSetupUtils.AddTriggeredState(machine, idleState, "SkyShot", skyShot, ReleaseTime / RainShotWindup,
                ArcherBowVisual.ShotTag, false, true, new Vector3(560f, -180f, 0f));
            AddMovementExit(attackState, runState, FindState(machine, "Retreat"));
            AddMovementExit(skyShotState, runState, FindState(machine, "Retreat"));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>
        /// Tras soltar la flecha, el disparo se puede interrumpir andando. Sin esto el Animator solo sale del clip por tiempo (a los
        /// ~1,18 s de 1,30) y pasa por Idle antes de Run, mientras el agente ya se mueve (ArcherAttack lo suelta 0,25 s después de
        /// la flecha): el arquero resbalaba sin animar los pies. Estas transiciones van antes de la salida a Idle, que es la que gana si
        /// no hay velocidad.
        /// </summary>
        private static void AddMovementExit(AnimatorState shot, AnimatorState run, AnimatorState retreat)
        {
            if (shot == null || run == null) return;
            foreach (AnimatorStateTransition existing in shot.transitions)
                if (existing.destinationState == run) return; // ya está (el menú se puede repetir)

            float exitTime = Mathf.Clamp01((ReleaseTime + 0.1f) / ShotLength); // 0,1 s después de soltar la flecha
            var added = new List<AnimatorStateTransition>();
            if (retreat != null)
            {
                AnimatorStateTransition toRetreat = shot.AddTransition(retreat);
                toRetreat.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                toRetreat.AddCondition(AnimatorConditionMode.If, 0f, "Retreat");
                added.Add(toRetreat);
            }

            AnimatorStateTransition toRun = shot.AddTransition(run);
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            if (retreat != null) toRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "Retreat");
            added.Add(toRun);

            foreach (AnimatorStateTransition transition in added)
            {
                transition.hasExitTime = true;
                transition.exitTime = exitTime;
                transition.hasFixedDuration = true;
                transition.duration = 0.12f;
            }

            // Primero las nuevas: el Animator toma la primera transición que se cumple.
            var ordered = new List<AnimatorStateTransition>(added);
            foreach (AnimatorStateTransition transition in shot.transitions)
                if (!added.Contains(transition)) ordered.Add(transition);
            shot.transitions = ordered.ToArray();
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (ChildAnimatorState child in machine.states)
                if (child.state.name == name) return child.state;
            return null;
        }

        /// <summary>
        /// Arregla el Arquero.controller que ya existe (sin reimportar clips ni rehacer el prefab): el disparo se interrumpe andando.
        /// Comando: -executeMethod TheLastBeat.EditorTools.ArcherModelSetup.PatchMovementExit
        /// </summary>
        [MenuItem(MenuRoot + "Arquero: arreglar que al disparar se quede sin andar")]
        public static void PatchMovementExit()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[{Tag}] No existe {ControllerPath}.");
                return;
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState run = FindState(machine, "Run");
            AnimatorState retreat = FindState(machine, "Retreat");
            AddMovementExit(FindState(machine, "Attack"), run, retreat);
            AddMovementExit(FindState(machine, "SkyShot"), run, retreat);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] {ControllerPath}: Attack y SkyShot ya se interrumpen andando (Speed > 0,1) 0,1 s después de soltar la flecha.");
        }

        // ---------------------------------------------------------------- 3. Prefab de modelo

        private static GameObject BuildPrefab(Avatar avatar, AnimatorController controller, Material bodyMaterial,
            GameObject bowAsset, Material bowMaterial, GameObject quiverAsset, Material quiverMaterial,
            GameObject arrowAsset, Material arrowMaterial, Material stringMaterial)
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

                if (!MountBow(root.transform, animator, bowAsset, bowMaterial, stringMaterial, out LineRenderer bowString, out Transform arrowSpawn))
                    return null;
                if (!MountStringHand(root.transform, animator, arrowAsset, arrowMaterial, out Transform stringHand, out Transform handArrow))
                    return null;
                if (!MountQuiver(root.transform, animator, quiverAsset, quiverMaterial))
                    return null;

                ArcherBowVisual visual = root.GetComponent<ArcherBowVisual>();
                if (visual == null) visual = root.AddComponent<ArcherBowVisual>();
                var serialized = new SerializedObject(visual);
                serialized.FindProperty("animator").objectReferenceValue = animator;
                serialized.FindProperty("bowString").objectReferenceValue = bowString;
                serialized.FindProperty("arrowSpawn").objectReferenceValue = arrowSpawn;
                serialized.FindProperty("stringHand").objectReferenceValue = stringHand;
                serialized.FindProperty("handArrow").objectReferenceValue = handArrow;
                serialized.FindProperty("arrowTakenAt").floatValue = ArrowTakenTime / ShotLength;
                serialized.FindProperty("nockedAt").floatValue = NockTime / ShotLength;
                serialized.FindProperty("releasedAt").floatValue = ReleaseTime / ShotLength;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                // Los efectos de los dos ataques (K4). Si algo les falta, el modelo queda montado igual.
                if (!ArcherVfxSetup.Mount(root))
                    Debug.LogWarning($"[{Tag}] El arquero quedó montado sin efectos: revisa el error de ArcherVfxSetup en la consola.");

                int triangles = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r => r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0)
                                + root.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[{Tag}] Arquero montado en {PrefabPath}: {triangles} triángulos entre cuerpo, arco, carcaj y flecha; " +
                          $"{ModelSetupUtils.MeasureHeight(modelAsset):F2} m de alto; cabeza a {(head != null ? head.position.y : 0f):F2} m; " +
                          $"mano izquierda a {(leftHand != null ? leftHand.position.y : 0f):F2} m y hombro a {(leftShoulder != null ? leftShoulder.position.y : 0f):F2} m. " +
                          $"Animator: {ControllerPath} (Speed, Attack, SkyShot, Hit, Die y Retreat).");
                return saved;
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Arco en la mano izquierda, vertical en el plano de la flecha cuando apunta, con la cuerda (LineRenderer en
        /// espacio local) y los anclajes: las dos puntas y la salida de la flecha.
        /// </summary>
        private static bool MountBow(Transform root, Animator animator, GameObject bowAsset, Material bowMaterial, Material stringMaterial,
            out LineRenderer bowString, out Transform arrowSpawn)
        {
            bowString = null;
            arrowSpawn = null;

            Transform hand = Bone(root, animator, HumanBodyBones.LeftHand, ":LeftHand");
            Transform middle = ModelSetupUtils.FindDeep(root, ":LeftHandMiddle1");
            Transform index = ModelSetupUtils.FindDeep(root, ":LeftHandIndex1");
            Transform pinky = ModelSetupUtils.FindDeep(root, ":LeftHandPinky1");
            if (hand == null || middle == null || index == null || pinky == null)
            {
                Debug.LogError($"[{Tag}] No encuentro los huesos de la mano izquierda (LeftHand, LeftHandMiddle1, LeftHandIndex1 y LeftHandPinky1).");
                return false;
            }

            Vector3 a = (middle.position - hand.position).normalized;
            Vector3 across = pinky.position - index.position;
            Vector3 b = (across - a * Vector3.Dot(across, a)).normalized;
            Vector3 n = Vector3.Cross(b, a);
            Vector3 upperLimb = (a * BowUpperLimb.x + b * BowUpperLimb.y + n * BowUpperLimb.z).normalized;
            Vector3 back = (a * BowBack.x + b * BowBack.y + n * BowBack.z).normalized;

            // En Arco.fbx la pala superior va por +Y y el lomo por +Z: el socket se orienta igual y el arco entra sin girar.
            Transform socket = new GameObject(BowSocketName).transform;
            socket.SetPositionAndRotation(Vector3.Lerp(hand.position, middle.position, BowGripAlongPalm), Quaternion.LookRotation(back, upperLimb));
            socket.SetParent(hand, true);

            var bow = (GameObject)PrefabUtility.InstantiatePrefab(bowAsset, socket);
            bow.name = BowName;
            bow.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(bow, bowMaterial);

            var top = new Vector3(0f, BowTipHeight, BowTipBack);
            var bottom = new Vector3(0f, -BowTipHeight, BowTipBack);
            ModelSetupUtils.AddAnchor(socket, UpperTipName, top);
            ModelSetupUtils.AddAnchor(socket, LowerTipName, bottom);
            arrowSpawn = ModelSetupUtils.AddAnchor(socket, ArrowSpawnName, ArrowSpawnLocal);

            bowString = ModelSetupUtils.AddAnchor(socket, StringName, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            bowString.useWorldSpace = false;
            bowString.positionCount = 3;
            bowString.SetPosition(0, top);
            bowString.SetPosition(1, (top + bottom) * 0.5f);
            bowString.SetPosition(2, bottom);
            bowString.widthMultiplier = StringWidth;
            bowString.numCapVertices = 0;
            bowString.numCornerVertices = 0;
            bowString.alignment = LineAlignment.View;
            bowString.textureMode = LineTextureMode.Stretch;
            bowString.shadowCastingMode = ShadowCastingMode.Off;
            bowString.receiveShadows = false;
            bowString.sharedMaterial = stringMaterial;
            return true;
        }

        /// <summary>Punto de la mano derecha que agarra la cuerda, con la flecha que se ve mientras prepara el disparo.</summary>
        private static bool MountStringHand(Transform root, Animator animator, GameObject arrowAsset, Material arrowMaterial,
            out Transform stringHand, out Transform handArrow)
        {
            stringHand = null;
            handArrow = null;

            Transform hand = Bone(root, animator, HumanBodyBones.RightHand, ":RightHand");
            Transform index = ModelSetupUtils.FindDeep(root, ":RightHandIndex1");
            if (hand == null || index == null)
            {
                Debug.LogError($"[{Tag}] No encuentro los huesos de la mano derecha (RightHand y RightHandIndex1).");
                return false;
            }

            stringHand = new GameObject(StringHandName).transform;
            stringHand.SetPositionAndRotation(Vector3.Lerp(hand.position, index.position, StringHandAlongFinger), root.rotation);
            stringHand.SetParent(hand, true);

            // En Flecha.fbx la cola está en el origen y la punta va por +Z. ArcherBowVisual la orienta hacia el arco.
            var arrow = (GameObject)PrefabUtility.InstantiatePrefab(arrowAsset, stringHand);
            arrow.name = HandArrowName;
            arrow.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(arrow, arrowMaterial);
            foreach (Renderer renderer in arrow.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;   // solo se ve entre que saca la flecha y la suelta
            }

            handArrow = arrow.transform;
            return true;
        }

        private static bool MountQuiver(Transform root, Animator animator, GameObject quiverAsset, Material quiverMaterial)
        {
            Transform chest = ModelSetupUtils.FindDeep(root, ":Spine2");
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el hueso del pecho (Spine2).");
                return false;
            }

            Vector3 mouth = root.TransformDirection(QuiverMouth).normalized;
            Vector3 face = root.TransformDirection(QuiverFace).normalized;

            // En Carcaj.fbx la boca va por +Y y la cara del remate en V por -X.
            Transform socket = new GameObject(QuiverSocketName).transform;
            socket.SetPositionAndRotation(chest.position + root.TransformVector(QuiverFromChest),
                Quaternion.LookRotation(Vector3.Cross(-face, mouth), mouth));
            socket.SetParent(chest, true);

            var quiver = (GameObject)PrefabUtility.InstantiatePrefab(quiverAsset, socket);
            quiver.name = QuiverName;
            quiver.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(quiver, quiverMaterial);
            return true;
        }

        private static Transform Bone(Transform root, Animator animator, HumanBodyBones bone, string nameEnding)
        {
            Transform found = ModelSetupUtils.FindDeep(root, nameEnding);
            return found != null ? found : animator.GetBoneTransform(bone);
        }
    }
}
