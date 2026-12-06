using System.Collections.Generic;
using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Efectos de Gromm (#63), en ocre, dentro de su prefab de modelo (hijo VFX_Gromm, que se suelta a la raíz de la
    /// escena con DetachedEffects, como los demás):
    ///  1. Golpe de compás: onda hasta 2,5 m, grietas pequeñas, polvo y escombros bajo el puño que golpea.
    ///  2. Temblor: los puños se encienden mientras los sostiene arriba; al clavarlos, anillo hasta 4 m, grietas,
    ///     polvareda, escombros y sacudida de cámara.
    ///  3. Muro de roca: grieta a lo largo, rocas que salen del suelo, aguantan 5 s y se derrumban.
    ///  4. Marca de provocación sobre los enemigos.
    /// Texturas, materiales y la malla del muro se generan por código en VFX/Gromm. Solo dibujan.
    ///
    /// Menú: The Last Beat > Arte > Gromm: montar solo los efectos. GrommModelSetup lo llama al montar el modelo.
    /// </summary>
    public static class GrommVfxSetup
    {
        private const string Tag = "GrommVfxSetup";
        private const string Title = "Gromm";
        private const string Folder = "Assets/_Project/VFX/Gromm";
        private const string RootName = "VFX_Gromm";

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú). Valores de la tabla de #42 ----------
        private const float StrikeRadius = 2.5f;
        private const float QuakeRadius = 4f;
        private const float WallLength = 5f;
        private const float WallSeconds = 5f;
        private const float TauntSeconds = 3f;

        private const float WallHeight = 2.6f;           // lo que sobresale la roca más alta
        private const float WallDepth = 0.75f;
        private const int MarkCount = 8;                 // enemigos provocados a la vez, como mucho
        private const float RingTextureRadius = 0.86f;   // parte del quad que ocupa el círculo en la textura de la onda

        private static readonly Color Dust = new Color(0.80f, 0.66f, 0.42f, 1f);
        private static readonly Color RockDark = new Color(0.36f, 0.27f, 0.17f, 1f);
        private static readonly Color RockLight = new Color(0.62f, 0.49f, 0.30f, 1f);

        [MenuItem("The Last Beat/Arte/Gromm: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GrommModelSetup.PrefabPath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + GrommModelSetup.PrefabPath +
                                                   ".\nEjecuta primero \"Gromm: montar el modelo\".", "Entendido");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(GrommModelSetup.PrefabPath);
            try
            {
                if (!Mount(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, GrommModelSetup.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos de Gromm montados en {GrommModelSetup.PrefabPath}. Se ven en Test_47_Personajes al dar Play.");
        }

        internal static bool Mount(GameObject root)
        {
            GrommAttackVisual gromm = root.GetComponent<GrommAttackVisual>();
            if (gromm == null || gromm.LeftFist == null || gromm.RightFist == null)
            {
                Debug.LogError($"[{Tag}] El modelo no tiene GrommAttackVisual con los dos puños: ejecuta \"Gromm: montar el modelo\".");
                return false;
            }

            // ----- Texturas, materiales y malla -----
            SetupUtils.EnsureFolder(Folder);
            Texture2D waveTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommOnda.png", 256, 256, BruteVfxSetup.WavePixel);
            Texture2D cracksTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommGrietas.png", 512, 512, BruteVfxSetup.FloorCracksPixel);
            Texture2D stripTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommFranja.png", 256, 64, StripPixel);
            Texture2D dotTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommPunto.png", 64, 64, ModelVfxUtils.SoftDotPixel);
            Texture2D puffTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommNube.png", 64, 64, BruteVfxSetup.PuffPixel);
            Texture2D rockTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommRoca.png", 32, 32, BruteVfxSetup.RockPixel);
            Texture2D markTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommMarca.png", 128, 128, MarkPixel);
            Texture2D wallTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_GrommMuro.png", 128, 128, WallPixel);

            Material waveMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommOnda.mat", waveTexture, true);
            Material cracksMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommGrietas.mat", cracksTexture, false);
            Material stripMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommFranja.mat", stripTexture, false);
            Material glowMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommBrillo.mat", dotTexture, true);
            Material dustMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommPolvo.mat", puffTexture, false);
            Material rockMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommRoca.mat", rockTexture, false);
            Material markMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_GrommMarca.mat", markTexture, false);
            Material wallMaterial = WallMaterial(Folder + "/M_VFX_GrommMuro.mat", wallTexture);
            Mesh wallMesh = BuildWallMesh(Folder + "/MuroDeRoca.asset");
            if (waveMaterial == null || cracksMaterial == null || stripMaterial == null || glowMaterial == null || dustMaterial == null ||
                rockMaterial == null || markMaterial == null || wallMaterial == null || wallMesh == null) return false;

            // ----- Limpia un montaje anterior -----
            ModelSetupUtils.DestroyNamed(root.transform, RootName);

            GameObject vfx = ModelVfxUtils.CreateChild(root.transform, RootName);
            DetachedEffects detached = vfx.AddComponent<DetachedEffects>();
            ModelVfxUtils.SetReference(detached, "owner", root.transform);

            // ----- 1. Golpe de compás: cada segundo, así que corto y sin tapar la pelea -----
            GrommSlamVfx strike = CreateSlam(vfx.transform, "GolpeDeCompas", gromm, waveMaterial, cracksMaterial, dustMaterial, rockMaterial,
                glowMaterial, 12, 6, 0.45f, 0.85f, 2.5f, 5f, 1.6f);
            var strikeObject = new SerializedObject(strike);
            strikeObject.FindProperty("attack").enumValueIndex = (int)GrommSlamVfx.Attack.BeatStrike;
            strikeObject.FindProperty("radius").floatValue = StrikeRadius;
            strikeObject.FindProperty("bigShake").boolValue = false;
            strikeObject.FindProperty("ringTextureRadius").floatValue = RingTextureRadius;
            strikeObject.FindProperty("cracksSize").floatValue = 0.55f;
            strikeObject.FindProperty("cracksHold").floatValue = 0.35f;
            strikeObject.FindProperty("cracksFade").floatValue = 0.4f;
            strikeObject.ApplyModifiedPropertiesWithoutUndo();

            // ----- 2. Temblor -----
            GrommSlamVfx quake = CreateSlam(vfx.transform, "Temblor", gromm, waveMaterial, cracksMaterial, dustMaterial, rockMaterial,
                glowMaterial, 36, 20, 0.9f, 1.6f, 5f, 9f, 4.5f);
            Renderer glowLeft = ModelVfxUtils.CreateQuad(quake.transform, "BrilloIzq", glowMaterial, 6, false);
            Renderer glowRight = ModelVfxUtils.CreateQuad(quake.transform, "BrilloDer", glowMaterial, 6, false);
            var quakeObject = new SerializedObject(quake);
            quakeObject.FindProperty("attack").enumValueIndex = (int)GrommSlamVfx.Attack.Quake;
            quakeObject.FindProperty("radius").floatValue = QuakeRadius;
            quakeObject.FindProperty("bigShake").boolValue = true;
            quakeObject.FindProperty("ringTextureRadius").floatValue = RingTextureRadius;
            quakeObject.FindProperty("shockwaveTime").floatValue = 0.5f;
            quakeObject.FindProperty("cracksSize").floatValue = 0.9f;
            quakeObject.FindProperty("cracksHold").floatValue = 1.6f;
            quakeObject.FindProperty("cracksFade").floatValue = 1f;
            quakeObject.FindProperty("cracksCoolTime").floatValue = 0.7f;
            quakeObject.FindProperty("glowLeft").objectReferenceValue = glowLeft;
            quakeObject.FindProperty("glowRight").objectReferenceValue = glowRight;
            quakeObject.ApplyModifiedPropertiesWithoutUndo();

            // ----- 3. Muro de roca -----
            GameObject wallEffect = ModelVfxUtils.CreateChild(vfx.transform, "MuroDeRoca");
            GameObject wallRoot = ModelVfxUtils.CreateChild(wallEffect.transform, "Muro");
            GameObject rocks = ModelVfxUtils.CreateChild(wallRoot.transform, "Rocas");
            rocks.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            MeshRenderer rocksRenderer = rocks.AddComponent<MeshRenderer>();
            rocksRenderer.sharedMaterial = wallMaterial;
            rocksRenderer.shadowCastingMode = ShadowCastingMode.On;
            rocks.SetActive(false);

            Renderer groundLine = ModelVfxUtils.CreateQuad(wallEffect.transform, "Grieta", stripMaterial, -2, true);
            ParticleSystem riseDust = CreateRiseDust(wallRoot.transform, dustMaterial);
            ParticleSystem crumble = CreateCrumble(wallRoot.transform, rockMaterial, dustMaterial);

            GrommRockWallVfx wallVfx = wallEffect.AddComponent<GrommRockWallVfx>();
            var wallObject = new SerializedObject(wallVfx);
            wallObject.FindProperty("gromm").objectReferenceValue = gromm;
            wallObject.FindProperty("wallRoot").objectReferenceValue = wallRoot.transform;
            wallObject.FindProperty("wall").objectReferenceValue = rocks.transform;
            wallObject.FindProperty("groundLine").objectReferenceValue = groundLine;
            wallObject.FindProperty("riseDust").objectReferenceValue = riseDust;
            wallObject.FindProperty("crumble").objectReferenceValue = crumble;
            wallObject.FindProperty("length").floatValue = WallLength;
            wallObject.FindProperty("designLength").floatValue = WallLength;
            wallObject.FindProperty("duration").floatValue = WallSeconds;
            wallObject.ApplyModifiedPropertiesWithoutUndo();

            // ----- 4. Marca de provocación -----
            GameObject tauntEffect = ModelVfxUtils.CreateChild(vfx.transform, "Provocacion");
            var marks = new Renderer[MarkCount];
            for (int i = 0; i < MarkCount; i++) marks[i] = ModelVfxUtils.CreateQuad(tauntEffect.transform, "Marca" + (i + 1), markMaterial, 8, false);

            GrommTauntMarkVfx taunt = tauntEffect.AddComponent<GrommTauntMarkVfx>();
            var tauntObject = new SerializedObject(taunt);
            tauntObject.FindProperty("gromm").objectReferenceValue = gromm;
            tauntObject.FindProperty("seconds").floatValue = TauntSeconds;
            SerializedProperty markList = tauntObject.FindProperty("marks");
            markList.arraySize = marks.Length;
            for (int i = 0; i < marks.Length; i++) markList.GetArrayElementAtIndex(i).objectReferenceValue = marks[i];
            tauntObject.ApplyModifiedPropertiesWithoutUndo();

            return true;
        }

        // ---------------------------------------------------------------- Golpes contra el suelo

        /// <summary>
        /// Un golpe: onda, grietas y el polvo con escombros del bruto, ajustado al tamaño de este ataque. Devuelve el
        /// componente con sus piezas ya enlazadas; el radio y los tiempos los pone quien llama.
        /// </summary>
        private static GrommSlamVfx CreateSlam(Transform parent, string name, GrommAttackVisual gromm, Material waveMaterial, Material cracksMaterial,
            Material dustMaterial, Material rockMaterial, Material flashMaterial, int dustCount, int rockCount, float minSize, float maxSize,
            float minSpeed, float maxSpeed, float flashSize)
        {
            GameObject effect = ModelVfxUtils.CreateChild(parent, name);
            GameObject impact = ModelVfxUtils.CreateChild(effect.transform, "Impacto");
            Renderer shockwave = ModelVfxUtils.CreateQuad(impact.transform, "Onda", waveMaterial, 2, true);
            Renderer cracks = ModelVfxUtils.CreateQuad(impact.transform, "Grietas", cracksMaterial, -1, true);

            ParticleSystem burst = BruteVfxSetup.CreateSmashBurst(impact.transform, dustMaterial, rockMaterial, flashMaterial);
            ParticleSystem.MainModule main = burst.main;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(Dust, 0.5f), ModelVfxUtils.WithAlpha(Dust, 0.75f));
            main.maxParticles = dustCount * 3;
            ModelVfxUtils.SingleBurst(burst, dustCount);

            foreach (ParticleSystem child in burst.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (child == burst) continue;
                ParticleSystem.MainModule childMain = child.main;
                if (child.name == "Escombros")
                {
                    childMain.startColor = new ParticleSystem.MinMaxGradient(RockDark, RockLight);
                    childMain.maxParticles = rockCount * 3;
                    ModelVfxUtils.SingleBurst(child, rockCount);
                }
                else
                {
                    // El destello del impacto, al tamaño de este golpe y en ocre.
                    childMain.startSize = flashSize;
                    childMain.startColor = new Color(1f, 0.82f, 0.45f, 0.8f);
                }
            }

            GrommSlamVfx slam = effect.AddComponent<GrommSlamVfx>();
            var serialized = new SerializedObject(slam);
            serialized.FindProperty("gromm").objectReferenceValue = gromm;
            serialized.FindProperty("impactRoot").objectReferenceValue = impact.transform;
            serialized.FindProperty("shockwave").objectReferenceValue = shockwave;
            serialized.FindProperty("cracks").objectReferenceValue = cracks;
            serialized.FindProperty("burst").objectReferenceValue = burst;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return slam;
        }

        // ---------------------------------------------------------------- Muro de roca

        /// <summary>Polvo que sube a lo largo del muro mientras las rocas salen.</summary>
        private static ParticleSystem CreateRiseDust(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "PolvoSalida", new Vector3(0f, 0.15f, 0f));
            system.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // la caja emite por su eje Z: hacia arriba

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(Dust, 0.45f), ModelVfxUtils.WithAlpha(Dust, 0.7f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;            // se estira con el muro
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 90f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(WallLength, WallDepth * 1.6f, 0.2f);

            BruteVfxSetup.Drag(system, 1.6f);
            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 1.7f);
            ModelVfxUtils.SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>Derrumbe: piedras que saltan de todo el muro y una nube de polvo.</summary>
        private static ParticleSystem CreateCrumble(Transform parent, Material rockMaterial, Material dustMaterial)
        {
            ParticleSystem rocks = BruteVfxSetup.CreateRocks(parent, "Derrumbe", rockMaterial, 30, new Vector3(-90f, 0f, 0f), 30f, 0.5f, 1.5f, 4.5f);
            ParticleSystem.MainModule main = rocks.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(RockDark, RockLight);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            // De todo el volumen del muro, no de un punto.
            ParticleSystem.ShapeModule shape = rocks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0f, WallHeight * 0.45f);
            shape.scale = new Vector3(WallLength, WallDepth, WallHeight * 0.8f);

            ParticleSystem dust = ModelVfxUtils.NewSystem(rocks.transform, "PolvoDerrumbe", Vector3.zero);
            ParticleSystem.MainModule dustMain = dust.main;
            dustMain.playOnAwake = false;
            dustMain.loop = false;
            dustMain.duration = 1f;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(1f, 1.9f);
            dustMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dustMain.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(Dust, 0.45f), ModelVfxUtils.WithAlpha(Dust, 0.7f));
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dustMain.scalingMode = ParticleSystemScalingMode.Hierarchy;
            dustMain.maxParticles = 80;
            ModelVfxUtils.SingleBurst(dust, 34);

            ParticleSystem.ShapeModule dustShape = dust.shape;
            dustShape.enabled = true;
            dustShape.shapeType = ParticleSystemShapeType.Box;
            dustShape.position = new Vector3(0f, 0f, WallHeight * 0.3f);
            dustShape.scale = new Vector3(WallLength, WallDepth * 1.5f, WallHeight * 0.6f);

            BruteVfxSetup.Drag(dust, 1.2f);
            ModelVfxUtils.FadeOut(dust);
            ModelVfxUtils.Grow(dust, 1.8f);
            ModelVfxUtils.SetupRenderer(dust, dustMaterial, 1);
            return rocks;
        }

        /// <summary>Material con luz para las rocas del muro (URP Lit, mate).</summary>
        private static Material WallMaterial(string path, Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el shader Universal Render Pipeline/Lit para el muro.");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.05f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Malla del muro: una fila de rocas desiguales a lo largo del eje X, centrada, con la base en el suelo.
        /// Siempre sale igual (semilla fija). Caras planas, sin compartir vértices, para que se vea tallada.
        /// </summary>
        private static Mesh BuildWallMesh(string path)
        {
            var random = new System.Random(7);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            float half = WallLength * 0.5f;
            float x = -half;
            while (x < half - 0.1f)
            {
                float width = Mathf.Min(Next(random, 0.6f, 1f), half - x);
                float height = Next(random, WallHeight * 0.72f, WallHeight);
                float depth = Next(random, WallDepth * 0.75f, WallDepth);
                float lean = Next(random, -0.1f, 0.1f);
                float offset = Next(random, -0.08f, 0.08f);
                AddRock(vertices, normals, uvs, triangles, random, x - 0.05f, x + width + 0.05f, height, depth, lean, offset);
                x += width;
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            else mesh.Clear();

            mesh.name = "MuroDeRoca";
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Una roca: base ancha en el suelo y una cima más estrecha, inclinada y con las esquinas desiguales.</summary>
        private static void AddRock(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, System.Random random,
            float fromX, float toX, float height, float depth, float lean, float offset)
        {
            float half = depth * 0.5f;
            float inset = (toX - fromX) * 0.14f;
            var corners = new Vector3[8];
            corners[0] = new Vector3(fromX, 0f, offset - half);
            corners[1] = new Vector3(toX, 0f, offset - half);
            corners[2] = new Vector3(toX, 0f, offset + half);
            corners[3] = new Vector3(fromX, 0f, offset + half);
            for (int i = 0; i < 4; i++)
            {
                Vector3 bottom = corners[i];
                float towardsCentre = bottom.x < (fromX + toX) * 0.5f ? inset : -inset;
                float z = offset + (bottom.z - offset) * 0.7f + lean;
                corners[4 + i] = new Vector3(bottom.x + towardsCentre + Next(random, -0.05f, 0.05f), height + Next(random, -0.22f, 0.12f), z);
            }

            Vector3 centre = new Vector3((fromX + toX) * 0.5f, height * 0.5f, offset);
            AddFace(vertices, normals, uvs, triangles, centre, corners[0], corners[1], corners[5], corners[4]);
            AddFace(vertices, normals, uvs, triangles, centre, corners[1], corners[2], corners[6], corners[5]);
            AddFace(vertices, normals, uvs, triangles, centre, corners[2], corners[3], corners[7], corners[6]);
            AddFace(vertices, normals, uvs, triangles, centre, corners[3], corners[0], corners[4], corners[7]);
            AddFace(vertices, normals, uvs, triangles, centre, corners[4], corners[5], corners[6], corners[7]);
        }

        private static void AddFace(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, Vector3 centre,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
            Vector3 middle = (a + b + c + d) * 0.25f;
            bool outwards = Vector3.Dot(normal, middle - centre) >= 0f;
            if (!outwards) normal = -normal;

            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            foreach (Vector3 corner in new[] { a, b, c, d })
            {
                normals.Add(normal);
                uvs.Add(new Vector2(Mathf.Clamp01(corner.x / WallLength + 0.5f), Mathf.Clamp01(corner.y / (WallHeight + 0.2f))));
            }

            // Unity dibuja la cara cuyos vértices giran en el sentido de las agujas del reloj vistos desde fuera.
            if (outwards)
            {
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
                triangles.Add(first); triangles.Add(first + 3); triangles.Add(first + 2);
            }
            else
            {
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            }
        }

        private static float Next(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        // ---------------------------------------------------------------- Texturas

        /// <summary>Grieta a lo largo: encendida en el centro, con el borde roto, y se apaga hacia las puntas.</summary>
        private static Color StripPixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float ragged = 0.5f + 0.5f * Noise(u * 22f, 3f);
            float core = 1f - ModelVfxUtils.Smooth(0.05f, 0.14f + ragged * 0.12f, across);
            float halo = (1f - ModelVfxUtils.Smooth(0.1f, 0.95f, across)) * 0.35f;
            float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.1f);
            float alpha = Mathf.Clamp01(Mathf.Max(core, halo)) * ends;
            return new Color(1f, 1f, 1f, alpha);
        }

        /// <summary>Marca de provocación: estrella de ocho puntas con un signo de exclamación. El color lo pone el componente.</summary>
        private static Color MarkPixel(float u, float v)
        {
            float x = u * 2f - 1f;
            float y = v * 2f - 1f;
            float distance = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float edge = 0.62f + 0.24f * Mathf.Abs(Mathf.Sin(angle * 4f));
            float body = 1f - ModelVfxUtils.Smooth(edge - 0.06f, edge, distance);
            float rim = ModelVfxUtils.Smooth(edge - 0.2f, edge - 0.1f, distance);

            bool bar = Mathf.Abs(x) < 0.1f - (0.42f - y) * 0.04f && y > -0.1f && y < 0.42f;
            bool dot = x * x + (y + 0.3f) * (y + 0.3f) < 0.012f;
            float dark = Mathf.Max(rim, bar || dot ? 1f : 0f);

            Color color = Color.Lerp(Color.white, new Color(0.22f, 0.1f, 0.04f, 1f), dark);
            color.a = body;
            return color;
        }

        /// <summary>Piedra ocre del muro: manchas grandes y grano fino, más oscura hacia la base.</summary>
        private static Color WallPixel(float u, float v)
        {
            float blotch = Noise(u * 9f, v * 9f) * 0.6f + Noise(u * 27f, v * 27f) * 0.4f;
            Color color = Color.Lerp(RockDark, RockLight, blotch);
            color *= Mathf.Lerp(0.7f, 1.08f, v);
            color.a = 1f;
            return color;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx), Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx), fy);
        }
    }
}
