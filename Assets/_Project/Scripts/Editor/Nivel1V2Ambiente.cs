using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using TheLastBeat.Environment;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Luz, cielo y detalles de ambiente del Nivel 1 v2 (parte de Nivel1V2Builder). Todo es decoración sin collider y
    /// fuera de la capa Ground: no cambia el NavMesh ni el recorrido. Un menú propio lo rehace sin reconstruir el nivel.
    ///   - Tarde cálida: sol bajo y anaranjado, cielo procedural, luz ambiente de tres colores y niebla suave.
    ///   - Entorno: suelo y colinas hasta el horizonte, bosque fuera de la muralla, camino que sigue al sur.
    ///   - Detalles: setos y vallas, arbustos y rocas en el pasto, y cuerdas de banderines.
    /// El Volume de post-procesado (desaturado y a todo color) no va aquí: es la tarea #49.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        private const string AmbienteName = "Ambiente";
        private const int Seed = 20261128;
        private const float EntornoFar = 1200f;   // hasta dónde llega el suelo de adorno (también lo usa Nivel1V2Mapa para las UV del pasto)

        [MenuItem("The Last Beat/Nivel v2/Ambiente: luz, cielo y detalles")]
        public static void ApplyAmbiente()
        {
            if (!SetupUtils.NotPlaying(Tag) || !OpenScene()) return;
            Nivel1Meshes.ClearCache();
            SetupUtils.EnsureFolder(KitMatFolder);

            GameObject root = SetupUtils.FindRoot(RootName);
            Transform gen = root != null ? root.transform.Find("Generado") : null;
            if (gen == null)
            {
                Debug.LogError($"[{Tag}] Falta Nivel1_v2/Generado. Corre antes 1. Construir escena.");
                return;
            }

            Transform old = gen.Find(AmbienteName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            BuildAmbiente(gen);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Ambiente aplicado a Nivel1_v2.");
        }

        /// <summary>
        /// Fotos del nivel con una cámara inclinada como la del juego (con cielo, niebla y posprocesado de la escena),
        /// en Logs/KitRenders o en la carpeta de la variable KIT_RENDER_DIR. No guarda la escena.
        /// </summary>
        [MenuItem("The Last Beat/Nivel v2/Ambiente: fotos del juego (Logs/KitRenders)")]
        public static void RenderGameShots()
        {
            if (!SetupUtils.NotPlaying(Tag) || !OpenScene()) return;
            string dir = System.Environment.GetEnvironmentVariable("KIT_RENDER_DIR") ?? "Logs/KitRenders";
            Directory.CreateDirectory(dir);

            var camGo = new GameObject("CamaraFotosJuego");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 45f;
            cam.farClipPlane = 1500f;
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = System.Environment.GetEnvironmentVariable("FOTOS_SIN_POSPROCESADO") != "1";
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;

            // Posición del héroe y mismo desfase que la cámara del juego (0, 12, -8).
            var shots = new (string name, Vector3 hero)[]
            {
                ("Juego_1_Camino", new Vector3(-1f, 0f, -70f)), ("Juego_2_Mercado", new Vector3(0f, 0f, -34f)),
                ("Juego_3_Patio", new Vector3(0f, 0f, 4f)), ("Juego_4_Plaza", new Vector3(0f, 0f, 44f)),
            };
            foreach (var (name, hero) in shots)
            {
                cam.transform.position = hero + new Vector3(0f, 12f, -8f);
                cam.transform.rotation = Quaternion.LookRotation(hero + Vector3.up - cam.transform.position);
                Save(cam, rt, Path.Combine(dir, name + ".png"));
            }

            // La cámara del final y una vista alta desde el sur, para ver el pueblo con su entorno.
            Transform finalT = null;
            foreach (var c in Object.FindObjectsByType<Unity.Cinemachine.CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.name == "CamaraFinal") finalT = c.transform;
            if (finalT != null)
            {
                cam.transform.SetPositionAndRotation(finalT.position, finalT.rotation);
                Save(cam, rt, Path.Combine(dir, "Juego_5_Final.png"));
            }

            cam.transform.position = new Vector3(0f, 55f, -125f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 10f) - cam.transform.position);
            cam.fieldOfView = 50f;
            Save(cam, rt, Path.Combine(dir, "Juego_6_Panoramica.png"));

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Debug.Log($"[{Tag}] Fotos del juego en {dir} (la escena no se guarda).");
        }

        private static void Save(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = null;
        }

        private static void BuildAmbiente(Transform gen)
        {
            Transform g = Group(gen, AmbienteName);
            ApplyLighting();
            BuildSurroundings(g);
            BuildForest(g);
            BuildHedgesAndFences(g);
            BuildScatter(g);
            BuildClutter(g);
            BuildPennants(g);
            FixCaminoJoints();
            ApplyDynamicDetails();
            BuildMapFixes(gen);   // camino continuo, bordes de pasto y retoques contra el parpadeo (Nivel1V2Mapa.cs)
        }

        // ---------------------------------------------------------------- Luz

        private static void ApplyLighting()
        {
            // Cielo procedural de tarde.
            string skyPath = $"{KitMatFolder}/Mat_Cielo_Tarde.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }

            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_SunSizeConvergence", 5f);
            sky.SetFloat("_AtmosphereThickness", 1.25f);
            sky.SetColor("_SkyTint", new Color(0.62f, 0.52f, 0.50f));
            sky.SetColor("_GroundColor", new Color(0.55f, 0.50f, 0.42f)); // parecido a la niebla: sin franja oscura en el horizonte
            sky.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.66f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.46f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.19f, 0.14f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.004f;
            RenderSettings.fogColor = new Color(0.78f, 0.68f, 0.58f);

            // Sol bajo y anaranjado, con sombras suaves.
            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) sun = l;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
                sun.color = new Color(1f, 0.82f, 0.60f);
                sun.intensity = 1.35f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
                RenderSettings.sun = sun;
                EditorUtility.SetDirty(sun);
            }
            else
            {
                Debug.LogWarning($"[{Tag}] No encontré la Directional Light.");
            }
        }

        // ---------------------------------------------------------------- Entorno

        private static void BuildSurroundings(Transform g)
        {
            Transform env = Group(g, "Entorno");
            Material pasto = Mat("Mat_Pasto");
            float far = EntornoFar; // el suelo llega más lejos que la cámara: no se ve la franja del cielo bajo el horizonte

            // Suelo en cuatro piezas alrededor del terreno (el río deja un hueco entre las dos mitades del pasto).
            var strips = new (string name, float x0, float x1, float z0, float z1)[]
            {
                ("Suelo_O", -far, -34f, -far, far), ("Suelo_E", 34f, far, -far, far),
                ("Suelo_S", -34f, 34f, -far, -80f), ("Suelo_N", -34f, 34f, 78f, far),
            };
            foreach (var s in strips)
            {
                Vector3 size = new Vector3(s.x1 - s.x0, 1f, s.z1 - s.z0);
                Piece(env, s.name, Nivel1Meshes.Box(size), pasto, new Vector3((s.x0 + s.x1) / 2f, -0.5f, (s.z0 + s.z1) / 2f),
                    Quaternion.identity, 0, Col.None, true, false);
            }

            // El camino sigue al sur, fuera de la zona de juego.
            Piece(env, "Camino_Sur", Nivel1Meshes.Box(new Vector3(CaminoAncho, 0.5f, 70f)), Mat("Mat_Tierra"),
                new Vector3(-1f, 0.012f - 0.25f, -115f), Quaternion.identity, 0, Col.None, true, false);

            // Colinas lejanas que rompen el horizonte.
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            Material hill = ColorMat("Mat_Kit_Colina", new Color(0.30f, 0.46f, 0.24f));
            hill.SetColor("_BaseColor", new Color(0.30f, 0.46f, 0.24f)); // se reaplica: ColorMat no pisa materiales que ya existen
            EditorUtility.SetDirty(hill);
            var rng = new System.Random(Seed);
            for (int i = 0; i < 18; i++)
            {
                float angle = i / 18f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.3f;
                float dist = 150f + (float)rng.NextDouble() * 60f;
                var h = Piece(env, $"Colina_{i + 1}", sphere, hill, new Vector3(Mathf.Sin(angle) * dist, -4f, 20f + Mathf.Cos(angle) * dist * 1.1f),
                    Quaternion.identity, 0, Col.None, true, false);
                h.transform.localScale = new Vector3(70f + (float)rng.NextDouble() * 50f, 34f + (float)rng.NextDouble() * 26f, 55f + (float)rng.NextDouble() * 40f);
            }
        }

        private static Mesh SphereMesh()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            return m;
        }

        // ---------------------------------------------------------------- Bosque y setos (prefabs del kit)

        private const string PropsFolder = "Assets/_Project/Prefabs/Environment/Props";

        private static GameObject KitPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsFolder}/{name}.prefab");

        /// <summary>Instancia un prefab del kit como decoración: sin colliders (no cambia el NavMesh) y estático.</summary>
        private static GameObject Decor(GameObject prefab, Transform parent, string name, Vector3 position, Quaternion rotation, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * scale;
            Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
            if (colliders.Length > 0)
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (Collider c in colliders) Object.DestroyImmediate(c);
            }

            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        private static float WidthX(GameObject prefab)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
            float w = 4f;
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                w = b.size.x;
            }

            Object.DestroyImmediate(inst);
            return w;
        }

        private static void BuildForest(Transform g)
        {
            Transform forest = Group(g, "Bosque");
            GameObject[] trees = { KitPrefab("Arbol"), KitPrefab("Arbol_B"), KitPrefab("Arbol_C") };
            if (trees[0] == null)
            {
                Debug.LogWarning($"[{Tag}] Faltan los prefabs del kit (Prefabs/Environment/Props): sin bosque. Corre Kit > Todo.");
                return;
            }

            var rng = new System.Random(Seed + 1);
            int placed = 0, attempts = 0;
            while (placed < 90 && attempts++ < 3000)
            {
                float x = Mathf.Lerp(-95f, 95f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-130f, 120f, (float)rng.NextDouble());
                if (!OutsideVillage(x, z, 4f)) continue;
                if (z < -80f && Mathf.Abs(x + 1f) < 8f) continue; // el camino sur queda libre

                placed++;
                float scale = 0.9f + (float)rng.NextDouble() * 0.7f;
                Decor(trees[rng.Next(trees.Length)], forest, $"Arbol_{placed}", new Vector3(x, 0f, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), scale);
            }
        }

        private static void BuildHedgesAndFences(Transform g)
        {
            Transform deco = Group(g, "Setos_y_vallas");
            GameObject hedge = KitPrefab("Seto"), fence = KitPrefab("Valla");
            if (hedge == null || fence == null) return;
            float hedgeW = WidthX(hedge), fenceW = WidthX(fence);

            // Setos a los dos lados del camino de entrada, con huecos entre uno y otro.
            for (int i = 0; i < Camino.Length - 1; i++)
            {
                Vector2 a = Camino[i], b = Camino[i + 1];
                Vector2 dir = (b - a).normalized;
                Vector2 normal = new Vector2(dir.y, -dir.x);
                float length = Vector2.Distance(a, b);
                Quaternion rot = Quaternion.FromToRotation(Vector3.right, new Vector3(dir.x, 0f, dir.y));
                for (float t = 3.5f; t + hedgeW < length - 3.5f; t += hedgeW + 2.5f)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 p = a + dir * (t + hedgeW / 2f) + normal * side * (CaminoAncho / 2f + 1.4f);
                        Decor(hedge, deco, $"Seto_{i + 1}_{(int)t}_{(side < 0f ? "O" : "E")}", new Vector3(p.x, 0f, p.y), rot, 1f);
                    }
            }

            // Vallas a lo largo de las dos orillas del río, a cada lado del puente.
            foreach (float z in new[] { RioZ0 - 0.9f, RioZ1 + 0.9f })
                foreach (float side in new[] { -1f, 1f })
                    for (float x = 4.5f; x + fenceW < 17f; x += fenceW)
                        Decor(fence, deco, $"Valla_{(z < 22f ? "S" : "N")}_{(side < 0f ? "O" : "E")}_{(int)x}",
                            new Vector3(side * (x + fenceW / 2f), 0f, z), Quaternion.identity, 1f);
        }

        // ---------------------------------------------------------------- Luces y agua vivas

        /// <summary>
        /// Las luces de antorchas y faroles del kit son baked, pero el nivel no tiene lightmaps horneados: no alumbran.
        /// Se pasan a tiempo real con un parpadeo suave. También hace correr el agua del río.
        /// </summary>
        private static void ApplyDynamicDetails()
        {
            int lights = 0, water = 0;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type != LightType.Point) continue;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.shadows = LightShadows.None;
                GameObject owner = light.transform.parent != null ? light.transform.parent.gameObject : light.gameObject;
                var flicker = owner.GetComponent<TorchFlicker>() ?? owner.AddComponent<TorchFlicker>();
                SetupUtils.Set(flicker, "torchLight", light);
                EditorUtility.SetDirty(light);
                lights++;
            }

            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Material m = r.sharedMaterial;
                if (m == null || m.name != "Mat_Agua" || r.GetComponent<WaterScroll>() != null) continue;
                r.gameObject.AddComponent<WaterScroll>();
                water++;
            }

            Debug.Log($"[{Tag}] Luces en tiempo real con parpadeo: {lights}. Agua con movimiento: {water}.");
        }

        // ---------------------------------------------------------------- Arbustos y rocas

        private static void BuildScatter(Transform g)
        {
            Transform scatter = Group(g, "Arbustos_y_rocas");
            Mesh sphere = SphereMesh();
            Material bush = ColorMat("Mat_Kit_Arbusto", new Color(0.22f, 0.42f, 0.19f));
            Material rock = ColorMat("Mat_Kit_Roca", new Color(0.50f, 0.49f, 0.46f));
            var rng = new System.Random(Seed + 2);
            int placed = 0, attempts = 0;
            while (placed < 110 && attempts++ < 4000)
            {
                float x = Mathf.Lerp(-29f, 29f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-44f, 73f, (float)rng.NextDouble());
                if (!FreeInside(x, z, 1.6f)) continue;
                placed++;
                bool isRock = rng.NextDouble() < 0.4;
                float s = 0.7f + (float)rng.NextDouble() * 0.9f;
                var go = Piece(scatter, isRock ? $"Roca_{placed}" : $"Arbusto_{placed}", sphere, isRock ? rock : bush,
                    new Vector3(x, isRock ? 0.15f * s : 0.3f * s, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), 0, Col.None);
                go.transform.localScale = isRock ? new Vector3(1.3f, 0.7f, 1f) * s : new Vector3(1.4f, 1f, 1.4f) * s;
            }
        }

        // ---------------------------------------------------------------- Barriles, cajas y sacos en las esquinas de las casas

        private static bool OnWalkable(float x, float z)
        {
            foreach (var f in Floors)
                if (x > f.x0 + 0.3f && x < f.x1 - 0.3f && z > f.z0 + 0.3f && z < f.z1 - 0.3f) return true;
            return Vector2.Distance(new Vector2(x, z), PlazaCenter) < PlazaRadius - 0.6f;
        }

        private static bool NearSpawnOrBarricade(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            foreach (Transform t in SetupUtils.FindAllInScene<Transform>())
                if (t.parent != null && t.parent.name.StartsWith("Spawns_") && Vector2.Distance(p, new Vector2(t.position.x, t.position.z)) < 3f) return true;
            foreach (var b in Barricadas)
                if (Vector2.Distance(p, (b.from + b.to) / 2f) < 5f) return true;
            return false;
        }

        /// <summary>
        /// Las plazas y calles se ven vacías desde la cámara del juego: se reparten barriles, cajas y sacos pegados a las
        /// esquinas de las casas (fuera de las rutas y de los spawns). Sin collider, para no tocar el NavMesh.
        /// </summary>
        private static void BuildClutter(Transform g)
        {
            Transform clutter = Group(g, "Barriles_cajas_y_sacos");
            Material wood = Mat("Mat_Madera");
            Material cloth = ColorMat("Mat_Kit_TelaCrema", new Color(0.925f, 0.839f, 0.651f));
            Material hay = ColorMat("Mat_Kit_Heno", new Color(0.80f, 0.66f, 0.28f));
            Mesh sphere = SphereMesh();
            Mesh barrel = Nivel1Meshes.Cylinder(0.42f, 0.9f, 12);
            Mesh crate = Nivel1Meshes.Box(new Vector3(0.8f, 0.8f, 0.8f), true);
            Mesh bale = Nivel1Meshes.Cylinder(0.5f, 1f, 12);
            var rng = new System.Random(Seed + 3);
            int placed = 0;

            foreach (var c in Casas)
            {
                var m = Modelos[c.letter];
                bool turned = Mathf.Abs(Mathf.Abs(c.rotY) - 90f) < 1f;
                float w = turned ? m.d : m.w, d = turned ? m.w : m.d;
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        if (rng.NextDouble() < 0.45) continue; // no todas las esquinas
                        float x = c.x + sx * (w / 2f + 0.9f), z = c.z + sz * (d / 2f + 0.9f);
                        if (!OnWalkable(x, z) || NearSpawnOrBarricade(x, z)) continue;
                        // Fuera del carril central de las calles, para que no estorbe a la vista de los combates.
                        if (Mathf.Abs(x) < 2.5f && z > -23f && z < -5f) continue;

                        int kind = rng.Next(4);
                        float yaw = (float)rng.NextDouble() * 360f;
                        string name = $"Esquina_{++placed}";
                        Transform group = Group(clutter, name);
                        group.position = new Vector3(x, 0f, z);
                        if (kind == 0)
                        {
                            Piece(group, "Barril_1", barrel, wood, new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), 0, Col.None);
                            Piece(group, "Barril_2", barrel, wood, new Vector3(x + 0.8f * sx, 0f, z - 0.3f * sz), Quaternion.Euler(0f, yaw + 40f, 0f), 0, Col.None);
                        }
                        else if (kind == 1)
                        {
                            Piece(group, "Caja_1", crate, wood, new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), 0, Col.None);
                            Piece(group, "Caja_2", crate, wood, new Vector3(x + 0.9f * sx, 0f, z), Quaternion.Euler(0f, yaw + 20f, 0f), 0, Col.None);
                            Piece(group, "Caja_3", crate, wood, new Vector3(x + 0.4f * sx, 0.8f, z), Quaternion.Euler(0f, yaw - 15f, 0f), 0, Col.None);
                        }
                        else if (kind == 2)
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                var sack = Piece(group, $"Saco_{i + 1}", sphere, cloth, new Vector3(x + i * 0.55f * sx, 0.28f, z + (i % 2) * 0.3f),
                                    Quaternion.Euler(0f, yaw + i * 30f, 0f), 0, Col.None);
                                sack.transform.localScale = new Vector3(0.7f, 0.55f, 0.55f);
                            }
                        }
                        else
                        {
                            var b = Piece(group, "Fardo", bale, hay, new Vector3(x, 0.5f, z), Quaternion.Euler(0f, yaw, 90f), 0, Col.None);
                            b.transform.localScale = new Vector3(1f, 1f, 1f);
                        }
                    }
            }
        }

        /// <summary>Los discos que tapan las uniones del camino quedaban a la misma altura que los tramos (se veía un moaré).</summary>
        private static void FixCaminoJoints()
        {
            foreach (Transform t in SetupUtils.FindAllInScene<Transform>())
                if (t.name.StartsWith("A_Camino_Union_"))
                {
                    Vector3 p = t.position;
                    p.y = 0.019f - 0.5f;
                    t.position = p;
                }
        }

        // ---------------------------------------------------------------- Banderines

        private static void BuildPennants(Transform g)
        {
            Transform pennants = Group(g, "Banderines");
            Material rope = ColorMat("Mat_Kit_Cuerda", new Color(0.30f, 0.22f, 0.14f));
            Material[] cloth =
            {
                ColorMat("Mat_Kit_RojoRey", new Color(0.659f, 0.118f, 0.133f)),
                ColorMat("Mat_Kit_HeroeOro", new Color(0.965f, 0.776f, 0.310f)),
                ColorMat("Mat_Kit_TelaCrema", new Color(0.925f, 0.839f, 0.651f)),
            };

            // Cuerdas entre las casas de la calle mayor y entre las torres de la puerta, por encima de las cabezas.
            var strings = new (string name, Vector3 a, Vector3 b)[]
            {
                ("Cuerda_Calle_1", new Vector3(-3.6f, 4.3f, -19f), new Vector3(3.6f, 4.3f, -19f)),
                ("Cuerda_Calle_2", new Vector3(-3.6f, 4.3f, -16f), new Vector3(3.6f, 4.3f, -16f)),
                ("Cuerda_Puerta", new Vector3(-3.1f, 5.4f, -46f), new Vector3(3.1f, 5.4f, -46f)),
            };
            foreach (var s in strings)
            {
                Transform t = Group(pennants, s.name);
                int count = Mathf.Max(5, Mathf.RoundToInt(Vector3.Distance(s.a, s.b) / 0.9f));
                float length = Vector3.Distance(s.a, s.b);
                Piece(t, "Cuerda", Nivel1Meshes.Box(new Vector3(length, 0.04f, 0.04f)), rope, (s.a + s.b) / 2f, Quaternion.identity, 0, Col.None, true, false);
                for (int i = 0; i < count; i++)
                {
                    float k = (i + 0.5f) / count;
                    Vector3 p = Vector3.Lerp(s.a, s.b, k) + new Vector3(0f, -0.35f, 0f); // la cuerda es recta: los banderines cuelgan de ella
                    Material m = cloth[i % cloth.Length];
                    foreach (float face in new[] { 0f, 180f }) // dos caras para que se vea desde ambos lados
                    {
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        q.name = face == 0f ? "Banderin_A" : "Banderin_B";
                        Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.transform.SetParent(t, false);
                        q.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 90f + face, 0f));
                        q.transform.localScale = new Vector3(0.55f, 0.7f, 1f);
                        q.GetComponent<MeshRenderer>().sharedMaterial = m;
                        q.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        q.isStatic = true;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- Dónde se puede poner decoración

        private static bool OutsideVillage(float x, float z, float margin)
        {
            bool outsideX = Mathf.Abs(x) > 30.5f + margin;
            bool outsideZ = z < -47f - margin || z > 74.5f + margin;
            if (!(outsideX || outsideZ)) return false;
            // Fuera de la muralla pero sobre el terreno de juego: que no pise el camino de entrada.
            return DistanceToCamino(new Vector2(x, z)) > CaminoAncho / 2f + 2.5f;
        }

        private static bool FreeInside(float x, float z, float margin)
        {
            foreach (var f in Floors)
                if (x > f.x0 - margin && x < f.x1 + margin && z > f.z0 - margin && z < f.z1 + margin) return false;
            if (Vector2.Distance(new Vector2(x, z), PlazaCenter) < PlazaRadius + margin) return false;
            if (z > RioZ0 - 2f && z < RioZ1 + 2f) return false;
            foreach (var c in Casas)
            {
                var m = Modelos[c.letter];
                bool turned = Mathf.Abs(Mathf.Abs(c.rotY) - 90f) < 1f;
                float w = turned ? m.d : m.w, d = turned ? m.w : m.d;
                if (Mathf.Abs(x - c.x) < w / 2f + margin && Mathf.Abs(z - c.z) < d / 2f + margin) return false;
            }

            // Props con collider y la zona de las barricadas.
            foreach (var b in Barricadas)
                if (Vector2.Distance(new Vector2(x, z), (b.from + b.to) / 2f) < 6f) return false;
            return true;
        }

        private static float DistanceToCamino(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Camino.Length - 1; i++)
            {
                Vector2 a = Camino[i], b = Camino[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }
    }
}
