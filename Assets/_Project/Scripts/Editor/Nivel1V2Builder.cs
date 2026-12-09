using System.Collections.Generic;
using System.IO;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Core;
using TheLastBeat.DebugTools;
using TheLastBeat.Enemies;
using TheLastBeat.Environment;
using TheLastBeat.Level;
using TheLastBeat.Player;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Nivel 1 v2 en blockout jugable, montado desde el boceto docs/arte/nivel1_v2_lofi.png (prompt 01 de la entrega).
    /// Menú The Last Beat / Nivel v2:
    ///   1. Construir escena Nivel1_v2: la primera vez copia Pueblo como plantilla (héroes, cámara, HUD, audio, pausa y
    ///      pantallas de fin) y quita su blockout; después borra y regenera solo la raíz "Nivel1_v2".
    ///   2. Hornear NavMesh: NavMeshSurface sobre la capa Ground.
    ///   3. Validar nivel: informe de comprobaciones en la consola.
    /// Convención: 1 unidad = 1 m, X y Z del boceto = X y Z de Unity (el norte es +Z), el suelo está en y = 0.
    /// Todas las posiciones están en las tablas de arriba, para retocar el nivel cambiando números.
    /// El terreno de pasto está en la capa Default (se camina, pero no entra al NavMesh): solo las calles y plazas
    /// son transitables para los enemigos, así que las barricadas sí cierran las arenas.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        private const string Tag = "Nivel1V2";
        public const string ScenePath = "Assets/_Project/Scenes/Nivel1_v2.unity";
        private const string RootName = "Nivel1_v2";
        private const string MatFolder = "Assets/_Project/Art/Environment/Pueblo/Materials";
        private const string KitMatFolder = MatFolder + "/Kit";
        private const string WavesFolder = "Assets/_Project/ScriptableObjects/Waves/Nivel1_v2";
        private const string EnemyFolder = "Assets/_Project/Prefabs/Enemies";
        private const string NavMeshPath = "Assets/_Project/Scenes/Nivel1_v2/NavMesh-Nivel1_v2.asset";

        // ---------------------------------------------------------------- Tablas del boceto

        // Terreno base (pasto), dos mitades porque el río (z 20 a 24) las separa. Capa Default: no entra al NavMesh.
        private static readonly (string name, float x0, float x1, float z0, float z1)[] TerrainParts =
        {
            ("Pasto_Sur", -34f, 34f, -80f, 20f),
            ("Pasto_Norte", -34f, 34f, 24f, 78f),
        };

        // Suelos transitables: nombre, x0, x1, z0, z1, material, altura de la cara superior (1 a 2 cm sobre el terreno).
        private static readonly (string name, float x0, float x1, float z0, float z1, string mat, float top)[] Floors =
        {
            ("A_Puerta", -3f, 3f, -47f, -44f, "Mat_Tierra", 0.01f),                     // entre el camino y el mercado, bajo la puerta
            ("B_Mercado", -14f, 14f, -44f, -22f, "Mat_Empedrado", 0.02f),               // zona B
            ("B_Callejon_O", -28f, -14f, -35f, -31f, "Mat_Tierra", 0.01f),              // callejón oeste del mercado
            ("B_Callejon_E", 14f, 28f, -32f, -28f, "Mat_Tierra", 0.01f),                // callejón este del mercado
            ("C_CalleMayor", -4f, 4f, -22f, -6f, "Mat_Tierra", 0.01f),                  // zona C
            ("C_DesvioRefugio", -18f, -4f, -13f, -9f, "Mat_Tierra", 0.01f),             // desvío al refugio
            ("D_PatioPozo", -12f, 12f, -6f, 16f, "Mat_Empedrado", 0.02f),               // zona D
            ("D_PatioBrutos", 12f, 26f, 2f, 10f, "Mat_Tierra", 0.01f),                  // patio lateral de los brutos
            ("E_PuenteSur", -3f, 3f, 16f, 18.5f, "Mat_Tierra", 0.01f),                  // salida al puente (parte sur del río)
            ("E_PuenteNorte", -3f, 3f, 25.5f, 33f, "Mat_Tierra", 0.01f),                // salida al puente (parte norte) hasta la plaza
            ("F_Callejon_O", -28f, -16f, 42f, 46f, "Mat_Tierra", 0.01f),                // callejones de la plaza
            ("F_Callejon_E", 16f, 28f, 42f, 46f, "Mat_Tierra", 0.01f),
        };

        // Gran plaza (zona F): círculo.
        private static readonly Vector2 PlazaCenter = new Vector2(0f, 46f);
        private const float PlazaRadius = 17f;

        // Camino de la zona A (polilínea de 6 m de ancho).
        private static readonly Vector2[] Camino = { new Vector2(-1f, -80f), new Vector2(-5f, -70f), new Vector2(-2f, -60f), new Vector2(2f, -52f), new Vector2(0f, -46f) };
        private const float CaminoAncho = 6f;

        // Río y puente. Río: X -34 a 34, Z 20 a 24; lámina de agua 0,3 m bajo el suelo.
        private const float RioZ0 = 20f, RioZ1 = 24f;
        private const float PuenteTablero = 0.55f;   // altura del tablero
        private const float PuenteZ0 = 18.5f, PuenteZ1 = 25.5f;

        // Muralla: grosor 1 m, alto 4 m. nombre, centro (x, z), tamaño (x, z).
        private const float MurallaAlto = 4f;
        private static readonly (string name, float cx, float cz, float sx, float sz)[] Murallas =
        {
            ("Muralla_Sur_O", -16.5f, -46f, 27f, 1f),   // tramo oeste de la entrada, de x -30 a -3
            ("Muralla_Sur_E", 16.5f, -46f, 27f, 1f),    // tramo este, de x 3 a 30
            ("Muralla_Oeste", -30f, 14f, 1f, 120f),     // lateral, de z -46 a 74
            ("Muralla_Este", 30f, 14f, 1f, 120f),
            ("Muralla_Norte", 0f, 74f, 60f, 1f),
        };
        private static readonly Vector2[] Torres = { new Vector2(-4.5f, -46f), new Vector2(4.5f, -46f) }; // 3 x 3 x 6 m a cada lado de la puerta

        // Casas. Planta del kit (W x D) y alturas. modelo, danada, muro, tejado, alero.
        private static readonly Dictionary<string, (string modelo, bool danada, float w, float d, float muro, float tejado, string mat)> Modelos =
            new Dictionary<string, (string, bool, float, float, float, float, string)>
            {
                ["P"] = ("casa_pequena", false, 8f, 6f, 3.0f, 2.2f, "Mat_Yeso"),
                ["M"] = ("casa_mediana", false, 8f, 8f, 3.2f, 2.8f, "Mat_Yeso"),
                ["L"] = ("casa_larga", false, 10f, 8f, 3.5f, 2.8f, "Mat_Yeso"),
                ["D"] = ("casa_danada", true, 8f, 8f, 3.2f, 2.8f, "Mat_Yeso"),
                ["DP"] = ("casa_pequena", true, 8f, 6f, 3.0f, 2.2f, "Mat_Yeso"),
                ["G"] = ("granero", false, 14f, 10f, 4.5f, 3.5f, "Mat_Madera"),
                ["A"] = ("ayuntamiento", false, 20f, 10f, 7.0f, 3.0f, "Mat_MuroPiedra"),
            };
        private const float Alero = 0.5f;

        // letra, centro (x, z), giro Y. La planta en el mundo es W x D (giro 0 o 180) o D x W (giro ±90).
        private static readonly (string letter, float x, float z, float rotY)[] Casas =
        {
            ("M", -19f, -39f, 0f), ("P", -19f, -26f, 0f),            // alrededor del mercado
            ("L", 19f, -38f, -90f), ("P", 19f, -25f, 180f),
            ("D", -8f, -17.5f, 0f), ("D", 8f, -18f, 180f),           // barrio en ruinas (zona C)
            ("D", 8.01f, -9.8f, 180f), ("L", -17f, 2f, 90f),         // 1 cm al este: su alero se cruza con el de la casa de abajo y los cantos coincidían (parpadeo)
            ("DP", 17f, -2f, 180f), ("P", 17f, 13f, 180f),           // patio del pozo
            ("M", -21f, 34f, 0f), ("L", -23f, 54f, 90f),             // plaza
            ("M", 21f, 34f, 180f), ("L", 23f, 54f, -90f),
            ("G", -23f, -11f, 90f),                                  // refugio (granero), puerta hacia el desvío (+X)
            ("A", 0f, 68f, 180f),                                    // ayuntamiento, fachada hacia la plaza (-Z)
        };

        // Props: fuente, pozo, tarima.
        private static readonly Vector2 FuentePos = new Vector2(0f, 36f);
        private static readonly Vector2 PozoPos = new Vector2(0f, 5f);
        private static readonly Vector2 TarimaPos = new Vector2(0f, 56.5f);  // 12 x 6 x 0,6 m, giro Y = 180
        private const float TarimaAlto = 0.6f;

        // Puestos del mercado (zona B, sin tapar los callejones): x, z, giro, volcado.
        private static readonly (float x, float z, float rot, bool volcado)[] Puestos =
        {
            (-10f, -40f, 0f, false), (10f, -40f, 0f, false), (-10f, -26f, 180f, false),
            (10f, -26f, 15f, true), (-9f, -33f, 70f, true),
        };

        // Escombros (zonas C y D, fuera del recorrido): x, z, giro.
        private static readonly (float x, float z, float rot)[] Escombros =
        {
            (-2.8f, -18f, 5f), (2.8f, -14f, -4f), (-2.8f, -10f, 8f), (2.8f, -20.5f, 0f),   // calle mayor
            (-9f, -3.5f, 10f), (9.5f, -3.5f, -8f), (-9.5f, 13.5f, 6f), (7f, 14.8f, 0f),   // patio del pozo
        };

        // Antorchas (point light baked, 2,4 m): junto a la puerta y a los lados de la tarima.
        private static readonly Vector2[] Antorchas =
        {
            new Vector2(-2.6f, -44.3f), new Vector2(2.6f, -44.3f),
            new Vector2(-7f, 57f), new Vector2(7f, 57f), new Vector2(-6.5f, 52.5f), new Vector2(6.5f, 52.5f),
        };

        // Árboles fuera de la muralla, junto al camino A (sin collider).
        private static readonly Vector2[] Arboles =
        {
            new Vector2(-9f, -75f), new Vector2(7f, -73f), new Vector2(-10f, -63f), new Vector2(8f, -58f),
            new Vector2(-8f, -52f), new Vector2(7f, -49.5f),
        };

        // Barricadas: nombre, desde (x, z), hasta (x, z), empieza cerrada. Miden 2 m de alto y 0,6 de fondo, +0,5 m por lado.
        private static readonly (string name, Vector2 from, Vector2 to, bool startClosed)[] Barricadas =
        {
            ("Barricada_Mercado_N", new Vector2(-4f, -22f), new Vector2(4f, -22f), false),
            ("Barricada_Patio_N", new Vector2(-3f, 16f), new Vector2(3f, 16f), false),
            ("Barricada_Brutos", new Vector2(12f, 2f), new Vector2(12f, 10f), true),
            ("Barricada_Puente", new Vector2(-3f, 29f), new Vector2(3f, 29f), false),
        };

        // Triggers: nombre, centro (x, z), tamaño (x, z), alto 4 m.
        private static readonly (string name, float x, float z, float sx, float sz)[] Triggers =
        {
            ("T_Mercado", 0f, -42f, 20f, 4f),
            ("T_Refugio", -15f, -11f, 5f, 4f),
            ("T_Patio", 0f, -4f, 8f, 3f),
            ("T_Plaza", 0f, 31f, 6f, 3f),
        };

        // Spawns por spawner: arena, spawner, puntos (nombre, x, z).
        private static readonly (string name, float x, float z)[] SpawnsB = { ("B_Callejon_O", -25f, -33f), ("B_Callejon_E", 25f, -30f), ("B_Calle_N", 0f, -25f) };
        private static readonly (string name, float x, float z)[] SpawnsDSoldados = { ("D_Pozo_N", 0f, 13f), ("D_Pozo_O", -10f, 8f), ("D_Pozo_E", 10f, 13f) };
        private static readonly (string name, float x, float z)[] SpawnsDBrutos = { ("D_Brutos_1", 24f, 6f), ("D_Brutos_2", 21f, 8f) };
        private static readonly (string name, float x, float z)[] SpawnsF1Tanque = { ("F1_Tanque_SO", 3f, 40f), ("F1_Tanque_E", 13f, 41f), ("F1_Tanque_N", 11f, 47f) };
        private static readonly (string name, float x, float z)[] SpawnsF1Callejones = { ("F1_Callejon_O", -26f, 44f), ("F1_Callejon_E", 26f, 44f) };
        private static readonly (string name, float x, float z)[] SpawnsF2Teniente = { ("F2_Ayuntamiento", -6f, 63f) };
        private static readonly (string name, float x, float z)[] SpawnsF2Adds = { ("F2_Callejon_O", -26f, 44f), ("F2_Callejon_E", 26f, 44f) };

        /// <summary>
        /// Arqueros que se suman (mezclados con los soldados) a la 2.ª etapa de cada arena: mercado «¡Vienen más!», brutos del patio,
        /// refuerzos del rescate y la 2.ª horda de los adds del teniente. Máximo 3 flechas a la vez (tarea 58).
        /// </summary>
        public const int ArchersPerWave = 2;

        /// <summary>Brutos que además se suman a los refuerzos del rescate y a la 2.ª horda de los adds del teniente.</summary>
        public const int BrutesPerWave = 1;

        // Puntos clave.
        private static readonly Vector3 InicioCaballero = new Vector3(-1f, 0f, -78f);
        private static readonly Vector3 InicioBardo = new Vector3(1f, 0f, -79f);
        private static readonly Vector3 InicioBruja = new Vector3(3f, 0f, -79f);   // TODO bruja: todavía no existe en el código
        private static readonly Vector3 PuntoTanque = new Vector3(8f, 0f, 43f);
        private static readonly Vector3 PuntoTanqueFinal = new Vector3(8.5f, 0f, 52f);
        private static readonly Vector3 PuntoBardo = new Vector3(0f, 0.6f, 57f);
        private static readonly Vector3 CamaraFinalPos = new Vector3(0f, 7f, 38f);
        private static readonly Vector3 CamaraFinalMira = new Vector3(0f, 1.5f, 55f);
        private static readonly Vector3 PublicoMira = new Vector3(0f, 1.5f, 57f);
        private static readonly Vector2[] EntradasAldeanos = { new Vector2(-22f, 44f), new Vector2(22f, 44f) };

        // Aldeanos escondidos en el granero.
        private static readonly Vector2[] Aldeanos =
        {
            new Vector2(-26f, -15f), new Vector2(-24f, -13f), new Vector2(-21f, -14f), new Vector2(-25f, -9f),
            new Vector2(-22f, -8f), new Vector2(-20f, -11f), new Vector2(-26f, -11f), new Vector2(-20f, -15f),
        };

        // Público frente a la tarima.
        private static readonly Vector2[] Publico =
        {
            new Vector2(-9f, 49f), new Vector2(-6f, 47.5f), new Vector2(-3f, 46.8f), new Vector2(3f, 46.8f),
            new Vector2(6f, 47.5f), new Vector2(9f, 49f), new Vector2(-4.5f, 50.5f), new Vector2(4.5f, 50.5f),
        };

        // ---------------------------------------------------------------- Menús

        [MenuItem("The Last Beat/Nivel v2/1. Construir escena Nivel1_v2")]
        public static void Build()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!OpenOrCreateScene()) return;

            Nivel1Meshes.ClearCache();
            ArtPackSetup.CreateMaterials();
            SetupUtils.EnsureFolder(KitMatFolder);

            PlayerController knight = SetupUtils.FindInScene<PlayerController>();
            BardCompanion bard = SetupUtils.FindInScene<BardCompanion>();
            LevelFlow flow = SetupUtils.FindInScene<LevelFlow>();
            EnemyPool soldierPool = SetupUtils.FindInScene<EnemyPool>();
            if (knight == null || bard == null || flow == null || soldierPool == null)
            {
                Debug.LogError($"[{Tag}] Faltan piezas en la escena base (caballero, bardo, LevelFlow o EnemyPool). Corre antes Pueblo > 1 y Nivel > 2.");
                return;
            }

            GameObject old = SetupUtils.FindRoot(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            Transform gen = new GameObject("Generado").transform;
            gen.SetParent(root.transform, false);

            // Mundo.
            BuildTerrain(gen);
            BuildFloors(gen);
            BuildRiver(gen);
            BuildWalls(gen);
            BuildLimits(gen);   // muros invisibles en los bordes del camino de entrada (Nivel1V2Limites.cs)
            BuildHouses(gen);
            BuildProps(gen);
            BuildAmbiente(gen);

            // Lógica.
            Barricade[] barricades = BuildBarricades(gen);
            Transform points = BuildPoints(gen, out Transform bardPoint, out Transform tankFinal, out Transform[] audience, out Transform[] entrances, out CinemachineCamera finalCamera);
            VillagerPlaceholder[] villagers = BuildVillagers(gen, audience);
            GrommCompanion tank = BuildTank(gen);
            BuildBrasa(gen);
            EnemyPool brutePool = BuildVariantPool(gen, "Bruto", 2);
            EnemyPool lieutenantPool = BuildVariantPool(gen, "Teniente", 1);
            EnemyPool archerPool = BuildVariantPool(gen, "Arquero", 3);
            ArenaEncounter[] arenas = BuildArenas(gen, soldierPool, brutePool, lieutenantPool, archerPool, barricades);

            // Director, saltos de prueba y triggers.
            GameObject directorObject = new GameObject("Director");
            directorObject.transform.SetParent(root.transform, false);
            var director = directorObject.AddComponent<Nivel1Director>();
            SetupUtils.Set(director, "flow", flow);
            SetupUtils.Set(director, "knight", knight);
            SetupUtils.Set(director, "bard", bard);
            SetupUtils.Set(director, "gromm", tank);
            SetupUtils.Set(director, "arenaMercado", arenas[0]);
            SetupUtils.Set(director, "arenaPatio", arenas[1]);
            SetupUtils.Set(director, "arenaRescate", arenas[2]);
            SetupUtils.Set(director, "arenaTeniente", arenas[3]);
            SetupUtils.Set(director, "puntoBardo", bardPoint);
            SetupUtils.Set(director, "puntoTanqueFinal", tankFinal);
            SetupUtils.Set(director, "camaraFinal", finalCamera);
            SetRefs(director, "publico", audience);
            SetRefs(director, "aldeanos", villagers);
            SetRefs(director, "entradasAldeanos", entrances);

            var jump = directorObject.AddComponent<Nivel1DebugJump>();
            SetupUtils.Set(jump, "director", director);
            SetupUtils.Set(jump, "knight", knight);
            SetupUtils.Set(jump, "bard", bard);

            BuildTriggers(gen, director);
            BuildGuion(gen, director); // T_Puerta, T_Puente y el granero (Nivel1V2Guion.cs, tareas 60 y 124)

            // Héroes, flujo y escena base.
            SetupUtils.SetBool(flow, "useEncounters", true);
            SetupUtils.Set(flow, "spawner", null);
            PlaceHeroes(knight, bard);
            var stress = SetupUtils.FindInScene<EnemyStressTest>(); // F5 es el salto al teniente
            if (stress != null) Object.DestroyImmediate(stress);

            GameObject navRoot = new GameObject("Navmesh");
            navRoot.transform.SetParent(root.transform, false);
            ConfigureSurface(navRoot.AddComponent<NavMeshSurface>());

            SetupUtils.EnsureInBuild(ScenePath);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Escena {ScenePath} construida. Siguiente: The Last Beat > Nivel v2 > 2. Hornear NavMesh.");
        }

        [MenuItem("The Last Beat/Nivel v2/2. Hornear NavMesh")]
        public static void Bake()
        {
            if (!SetupUtils.NotPlaying(Tag) || !OpenScene()) return;
            NavMeshSurface surface = SetupUtils.FindInScene<NavMeshSurface>();
            if (surface == null)
            {
                Debug.LogError($"[{Tag}] La escena no tiene NavMeshSurface. Corre antes 1. Construir escena.");
                return;
            }

            ConfigureSurface(surface);
            surface.BuildNavMesh();
            SaveNavMeshAsset(surface);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] NavMesh horneado en {NavMeshPath}. Siguiente: 3. Validar nivel.");
        }

        [MenuItem("The Last Beat/Nivel v2/Generar WaveData")]
        public static void GenerateWaveData()
        {
            EnsureWaveData();
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] WaveData listos en {WavesFolder} (los que ya existían no se tocaron).");
        }

        [MenuItem("The Last Beat/Nivel v2/Todo (1, 2 y 3)")]
        public static void RunAll()
        {
            Build();
            Bake();
            Nivel1V2Validator.Validate();
        }

        [MenuItem("The Last Beat/Nivel v2/3. Validar nivel")]
        public static void ValidateMenu() => Nivel1V2Validator.Validate();

        // ---------------------------------------------------------------- Escena

        private static bool OpenScene()
        {
            if (SceneManager.GetActiveScene().path == ScenePath) return true;
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[{Tag}] No existe {ScenePath}. Corre antes 1. Construir escena.");
                return false;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        private static bool OpenOrCreateScene()
        {
            if (SceneManager.GetActiveScene().path == ScenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

            if (!File.Exists(ScenePath))
            {
                // Pueblo es la plantilla: héroes, cámara, HUD, audio, pausa y pantallas de fin ya están montados ahí.
                if (!AssetDatabase.CopyAsset(SetupUtils.PuebloPath, ScenePath))
                {
                    Debug.LogError($"[{Tag}] No pude copiar {SetupUtils.PuebloPath} a {ScenePath}.");
                    return false;
                }

                AssetDatabase.Refresh();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                foreach (string rootName in new[] { "Blockout", "Navmesh", "Spawns", "Hordas" })
                {
                    GameObject go = SetupUtils.FindRoot(rootName);
                    if (go != null) Object.DestroyImmediate(go);
                }

                GameObject level = SetupUtils.FindRoot(LevelFlowSetup.RootName);
                Transform trigger = level != null ? level.transform.Find("Trigger_Plaza") : null;
                if (trigger != null) Object.DestroyImmediate(trigger.gameObject);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                return true;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        private static void ConfigureSurface(NavMeshSurface surface)
        {
            surface.collectObjects = CollectObjects.All;
            surface.layerMask = 1 << GameLayers.Ground;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.defaultArea = 0;
            surface.ignoreNavMeshAgent = true;
            surface.ignoreNavMeshObstacle = true;
        }

        internal static void SaveNavMeshAsset(NavMeshSurface surface)
        {
            if (surface.navMeshData == null) return;
            SetupUtils.EnsureFolder("Assets/_Project/Scenes/Nivel1_v2");
            if (!AssetDatabase.Contains(surface.navMeshData))
            {
                AssetDatabase.DeleteAsset(NavMeshPath);
                AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            }

            EditorUtility.SetDirty(surface);
            AssetDatabase.SaveAssets();
        }

        private static void PlaceHeroes(PlayerController knight, BardCompanion bard)
        {
            var controller = knight.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            knight.transform.SetPositionAndRotation(InicioCaballero, Quaternion.identity);
            if (controller != null) controller.enabled = true;
            bard.transform.SetPositionAndRotation(InicioBardo, Quaternion.identity);

            // La cámara cenital conserva su desfase respecto al caballero (0, 12, -8).
            foreach (string cameraName in new[] { "CM_Seguimiento", "Main Camera" })
            {
                GameObject cam = GameObject.Find(cameraName);
                if (cam != null) cam.transform.position = InicioCaballero + new Vector3(0f, 12f, -8f);
            }
        }

        // ---------------------------------------------------------------- Geometría

        private static int Ground => GameLayers.Ground;

        private static Material Mat(string name)
        {
            string path = $"{MatFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) Debug.LogWarning($"[{Tag}] Falta el material {path}.");
            return m;
        }

        /// <summary>Material de color liso (y brillo opcional) en Materials/Kit. Si ya existe, se reutiliza.</summary>
        private static Material ColorMat(string name, Color color, bool emissive = false)
        {
            string path = $"{KitMatFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.1f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 2.5f);
            }

            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private enum Col { None, Box, Mesh, ConvexMesh }

        private static GameObject Piece(Transform parent, string name, Mesh mesh, Material mat, Vector3 position, Quaternion rotation,
            int layer, Col collider = Col.Box, bool isStatic = true, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.layer = layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            if (!castShadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (collider == Col.Box)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
            }
            else if (collider != Col.None)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = collider == Col.ConvexMesh;
            }

            go.isStatic = isStatic;
            return go;
        }

        private static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static KitPlaceholder Kit(GameObject go, string modelo, bool danada = false)
        {
            var kit = go.AddComponent<KitPlaceholder>();
            kit.modelo = modelo;
            kit.danada = danada;
            return kit;
        }

        private static void BuildTerrain(Transform gen)
        {
            Transform g = Group(gen, "Terreno");
            Material pasto = Mat("Mat_Pasto");
            foreach (var t in TerrainParts)
            {
                Vector3 size = new Vector3(t.x1 - t.x0, 1f, t.z1 - t.z0);
                Piece(g, t.name, Nivel1Meshes.Box(size), pasto, new Vector3((t.x0 + t.x1) / 2f, -0.5f, (t.z0 + t.z1) / 2f),
                    Quaternion.identity, 0, Col.Box, true, false);
            }
        }

        private static void BuildFloors(Transform gen)
        {
            Transform g = Group(gen, "Suelos");
            foreach (var f in Floors)
            {
                Vector3 size = new Vector3(f.x1 - f.x0, 0.5f, f.z1 - f.z0);
                Piece(g, f.name, Nivel1Meshes.Box(size), Mat(f.mat), new Vector3((f.x0 + f.x1) / 2f, f.top - 0.25f, (f.z0 + f.z1) / 2f),
                    Quaternion.identity, Ground, Col.Box, true, false);
            }

            // Gran plaza: disco de 17 m de radio.
            Mesh plaza = Nivel1Meshes.Cylinder(PlazaRadius, 0.5f, 40);
            Piece(g, "F_GranPlaza", plaza, Mat("Mat_Empedrado"), new Vector3(PlazaCenter.x, 0.02f - 0.5f, PlazaCenter.y), Quaternion.identity,
                Ground, Col.Mesh, true, false);

            // Camino de la zona A: un tramo por segmento, con un disco en cada vértice para tapar las uniones.
            Material tierra = Mat("Mat_Tierra");
            for (int i = 0; i < Camino.Length - 1; i++)
            {
                Vector2 a = Camino[i], b = Camino[i + 1];
                Vector2 mid = (a + b) / 2f;
                float length = Vector2.Distance(a, b);
                float yaw = Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg;
                Piece(g, $"A_Camino_{i + 1}", Nivel1Meshes.Box(new Vector3(CaminoAncho, 0.5f, length)), tierra,
                    new Vector3(mid.x, 0.015f - 0.25f, mid.y), Quaternion.Euler(0f, yaw, 0f), Ground, Col.Box, true, false);
            }

            Mesh joint = Nivel1Meshes.Cylinder(CaminoAncho / 2f, 0.5f, 16);
            for (int i = 1; i < Camino.Length - 1; i++)
                Piece(g, $"A_Camino_Union_{i}", joint, tierra, new Vector3(Camino[i].x, 0.019f - 0.5f, Camino[i].y), Quaternion.identity,
                    Ground, Col.Mesh, true, false);
        }

        private static void BuildRiver(Transform gen)
        {
            Transform g = Group(gen, "Rio");
            float width = 68f, depth = RioZ1 - RioZ0;
            Vector3 center = new Vector3(0f, 0f, (RioZ0 + RioZ1) / 2f);

            // Agua: 0,3 m bajo el suelo. Sin collider y fuera de Ground: no entra al NavMesh.
            Piece(g, "Agua", Nivel1Meshes.Box(new Vector3(width, 0.1f, depth)), Mat("Mat_Agua"), center + new Vector3(0f, -0.3f, 0f),
                Quaternion.identity, 0, Col.None, true, false);
            GameObject water = g.Find("Agua").gameObject;
            water.AddComponent<WaterScroll>();
            // Lecho invisible, por si algo cae al río.
            var bed = Piece(g, "Lecho", Nivel1Meshes.Box(new Vector3(width, 0.5f, depth)), Mat("Mat_Tierra"), center + new Vector3(0f, -0.85f, 0f),
                Quaternion.identity, 0, Col.Box, true, false);
            bed.GetComponent<MeshRenderer>().enabled = false;

            // Colliders invisibles en cada orilla, salvo en el hueco del puente.
            float[] zs = { RioZ0 - 0.25f, RioZ1 + 0.25f };
            float[] segX0 = { -34f, 3f };
            float[] segX1 = { -3f, 34f };
            foreach (float z in zs)
                for (int s = 0; s < 2; s++)
                {
                    var wall = Piece(g, $"Orilla_{(z < 22f ? "S" : "N")}_{(s == 0 ? "O" : "E")}",
                        Nivel1Meshes.Box(new Vector3(segX1[s] - segX0[s], 3f, 0.5f)), Mat("Mat_MuroPiedra"),
                        new Vector3((segX0[s] + segX1[s]) / 2f, 1.5f, z), Quaternion.identity, Ground, Col.Box, true, false);
                    wall.GetComponent<MeshRenderer>().enabled = false;
                }

            // Puente: tablero entre las orillas, rampas suaves en los extremos y barandas de 1 m.
            Transform bridge = Group(g, "Puente");
            Kit(bridge.gameObject, "puente");
            Material wood = Mat("Mat_Madera");
            Piece(bridge, "Tablero", Nivel1Meshes.Box(new Vector3(6f, 0.5f, depth)), wood, new Vector3(0f, PuenteTablero - 0.25f, (RioZ0 + RioZ1) / 2f),
                Quaternion.identity, Ground, Col.Box, true);
            float rampRun = RioZ0 - PuenteZ0;
            float rampLen = Mathf.Sqrt(rampRun * rampRun + PuenteTablero * PuenteTablero);
            float rampAngle = Mathf.Atan2(PuenteTablero, rampRun) * Mathf.Rad2Deg;
            Piece(bridge, "Rampa_S", Nivel1Meshes.Box(new Vector3(6f, 0.3f, rampLen)), wood,
                new Vector3(0f, PuenteTablero / 2f - 0.13f, (PuenteZ0 + RioZ0) / 2f), Quaternion.Euler(-rampAngle, 0f, 0f), Ground, Col.Box, true);
            Piece(bridge, "Rampa_N", Nivel1Meshes.Box(new Vector3(6f, 0.3f, rampLen)), wood,
                new Vector3(0f, PuenteTablero / 2f - 0.13f, (RioZ1 + PuenteZ1) / 2f), Quaternion.Euler(rampAngle, 0f, 0f), Ground, Col.Box, true);
            foreach (float x in new[] { -2.9f, 2.9f })
                Piece(bridge, x < 0f ? "Baranda_O" : "Baranda_E", Nivel1Meshes.Box(new Vector3(0.2f, 1f, depth)), wood,
                    new Vector3(x, PuenteTablero + 0.5f, (RioZ0 + RioZ1) / 2f), Quaternion.identity, Ground, Col.Box, true);
        }

        private static void BuildWalls(Transform gen)
        {
            Transform g = Group(gen, "Muralla");
            Material stone = Mat("Mat_MuroPiedra");
            foreach (var w in Murallas)
            {
                var go = Piece(g, w.name, Nivel1Meshes.Box(new Vector3(w.sx, MurallaAlto, w.sz)), stone,
                    new Vector3(w.cx, MurallaAlto / 2f, w.cz), Quaternion.identity, Ground);
                Kit(go, "muralla_modulo");
            }

            Material red = ColorMat("Mat_Kit_RojoRey", new Color(0.659f, 0.118f, 0.133f));
            for (int i = 0; i < Torres.Length; i++)
            {
                var tower = Piece(g, i == 0 ? "Torre_O" : "Torre_E", Nivel1Meshes.Box(new Vector3(3f, 6f, 3f)), stone,
                    new Vector3(Torres[i].x, 3f, Torres[i].y), Quaternion.identity, Ground);
                Kit(tower, "muralla_torre");

                // Estandarte del rey (provisional: un quad rojo) en la cara sur de la torre.
                var banner = GameObject.CreatePrimitive(PrimitiveType.Quad);
                banner.name = i == 0 ? "Estandarte_O" : "Estandarte_E";
                Object.DestroyImmediate(banner.GetComponent<Collider>());
                banner.transform.SetParent(g, false);
                banner.transform.SetPositionAndRotation(new Vector3(Torres[i].x, 4f, Torres[i].y - 1.55f), Quaternion.LookRotation(Vector3.forward)); // la cara visible del quad mira a -Z
                banner.transform.localScale = new Vector3(1f, 2f, 1f);
                banner.GetComponent<MeshRenderer>().sharedMaterial = red;
                banner.isStatic = true;
                Kit(banner, "estandarte_rey");
            }

            // Puerta de la muralla: solo el hueco de 6 m. Marcador visual para el kit.
            var gate = new GameObject("Muralla_Puerta");
            gate.transform.SetParent(g, false);
            gate.transform.position = new Vector3(0f, 0f, -46f);
            Kit(gate, "muralla_puerta");
        }

        private static void BuildHouses(Transform gen)
        {
            Transform g = Group(gen, "Casas");
            var counters = new Dictionary<string, int>();
            Material roofDamaged = ColorMat("Mat_Blockout_TejaDanada", new Color(0.38f, 0.36f, 0.35f));
            Material roofNormal = Mat("Mat_Tejas");
            Material stone = Mat("Mat_MuroPiedra");

            foreach (var c in Casas)
            {
                var m = Modelos[c.letter];
                counters[c.letter] = counters.TryGetValue(c.letter, out int n) ? n + 1 : 1;

                var house = Piece(g, $"Casa_{c.letter}_{counters[c.letter]}", Nivel1Meshes.Box(new Vector3(m.w, m.muro, m.d), true), Mat(m.mat),
                    new Vector3(c.x, 0f, c.z), Quaternion.Euler(0f, c.rotY, 0f), Ground);
                var box = house.GetComponent<BoxCollider>();
                box.center = new Vector3(0f, m.muro / 2f, 0f);
                box.size = new Vector3(m.w, m.muro, m.d);
                Kit(house, m.modelo, m.danada && c.letter == "DP");

                // Tejado a dos aguas con alero. La casa dañada es un poco más baja y de tinte gris.
                float roofHeight = m.danada ? m.tejado * 0.85f : m.tejado;
                var roof = Piece(house.transform, "Tejado", Nivel1Meshes.Gable(m.w + 2f * Alero, m.d + 2f * Alero, roofHeight),
                    m.danada ? roofDamaged : roofNormal, Vector3.zero, Quaternion.identity, Ground, Col.None);
                roof.transform.localPosition = new Vector3(0f, m.muro, 0f);
                roof.transform.localRotation = Quaternion.identity;

                if (c.letter == "A")
                {
                    // Campanario sobre el tejado.
                    float tower = m.tejado + 3.5f;
                    var bell = Piece(house.transform, "Campanario", Nivel1Meshes.Box(new Vector3(3f, tower, 3f), true), stone,
                        Vector3.zero, Quaternion.identity, Ground, Col.None);
                    bell.transform.localPosition = new Vector3(0f, m.muro, 0f);
                    bell.transform.localRotation = Quaternion.identity;
                }
            }
        }

        private static void BuildProps(Transform gen)
        {
            Transform g = Group(gen, "Props");
            Material stone = Mat("Mat_MuroPiedra"), wood = Mat("Mat_Madera"), tejas = Mat("Mat_Tejas");

            // Fuente: base de 6 m de diámetro y 0,8 m, con columna de 2,4 m. Obstáculo con carve.
            var fountain = Piece(g, "Fuente", Nivel1Meshes.Cylinder(3f, 0.8f, 20), stone, new Vector3(FuentePos.x, 0f, FuentePos.y), Quaternion.identity,
                Ground, Col.ConvexMesh);
            Kit(fountain, "fuente");
            Piece(fountain.transform, "Columna", Nivel1Meshes.Cylinder(0.5f, 2.4f, 12), stone, fountain.transform.position + Vector3.up * 0.8f,
                Quaternion.identity, Ground, Col.None);
            AddCarve(fountain, 3f);

            // Pozo: Ø 2 m, 0,9 m de alto, con techito a 2,6 m.
            var well = Piece(g, "Pozo", Nivel1Meshes.Cylinder(1f, 0.9f, 14), stone, new Vector3(PozoPos.x, 0f, PozoPos.y), Quaternion.identity,
                Ground, Col.ConvexMesh);
            Kit(well, "pozo");
            foreach (float x in new[] { -0.9f, 0.9f })
                Piece(well.transform, x < 0f ? "Poste_O" : "Poste_E", Nivel1Meshes.Box(new Vector3(0.15f, 1.7f, 0.15f), true), wood,
                    well.transform.position + new Vector3(x, 0.9f, 0f), Quaternion.identity, Ground, Col.None);
            Piece(well.transform, "Techito", Nivel1Meshes.Gable(2.4f, 2.4f, 0.7f), tejas, well.transform.position + Vector3.up * 2.6f,
                Quaternion.identity, Ground, Col.None);
            AddCarve(well, 1.1f);

            BuildStage(g, wood);
            BuildStalls(g, wood);
            BuildRubble(g, wood);
            BuildTorches(g);
            BuildTrees(g);
        }

        private static void AddCarve(GameObject go, float radius)
        {
            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = radius;
            obstacle.height = 2f;
            obstacle.center = new Vector3(0f, 1f, 0f);
            obstacle.carving = true;
        }

        private static void BuildStage(Transform g, Material wood)
        {
            // Tarima de la bardo: 12 x 6 x 0,6 m, giro Y = 180, con dos escalones de 4 x 1,2 m frente a ella (lado -Z).
            Transform stage = Group(g, "Tarima");
            stage.position = new Vector3(TarimaPos.x, 0f, TarimaPos.y);
            stage.rotation = Quaternion.Euler(0f, 180f, 0f);
            Kit(stage.gameObject, "tarima");

            Piece(stage, "Plataforma", Nivel1Meshes.Box(new Vector3(12f, TarimaAlto, 6f)), wood,
                stage.position + new Vector3(0f, TarimaAlto / 2f, 0f), stage.rotation, Ground);
            // Los escalones son de 0,2 y 0,4 m: el caballero sube sin saltar (step offset 0,3 m).
            Piece(stage, "Escalon_1", Nivel1Meshes.Box(new Vector3(4f, 0.2f, 0.6f)), wood, new Vector3(0f, 0.1f, 52.6f), stage.rotation, Ground);
            Piece(stage, "Escalon_2", Nivel1Meshes.Box(new Vector3(4f, 0.4f, 0.6f)), wood, new Vector3(0f, 0.2f, 53.2f), stage.rotation, Ground);

            // Marco trasero de 4,4 m con banderines de los cuatro héroes.
            Piece(stage, "Marco_O", Nivel1Meshes.Box(new Vector3(0.3f, 4.4f, 0.3f), true), wood, new Vector3(-2.2f, TarimaAlto, 59f), Quaternion.identity, Ground, Col.None);
            Piece(stage, "Marco_E", Nivel1Meshes.Box(new Vector3(0.3f, 4.4f, 0.3f), true), wood, new Vector3(2.2f, TarimaAlto, 59f), Quaternion.identity, Ground, Col.None);
            Piece(stage, "Marco_Viga", Nivel1Meshes.Box(new Vector3(4.7f, 0.3f, 0.3f)), wood, new Vector3(0f, TarimaAlto + 4.4f, 59f), Quaternion.identity, Ground, Col.None);
            Color[] heroColors =
            {
                new Color(0.231f, 0.510f, 0.965f), new Color(0.698f, 0.400f, 0.902f),
                new Color(0.753f, 0.224f, 0.169f), new Color(0.965f, 0.776f, 0.310f),
            };
            string[] names = { "Azul", "Morado", "Rojo", "Oro" };
            for (int i = 0; i < 4; i++)
            {
                var flag = GameObject.CreatePrimitive(PrimitiveType.Quad);
                flag.name = "Banderin_" + names[i];
                Object.DestroyImmediate(flag.GetComponent<Collider>());
                flag.transform.SetParent(stage, false);
                flag.transform.position = new Vector3(-1.65f + i * 1.1f, TarimaAlto + 3.9f, 58.8f);
                flag.transform.rotation = Quaternion.LookRotation(Vector3.forward); // la cara visible del quad mira a -Z, hacia el público
                flag.transform.localScale = new Vector3(0.7f, 1f, 1f);
                flag.GetComponent<MeshRenderer>().sharedMaterial = ColorMat("Mat_Kit_Heroe" + names[i], heroColors[i]);
            }
        }

        private static void BuildStalls(Transform g, Material wood)
        {
            Transform stalls = Group(g, "Puestos");
            Material awning = ColorMat("Mat_Kit_Toldo", new Color(0.78f, 0.55f, 0.32f));
            int n = 0;
            foreach (var s in Puestos)
            {
                n++;
                Vector3 pos = new Vector3(s.x, 0f, s.z);
                if (!s.volcado)
                {
                    var stall = Piece(stalls, $"Puesto_{n}", Nivel1Meshes.Box(new Vector3(3f, 0.9f, 1.4f), true), wood, pos, Quaternion.Euler(0f, s.rot, 0f), Ground);
                    Kit(stall, "puesto_mercado");
                    foreach (float x in new[] { -1.4f, 1.4f })
                        Piece(stall.transform, "Poste", Nivel1Meshes.Box(new Vector3(0.1f, 2.4f, 0.1f), true), wood, Vector3.zero, Quaternion.identity, Ground, Col.None)
                            .transform.localPosition = new Vector3(x, 0f, -0.5f);
                    var top = Piece(stall.transform, "Toldo", Nivel1Meshes.Box(new Vector3(3.2f, 0.12f, 1.8f)), awning, Vector3.zero, Quaternion.identity, Ground, Col.None);
                    top.transform.localPosition = new Vector3(0f, 2.4f, 0f);
                }
                else
                {
                    // Volcado: la mesa de lado, de cobertura.
                    var stall = Piece(stalls, $"Puesto_Volcado_{n}", Nivel1Meshes.Box(new Vector3(3f, 0.9f, 1.4f)), wood, pos + Vector3.up * 0.7f,
                        Quaternion.Euler(0f, s.rot, 80f), Ground);
                    Kit(stall, "puesto_volcado");
                }
            }
        }

        private static void BuildRubble(Transform g, Material wood)
        {
            Transform rubble = Group(g, "Escombros");
            Material mat = Mat("Mat_MuroPiedra");
            int n = 0;
            foreach (var e in Escombros)
            {
                n++;
                // 4,5 x 2,4 m y 0,8 m de alto: no se sube encima (el agente sube hasta 0,75 m) y bloquea con carve.
                var go = Piece(rubble, $"Escombros_{n}", Nivel1Meshes.Box(new Vector3(2.4f, 0.8f, 4.5f), true), mat, new Vector3(e.x, 0f, e.z),
                    Quaternion.Euler(0f, e.rot, 0f), Ground);
                Kit(go, "escombros");
                var obstacle = go.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = new Vector3(2.4f, 1f, 4.5f);
                obstacle.center = new Vector3(0f, 0.5f, 0f);
                obstacle.carving = true;
            }
        }

        private static void BuildTorches(Transform g)
        {
            Transform torches = Group(g, "Antorchas");
            Material wood = Mat("Mat_Madera");
            Material flame = ColorMat("Mat_Kit_Llama", new Color(1f, 0.55f, 0.15f), true);
            Mesh sphere = null;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);

            int n = 0;
            foreach (Vector2 p in Antorchas)
            {
                n++;
                var torch = Piece(torches, $"Antorcha_{n}", Nivel1Meshes.Box(new Vector3(0.15f, 2.4f, 0.15f), true), wood, new Vector3(p.x, 0f, p.y),
                    Quaternion.identity, Ground, Col.None);
                Kit(torch, "antorcha");
                var fire = Piece(torch.transform, "Llama", sphere, flame, new Vector3(p.x, 2.55f, p.y), Quaternion.identity, 0, Col.None, true, false);
                fire.transform.localScale = new Vector3(0.35f, 0.5f, 0.35f);

                var lightObject = new GameObject("Luz");
                lightObject.transform.SetParent(torch.transform, false);
                lightObject.transform.position = new Vector3(p.x, 2.7f, p.y);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.65f, 0.3f);
                light.range = 6f;
                light.intensity = 2f;
                // En tiempo real (con parpadeo): el nivel no tiene lightmaps horneados, así que una luz baked no aportaría nada.
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.shadows = LightShadows.None;
                var flicker = torch.AddComponent<TorchFlicker>();
                SetupUtils.Set(flicker, "torchLight", light);
                SetupUtils.Set(flicker, "flame", fire.transform);
            }
        }

        private static void BuildTrees(Transform g)
        {
            Transform trees = Group(g, "Arboles");
            Material trunk = ColorMat("Mat_Kit_Tronco", new Color(0.36f, 0.24f, 0.13f));
            Material leaves = ColorMat("Mat_Kit_Follaje", new Color(0.24f, 0.45f, 0.20f));
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);

            int n = 0;
            foreach (Vector2 p in Arboles)
            {
                n++;
                float size = 3f + (n % 3) * 0.5f;   // copas de 3 a 4 m
                var tree = Piece(trees, $"Arbol_{n}", Nivel1Meshes.Cylinder(0.3f, 3f, 8), trunk, new Vector3(p.x, 0f, p.y), Quaternion.identity,
                    0, Col.None);
                Kit(tree, "arbol");
                var crown = Piece(tree.transform, "Copa", sphere, leaves, new Vector3(p.x, 3.4f, p.y), Quaternion.identity, 0, Col.None);
                crown.transform.localScale = Vector3.one * size;
            }
        }

        // ---------------------------------------------------------------- Lógica del nivel

        private static Barricade[] BuildBarricades(Transform gen)
        {
            Transform g = Group(gen, "Barricadas");
            Material wood = Mat("Mat_Madera");
            var result = new Barricade[Barricadas.Length];
            for (int i = 0; i < Barricadas.Length; i++)
            {
                var b = Barricadas[i];
                Vector2 mid = (b.from + b.to) / 2f;
                Vector2 dir = b.to - b.from;
                bool alongX = Mathf.Abs(dir.x) >= Mathf.Abs(dir.y);
                float length = dir.magnitude + 1f; // sobra 0,5 m por cada lado para que no quede ningún hueco
                Vector3 size = alongX ? new Vector3(length, 2f, 0.6f) : new Vector3(0.6f, 2f, length);

                // Capa Default: no entra al horneado del NavMesh (se cierra con NavMeshObstacle y carve).
                var go = Piece(g, b.name, Nivel1Meshes.Box(size), wood, new Vector3(mid.x, 1f, mid.y), Quaternion.identity, 0, Col.Box, false);
                Kit(go, "barricada");
                var obstacle = go.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = size;
                obstacle.center = Vector3.zero;
                obstacle.carving = true;
                // En el editor un obstáculo con carve ya recorta el NavMesh: se guarda apagado y Barricade lo enciende al cerrarse.
                obstacle.enabled = false;
                var barricade = go.AddComponent<Barricade>();
                SetupUtils.SetBool(barricade, "startClosed", b.startClosed);
                result[i] = barricade;
            }

            return result;
        }

        private static Transform BuildPoints(Transform gen, out Transform bardPoint, out Transform tankFinal, out Transform[] audience,
            out Transform[] entrances, out CinemachineCamera finalCamera)
        {
            Transform g = Group(gen, "Puntos");
            Transform Point(string name, Vector3 pos, Quaternion rot)
            {
                var t = new GameObject(name).transform;
                t.SetParent(g, false);
                t.SetPositionAndRotation(pos, rot);
                return t;
            }

            Point("Inicio_Caballero", InicioCaballero, Quaternion.identity);
            Point("Inicio_Bardo", InicioBardo, Quaternion.identity);
            Point("Inicio_Bruja", InicioBruja, Quaternion.identity); // TODO bruja
            Point("PuntoTanque", PuntoTanque, Quaternion.LookRotation(new Vector3(0f, 0f, 68f) - PuntoTanque));
            tankFinal = Point("PuntoTanqueFinal", PuntoTanqueFinal, Quaternion.LookRotation(Vector3.back));
            bardPoint = Point("PuntoBardo", PuntoBardo, Quaternion.LookRotation(Vector3.back));

            audience = new Transform[Publico.Length];
            for (int i = 0; i < Publico.Length; i++)
            {
                Vector3 p = new Vector3(Publico[i].x, 0f, Publico[i].y);
                audience[i] = Point($"Publico_{i + 1}", p, Quaternion.LookRotation(PublicoMira - p));
            }

            entrances = new Transform[EntradasAldeanos.Length];
            for (int i = 0; i < EntradasAldeanos.Length; i++)
                entrances[i] = Point(i == 0 ? "EntradaAldeanos_O" : "EntradaAldeanos_E", new Vector3(EntradasAldeanos[i].x, 0f, EntradasAldeanos[i].y), Quaternion.identity);

            // Cámara del final: apagada hasta el paso 7.
            var camObject = new GameObject("CamaraFinal");
            camObject.transform.SetParent(g, false);
            camObject.transform.SetPositionAndRotation(CamaraFinalPos, Quaternion.LookRotation(CamaraFinalMira - CamaraFinalPos));
            finalCamera = camObject.AddComponent<CinemachineCamera>();
            finalCamera.Lens.FieldOfView = 45f;
            camObject.SetActive(false);
            return g;
        }

        /// <summary>
        /// Carpeta donde la línea C deja los prefabs de modelo (Aldeano.prefab, Gromm.prefab). Si existen, el builder los
        /// usa en lugar de la cápsula provisional: así cambiar el modelo no pide tocar código ni la escena a mano.
        /// </summary>
        public const string ModelosFolder = "Assets/_Project/Prefabs/Modelos";

        /// <summary>Instancia ModelosFolder/nombre.prefab como hijo "Modelo" de parent. Null si todavía no existe.</summary>
        private static GameObject TryModelo(string name, Transform parent, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelosFolder}/{name}.prefab");
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = "Modelo";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (Collider c in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); // el collider es del padre
            return instance;
        }

        private static VillagerPlaceholder[] BuildVillagers(Transform gen, Transform[] audience)
        {
            Transform g = Group(gen, "Aldeanos");
            Material skin = ColorMat("Mat_Kit_PielAldeano", new Color(0.56f, 0.48f, 0.62f));
            Material horn = ColorMat("Mat_Kit_Cuerno", new Color(0.85f, 0.8f, 0.7f));
            var list = new VillagerPlaceholder[Aldeanos.Length];
            for (int i = 0; i < Aldeanos.Length; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = $"Aldeano_{i + 1}";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(g, false);
                body.transform.position = new Vector3(Aldeanos[i].x, 0f, Aldeanos[i].y);
                body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
                // La cápsula de Unity tiene el pivote en el centro: se baja el mesh con un hijo.
                var mesh = body.GetComponent<MeshFilter>().sharedMesh;
                var renderer = body.GetComponent<MeshRenderer>();
                Object.DestroyImmediate(body.GetComponent<MeshFilter>());
                Object.DestroyImmediate(renderer);
                var visual = new GameObject("Modelo");
                visual.transform.SetParent(body.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = skin;

                foreach (float side in new[] { -1f, 1f })
                {
                    var h = new GameObject(side < 0f ? "Cuerno_I" : "Cuerno_D");
                    h.transform.SetParent(body.transform, false);
                    h.transform.localPosition = new Vector3(side * 0.18f, 1.75f, 0.05f);
                    h.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 20f);
                    h.AddComponent<MeshFilter>().sharedMesh = Nivel1Meshes.Cone(0.08f, 0.3f, 8);
                    h.AddComponent<MeshRenderer>().sharedMaterial = horn;
                }

                // Con el modelo definitivo (Prefabs/Modelos/Aldeano.prefab) se quita la cápsula con cuernos.
                if (TryModelo("Aldeano", body.transform, body.layer) != null)
                {
                    Object.DestroyImmediate(visual);
                    foreach (string hornName in new[] { "Cuerno_I", "Cuerno_D" })
                        Object.DestroyImmediate(body.transform.Find(hornName).gameObject);
                    body.transform.localScale = Vector3.one;
                }

                var agent = body.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f;
                agent.height = 1.8f;
                agent.enabled = false; // el refugio no tiene NavMesh: VillagerPlaceholder lo enciende al recibir una orden
                var villager = body.AddComponent<VillagerPlaceholder>();
                SetupUtils.SetBool(villager, "cowerOnStart", true);
                list[i] = villager;
            }

            return list;
        }

        private const string GrommPrefabPath = "Assets/_Project/Prefabs/Heroes/Gromm.prefab";
        private const string BrasaPrefabPath = "Assets/_Project/Prefabs/Heroes/Brasa.prefab";
        private static readonly Vector3 InicioBrasa = new Vector3(2.5f, 0f, -80f);

        /// <summary>
        /// El demonio tanque del rescate: el prefab de Gromm (Prefabs/Heroes/Gromm.prefab) en su punto, mirando al pueblo. El director lo deja
        /// defendiendo su sitio hasta el rescate. La línea C cambia el modelo editando el hijo "Modelo" del prefab.
        /// </summary>
        internal static GrommCompanion BuildTank(Transform gen)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrommPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[{Tag}] No existe {GrommPrefabPath}. Corre antes The Last Beat > Fase 2 > 4. Crear prefab de Gromm provisional.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gen);
            instance.name = "DemonioTanque";
            instance.transform.SetPositionAndRotation(PuntoTanque, Quaternion.LookRotation(new Vector3(0f, 0f, 68f) - PuntoTanque));
            return instance.GetComponent<GrommCompanion>();
        }

        /// <summary>Brasa, la bruja de fuego: acompaña al grupo desde el inicio del nivel, junto a la bardo.</summary>
        internal static GameObject BuildBrasa(Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrasaPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[{Tag}] No existe {BrasaPrefabPath}. Corre antes The Last Beat > Fase 2 > 5. Crear prefab de Brasa provisional.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = "Brasa";
            instance.transform.SetPositionAndRotation(InicioBrasa, Quaternion.identity);
            return instance;
        }

        /// <summary>Pool de una variante del soldado (Bruto o Teniente) con su prefab variant, creado si no existe.</summary>
        private static EnemyPool BuildVariantPool(Transform gen, string variant, int prewarm)
        {
            string path = $"{EnemyFolder}/{variant}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? CreateVariant(variant, path);
            Transform g = gen.Find("Pools") ?? Group(gen, "Pools");
            var go = new GameObject("Pool_" + variant);
            go.transform.SetParent(g, false);
            var pool = go.AddComponent<EnemyPool>();
            SetupUtils.Set(pool, "prefab", prefab != null ? prefab.GetComponent<EnemySoldier>() : null);
            SetupUtils.SetInt(pool, "prewarm", prewarm);
            SetupUtils.SetInt(pool, "maxSize", prewarm + 2);
            return pool;
        }

        private static GameObject CreateVariant(string variant, string path)
        {
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Soldado.prefab");
            if (soldier == null)
            {
                Debug.LogError($"[{Tag}] No existe {EnemyFolder}/Soldado.prefab.");
                return null;
            }

            bool brute = variant == "Bruto";
            float scale = brute ? 1.5f : 1.3f;
            float hp = brute ? 3f : 6f;
            float dmg = brute ? 2f : 1.5f;
            Color tint = brute ? new Color(0.55f, 0.12f, 0.12f) : new Color(0.95f, 0.78f, 0.25f);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(soldier, SceneManager.GetActiveScene());
            instance.name = variant;
            instance.transform.localScale = Vector3.one * scale;

            var health = instance.GetComponent<Health>();
            SetupUtils.SetFloat(health, "maxHealth", health.MaxHealth * hp);
            var enemy = instance.GetComponent<EnemySoldier>();
            var serialized = new SerializedObject(enemy);
            SerializedProperty damage = serialized.FindProperty("damage");
            if (damage != null) damage.floatValue *= dmg;
            serialized.ApplyModifiedProperties();
            var agent = instance.GetComponent<NavMeshAgent>();
            if (brute && agent != null) agent.speed *= 0.7f;   // el teniente conserva la velocidad del soldado

            SetupUtils.EnsureFolder(EnemyFolder + "/Materials");
            int n = 0;
            foreach (MeshRenderer r in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name == "AvisoAtaque") continue; // el aviso rojo del golpe no se tiñe
                Material source = r.sharedMaterial;
                if (source == null) continue;
                var copy = new Material(source);
                string colorProp = copy.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                copy.SetColor(colorProp, copy.GetColor(colorProp) * tint);
                string matPath = $"{EnemyFolder}/Materials/Mat_{variant}_{++n}.mat";
                AssetDatabase.DeleteAsset(matPath);
                AssetDatabase.CreateAsset(copy, matPath);
                r.sharedMaterial = copy;
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return saved;
        }

        private static ArenaEncounter[] BuildArenas(Transform gen, EnemyPool soldiers, EnemyPool brutes, EnemyPool lieutenants, EnemyPool archers, Barricade[] barricades)
        {
            WaveData[] waves = EnsureWaveData();
            Barricade mercadoN = barricades[0], patioN = barricades[1], brutos = barricades[2], puente = barricades[3];
            Transform g = Group(gen, "Arenas");

            // B · Mercado.
            ArenaEncounter b = Arena(g, "Arena_B", false, new[] { mercadoN }, new[] { mercadoN }, null,
                new[] { Spawner(g, "B_Soldados", waves[0], soldiers, SpawnsB, new Vector2(0f, -33f), 8f, archers) });

            // D · Patio del pozo: soldados y, con la puerta interna abierta, los brutos.
            ArenaEncounter d = Arena(g, "Arena_D", false, new[] { patioN }, new[] { patioN }, new Barricade[] { null, brutos },
                new[]
                {
                    Spawner(g, "D_Soldados", waves[1], soldiers, SpawnsDSoldados, new Vector2(0f, 5f), 8f, archers),
                    Spawner(g, "D_Brutos", waves[2], brutes, SpawnsDBrutos, new Vector2(19f, 6f), 8f),
                });

            // F1 · Rescate del tanque. El primer spawner usa minDistanceFromHeroes = 0: con el tanque como aliado, si no,
            // el spawner descartaría los puntos que están junto a él.
            ArenaEncounter f1 = Arena(g, "Arena_F1", false, new[] { puente }, null, null,
                new[]
                {
                    Spawner(g, "F1_Tanque", waves[3], soldiers, SpawnsF1Tanque, PlazaCenter, 0f),
                    Spawner(g, "F1_Callejones", waves[4], soldiers, SpawnsF1Callejones, PlazaCenter, 8f, archers, brutes),
                });

            // F2 · Teniente corrupto y sus adds, en paralelo.
            ArenaEncounter f2 = Arena(g, "Arena_F2", true, null, null, null,
                new[]
                {
                    Spawner(g, "F2_Teniente", waves[5], lieutenants, SpawnsF2Teniente, PlazaCenter, 0f),
                    Spawner(g, "F2_Adds", waves[6], soldiers, SpawnsF2Adds, PlazaCenter, 8f, archers, brutes),
                });

            return new[] { b, d, f1, f2 };
        }

        private static ArenaEncounter Arena(Transform parent, string name, bool parallel, Barricade[] close, Barricade[] open, Barricade[] inner, WaveSpawner[] spawners)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // Los spawners son hijos de la arena para que el árbol quede ordenado.
            foreach (WaveSpawner s in spawners) s.transform.SetParent(go.transform, true);
            var arena = go.AddComponent<ArenaEncounter>();
            SetRefs(arena, "spawners", spawners);
            SetupUtils.SetBool(arena, "parallel", parallel);
            SetRefs(arena, "closeOnStart", close ?? new Barricade[0]);
            SetRefs(arena, "openOnClear", open ?? new Barricade[0]);
            SetRefs(arena, "innerGates", inner ?? new Barricade[0]);
            return arena;
        }

        private static WaveSpawner Spawner(Transform parent, string name, WaveData data, EnemyPool pool, (string name, float x, float z)[] points,
            Vector2 lookAt, float minDistanceFromHeroes, EnemyPool extraPool = null, EnemyPool heavyPool = null)
        {
            var go = new GameObject("Spawner_" + name);
            go.transform.SetParent(parent, false);
            Transform spawns = Group(go.transform, "Spawns_" + name);
            foreach (var p in points)
            {
                var t = new GameObject(p.name).transform;
                t.SetParent(spawns, false);
                Vector3 pos = new Vector3(p.x, 0f, p.z);
                Vector3 toCenter = new Vector3(lookAt.x, 0f, lookAt.y) - pos;
                t.SetPositionAndRotation(pos, toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : Quaternion.identity);
            }

            var spawner = go.AddComponent<WaveSpawner>();
            SetupUtils.Set(spawner, "data", data);
            SetupUtils.Set(spawner, "pool", pool);
            if (extraPool != null) SetupUtils.Set(spawner, "extraPool", extraPool);   // arqueros mezclados en las hordas con extraCount
            if (heavyPool != null) SetupUtils.Set(spawner, "heavyPool", heavyPool);   // brutos mezclados en las hordas con heavyCount
            SetupUtils.Set(spawner, "spawnPointsRoot", spawns);
            SetupUtils.SetBool(spawner, "autoStart", false);
            SetupUtils.SetFloat(spawner, "startDelay", 0.5f);
            SetupUtils.SetFloat(spawner, "minDistanceFromHeroes", minDistanceFromHeroes);
            return spawner;
        }

        private static void BuildTriggers(Transform gen, Nivel1Director director)
        {
            Transform g = Group(gen, "Triggers");
            UnityEngine.Events.UnityAction[] actions =
            {
                director.OnMercadoEntered, director.OnRefugioEntered, director.OnPatioEntered, director.OnPlazaEntered,
            };
            for (int i = 0; i < Triggers.Length; i++)
            {
                var t = Triggers[i];
                var go = new GameObject(t.name);
                go.transform.SetParent(g, false);
                go.transform.position = new Vector3(t.x, 2f, t.z);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(t.sx, 4f, t.sz);
                var zone = go.AddComponent<ZoneTrigger>();
                UnityEventTools.AddPersistentListener(zone.OnPlayerEnter, actions[i]);
                EditorUtility.SetDirty(zone);
            }
        }

        // ---------------------------------------------------------------- Oleadas

        private static WaveData[] EnsureWaveData()
        {
            SetupUtils.EnsureFolder(WavesFolder);
            return new[]
            {
                // Cada tipo se presenta solo antes de mezclarlo (tarea 58): los arqueros solos en el mercado y los brutos solos en el patio.
                Waves("Ola_Mercado", new Wave { name = "Primera horda", count = 6, spawnInterval = 0.8f, maxAlive = 4, delayBefore = 0.5f },
                    ArcherIntroWave(),
                    new Wave { name = "¡Vienen más!", count = 8, spawnInterval = 0.8f, maxAlive = 5, delayBefore = 2f }),
                Waves("Ola_Patio_Soldados", new Wave { name = "Segunda horda", count = 8, spawnInterval = 0.7f, maxAlive = 5, delayBefore = 0.5f, extraCount = ArchersPerWave }),
                Waves("Ola_Patio_Brutos", new Wave { name = "Brutos del ejército", count = 2, spawnInterval = 1f, maxAlive = 2, delayBefore = 0.5f }),
                Waves("Ola_Rescate_Tanque", new Wave { name = "¡Defiendan al demonio de la plaza!", count = 6, spawnInterval = 0.3f, maxAlive = 6, delayBefore = 0.5f }),
                Waves("Ola_Rescate_Refuerzos", new Wave { name = "Refuerzos del ejército", count = 6, spawnInterval = 0.7f, maxAlive = 5, delayBefore = 2f, extraCount = ArchersPerWave, heavyCount = BrutesPerWave }),
                Waves("Ola_Teniente", new Wave { name = "", count = 1, spawnInterval = 0f, maxAlive = 1, delayBefore = 0f }),
                Waves("Ola_Teniente_Adds", new Wave { name = "", count = 4, spawnInterval = 0.8f, maxAlive = 4, delayBefore = 6f },
                    new Wave { name = "", count = 4, spawnInterval = 0.8f, maxAlive = 4, delayBefore = 6f, extraCount = ArchersPerWave, heavyCount = BrutesPerWave }),
            };
        }

        private static WaveData Waves(string name, params Wave[] waves)
        {
            string path = $"{WavesFolder}/{name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<WaveData>(path);
            if (data != null) return data;   // si ya existe, no se pisa: las hordas se ajustan en el asset
            data = ScriptableObject.CreateInstance<WaveData>();
            data.waves = waves;
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        // ---------------------------------------------------------------- Ayudas de serialización

        private static void SetRefs(Object target, string field, IList<Object> values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[{Tag}] {target.GetType().Name} no tiene el campo '{field}'.");
                return;
            }

            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedProperties();
        }

        private static void SetRefs<T>(Object target, string field, T[] values) where T : Object
        {
            var list = new List<Object>(values.Length);
            foreach (T v in values) list.Add(v);
            SetRefs(target, field, (IList<Object>)list);
        }
    }
}
