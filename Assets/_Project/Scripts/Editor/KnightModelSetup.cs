using System.IO;
using TheLastBeat.Abilities;
using TheLastBeat.Characters;
using TheLastBeat.DebugTools;
using TheLastBeat.Feedback;
using TheLastBeat.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta el caballero desde el menú The Last Beat/Arte:
    ///  1. Configura la importación de Caballero.fbx (rig Humanoid de Mixamo) y de sus clips (Art/Models/Caballero/Clips):
    ///     reposo, caminar, correr, el combo de tres golpes (un solo clip, recortado en Attack1, Attack2 y Attack3),
    ///     Embestida, Giro y su remate, las reacciones al golpe y la muerte. Attack1-3 llevan el evento OnHit en el
    ///     instante del impacto, que es cuando PlayerCombat aplica el daño.
    ///  2. Crea los materiales y Caballero.controller: capa base (el estado "Idle" es la mezcla reposo-caminar-correr
    ///     según Speed, más los estados Attack1-3, Charge, Spin, SpinFinish y Die) y capa "Reacciones" (tren superior).
    ///  3. Guarda el modelo montado en Prefabs/Modelos/Caballero.prefab (Animator, materiales, espadón en la mano
    ///     derecha y CombatAnimationEvents) y lo pone en Knight.prefab como hijo "Modelo_Caballero", conectado a
    ///     PlayerController, PlayerCombat, AbilityCaster y CharacterAnimationBridge. Los efectos los monta KnightVfxSetup.
    ///  4. Ajusta el combo de PlayerCombat (J encadena Attack1, Attack2 y Attack3; K lanza Attack3 directo) y los
    ///     tiempos de GiroConExplosion y Embestida para que cuadren con las animaciones. El daño y el empuje que ya
    ///     tuviera el prefab se conservan.
    /// Los clips de reposo, caminar, correr, golpes y muerte los reutilizan la bardo y el soldado (los tres son
    /// Humanoid), así que este menú va antes que los suyos. Se puede ejecutar varias veces. Es código de editor.
    /// </summary>
    public static class KnightModelSetup
    {
        private const string Tag = "KnightModelSetup";
        private const string Title = "Caballero";
        private const string MenuRoot = "The Last Beat/Arte/";

        internal const string ModelPrefabPath = ModelSetupUtils.ModelPrefabFolder + "/Caballero.prefab";
        internal const string KnightPrefabPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string ModelChildName = "Modelo_Caballero";
        private const string SpinAssetPath = "Assets/_Project/ScriptableObjects/Abilities/GiroConExplosion.asset";
        private const string ChargeAssetPath = "Assets/_Project/ScriptableObjects/Abilities/Embestida.asset";
        private const int TestSlot = 5;       // puestos de la fila: Brasa, Gromm, arquero, bruto, Varkas, caballero, bardo, soldado
        private const float TestYaw = 100f;   // de perfil, como el resto de la fila

        // Instante del impacto de cada golpe, en segundos reales desde que empieza (los estados van acelerados).
        private const float Attack1Hit = 0.14f, Attack2Hit = 0.14f, Attack3Hit = 0.22f;

        // ---------- Archivos ----------
        private const string KnightFolder = "Assets/_Project/Art/Models/Caballero/";
        private const string ModelPath = KnightFolder + "Caballero.fbx";
        private const string IdlePath = KnightFolder + "Clips/Caballero@Idle.fbx";
        private const string WalkPath = KnightFolder + "Clips/Caballero@Walk.fbx";
        private const string RunPath = KnightFolder + "Clips/Caballero@Run.fbx";
        private const string ComboPath = KnightFolder + "Clips/Caballero@AttackCombo.fbx";
        private const string DeathPath = KnightFolder + "Clips/Caballero@Death.fbx";
        // Las tres animaciones de habilidades están hechas en Blender sobre el esqueleto de Mixamo.
        private const string ChargePath = KnightFolder + "Clips/Caballero@Charge.fbx";         // embestida: estocada baja
        private const string SpinPath = KnightFolder + "Clips/Caballero@Spin.fbx";             // giro: pose con la espada extendida, en bucle
        private const string SpinFinishPath = KnightFolder + "Clips/Caballero@SpinFinish.fbx"; // remate del giro: clava la espada en el suelo
        private const string HitGutPath = KnightFolder + "Clips/Caballero@HitGut.fbx";     // Standing React Large Gut
        private const string HitRightPath = KnightFolder + "Clips/Caballero@HitRight.fbx"; // Standing React Large From Right
        private const string HitLeftPath = KnightFolder + "Clips/Caballero@HitLeft.fbx";   // Standing React Large From Left
        private const string KnightTexturePath = KnightFolder + "Caballero_Color.jpg";
        private const string ControllerPath = KnightFolder + "Caballero.controller";
        private const string UpperBodyMaskPath = KnightFolder + "Caballero_UpperBody.mask";

        private const string SwordPath = KnightFolder + "Espadon.fbx";
        private const string SwordTexturePath = KnightFolder + "Espadon_Color.jpg";

        private const string KnightMaterialPath = KnightFolder + "Caballero.mat";
        private const string SwordMaterialPath = KnightFolder + "Espadon.mat";

        private const string SocketName = "SwordSocket";

        // ---------- Ajustes de animación (cambiar aquí y volver a ejecutar el menú) ----------
        private const int TextureMaxSize = 1024;

        // Umbral de Speed (0 a 1) en el que el blend tree ya muestra "caminar" puro.
        private const float WalkThreshold = 0.35f;
        // "Sword And Shield Run" avanza a unos 4.2 m/s y el caballero se mueve a 6 m/s: se acelera para que los pies no patinen.
        private const float RunTimeScale = 1.4f;

        // El clip "Standing Melee Combo Attack Ver. 2" trae los 3 golpes seguidos (127 fotogramas a 30 fps).
        // Cada golpe se recorta como fracción del clip completo (0 = inicio, 1 = final), quitando la preparación lenta.
        // La velocidad de cada estado hace que el impacto caiga en el hitTime de PlayerCombat (0.14, 0.14 y 0.22 s).
        private const float Attack1Start = 0.151f, Attack1End = 0.294f, Attack1Speed = 1.90f;
        private const float Attack2Start = 0.310f, Attack2End = 0.492f, Attack2Speed = 2.38f;
        private const float Attack3Start = 0.500f, Attack3End = 0.786f, Attack3Speed = 2.27f;

        // En los tres archivos de Blender el primer fotograma es la pose de reposo del esqueleto (Unity la necesita
        // para crear el avatar de ese archivo) y la animación empieza en el segundo. Por eso cada clip arranca en 1 / N.
        //
        // Embestida (12 fotogramas, 0.37 s): toma impulso con la espada atrás (2 fotogramas), estocada baja que llega
        // extendida a los 0.10 s, se mantiene durante la carrera y se recoge al final. Pensada para Ability_Embestida
        // (duration 0.25 + recovery 0.15). Si cambias esos tiempos, ajusta ChargeSpeed.
        private const float ChargeStart = 1f / 12f, ChargeSpeed = 1f;

        // Giro (17 fotogramas en bucle): pose baja con la espada horizontal; SpinAbility hace girar el objeto Visual.
        private const float SpinStart = 1f / 17f;

        // Remate del giro (24 fotogramas, 0.77 s): levanta la espada, la clava en el suelo a los 0.17 s, aguanta
        // arrodillado y se levanta. Arranca cuando SpinAbility termina, que es cuando ocurre la explosión.
        // Si el jugador se mueve, el remate se corta a partir de SpinFinishMoveExit (fracción del clip).
        private const float SpinFinishStart = 1f / 24f, SpinFinishSpeed = 1f, SpinFinishMoveExit = 0.45f;

        // Reacciones al golpe: solo el sacudón inicial de cada clip (unos 0.8 s), acelerado para que dure medio segundo.
        // Van en una capa aparte que solo mueve el torso, la cabeza y los brazos: las piernas siguen corriendo.
        private const float HitGutEnd = 0.50f, HitRightEnd = 0.45f, HitLeftEnd = 0.75f;
        private const float HitSpeed = 1.5f;

        // Etiqueta de los estados de ataque y embestida. CharacterAnimationBridge no reproduce la reacción
        // al golpe mientras el Animator está en un estado con esta etiqueta.
        private const string ActionTag = "Action";
        private const string ReactionLayerName = "Reacciones";

        // Posición de la empuñadura respecto al hueso de la mano: metros hacia los dedos.
        private const float SwordAlongHand = 0.08f;


        /// <summary>true mientras el menú está reimportando: KnightAssetWatcher no avisa de esos cambios.</summary>

        private struct ClipSpec
        {
            public string name;
            public float start;      // fracción del clip original
            public float end;        // fracción del clip original
            public bool loop;
            public bool bakeXZ;      // true: el desplazamiento horizontal queda dentro de la pose (muerte)
            public float hitSeconds; // segundo del recorte (a velocidad 1) en el que va el evento OnHit; 0 = sin evento

            public ClipSpec(string name, float start, float end, bool loop, bool bakeXZ, float hitSeconds = 0f)
            {
                this.name = name;
                this.start = start;
                this.end = end;
                this.loop = loop;
                this.bakeXZ = bakeXZ;
                this.hitSeconds = hitSeconds;
            }
        }

        [MenuItem(MenuRoot + "Caballero: montar el modelo (importar + Animator + prefabs)", false, 1)]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!Build()) return;
            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog(Title,
                    "El caballero quedó montado en " + KnightPrefabPath + " y su modelo en " + ModelPrefabPath +
                    ".\n\n¿Abrir la escena de prueba para ver sus animaciones?", "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem(MenuRoot + "Caballero: verlo en la escena de prueba Test_47_Personajes", false, 2)]
        public static void OpenTestScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefabPath);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + ModelPrefabPath + ".\nEjecuta primero \"Caballero: montar el modelo\".", "Entendido");
                return;
            }

            if (!ModelSetupUtils.PlaceInTestScene(Tag, prefab, TestSlot, TestYaw, Title, PreviewSteps())) return;
            Debug.Log($"[{Tag}] Caballero en {ModelSetupUtils.TestScenePath}. Dale Play: Espacio pausa, flecha derecha pasa de animación y L es cámara lenta.");
        }

        private static ModelAnimationPreview.Step[] PreviewSteps()
        {
            return new[]
            {
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 2.5f),
                ModelSetupUtils.Step("Walk · caminar", ModelAnimationPreview.StepKind.Float, "Speed", WalkThreshold, 2.5f),
                ModelSetupUtils.Step("Run · correr", ModelAnimationPreview.StepKind.Float, "Speed", 1f, 2.5f),
                ModelSetupUtils.Step("Idle · reposo", ModelAnimationPreview.StepKind.Float, "Speed", 0f, 1.2f),
                ModelSetupUtils.Step("Attack1 · corte 1 (J)", ModelAnimationPreview.StepKind.Trigger, "Attack1", 0f, 1.2f),
                ModelSetupUtils.Step("Attack2 · corte 2 (J, J)", ModelAnimationPreview.StepKind.Trigger, "Attack2", 0f, 1.2f),
                ModelSetupUtils.Step("Attack3 · golpe final (J, J, J o K)", ModelAnimationPreview.StepKind.Trigger, "Attack3", 0f, 1.6f),
                ModelSetupUtils.Step("Charge · Embestida", ModelAnimationPreview.StepKind.Trigger, "Charge", 0f, 1.6f),
                ModelSetupUtils.Step("Spin · Giro (pose en bucle; en el juego el modelo da vueltas)", ModelAnimationPreview.StepKind.Trigger, "Spin", 0f, 1.2f),
                ModelSetupUtils.Step("SpinFinish · remate del Giro", ModelAnimationPreview.StepKind.Trigger, "SpinEnd", 0f, 2f),
                ModelSetupUtils.Step("HitGut · golpe de frente", ModelAnimationPreview.StepKind.Trigger, "Hit", 0f, 1.5f),
                ModelSetupUtils.Step("Die · muere", ModelAnimationPreview.StepKind.Trigger, "Die", 0f, 3.6f),
            };
        }

        /// <summary>Hace todo el montaje sin diálogos al final. Lo usa también "montar los tres". false si algo falta.</summary>
        internal static bool Build()
        {
            if (AssetImporter.GetAtPath(ModelPath) == null)
            {
                EditorUtility.DisplayDialog(Title,
                    "No encuentro " + ModelPath + ".\nRevisa que los FBX estén en esa carpeta y que Unity ya los haya importado.", "Entendido");
                return false;
            }

            Avatar avatar = ConfigureModel();
            if (avatar == null) return false;

            ConfigureTexture(KnightTexturePath);
            ConfigureTexture(SwordTexturePath);
            ConfigureClips(IdlePath, avatar, new ClipSpec("Idle", 0f, 1f, true, false));
            ConfigureClips(WalkPath, avatar, new ClipSpec("Walk", 0f, 1f, true, false));
            ConfigureClips(RunPath, avatar, new ClipSpec("Run", 0f, 1f, true, false));
            ConfigureClips(DeathPath, avatar, new ClipSpec("Death", 0f, 1f, false, true));
            ConfigureClips(ComboPath, avatar,
                new ClipSpec("Attack1", Attack1Start, Attack1End, false, false, Attack1Hit * Attack1Speed),
                new ClipSpec("Attack2", Attack2Start, Attack2End, false, false, Attack2Hit * Attack2Speed),
                new ClipSpec("Attack3", Attack3Start, Attack3End, false, false, Attack3Hit * Attack3Speed));
            ConfigureBlenderClip(ChargePath, avatar, new ClipSpec("Charge", ChargeStart, 1f, false, false));
            ConfigureBlenderClip(SpinPath, avatar, new ClipSpec("Spin", SpinStart, 1f, true, false));
            ConfigureBlenderClip(SpinFinishPath, avatar, new ClipSpec("SpinFinish", SpinFinishStart, 1f, false, false));
            ConfigureClips(HitGutPath, avatar, new ClipSpec("HitGut", 0f, HitGutEnd, false, false));
            ConfigureClips(HitRightPath, avatar, new ClipSpec("HitRight", 0f, HitRightEnd, false, false));
            ConfigureClips(HitLeftPath, avatar, new ClipSpec("HitLeft", 0f, HitLeftEnd, false, false));

            Material knightMaterial = GetOrCreateMaterial(KnightMaterialPath, KnightTexturePath);
            Material swordMaterial = GetOrCreateMaterial(SwordMaterialPath, SwordTexturePath);

            AnimatorController controller = BuildController();
            if (controller == null) return false;

            GameObject modelPrefab = BuildModelPrefab(avatar, controller, knightMaterial, swordMaterial);
            if (modelPrefab == null) return false;
            if (!MountInKnightPrefab(modelPrefab)) return false;
            ConfigureAbilities();

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Caballero montado en {KnightPrefabPath}. Modelo: {ModelPrefabPath}. Animator: {ControllerPath}");
            return true;
        }

        // ---------- 3. Prefabs ----------

        /// <summary>Prefabs/Modelos/Caballero.prefab: el FBX con su Animator, los materiales y el espadón en la mano derecha.</summary>
        private static GameObject BuildModelPrefab(Avatar avatar, AnimatorController controller, Material knightMaterial, Material swordMaterial)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError($"[{Tag}] No se pudo cargar {ModelPath}.");
                return null;
            }

            SetupUtils.EnsureFolder(ModelSetupUtils.ModelPrefabFolder);
            bool existed = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefabPath) != null;
            GameObject root = existed ? PrefabUtility.LoadPrefabContents(ModelPrefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            try
            {
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                // Quita el espadón de un montaje anterior. Si ya lo habías acomodado a mano (SwordSocket), se conserva su ajuste.
                bool keepSocket = false;
                Vector3 socketPosition = Vector3.zero;
                Quaternion socketRotation = Quaternion.identity;
                Vector3 socketScale = Vector3.one;
                Transform oldSocket = FindDeep(root.transform, SocketName);
                if (oldSocket != null)
                {
                    keepSocket = true;
                    socketPosition = oldSocket.localPosition;
                    socketRotation = oldSocket.localRotation;
                    socketScale = oldSocket.localScale;
                    Object.DestroyImmediate(oldSocket.gameObject);
                }

                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                if (knightMaterial != null)
                {
                    SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    for (int i = 0; i < skins.Length; i++) skins[i].sharedMaterial = knightMaterial;
                }

                Transform socket = MountSword(root.transform, root.transform, animator, swordMaterial);
                if (socket != null && keepSocket)
                {
                    socket.localPosition = socketPosition;
                    socket.localRotation = socketRotation;
                    socket.localScale = socketScale;
                }

                // Recibe el evento OnHit de los clips de ataque y se lo pasa al PlayerCombat de sus padres.
                if (root.GetComponent<CombatAnimationEvents>() == null) root.AddComponent<CombatAnimationEvents>();

                return PrefabUtility.SaveAsPrefabAsset(root, ModelPrefabPath);
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        /// <summary>Cambia el modelo de Knight.prefab por el prefab de modelo y lo conecta a los componentes del héroe.</summary>
        private static bool MountInKnightPrefab(GameObject modelPrefab)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(KnightPrefabPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {KnightPrefabPath}.");
                return false;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(KnightPrefabPath);
            try
            {
                PlayerCombat combat = root.GetComponent<PlayerCombat>();
                if (combat == null)
                {
                    Debug.LogError($"[{Tag}] {KnightPrefabPath} no tiene PlayerCombat en su raíz.");
                    return false;
                }

                // Fuera el montaje anterior: cualquier modelo (con lo que colgara de él), la pieza de prueba y los efectos.
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child.name == ModelChildName || child.name == "Modelo_Temporal" || child.GetComponentInChildren<Animator>(true) != null)
                        Object.DestroyImmediate(child.gameObject);
                }

                KnightVfxSetup.RemoveEffects(root.transform);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                Animator animator = model.GetComponent<Animator>();

                SetReference(root.GetComponent<PlayerController>(), "animator", animator);
                SetReference(combat, "animator", animator);
                SetReference(root.GetComponent<AbilityCaster>(), "animator", animator);

                // Reacción al golpe según el lado, muerte y vuelta a la pose inicial al reaparecer.
                CharacterAnimationBridge bridge = root.GetComponent<CharacterAnimationBridge>();
                if (bridge == null) bridge = root.AddComponent<CharacterAnimationBridge>();
                SetReference(bridge, "animator", animator);

                // El destello al recibir daño busca solo las mallas del modelo cuando no tiene nada asignado.
                HitFlash flash = root.GetComponent<HitFlash>();
                if (flash != null)
                {
                    SerializedObject flashObject = new SerializedObject(flash);
                    SerializedProperty list = flashObject.FindProperty("renderers");
                    if (list != null)
                    {
                        list.arraySize = 0;
                        flashObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                ConfigureCombo(combat);
                KnightVfxSetup.Mount(root, animator);

                PrefabUtility.SaveAsPrefabAsset(root, KnightPrefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------- 4. Combate ----------

        /// <summary>
        /// Combo de tres golpes: J encadena Attack1, Attack2 y Attack3 (el remate); K lanza Attack3 directo, y en mitad
        /// del combo salta al remate. La duración de cada golpe se fija aquí porque los estados van acelerados.
        /// </summary>
        private static void ConfigureCombo(PlayerCombat combat)
        {
            SerializedObject serialized = new SerializedObject(combat);
            SerializedProperty steps = serialized.FindProperty("steps");
            if (steps == null)
            {
                Debug.LogWarning($"[{Tag}] PlayerCombat no tiene la lista 'steps': el combo queda como estaba.");
                return;
            }

            // Daño y empuje: Attack1, Attack2, remate del combo y golpe fuerte directo. Si el prefab ya tenía cuatro
            // golpes, se conservan los suyos (los dos fuertes de antes pasan a ser el directo y el remate).
            float[] damage = { 10f, 12f, 32f, 24f };
            float[] knockback = { 3f, 3f, 9f, 6f };
            if (steps.arraySize == 4)
            {
                bool oldLayout = steps.GetArrayElementAtIndex(0).FindPropertyRelative("stateName").stringValue == "Light1";
                int[] from = oldLayout ? new[] { 0, 1, 3, 2 } : new[] { 0, 1, 2, 3 };
                for (int i = 0; i < 4; i++)
                {
                    SerializedProperty old = steps.GetArrayElementAtIndex(from[i]);
                    damage[i] = old.FindPropertyRelative("damage").floatValue;
                    knockback[i] = old.FindPropertyRelative("knockback").floatValue;
                }
            }

            steps.arraySize = 4;
            SetStep(steps.GetArrayElementAtIndex(0), "Attack1", damage[0], 1f, 1.3f, knockback[0], 0.4f, false, 0.9f, 0.40f, 1, 2);
            SetStep(steps.GetArrayElementAtIndex(1), "Attack2", damage[1], 1f, 1.3f, knockback[1], 0.4f, false, 0.9f, 0.42f, 2, 2);
            SetStep(steps.GetArrayElementAtIndex(2), "Attack3", damage[2], 1.2f, 1.6f, knockback[2], 0.8f, true, 1f, 0.65f, -1, -1);
            SetStep(steps.GetArrayElementAtIndex(3), "Attack3", damage[3], 1.2f, 1.6f, knockback[3], 0.8f, true, 1f, 0.65f, -1, -1);
            SetInt(serialized, "lightOpener", 0);
            SetInt(serialized, "heavyOpener", 3);
            SerializedProperty lungeShare = serialized.FindProperty("lungeShare");
            if (lungeShare != null) lungeShare.floatValue = 0.25f; // el paso al frente ocupa el primer cuarto del golpe
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetStep(SerializedProperty step, string state, float damage, float range, float radius, float knockback,
            float lunge, bool heavy, float chainFrom, float duration, int nextOnLight, int nextOnHeavy)
        {
            step.FindPropertyRelative("stateName").stringValue = state;
            step.FindPropertyRelative("damage").floatValue = damage;
            step.FindPropertyRelative("range").floatValue = range;
            step.FindPropertyRelative("radius").floatValue = radius;
            step.FindPropertyRelative("knockback").floatValue = knockback;
            step.FindPropertyRelative("lunge").floatValue = lunge;
            step.FindPropertyRelative("heavy").boolValue = heavy;
            step.FindPropertyRelative("chainFrom").floatValue = chainFrom;
            step.FindPropertyRelative("duration").floatValue = duration;
            step.FindPropertyRelative("nextOnLight").intValue = nextOnLight;
            step.FindPropertyRelative("nextOnHeavy").intValue = nextOnHeavy;
        }

        private static void SetInt(SerializedObject serialized, string propertyName, int value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.intValue = value;
        }

        /// <summary>
        /// Tiempos del Giro y la Embestida para sus animaciones: el Giro dura 1 s (el modelo da tres vueltas con la
        /// pose Spin) y remata con SpinFinish; la Embestida es una estocada corta. El daño de cada una no cambia:
        /// el Giro sigue dando siete golpes.
        /// </summary>
        private static void ConfigureAbilities()
        {
            var spin = AssetDatabase.LoadAssetAtPath<SpinAbilityData>(SpinAssetPath);
            if (spin != null)
            {
                spin.animatorState = "Spin";
                spin.endAnimatorState = "";          // SpinFinish vuelve solo al reposo
                spin.spinDuration = 1f;
                spin.turns = 3f;
                spin.tickInterval = 0.14f;
                spin.moveSpeedWhileSpinning = 0.4f;
                spin.explosionState = "SpinFinish";
                spin.explosionStateOffset = 0f;
                spin.explosionDelay = 0.15f;         // clava el espadón y estalla
                spin.recovery = 0.2f;
                spin.pooledEffects = false;          // sus efectos van en el modelo (KnightAbilityVfx)
                EditorUtility.SetDirty(spin);
            }
            else Debug.LogWarning($"[{Tag}] No encuentro {SpinAssetPath}: el Giro queda con sus tiempos de antes.");

            var charge = AssetDatabase.LoadAssetAtPath<ChargeAbilityData>(ChargeAssetPath);
            if (charge != null)
            {
                charge.animatorState = "Charge";
                charge.endAnimatorState = "Idle";
                charge.windup = 0.05f;
                charge.chargeDuration = 0.25f;
                charge.recovery = 0.15f;
                charge.pooledEffects = false;
                EditorUtility.SetDirty(charge);
            }
            else Debug.LogWarning($"[{Tag}] No encuentro {ChargeAssetPath}: la Embestida queda con sus tiempos de antes.");
        }

        private static Avatar ConfigureModel()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[KnightModelSetup] " + ModelPath + " no es un modelo.");
                return null;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();

            Avatar avatar = LoadSubAsset<Avatar>(ModelPath, null);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError("[KnightModelSetup] Unity no pudo crear el avatar Humanoid de " + ModelPath +
                               ". Ábrelo en el Inspector > Rig > Configure para ver qué hueso falta.");
                return null;
            }
            return avatar;
        }

        /// <summary>
        /// Clips que no vienen de Mixamo sino de Blender, que añade un nodo "Armature" encima del esqueleto.
        /// Por eso cada archivo usa su propio avatar (Unity pasa la animación al caballero igual, porque ambos son Humanoid).
        /// Si Unity no logra crear ese avatar, se intenta con el del caballero.
        /// </summary>
        private static void ConfigureBlenderClip(string path, Avatar knightAvatar, ClipSpec spec)
        {
            if (AssetImporter.GetAtPath(path) == null)
            {
                Debug.LogWarning("[KnightModelSetup] Falta " + path + ": se omite.");
                return;
            }

            ConfigureClipsCore(path, null, true, new[] { spec });

            Avatar own = LoadSubAsset<Avatar>(path, null);
            if (own != null && own.isValid && own.isHuman) return;

            Debug.LogWarning("[KnightModelSetup] " + path + " no generó un avatar Humanoid propio: se usa el del caballero.");
            ConfigureClipsCore(path, knightAvatar, false, new[] { spec });
        }

        private static void ConfigureClips(string path, Avatar avatar, params ClipSpec[] specs)
        {
            ConfigureClipsCore(path, avatar, false, specs);
        }

        private static void ConfigureClipsCore(string path, Avatar avatar, bool ownAvatar, ClipSpec[] specs)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[KnightModelSetup] Falta " + path + ": se omite.");
                return;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            if (ownAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
            }
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                // Primera importación sin animación leída todavía: reimportar y volver a consultar.
                importer.SaveAndReimport();
                takes = importer.defaultClipAnimations;
            }
            if (takes == null || takes.Length == 0)
            {
                Debug.LogWarning("[KnightModelSetup] " + path + " no trae ninguna animación.");
                return;
            }

            ModelImporterClipAnimation take = takes[0];
            float first = take.firstFrame;
            float length = take.lastFrame - take.firstFrame;

            ModelImporterClipAnimation[] clips = new ModelImporterClipAnimation[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                ClipSpec spec = specs[i];
                ModelImporterClipAnimation clip = new ModelImporterClipAnimation();
                clip.name = spec.name;
                clip.takeName = take.takeName;
                clip.firstFrame = Mathf.Round(first + length * Mathf.Clamp01(spec.start));
                clip.lastFrame = Mathf.Round(first + length * Mathf.Clamp01(spec.end));
                clip.loopTime = spec.loop;
                clip.loopPose = spec.loop;

                // El personaje lo mueve el CharacterController, no la animación:
                // rotación y altura quedan dentro de la pose; el avance horizontal se descarta
                // (Animator.applyRootMotion = false), salvo en la muerte, donde cae hacia atrás.
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = spec.bakeXZ;
                clip.keepOriginalPositionXZ = true;
                if (spec.hitSeconds > 0f)
                {
                    // PlayerCombat aplica el daño cuando el clip dispara OnHit. El tiempo del evento va de 0 a 1 sobre el recorte.
                    float seconds = (clip.lastFrame - clip.firstFrame) / SampleRate(importer);
                    clip.events = new[] { new AnimationEvent { functionName = "OnHit", time = Mathf.Clamp01(spec.hitSeconds / Mathf.Max(0.01f, seconds)) } };
                }

                clips[i] = clip;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static void ConfigureTexture(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            if (importer.maxTextureSize == TextureMaxSize) return;

            importer.maxTextureSize = TextureMaxSize;
            importer.SaveAndReimport();
        }

        private static Material GetOrCreateMaterial(string path, string texturePath)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[KnightModelSetup] No encuentro el shader 'Universal Render Pipeline/Lit'.");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null) Debug.LogWarning("[KnightModelSetup] Falta la textura " + texturePath + ".");

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true;

            EditorUtility.SetDirty(material);
            return material;
        }

        private static AnimatorController BuildController()
        {
            AnimationClip idle = LoadSubAsset<AnimationClip>(IdlePath, "Idle");
            AnimationClip walk = LoadSubAsset<AnimationClip>(WalkPath, "Walk");
            AnimationClip run = LoadSubAsset<AnimationClip>(RunPath, "Run");
            AnimationClip death = LoadSubAsset<AnimationClip>(DeathPath, "Death");
            AnimationClip attack1 = LoadSubAsset<AnimationClip>(ComboPath, "Attack1");
            AnimationClip attack2 = LoadSubAsset<AnimationClip>(ComboPath, "Attack2");
            AnimationClip attack3 = LoadSubAsset<AnimationClip>(ComboPath, "Attack3");
            AnimationClip charge = LoadSubAsset<AnimationClip>(ChargePath, "Charge");
            AnimationClip spin = LoadSubAsset<AnimationClip>(SpinPath, "Spin");
            AnimationClip spinFinish = LoadSubAsset<AnimationClip>(SpinFinishPath, "SpinFinish");
            AnimationClip hitGut = LoadSubAsset<AnimationClip>(HitGutPath, "HitGut");
            AnimationClip hitRight = LoadSubAsset<AnimationClip>(HitRightPath, "HitRight");
            AnimationClip hitLeft = LoadSubAsset<AnimationClip>(HitLeftPath, "HitLeft");

            if (idle == null)
            {
                Debug.LogError("[KnightModelSetup] No se pudo leer el clip Idle de " + IdlePath + ". Sin él no se crea el Animator.");
                return null;
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack1", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack3", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Charge", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Spin", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("SpinEnd", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("HitType", AnimatorControllerParameterType.Int); // 0 = frente, 1 = desde la derecha, 2 = desde la izquierda
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            // Locomoción: Idle (0) -> Walk -> Run (1), según el parámetro Speed que escribe PlayerController.
            BlendTree tree;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Idle", out tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, WalkThreshold);
            if (run != null) tree.AddChild(run, 1f);

            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion == run) children[i].timeScale = RunTimeScale;
            }
            tree.children = children;
            machine.defaultState = locomotion;

            // La muerte se añade primero para que gane si coincide con otro trigger en el mismo fotograma.
            if (death != null)
            {
                AnimatorState die = machine.AddState("Die");
                die.motion = death;
                AnimatorStateTransition toDie = machine.AddAnyStateTransition(die);
                toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
                toDie.hasExitTime = false;
                toDie.hasFixedDuration = true;
                toDie.duration = 0.1f;
                toDie.canTransitionToSelf = false;
            }

            AddActionState(machine, locomotion, "Attack1", attack1, Attack1Speed, "Attack1", -1);
            AddActionState(machine, locomotion, "Attack2", attack2, Attack2Speed, "Attack2", -1);
            AddActionState(machine, locomotion, "Attack3", attack3, Attack3Speed, "Attack3", -1);
            AddActionState(machine, locomotion, "Charge", charge, ChargeSpeed, "Charge", -1);

            // Giro: la pose se mantiene en bucle mientras SpinAbility rota el objeto Visual. Cuando la habilidad
            // avisa que terminó (trigger SpinEnd) pasa al remate, y de ahí a Locomotion. Sin remate, vuelve directo.
            if (spin != null)
            {
                AnimatorState spinState = machine.AddState("Spin");
                spinState.motion = spin;
                spinState.tag = ActionTag;

                AnimatorStateTransition toSpin = machine.AddAnyStateTransition(spinState);
                toSpin.AddCondition(AnimatorConditionMode.If, 0f, "Spin");
                toSpin.hasExitTime = false;
                toSpin.hasFixedDuration = true;
                toSpin.duration = 0.08f;
                toSpin.canTransitionToSelf = false;

                AnimatorState afterSpin = locomotion;
                if (spinFinish != null)
                {
                    AnimatorState finishState = machine.AddState("SpinFinish");
                    finishState.motion = spinFinish;
                    finishState.speed = SpinFinishSpeed;
                    finishState.tag = ActionTag;

                    // Primero la salida anticipada: si el jugador ya se está moviendo, no espera a que se levante.
                    AnimatorStateTransition moveOut = finishState.AddTransition(locomotion);
                    moveOut.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");
                    moveOut.hasExitTime = true;
                    moveOut.exitTime = SpinFinishMoveExit;
                    moveOut.hasFixedDuration = true;
                    moveOut.duration = 0.15f;

                    AnimatorStateTransition finishOut = finishState.AddTransition(locomotion);
                    finishOut.hasExitTime = true;
                    finishOut.exitTime = 0.92f;
                    finishOut.hasFixedDuration = true;
                    finishOut.duration = 0.12f;

                    afterSpin = finishState;
                }
                else
                {
                    Debug.LogWarning("[KnightModelSetup] Falta el clip SpinFinish: el giro vuelve directo a Locomotion.");
                }

                AnimatorStateTransition fromSpin = spinState.AddTransition(afterSpin);
                fromSpin.AddCondition(AnimatorConditionMode.If, 0f, "SpinEnd");
                fromSpin.hasExitTime = false;
                fromSpin.hasFixedDuration = true;
                fromSpin.duration = spinFinish != null ? 0.06f : 0.15f;
            }
            else
            {
                Debug.LogWarning("[KnightModelSetup] Falta el clip Spin: no se crea ese estado.");
            }

            BuildReactionLayer(controller, hitGut, hitRight, hitLeft);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// Estado al que se entra desde cualquier otro con un trigger y que vuelve solo al estado de reposo al terminar.
        /// Con hitType >= 0 es una reacción al golpe: además exige que el parámetro HitType valga ese número.
        /// Con hitType = -1 es un ataque o habilidad y lleva la etiqueta "Action".
        /// </summary>
        private static void AddActionState(AnimatorStateMachine machine, AnimatorState restState, string stateName,
                                           AnimationClip clip, float speed, string trigger, int hitType)
        {
            if (clip == null)
            {
                Debug.LogWarning("[KnightModelSetup] Falta el clip " + stateName + ": no se crea ese estado.");
                return;
            }

            AnimatorState state = machine.AddState(stateName);
            state.motion = clip;
            state.speed = speed;
            if (hitType < 0) state.tag = ActionTag;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            if (hitType >= 0) enter.AddCondition(AnimatorConditionMode.Equals, hitType, "HitType");
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = 0.05f;
            enter.canTransitionToSelf = true;

            AnimatorStateTransition exit = state.AddTransition(restState);
            exit.hasExitTime = true;
            exit.exitTime = hitType >= 0 ? 0.8f : 0.9f;
            exit.hasFixedDuration = true;
            exit.duration = hitType >= 0 ? 0.15f : 0.12f;
        }

        /// <summary>
        /// Capa "Reacciones": solo torso, cabeza y brazos. Por defecto está en un estado vacío (no cambia nada)
        /// y con el trigger Hit reproduce la reacción que indique HitType. Si falta algún clip, usa otro en su lugar
        /// para que el trigger siempre se consuma.
        /// </summary>
        private static void BuildReactionLayer(AnimatorController controller, AnimationClip gut, AnimationClip right, AnimationClip left)
        {
            AnimationClip fallback = gut;
            if (fallback == null) fallback = right;
            if (fallback == null) fallback = left;
            if (fallback == null)
            {
                Debug.LogWarning("[KnightModelSetup] No hay clips de reacción al golpe: no se crea la capa " + ReactionLayerName + ".");
                return;
            }
            if (gut == null) gut = fallback;
            if (right == null) right = fallback;
            if (left == null) left = fallback;

            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            EditorUtility.SetDirty(mask);

            AnimatorStateMachine machine = new AnimatorStateMachine();
            machine.name = ReactionLayerName;
            machine.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(machine, controller);

            AnimatorControllerLayer layer = new AnimatorControllerLayer();
            layer.name = ReactionLayerName;
            layer.defaultWeight = 1f;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.avatarMask = mask;
            layer.stateMachine = machine;
            controller.AddLayer(layer);

            AnimatorState none = machine.AddState("Sin reaccion");
            machine.defaultState = none;

            AddActionState(machine, none, "HitGut", gut, HitSpeed, "Hit", 0);
            AddActionState(machine, none, "HitRight", right, HitSpeed, "Hit", 1);
            AddActionState(machine, none, "HitLeft", left, HitSpeed, "Hit", 2);
        }

        private static Transform MountSword(Transform knightRoot, Transform model, Animator animator, Material swordMaterial)
        {
            GameObject swordAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SwordPath);
            if (swordAsset == null)
            {
                Debug.LogWarning("[KnightModelSetup] Falta " + SwordPath + ": el caballero queda sin espada.");
                return null;
            }

            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) hand = FindDeep(model, "RightHand");
            Transform forearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (forearm == null) forearm = FindDeep(model, "RightForeArm");
            if (hand == null)
            {
                Debug.LogWarning("[KnightModelSetup] No encuentro el hueso de la mano derecha: el caballero queda sin espada.");
                return null;
            }

            // En pose T el brazo apunta hacia la derecha del personaje. La espada se coloca con la hoja
            // hacia el frente y el filo hacia arriba y abajo, y luego se cuelga del hueso para que lo siga.
            Vector3 handDirection = forearm != null ? (hand.position - forearm.position).normalized : knightRoot.right;
            Vector3 bladeDirection = knightRoot.forward;

            GameObject socket = new GameObject(SocketName);
            socket.transform.position = hand.position + handDirection * SwordAlongHand;
            socket.transform.rotation = Quaternion.LookRotation(handDirection, bladeDirection);
            socket.transform.SetParent(hand, true);

            GameObject sword = (GameObject)PrefabUtility.InstantiatePrefab(swordAsset, socket.transform);
            sword.name = "Espadon";
            sword.transform.localPosition = Vector3.zero;

            if (swordMaterial != null)
            {
                Renderer[] renderers = sword.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = swordMaterial;
            }

            return socket.transform;
        }

        private static void SetReference(Object component, string propertyName, Object value)
        {
            if (component == null) return;

            SerializedObject serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogWarning("[KnightModelSetup] " + component.GetType().Name + " no tiene el campo '" + propertyName + "'.");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        /// <summary>Busca un sub-recurso dentro de un FBX. Con name = null devuelve el primero de ese tipo.</summary>
        private static T LoadSubAsset<T>(string path, string name) where T : Object
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                T candidate = assets[i] as T;
                if (candidate == null) continue;
                if (candidate.name.StartsWith("__preview__")) continue;
                if (name == null || candidate.name == name) return candidate;
            }
            return null;
        }

        /// <summary>Busca en toda la jerarquía un hijo cuyo nombre termine así ("mixamorig:RightHand" termina en "RightHand").</summary>
        private static Transform FindDeep(Transform root, string nameEnding)
        {
            if (root.name.EndsWith(nameEnding)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), nameEnding);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Fotogramas por segundo del FBX (los de Mixamo van a 30).</summary>
        private static float SampleRate(ModelImporter importer)
        {
            TakeInfo[] takes = importer.importedTakeInfos;
            return takes != null && takes.Length > 0 && takes[0].sampleRate > 0f ? takes[0].sampleRate : 30f;
        }
    }
}
