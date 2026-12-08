using System.Linq;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies.Boss;
using TheLastBeat.Core;
using TheLastBeat.DebugTools;
using TheLastBeat.Player;
using TheLastBeat.UI;
using TheLastBeat.VFX;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Escena de pruebas de la fase 2 (línea A). Nivel1_v2 es de la línea B, así que las mecánicas nuevas se prueban
    /// aquí: una arena plana con NavMesh, el caballero, Lira, el HUD y las teclas de Fase2DebugKeys.
    /// Menús: The Last Beat > Fase 2 > 1. Poner los componentes en los prefabs y 2. Construir Test_Fase2.
    /// Los dos se pueden repetir: no duplican nada y la escena se regenera entera.
    /// </summary>
    public static class Fase2TestSetup
    {
        private const string Tag = "Fase2TestSetup";
        public const string ScenePath = "Assets/_Project/Scenes/Test_Fase2.unity";
        private const string KnightPath = "Assets/_Project/Prefabs/Heroes/Knight.prefab";
        private const string BardPath = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string HudPath = "Assets/_Project/Prefabs/UI/Hud.prefab";
        private const string SoldierPath = "Assets/_Project/Prefabs/Enemies/Soldado.prefab";
        private const string BrutePath = "Assets/_Project/Prefabs/Enemies/Bruto.prefab";
        public const string RolesFolder = "Assets/_Project/ScriptableObjects/Companions";
        private const float VarkasHealth = 1500f; // balance (docs/BALANCE.md): la pelea dura unos 45 s
        private const float BardHealth = 110f;     // balance: con 80, Lira cae en unos 15 s
        private const string LieutenantPath = "Assets/_Project/Prefabs/Enemies/Teniente.prefab";
        public const string BrasaPath = "Assets/_Project/Prefabs/Heroes/Brasa.prefab";
        public const string GrommPath = "Assets/_Project/Prefabs/Heroes/Gromm.prefab";
        private const string NavMeshFolder = "Assets/_Project/Scenes/Test_Fase2";
        private const string GroundMaterialPath = "Assets/_Project/Scenes/Test_Fase2_Suelo.mat";

        // ---------------------------------------------------------------- 1. Prefabs

        [MenuItem("The Last Beat/Fase 2/1. Poner efectos de estado en los prefabs")]
        public static void SetupPrefabs()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            int changed = 0;
            changed += AddStatus(SoldierPath, true);
            changed += AddStatus(KnightPath, false);
            changed += AddStatus(BardPath, false);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] StatusEffects en los prefabs: {changed} cambiados. Bruto y Teniente lo heredan del soldado.");
        }

        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/Hud.prefab";
        private const string IconsPath = "Assets/_Project/Art/UI/Icons";

        // Íconos de las habilidades de la fase 2: el asset de datos y el PNG que lo asigna (los hace la línea C o se generan con
        // docs/arte/PROMPTS_ICONOS_FASE2.md). Mientras no existan, el HUD muestra un recuadro de color con la inicial.
        private static readonly (string asset, string icon)[] CompanionIcons =
        {
            (RolesFolder + "/Brasa/Chispa.asset", "hab_chispa"),
            (RolesFolder + "/Brasa/BolaDeFuego.asset", "hab_bola_de_fuego"),
            (RolesFolder + "/Brasa/CortinaDeFuego.asset", "hab_cortina_de_fuego"),
            (RolesFolder + "/Gromm/Temblor.asset", "hab_temblor"),
            (RolesFolder + "/Gromm/MuroDeRoca.asset", "hab_muro_de_roca"),
        };

        [MenuItem("The Last Beat/Fase 2/9. Poner la bardo sobre la IA de compañeros")]
        public static void SetupBard()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BardPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {BardPath}.");
                return;
            }

            CompanionRole support = EnsureRoles()[0];
            if (!support.seeksShelter)
            {
                support.seeksShelter = true; // el asset es anterior a este campo
                EditorUtility.SetDirty(support);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(BardPath);
            try
            {
                var brain = root.GetComponent<CompanionBrain>();
                bool dirty = false;
                if (brain == null) { brain = root.AddComponent<CompanionBrain>(); dirty = true; }
                var roleProperty = new SerializedObject(brain).FindProperty("role");
                if (roleProperty.objectReferenceValue != support)
                {
                    SetupUtils.Set(brain, "role", support);
                    dirty = true;
                }

                var bardHealth = root.GetComponent<Health>();
                if (bardHealth != null && !Mathf.Approximately(bardHealth.MaxHealth, BardHealth))
                {
                    SetupUtils.SetFloat(bardHealth, "maxHealth", BardHealth);
                    dirty = true;
                }

                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, BardPath);
                Debug.Log($"[{Tag}] {BardPath}: {(dirty ? "CompanionBrain con Rol_Apoyo añadido" : "ya estaba sobre la IA de compañeros")}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("The Last Beat/Fase 2/7. Poner el HUD del grupo en el prefab del HUD")]
        public static void SetupPartyHud()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {HudPrefabPath}. Corre antes The Last Beat > HUD > Añadir HUD a Test_Combo.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                if (root.GetComponent<PartyHud>() == null)
                {
                    root.AddComponent<PartyHud>();
                    PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
                    Debug.Log($"[{Tag}] PartyHud añadido a {HudPrefabPath}: vida y recargas del grupo y barra de Varkas.");
                }
                else Debug.Log($"[{Tag}] {HudPrefabPath} ya tiene PartyHud.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("The Last Beat/Fase 2/8. Asignar íconos de Brasa y Gromm")]
        public static void AssignCompanionIcons()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            int assigned = 0, missing = 0;
            foreach (var (asset, icon) in CompanionIcons)
            {
                var data = AssetDatabase.LoadAssetAtPath<CompanionAbilityData>(asset);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconsPath}/{icon}.png");
                if (data == null || sprite == null)
                {
                    Debug.LogWarning($"[{Tag}] Falta {(data == null ? asset : icon + ".png (como Sprite)")}: ese ícono queda como recuadro de color.");
                    missing++;
                    continue;
                }

                data.icon = sprite;
                EditorUtility.SetDirty(data);
                assigned++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Íconos asignados: {assigned}. Sin PNG todavía: {missing}.");
        }

        private static int AddStatus(string path, bool withView)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogError($"[{Tag}] No existe {path}.");
                return 0;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool dirty = false;
                if (root.GetComponent<StatusEffects>() == null) { root.AddComponent<StatusEffects>(); dirty = true; }
                if (root.GetComponent<StatusEffectVfx>() == null) { root.AddComponent<StatusEffectVfx>(); dirty = true; }
                if (withView && root.GetComponent<StatusEffectDebugView>() == null) { root.AddComponent<StatusEffectDebugView>(); dirty = true; }
                dirty |= StatusAnchorSetup.Place(root, path); // de ahí cuelgan los efectos de estado
                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, path);
                return dirty ? 1 : 0;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- 3. Biblioteca de efectos y carpeta de modelos

        [MenuItem("The Last Beat/Fase 2/3. Preparar biblioteca de efectos y carpeta de modelos")]
        public static void SetupIntegration()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            var library = Resources.Load<VfxLibrary>("VfxLibrary");
            if (library == null)
            {
                Debug.LogError($"[{Tag}] No existe VFX/Resources/VfxLibrary.asset. Corre antes The Last Beat > VFX > Crear efectos.");
                return;
            }

            int added = library.EnsureExtras();
            EditorUtility.SetDirty(library);
            SetupUtils.EnsureFolder(Nivel1V2Builder.ModelosFolder);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Biblioteca de efectos: {added} entradas nuevas para la fase 2 (arrastra ahí cada prefab). " +
                      $"Carpeta de modelos lista: {Nivel1V2Builder.ModelosFolder}.");
        }

        // ---------------------------------------------------------------- Gromm (tarea 53)

        private static T EnsureAsset<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        [MenuItem("The Last Beat/Fase 2/4. Crear prefab de Gromm provisional")]
        public static void SetupGrommMenu() => SetupGromm();

        /// <summary>
        /// Crea Prefabs/Heroes/Gromm.prefab con su modelo provisional (cápsula ocre con cuernos), el cerebro, el Temblor, el Muro
        /// de roca y la IA. Si el prefab ya existe NO lo pisa: la línea C le pone su modelo definitivo como hijo "Modelo".
        /// </summary>
        public static void SetupGromm()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GrommPath) != null)
            {
                Debug.Log($"[{Tag}] {GrommPath} ya existe: no se pisa (puede llevar el modelo definitivo).");
                return;
            }

            string dataFolder = RolesFolder + "/Gromm";
            SetupUtils.EnsureFolder(dataFolder);
            CompanionRole tank = EnsureRoles()[2];
            Material rock = SetupUtils.CreateMaterial(dataFolder + "/Mat_MuroDeRoca.mat", new Color(0.55f, 0.42f, 0.28f), false);
            var quake = EnsureAsset<QuakeAbilityData>(dataFolder + "/Temblor.asset", d =>
            {
                d.displayName = "Temblor"; d.castTime = 0.5f; d.cooldown = 10f; d.cancelCooldown = 1f; d.damage = 0f;
                d.radius = 4f; d.range = 4f; d.stunSeconds = 1.5f; d.songBonusStun = 0.5f; d.cancelledByHit = false;
                d.animTrigger = "Quake";
            });
            var wall = EnsureAsset<RockWallAbilityData>(dataFolder + "/MuroDeRoca.asset", d =>
            {
                d.displayName = "Muro de roca"; d.castTime = 0.6f; d.cooldown = 14f; d.cancelCooldown = 2f; d.damage = 0f;
                d.radius = 2.5f; d.range = 12f; d.length = 5f; d.duration = 5f; d.songBonusDuration = 2f; d.cancelledByHit = false;
                d.animTrigger = "Wall"; d.material = rock;
            });

            var root = new GameObject("Gromm") { layer = GameLayers.Ally };
            try
            {
                var model = new GameObject("Modelo") { layer = GameLayers.Ally };
                model.transform.SetParent(root.transform, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Cuerpo";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(model.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                body.transform.localScale = new Vector3(1.3f, 1.25f, 1.3f);
                body.layer = GameLayers.Ally;
                body.GetComponent<Renderer>().sharedMaterial = SetupUtils.CreateMaterial(dataFolder + "/Mat_Gromm.mat", new Color(0.7f, 0.55f, 0.3f), false);
                foreach (float side in new[] { -1f, 1f })
                {
                    var horn = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    horn.name = side < 0f ? "Cuerno_I" : "Cuerno_D";
                    Object.DestroyImmediate(horn.GetComponent<Collider>());
                    horn.transform.SetParent(model.transform, false);
                    horn.transform.localPosition = new Vector3(side * 0.4f, 2.6f, 0.05f);
                    horn.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 25f);
                    horn.transform.localScale = new Vector3(0.16f, 0.3f, 0.16f);
                    horn.layer = GameLayers.Ally;
                    horn.GetComponent<Renderer>().sharedMaterial = SetupUtils.CreateMaterial(dataFolder + "/Mat_GrommCuerno.mat", new Color(0.85f, 0.8f, 0.7f), false);
                }

                // Anclajes para los efectos de la línea C.
                MakeAnchor(root.transform, "Anclaje_Cabeza", new Vector3(0f, 2.9f, 0f));
                MakeAnchor(root.transform, "Anclaje_PunoIzq", new Vector3(-0.9f, 1.2f, 0.4f));
                MakeAnchor(root.transform, "Anclaje_PunoDer", new Vector3(0.9f, 1.2f, 0.4f));

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 1.25f, 0f);
                capsule.height = 2.5f;
                capsule.radius = 0.7f;
                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.6f;
                agent.height = 2.5f;
                var health = root.AddComponent<Health>();
                SetupUtils.SetFloat(health, "maxHealth", 400f);
                SetupUtils.SetInt(health, "team", (int)Team.Heroes);
                var knockback = root.AddComponent<KnockbackReceiver>();
                SetupUtils.SetFloat(knockback, "resistance", 0.8f);
                root.AddComponent<StatusEffects>();
                root.AddComponent<StatusEffectVfx>();
                root.AddComponent<StatusEffectDebugView>();
                root.AddComponent<TheLastBeat.Buffs.BuffReceiver>();
                var brain = root.AddComponent<CompanionBrain>();
                SetupUtils.Set(brain, "role", tank);
                root.AddComponent<CompanionAbilityCaster>();
                var quakeAbility = root.AddComponent<QuakeAbility>();
                SetupUtils.Set(quakeAbility, "data", quake);
                SetupUtils.SetInt(quakeAbility, "slot", 0);
                var wallAbility = root.AddComponent<RockWallAbility>();
                SetupUtils.Set(wallAbility, "data", wall);
                SetupUtils.SetInt(wallAbility, "slot", 1);
                root.AddComponent<GrommCompanion>();
                root.AddComponent<GrommAI>();

                SetupUtils.EnsureFolder("Assets/_Project/Prefabs/Heroes");
                PrefabUtility.SaveAsPrefabAsset(root, GrommPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Creado {GrommPath} con el Temblor y el Muro de roca. Kevin cambia el hijo 'Modelo' por el definitivo.");
        }

        [MenuItem("The Last Beat/Fase 2/6. Convertir el Teniente en Varkas")]
        public static void SetupVarkas()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LieutenantPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {LieutenantPath}. Corre antes The Last Beat > Nivel v2 > 1. Construir.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(LieutenantPath);
            try
            {
                bool dirty = false;
                if (root.GetComponent<Varkas>() == null) { root.AddComponent<Varkas>(); dirty = true; }
                var health = root.GetComponent<Health>();
                if (health != null && !Mathf.Approximately(health.MaxHealth, VarkasHealth))
                {
                    SetupUtils.SetFloat(health, "maxHealth", VarkasHealth);
                    dirty = true;
                }

                // Valores del balance (docs/BALANCE.md): se fijan aquí porque el prefab guarda los que tenía al añadir el componente.
                var varkas = root.GetComponent<Varkas>();
                var serialized = new SerializedObject(varkas);
                foreach (var (field, value) in new[] { ("attackInterval", 2f), ("sweepDamage", 16f), ("lanceDamage", 18f), ("leapDamage", 22f) })
                {
                    SerializedProperty property = serialized.FindProperty(field);
                    if (property != null && !Mathf.Approximately(property.floatValue, value))
                    {
                        property.floatValue = value;
                        dirty = true;
                    }
                }

                if (serialized.hasModifiedProperties) serialized.ApplyModifiedPropertiesWithoutUndo();

                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, LieutenantPath);
                Debug.Log($"[{Tag}] {LieutenantPath}: Varkas {(dirty ? $"listo ({VarkasHealth} de vida y los valores del balance)" : "ya estaba")}. El nivel lo usa sin cambios: sigue siendo el Teniente del pool.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("The Last Beat/Fase 2/5. Crear prefab de Brasa provisional")]
        public static void SetupBrasaMenu() => SetupBrasa();

        /// <summary>
        /// Crea Prefabs/Heroes/Brasa.prefab con su modelo provisional (cápsula naranja con sombrero), el cerebro con el rol de distancia,
        /// la Chispa, la Bola de fuego, la Cortina de fuego y la IA. Si el prefab ya existe NO lo pisa: la línea C le pone su modelo
        /// definitivo como hijo "Modelo".
        /// </summary>
        public static void SetupBrasa()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BrasaPath) != null)
            {
                Debug.Log($"[{Tag}] {BrasaPath} ya existe: no se pisa (puede llevar el modelo definitivo).");
                return;
            }

            string dataFolder = RolesFolder + "/Brasa";
            SetupUtils.EnsureFolder(dataFolder);
            CompanionRole ranged = EnsureRoles()[1];
            Material sparkMat = SetupUtils.CreateMaterial(dataFolder + "/Mat_Chispa.mat", new Color(1f, 0.85f, 0.3f), true);
            Material fireMat = SetupUtils.CreateMaterial(dataFolder + "/Mat_BolaDeFuego.mat", new Color(1f, 0.45f, 0.1f), true);
            Material markMat = SetupUtils.CreateMaterial(dataFolder + "/Mat_MarcaFuego.mat", new Color(0.85f, 0.2f, 0.1f), true);
            Material curtainMat = SetupUtils.CreateMaterial(dataFolder + "/Mat_CortinaFuego.mat", new Color(1f, 0.5f, 0.1f), true);
            var spark = EnsureAsset<SparkAbilityData>(dataFolder + "/Chispa.asset", d =>
            {
                d.displayName = "Chispa"; d.castTime = 0f; d.cooldown = 1.2f; d.cancelCooldown = 0f; d.damage = 12f; d.radius = 0f;
                d.range = 10f; d.projectileSpeed = 18f; d.material = sparkMat; d.animTrigger = "Spark"; d.rootsCaster = false;
            });
            var fireball = EnsureAsset<FireballAbilityData>(dataFolder + "/BolaDeFuego.asset", d =>
            {
                d.displayName = "Bola de fuego"; d.castTime = 1.5f; d.cooldown = 9f; d.cancelCooldown = 2f; d.damage = 45f; d.radius = 3f;
                d.range = 10f; d.fireballMaterial = fireMat; d.markMaterial = markMat; d.animTrigger = "FireballCast"; d.releaseAnimTrigger = "FireballThrow";
            });
            var curtain = EnsureAsset<FlameCurtainAbilityData>(dataFolder + "/CortinaDeFuego.asset", d =>
            {
                d.displayName = "Cortina de fuego"; d.castTime = 1f; d.cooldown = 14f; d.cancelCooldown = 2f; d.damage = 0f; d.radius = 0f;
                d.range = 10f; d.length = 8f; d.duration = 5f; d.burnDps = 8f; d.burnSeconds = 3f; d.slowFraction = 0.5f;
                d.material = curtainMat; d.animTrigger = "CurtainCast";
            });

            var root = new GameObject("Brasa") { layer = GameLayers.Ally };
            try
            {
                var model = new GameObject("Modelo") { layer = GameLayers.Ally };
                model.transform.SetParent(root.transform, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Cuerpo";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(model.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
                body.layer = GameLayers.Ally;
                body.GetComponent<Renderer>().sharedMaterial = SetupUtils.CreateMaterial(dataFolder + "/Mat_Brasa.mat", new Color(0.95f, 0.5f, 0.15f), false);
                var hat = new GameObject("Sombrero") { layer = GameLayers.Ally };
                hat.transform.SetParent(model.transform, false);
                hat.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                hat.AddComponent<MeshFilter>().sharedMesh = Nivel1Meshes.Cone(0.35f, 0.7f, 10);
                hat.AddComponent<MeshRenderer>().sharedMaterial = SetupUtils.CreateMaterial(dataFolder + "/Mat_BrasaSombrero.mat", new Color(0.25f, 0.1f, 0.3f), false);

                MakeAnchor(root.transform, "Anclaje_Cabeza", new Vector3(0f, 2.1f, 0f));
                MakeAnchor(root.transform, "Anclaje_PuntaBaculo", new Vector3(0.5f, 1.6f, 0.4f));

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.9f, 0f);
                capsule.height = 1.8f;
                capsule.radius = 0.4f;
                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f;
                agent.height = 1.8f;
                var health = root.AddComponent<Health>();
                SetupUtils.SetFloat(health, "maxHealth", 90f);
                SetupUtils.SetInt(health, "team", (int)Team.Heroes);
                root.AddComponent<KnockbackReceiver>();
                root.AddComponent<StatusEffects>();
                root.AddComponent<StatusEffectVfx>();
                root.AddComponent<StatusEffectDebugView>();
                root.AddComponent<TheLastBeat.Buffs.BuffReceiver>();
                var brain = root.AddComponent<CompanionBrain>();
                SetupUtils.Set(brain, "role", ranged);
                var caster = root.AddComponent<CompanionAbilityCaster>();
                SetupUtils.SetBool(caster, "songAffectsCastSpeed", true);
                SetupUtils.SetBool(caster, "songAffectsArea", true);
                var sparkAbility = root.AddComponent<SparkAbility>();
                SetupUtils.Set(sparkAbility, "data", spark);
                SetupUtils.SetInt(sparkAbility, "slot", 0);
                var fireballAbility = root.AddComponent<FireballAbility>();
                SetupUtils.Set(fireballAbility, "data", fireball);
                SetupUtils.SetInt(fireballAbility, "slot", 1);
                var curtainAbility = root.AddComponent<FlameCurtainAbility>();
                SetupUtils.Set(curtainAbility, "data", curtain);
                SetupUtils.SetInt(curtainAbility, "slot", 2);
                root.AddComponent<BrasaCompanion>();
                root.AddComponent<BrasaAI>();

                SetupUtils.EnsureFolder("Assets/_Project/Prefabs/Heroes");
                PrefabUtility.SaveAsPrefabAsset(root, BrasaPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Creado {BrasaPath} con la Chispa, la Bola de fuego y la Cortina de fuego. Kevin cambia el hijo 'Modelo' por el definitivo.");
        }

        private static void MakeAnchor(Transform parent, string name, Vector3 localPosition)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            anchor.transform.localPosition = localPosition;
        }

        // ---------------------------------------------------------------- Roles de compañeros

        /// <summary>Los tres roles de la IA de compañeros (tarea 51). Si el asset ya existe no se pisa: se afina a mano.</summary>
        public static CompanionRole[] EnsureRoles()
        {
            SetupUtils.EnsureFolder(RolesFolder);
            var support = EnsureRole("Rol_Apoyo", r =>
            {
                r.displayName = "Apoyo"; r.behavior = CompanionRole.Behavior.Support;
                r.followDistance = 3.5f; r.tolerance = 0.75f; r.minDistance = 2f; r.slotAngle = 20f; r.followSpeed = 5.5f;
                r.dangerRadius = 5f; r.safeRadius = 7.5f; r.fleeDistance = 6f; r.fleeSpeed = 6.5f; r.leashRadius = 7f;
                r.lossIsDefeat = true; r.attackable = false; r.seeksShelter = true; // Lira ya es objetivo de los enemigos por HeroTargets
            });
            var ranged = EnsureRole("Rol_Distancia", r =>
            {
                r.displayName = "Daño a distancia"; r.behavior = CompanionRole.Behavior.Ranged;
                r.followDistance = 5f; r.tolerance = 1.2f; r.minDistance = 2.5f; r.slotAngle = 50f; r.followSpeed = 5f;
                r.dangerRadius = 4f; r.safeRadius = 6f; r.fleeDistance = 6f; r.fleeSpeed = 6f; r.leashRadius = 9f; r.attackRange = 10f;
                r.lossIsDefeat = false; r.attackable = true;
            });
            var tank = EnsureRole("Rol_Tanque", r =>
            {
                r.displayName = "Tanque"; r.behavior = CompanionRole.Behavior.Tank;
                r.followDistance = 4.5f; r.tolerance = 1.5f; r.minDistance = 2f; r.slotAngle = -60f; r.followSpeed = 4.5f;
                r.flees = false; r.engageRadius = 7f; r.engageStopDistance = 1.8f; r.leashRadius = 9f;
                r.lossIsDefeat = false; r.attackable = true;
            });
            AssetDatabase.SaveAssets();
            return new[] { support, ranged, tank };
        }

        private static CompanionRole EnsureRole(string name, System.Action<CompanionRole> init)
        {
            string path = $"{RolesFolder}/{name}.asset";
            var role = AssetDatabase.LoadAssetAtPath<CompanionRole>(path);
            if (role != null) return role;
            role = ScriptableObject.CreateInstance<CompanionRole>();
            init(role);
            AssetDatabase.CreateAsset(role, path);
            return role;
        }

        private static DebugAreaAbilityData EnsureDebugAbility()
        {
            string path = $"{RolesFolder}/Debug_GolpeDePrueba.asset";
            var data = AssetDatabase.LoadAssetAtPath<DebugAreaAbilityData>(path);
            if (data != null) return data;
            data = ScriptableObject.CreateInstance<DebugAreaAbilityData>();
            data.displayName = "Golpe de prueba"; data.castTime = 1.5f; data.cooldown = 4f; data.cancelCooldown = 1f;
            data.damage = 30f; data.radius = 3f; data.range = 10f;
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        /// <summary>Un compañero provisional (cápsula de color) con el cerebro, el caster y los efectos de estado.</summary>
        private static GameObject MakeCompanion(string name, CompanionRole role, Color color, float hp, Vector3 position, bool withAbility, Scene scene)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = position;
            root.layer = GameLayers.Ally;

            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Modelo";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.layer = GameLayers.Ally;
            var material = SetupUtils.CreateMaterial($"{RolesFolder}/Mat_{name}.mat", color, false);
            visual.GetComponent<Renderer>().sharedMaterial = material;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1f, 0f);
            capsule.height = 2f;
            capsule.radius = 0.5f;
            root.AddComponent<UnityEngine.AI.NavMeshAgent>();
            var health = root.AddComponent<Health>();
            SetupUtils.SetFloat(health, "maxHealth", hp);
            SetupUtils.SetInt(health, "team", (int)Team.Heroes);
            root.AddComponent<KnockbackReceiver>();
            root.AddComponent<StatusEffects>();
            root.AddComponent<StatusEffectVfx>();
            root.AddComponent<StatusEffectDebugView>();
            var brain = root.AddComponent<CompanionBrain>();
            SetupUtils.Set(brain, "role", role);
            root.AddComponent<CompanionAbilityCaster>();
            if (withAbility)
            {
                var ability = root.AddComponent<DebugAreaAbility>();
                SetupUtils.Set(ability, "data", EnsureDebugAbility());
            }

            return root;
        }

        // ---------------------------------------------------------------- 2. Escena

        [MenuItem("The Last Beat/Fase 2/2. Construir Test_Fase2")]
        public static void Build()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GameObject knightPrefab = Load(KnightPath);
            GameObject bardPrefab = Load(BardPath);
            GameObject hudPrefab = Load(HudPath);
            GameObject soldierPrefab = Load(SoldierPath);
            GameObject brutePrefab = Load(BrutePath);
            if (knightPrefab == null || bardPrefab == null || soldierPrefab == null) return;

            SetupPrefabs();
            SetupPartyHud();
            SetupBard();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Luz
            var light = new GameObject("Directional Light");
            var l = light.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            l.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Suelo
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Suelo";
            ground.layer = GameLayers.Ground;
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(80f, 1f, 80f);
            ground.isStatic = true;
            ground.GetComponent<Renderer>().sharedMaterial = GroundMaterial();

            // Algunas paredes para probar la línea de visión y el Muro de roca más adelante.
            MakeWall("Pared_1", new Vector3(-12f, 1f, 8f), new Vector3(8f, 2f, 1f));
            MakeWall("Pared_2", new Vector3(14f, 1f, -6f), new Vector3(1f, 2f, 10f));

            // NavMesh
            var nav = new GameObject("Navmesh");
            var surface = nav.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.layerMask = 1 << GameLayers.Ground;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.ignoreNavMeshAgent = true;
            surface.ignoreNavMeshObstacle = true;
            surface.BuildNavMesh();
            // El NavMesh va como asset aparte: dentro de la escena la dejaba en formato binario.
            SetupUtils.EnsureFolder(NavMeshFolder);
            AssetDatabase.DeleteAsset(NavMeshFolder + "/NavMesh.asset");
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshFolder + "/NavMesh.asset");

            // Héroes y HUD
            var knight = (GameObject)PrefabUtility.InstantiatePrefab(knightPrefab, scene);
            knight.name = "Knight";
            knight.transform.position = Vector3.zero;
            var bard = (GameObject)PrefabUtility.InstantiatePrefab(bardPrefab, scene);
            bard.name = "Bardo";
            bard.transform.position = new Vector3(-1.5f, 0f, -1.5f);
            if (hudPrefab != null)
            {
                var hud = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, scene);
                hud.name = "HUD";
            }

            // Compañeros provisionales: una a distancia (con el golpe de prueba) y un tanque.
            CompanionRole[] roles = EnsureRoles();
            MakeCompanion("Aprendiz", roles[1], new Color(0.95f, 0.5f, 0.15f), 90f, new Vector3(3f, 0f, -3f), true, scene);
            SetupGromm();
            var grommPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrommPath);
            var gromm = (GameObject)PrefabUtility.InstantiatePrefab(grommPrefab, scene);
            gromm.name = "Gromm";
            gromm.transform.position = new Vector3(-3f, 0f, -3f);
            SetupBrasa();
            var brasaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrasaPath);
            var brasa = (GameObject)PrefabUtility.InstantiatePrefab(brasaPrefab, scene);
            brasa.name = "Brasa";
            brasa.transform.position = new Vector3(0f, 0f, -5f);

            // Cámara cenital, igual que la de Pueblo: FOV 40, 55 grados, a (0, 12, -8) del caballero.
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>().fieldOfView = 40f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CinemachineBrain>();
            var rig = new GameObject("CM_Seguimiento");
            rig.transform.SetPositionAndRotation(new Vector3(0f, 12f, -8f), Quaternion.Euler(55f, 0f, 0f));
            var cm = rig.AddComponent<CinemachineCamera>();
            cm.Lens.FieldOfView = 40f;
            cm.Target.TrackingTarget = knight.transform;
            var follow = rig.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 12f, -8f);
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = new Vector3(0.5f, 0.5f, 0.5f);

            // Teclas de prueba
            var keys = new GameObject("Fase2_Teclas").AddComponent<Fase2DebugKeys>();
            SetupUtils.Set(keys, "soldierPrefab", soldierPrefab);
            SetupUtils.Set(keys, "brutePrefab", brutePrefab != null ? brutePrefab : soldierPrefab);
            SetupVarkas();
            SetupUtils.Set(keys, "lieutenantPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(LieutenantPath));

            EditorSceneManager.SaveScene(scene, ScenePath);
            // Las escenas del repo son de texto: así Git las puede comparar y mezclar.
            AssetDatabase.ForceReserializeAssets(new[] { ScenePath }, ForceReserializeAssetsOptions.ReserializeAssets);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Listo: {ScenePath}. Ábrela, dale Play y usa las teclas F1 a F10 (se ven abajo en pantalla).");
        }

        /// <summary>
        /// Abre Test_Fase2, pone la prueba automática (Fase2Probe) y entra en Play. Para batchmode:
        /// -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunProbe. El resultado queda en Logs/fase2_probe.txt.
        /// </summary>
        public static void RunProbe()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            new GameObject("Fase2_Probe").AddComponent<Fase2Probe>();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Comprueba la integración con la línea C sin dejar rastro: (1) Kit > 2 respeta un prefab con KitProtegido,
        /// (2) la biblioteca de efectos devuelve null para un tipo sin prefab y (3) el gancho de modelos del builder.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.CheckIntegration. Escribe Logs/fase2_integracion.txt.
        /// Deja el prefab de prueba igual que estaba (restaura el archivo desde Git si hace falta).
        /// </summary>
        public static void CheckIntegration()
        {
            const string housePath = "Assets/_Project/Prefabs/Environment/Casas/Casa_Pequena.prefab";
            var report = new System.Text.StringBuilder();
            int failures = 0;
            void Check(bool ok, string what) { report.AppendLine((ok ? "OK    " : "FALLA ") + what); if (!ok) failures++; }

            // 1. Protección del kit.
            string before = System.IO.File.ReadAllText(housePath);
            GameObject contents = PrefabUtility.LoadPrefabContents(housePath);
            contents.AddComponent<TheLastBeat.Level.KitProtegido>();
            GameObject marker = contents.transform.childCount > 0 ? contents.transform.GetChild(0).gameObject : null;
            if (marker != null) marker.name = "ProbandoProteccion"; // si el generador lo pisara, este nombre desaparece
            PrefabUtility.SaveAsPrefabAsset(contents, housePath);
            PrefabUtility.UnloadPrefabContents(contents);
            EditorApplication.ExecuteMenuItem("The Last Beat/Kit/2. Generar prefabs de casas");
            GameObject after = AssetDatabase.LoadAssetAtPath<GameObject>(housePath);
            Check(after.GetComponent<TheLastBeat.Level.KitProtegido>() != null, "Kit > 2 no pisa un prefab con KitProtegido");
            Check(after.transform.Find("ProbandoProteccion") != null, "el prefab protegido conserva su contenido");
            System.IO.File.WriteAllText(housePath, before); // restaura la casa tal como estaba
            AssetDatabase.ImportAsset(housePath, ImportAssetOptions.ForceUpdate);

            // 2. Biblioteca.
            var library = Resources.Load<VfxLibrary>("VfxLibrary");
            Check(library != null && library.Get(VfxKind.SongBreak) == library.songBreak, "SongBreak sigue siendo la entrada de la canción rota");
            // Se busca un tipo que hoy no tenga prefab, sin darlo por hecho de uno concreto: mañana puede tenerlo.
            bool allRegistered = true;
            VfxKind? empty = null;
            foreach (VfxKind kind in System.Enum.GetValues(typeof(VfxKind)))
            {
                VfxLibrary.Entry entry = library.Get(kind);
                allRegistered &= kind <= VfxKind.SongBreak || entry != null;
                if (empty == null && kind > VfxKind.SongBreak && entry != null && entry.prefab == null) empty = kind;
            }

            Check(allRegistered, "todos los efectos de la fase 2 tienen su entrada en la biblioteca");
            Check(library.Get(VfxKind.Impact) != library.Get(VfxKind.FireballMark), "un tipo nuevo ya no cae en la entrada de la canción rota");
            if (empty.HasValue) Check(!Vfx.Has(empty.Value), $"sin prefab ({empty.Value}), Vfx.Has es false: no se reproduce nada");
            else report.AppendLine("OK    todos los efectos tienen ya prefab: no queda ninguno vacío que probar");

            // 3. Gancho de modelos: la carpeta existe y el builder la conoce.
            Check(AssetDatabase.IsValidFolder(Nivel1V2Builder.ModelosFolder), "existe Prefabs/Modelos");

            report.AppendLine(failures == 0 ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS");
            System.IO.File.WriteAllText("Logs/fase2_integracion.txt", report.ToString());
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        /// <summary>
        /// Analiza la captura del Profiler que graba RunPerf con PERF_RAW=1 (Logs/perf.raw): en los frames que más memoria asignan lista qué muestras
        /// de GC.Alloc hay y bajo qué componentes (la cadena de marcadores que las contiene). Resultado en Logs/fase2_alloc_stacks.txt.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.AnalyzeProfile
        /// </summary>
        public static void AnalyzeProfile()
        {
            var sb = new System.Text.StringBuilder();
            string path = "Logs/perf.raw";
            if (!System.IO.File.Exists(path)) { System.IO.File.WriteAllText("Logs/fase2_alloc_stacks.txt", "No existe Logs/perf.raw"); return; }
            UnityEditorInternal.ProfilerDriver.LoadProfile(path, false);
            int first = UnityEditorInternal.ProfilerDriver.firstFrameIndex, last = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
            sb.AppendLine($"Frames capturados: {first} a {last}");

            // Por frame: bytes de GC.Alloc en el hilo principal.
            var perFrame = new System.Collections.Generic.List<(int frame, long bytes)>();
            var byOwner = new System.Collections.Generic.Dictionary<string, long>();
            for (int f = first; f <= last; f++)
            {
                using (var view = UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(f, 0))
                {
                    if (view == null || !view.valid) continue;
                    long total = 0;
                    // Las muestras vienen en orden de profundidad: una muestra con N descendientes los tiene en las N siguientes.
                    var stack = new System.Collections.Generic.List<string>();
                    var ends = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < view.sampleCount; i++)
                    {
                        string name = view.GetSampleName(i);
                        while (ends.Count > 0 && ends[ends.Count - 1] < i) { ends.RemoveAt(ends.Count - 1); stack.RemoveAt(stack.Count - 1); }
                        stack.Add(name);
                        ends.Add(i + view.GetSampleChildrenCountRecursive(i));
                        if (name != "GC.Alloc") continue;
                        long bytes = view.GetSampleMetadataAsLong(i, 0);
                        total += bytes;
                        // El dueño: el marcador más profundo que no es un detalle del motor (Update, LateUpdate, FixedUpdate o un evento).
                        string owner = stack.Count >= 2 ? stack[stack.Count - 2] : "?";
                        string chain = string.Join(" > ", stack.Skip(System.Math.Max(0, stack.Count - 5)));
                        string key = chain;
                        byOwner[key] = (byOwner.TryGetValue(key, out long prev) ? prev : 0) + bytes;
                    }

                    perFrame.Add((f, total));
                }
            }

            sb.AppendLine();
            sb.AppendLine("Frames que más asignan (KB):");
            foreach (var (frame, bytes) in perFrame.OrderByDescending(x => x.bytes).Take(8)) sb.AppendLine($"  frame {frame}: {bytes / 1024f:0.0} KB");
            sb.AppendLine();
            sb.AppendLine("Quién asigna (cadena de marcadores que contiene cada GC.Alloc, suma de todos los frames capturados):");
            foreach (var kv in byOwner.OrderByDescending(x => x.Value).Take(25)) sb.AppendLine($"  {kv.Value / 1024f,8:0.0} KB  {kv.Key}");
            System.IO.File.WriteAllText("Logs/fase2_alloc_stacks.txt", sb.ToString());
        }

        /// <summary>
        /// Abre Test_Fase2, pone la medición de memoria por habilidad (AllocProbe) y entra en Play. Resultado en Logs/fase2_allocs.md.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunAllocs (con pantalla).
        /// </summary>
        public static void RunAllocs()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) b.gameObject.SetActive(true);
            new GameObject("Fase2_Allocs").AddComponent<AllocProbe>();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Abre Test_Fase2, pone la simulación de la pelea contra Varkas (BalanceProbe) y entra en Play. Resultado en Logs/fase2_balance.md.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunBalance (con pantalla). BAL_RUNS = peleas por modo.
        /// </summary>
        public static void RunBalance()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) b.gameObject.SetActive(true);
            new GameObject("Fase2_Balance").AddComponent<BalanceProbe>();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Abre Test_Fase2, pone la medición de rendimiento (PerfProbe) y entra en Play. Resultado en Logs/fase2_perf.txt.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunPerf
        /// </summary>
        public static void RunPerf()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) b.gameObject.SetActive(true);
            new GameObject("Fase2_Perf").AddComponent<PerfProbe>();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// Pesos de los assets para la optimización (tarea 66): triángulos y materiales de cada personaje, partículas de cada efecto y
        /// triángulos del Nivel 1 v2 (solo renderers encendidos). Resultado en Logs/fase2_assets.txt.
        /// Comando: -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.MeasureAssets
        /// </summary>
        public static void MeasureAssets()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("PESO DE LOS ASSETS (fase 2)");
            sb.AppendLine();
            sb.AppendLine("Personajes (triángulos de todas las mallas del prefab, materiales distintos, ¿proyecta sombra?):");
            foreach (string path in new[]
            {
                "Assets/_Project/Prefabs/Heroes/Knight.prefab", "Assets/_Project/Prefabs/Heroes/Bardo.prefab",
                "Assets/_Project/Prefabs/Heroes/Brasa.prefab", "Assets/_Project/Prefabs/Heroes/Gromm.prefab",
                "Assets/_Project/Prefabs/Enemies/Soldado.prefab", "Assets/_Project/Prefabs/Enemies/Bruto.prefab",
                "Assets/_Project/Prefabs/Enemies/Teniente.prefab",
            })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                sb.AppendLine("  " + Describe(prefab));
            }

            sb.AppendLine();
            sb.AppendLine("Efectos (partículas máximas sumando todos sus sistemas, sistemas, ¿luces?):");
            var library = Resources.Load<VfxLibrary>("VfxLibrary");
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/VFX/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!seen.Add(path)) continue;
                var fx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var systems = fx.GetComponentsInChildren<ParticleSystem>(true);
                int max = 0;
                foreach (var ps in systems) max += ps.main.maxParticles;
                sb.AppendLine($"  {fx.name}: {max} partículas máx., {systems.Length} sistemas, {fx.GetComponentsInChildren<Light>(true).Length} luces");
            }

            sb.AppendLine();
            sb.AppendLine("Nivel 1 v2 (renderers encendidos):");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Nivel1_v2.unity", OpenSceneMode.Single);
            long tris = 0;
            int renderers = 0;
            var materials = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                renderers++;
                tris += f.sharedMesh.triangles.Length / 3;
                foreach (var m in r.sharedMaterials) if (m != null) materials.Add(m);
            }

            int lights = 0, realtime = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                lights++;
                if (l.lightmapBakeType == LightmapBakeType.Realtime) realtime++;
            }

            sb.AppendLine($"  {tris} triángulos, {renderers} renderers, {materials.Count} materiales distintos, {lights} luces ({realtime} en tiempo real)");
            // Triángulos visibles: lo que entra en el encuadre de la cámara cenital (FOV 40, a 12 m de altura y 8 detrás, 55 grados) con el
            // caballero en distintos puntos del recorrido. Sin sombras ni personajes.
            var camObject = new GameObject("CamaraMedicion");
            var cam = camObject.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 1000f;
            var meshRenderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            long maxVisible = 0, sumVisible = 0;
            int points = 0;
            var visibleReport = new System.Text.StringBuilder();
            for (float z = -78f; z <= 70f; z += 8f)
            {
                camObject.transform.SetPositionAndRotation(new Vector3(0f, 12f, z - 8f), Quaternion.Euler(55f, 0f, 0f));
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                long visible = 0;
                foreach (var r in meshRenderers)
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    var f = r.GetComponent<MeshFilter>();
                    if (f != null && f.sharedMesh != null) visible += f.sharedMesh.triangles.Length / 3;
                }

                maxVisible = System.Math.Max(maxVisible, visible);
                sumVisible += visible;
                points++;
                visibleReport.Append($"z={z:0}: {visible}  ");
            }

            Object.DestroyImmediate(camObject);
            sb.AppendLine($"  Triángulos en el encuadre de la cámara, recorriendo el nivel: máximo {maxVisible}, media {sumVisible / System.Math.Max(1, points)}");
            sb.AppendLine("  (" + visibleReport.ToString().Trim() + ")");
            System.IO.File.WriteAllText("Logs/fase2_assets.txt", sb.ToString());
        }

        private static string Describe(GameObject prefab)
        {
            long tris = 0;
            var mats = new System.Collections.Generic.HashSet<Material>();
            int shadows = 0, renderers = 0;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer) mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh != null) tris += mesh.triangles.Length / 3;
                foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
                renderers++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadows++;
            }

            return $"{prefab.name}: {tris} triángulos, {mats.Count} materiales, {renderers} renderers ({shadows} con sombra)";
        }

        private static GameObject Load(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) Debug.LogError($"[{Tag}] No existe {path}.");
            return go;
        }

        private static void MakeWall(string name, Vector3 position, Vector3 scale)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.layer = GameLayers.Ground;
            wall.transform.position = position;
            wall.transform.localScale = scale;
            wall.isStatic = true;
        }

        private static Material GroundMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
            if (material != null) return material;
            return SetupUtils.CreateMaterial(GroundMaterialPath, new Color(0.35f, 0.4f, 0.33f), false);
        }
    }
}
