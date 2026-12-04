using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Core;
using TheLastBeat.DebugTools;
using TheLastBeat.Player;
using TheLastBeat.UI;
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
                if (withView && root.GetComponent<StatusEffectDebugView>() == null) { root.AddComponent<StatusEffectDebugView>(); dirty = true; }
                if (dirty) PrefabUtility.SaveAsPrefabAsset(root, path);
                return dirty ? 1 : 0;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
