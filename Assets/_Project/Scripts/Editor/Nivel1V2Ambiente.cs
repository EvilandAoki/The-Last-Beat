using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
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

        private static void BuildAmbiente(Transform gen)
        {
            Transform g = Group(gen, AmbienteName);
            ApplyLighting();
            BuildSurroundings(g);
            BuildForest(g);
            BuildHedgesAndFences(g);
            BuildScatter(g);
            BuildPennants(g);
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
            sky.SetColor("_GroundColor", new Color(0.42f, 0.38f, 0.32f));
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
            RenderSettings.fogDensity = 0.006f;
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
            float far = 420f;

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
            Material hill = ColorMat("Mat_Kit_Colina", new Color(0.22f, 0.35f, 0.19f));
            var rng = new System.Random(Seed);
            for (int i = 0; i < 18; i++)
            {
                float angle = i / 18f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.3f;
                float dist = 150f + (float)rng.NextDouble() * 60f;
                var h = Piece(env, $"Colina_{i + 1}", sphere, hill, new Vector3(Mathf.Sin(angle) * dist, -4f, 20f + Mathf.Cos(angle) * dist * 1.1f),
                    Quaternion.identity, 0, Col.None, true, false);
                h.transform.localScale = new Vector3(70f + (float)rng.NextDouble() * 50f, 16f + (float)rng.NextDouble() * 18f, 55f + (float)rng.NextDouble() * 40f);
            }
        }

        private static Mesh SphereMesh()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            return m;
        }

        // ---------------------------------------------------------------- Bosque

        private static void BuildForest(Transform g)
        {
            Transform forest = Group(g, "Bosque");
            Material trunk = ColorMat("Mat_Kit_Tronco", new Color(0.36f, 0.24f, 0.13f));
            Material[] leaves =
            {
                ColorMat("Mat_Kit_Follaje", new Color(0.24f, 0.45f, 0.20f)),
                ColorMat("Mat_Kit_FollajeOscuro", new Color(0.17f, 0.34f, 0.17f)),
                ColorMat("Mat_Kit_FollajeOtono", new Color(0.55f, 0.42f, 0.16f)),
            };
            Material pine = ColorMat("Mat_Kit_Pino", new Color(0.12f, 0.30f, 0.17f));
            Mesh sphere = SphereMesh();
            var rng = new System.Random(Seed + 1);
            int placed = 0, attempts = 0;
            while (placed < 90 && attempts++ < 2000)
            {
                float x = Mathf.Lerp(-95f, 95f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-130f, 120f, (float)rng.NextDouble());
                if (!OutsideVillage(x, z, 4f)) continue;
                if (z < -80f && Mathf.Abs(x + 1f) < 8f) continue; // el camino sur queda libre
                if (z > 74f && z < 82f) z += 8f;

                placed++;
                bool isPine = rng.NextDouble() < 0.45;
                float scale = 0.8f + (float)rng.NextDouble() * 0.9f;
                var tree = Piece(forest, isPine ? $"Pino_{placed}" : $"Arbol_{placed}", Nivel1Meshes.Cylinder(0.3f * scale, 3f * scale, 8), trunk,
                    new Vector3(x, 0f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), 0, Col.None);
                Kit(tree, "arbol");
                if (isPine)
                {
                    Piece(tree.transform, "Copa_1", Nivel1Meshes.Cone(1.9f * scale, 3.4f * scale, 10), pine, new Vector3(x, 1.6f * scale, z), Quaternion.identity, 0, Col.None);
                    Piece(tree.transform, "Copa_2", Nivel1Meshes.Cone(1.4f * scale, 3f * scale, 10), pine, new Vector3(x, 3.6f * scale, z), Quaternion.identity, 0, Col.None);
                }
                else
                {
                    var crown = Piece(tree.transform, "Copa", sphere, leaves[rng.Next(leaves.Length)], new Vector3(x, 3.5f * scale, z), Quaternion.identity, 0, Col.None);
                    crown.transform.localScale = new Vector3(3.2f, 2.8f, 3.2f) * scale;
                }
            }
        }

        // ---------------------------------------------------------------- Setos y vallas

        private static void BuildHedgesAndFences(Transform g)
        {
            Transform deco = Group(g, "Setos_y_vallas");
            Material hedge = ColorMat("Mat_Kit_Seto", new Color(0.19f, 0.38f, 0.16f));
            Material wood = Mat("Mat_Madera");

            // Setos a los dos lados del camino de entrada, con huecos.
            for (int i = 0; i < Camino.Length - 1; i++)
            {
                Vector2 a = Camino[i], b = Camino[i + 1];
                Vector2 dir = (b - a).normalized;
                Vector2 normal = new Vector2(dir.y, -dir.x);
                float length = Vector2.Distance(a, b);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                for (float t = 2f; t < length - 2f; t += 6f)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 p = a + dir * t + normal * side * (CaminoAncho / 2f + 1.4f);
                        var h = Piece(deco, $"Seto_{i + 1}_{(int)t}_{(side < 0f ? "O" : "E")}", Nivel1Meshes.Box(new Vector3(0.9f, 1f, 4f), true), hedge,
                            new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, yaw, 0f), 0, Col.None);
                        Kit(h, "seto");
                    }
            }

            // Vallas de madera a lo largo de las dos orillas del río, a cada lado del puente.
            foreach (float z in new[] { RioZ0 - 0.9f, RioZ1 + 0.9f })
                foreach (float side in new[] { -1f, 1f })
                    for (float x = 4.5f; x < 17f; x += 2f)
                    {
                        var fence = Group(deco, $"Valla_{(z < 22f ? "S" : "N")}_{(side < 0f ? "O" : "E")}_{(int)x}");
                        fence.position = new Vector3(side * x, 0f, z);
                        Kit(fence.gameObject, "valla");
                        Piece(fence, "Poste", Nivel1Meshes.Box(new Vector3(0.15f, 1.1f, 0.15f), true), wood, fence.position, Quaternion.identity, 0, Col.None);
                        Piece(fence, "Travesano", Nivel1Meshes.Box(new Vector3(2f, 0.12f, 0.1f)), wood, fence.position + new Vector3(side * 1f, 0.8f, 0f), Quaternion.identity, 0, Col.None);
                    }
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
