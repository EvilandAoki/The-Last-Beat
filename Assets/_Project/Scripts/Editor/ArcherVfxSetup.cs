using System.IO;
using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta en el prefab de modelo del arquero los efectos de sus dos ataques (K4), con el mismo esquema que los de
    /// la bardo: genera por código las texturas y los materiales en VFX/Arquero y crea los objetos y componentes.
    ///  - Flecha apuntada: línea roja de aviso en el suelo mientras apunta, flecha con estela dorada y chispas al llegar.
    ///  - Lluvia de flechas: flecha que sube al soltar, aro rojo que crece en el suelo, flechas que caen y se clavan
    ///    levantando polvo, como en el video de referencia.
    /// Todo cuelga de un hijo "VFX_Arquero" que al empezar se suelta del arquero (DetachedEffects), para que lo que
    /// ya salió del arco termine aunque el arquero muera o vuelva al pool.
    /// Lo llama "Arquero: montar el modelo"; también tiene su menú para rehacer solo los efectos.
    /// Los objetos se rehacen en cada ejecución: para cambiar el aspecto, edita las constantes y vuelve a ejecutar.
    /// </summary>
    public static class ArcherVfxSetup
    {
        private const string Tag = "ArcherVfxSetup";
        private const string Title = "Arquero";
        private const string Folder = "Assets/_Project/VFX/Arquero";
        private const string RootName = "VFX_Arquero";

        private const string ModelFolder = "Assets/_Project/Art/Models/Arquero";
        private const string ArrowPath = ModelFolder + "/Flecha.fbx";                 // cola en el origen, punta hacia +Z
        private const string StuckArrowPath = ModelFolder + "/FlechaClavada.fbx";     // de pie, con la punta 10 cm bajo el origen
        private const string ArrowTexturePath = ModelFolder + "/Flecha_Color.png";
        private const string ArrowMaterialPath = ModelFolder + "/Flecha.mat";

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú) ----------
        private static readonly Color WarnRed = new Color(1.00f, 0.14f, 0.10f, 1f);    // rojo de los avisos, como el disco del soldado
        private static readonly Color WarnHot = new Color(1.00f, 0.93f, 0.88f, 1f);    // filo casi blanco
        private static readonly Color Gold = new Color(1.00f, 0.76f, 0.22f, 1f);       // el dorado del Rey
        private static readonly Color GoldPale = new Color(1.00f, 0.95f, 0.70f, 1f);
        private static readonly Color DustColor = new Color(0.62f, 0.52f, 0.42f, 1f);

        // Flecha apuntada (tabla de #42: alcance 14 m).
        private const float AimedRange = 14f;
        private const float ArrowSpeed = 32f;          // metros por segundo: cruza el alcance en 0,44 s
        private const float AimLineWidth = 0.55f;
        private const int ImpactSparks = 12;

        // Lluvia de flechas (tabla de #42: círculo de 2,5 m que cae a los 1,2 s).
        private const float RainRadius = 2.5f;
        private const float RainWarning = 1.2f;        // del aro a las primeras flechas
        private const float RainDuration = 0.7f;       // segundos durante los que siguen cayendo
        private const int RainArrows = 36;
        private const float FallHeight = 9f;           // metros sobre el suelo desde donde caen
        private const float FallTime = 0.25f;          // lo que tarda cada una en bajar
        private const float StayTime = 1.3f;           // lo que se queda clavada
        private const float PreviewDistance = 5f;      // sin IA: metros por delante del arquero donde cae
        private const float RingTextureRadius = 0.86f; // parte del quad que ocupa el aro en su textura

        // Estelas.
        private const float TrailWidth = 0.1f;
        private const float TrailSeconds = 0.14f;

        [MenuItem("The Last Beat/Arte/Arquero: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ArcherModelSetup.PrefabPath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + ArcherModelSetup.PrefabPath +
                                                   ".\nEjecuta primero \"Arquero: montar el modelo\".", "Entendido");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(ArcherModelSetup.PrefabPath);
            try
            {
                if (!Mount(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, ArcherModelSetup.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos del arquero montados en {ArcherModelSetup.PrefabPath}. Se ven en Test_47_Personajes al dar Play.");
        }

        /// <summary>Monta los efectos en el modelo abierto (el contenido del prefab). Lo llama ArcherModelSetup.</summary>
        internal static bool Mount(GameObject root)
        {
            ArcherBowVisual bow = root.GetComponent<ArcherBowVisual>();
            if (bow == null)
            {
                Debug.LogError($"[{Tag}] El modelo no tiene ArcherBowVisual: ejecuta \"Arquero: montar el modelo\".");
                return false;
            }

            // ----- Flechas -----
            GameObject arrowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPath);
            if (ModelSetupUtils.ImportStatic(Tag, StuckArrowPath) == null || arrowAsset == null)
            {
                Debug.LogError($"[{Tag}] Faltan {ArrowPath} o {StuckArrowPath}.");
                return false;
            }

            // Las partículas con malla necesitan leer sus vértices.
            var stuckImporter = (ModelImporter)AssetImporter.GetAtPath(StuckArrowPath);
            if (!stuckImporter.isReadable)
            {
                stuckImporter.isReadable = true;
                stuckImporter.SaveAndReimport();
            }

            Material arrowMaterial = ModelSetupUtils.TexturedMaterial(Tag, StuckArrowPath, ArrowTexturePath, ArrowMaterialPath, 0.2f);
            Mesh stuckMesh = ModelSetupUtils.LoadSubAsset<Mesh>(StuckArrowPath, null);
            if (arrowMaterial == null || stuckMesh == null)
            {
                Debug.LogError($"[{Tag}] No se pudo leer la malla o el material de {StuckArrowPath}.");
                return false;
            }

            // ----- Texturas y materiales -----
            SetupUtils.EnsureFolder(Folder);
            Texture2D ringTexture = WriteTexture(Folder + "/T_VFX_ArqueroAro.png", 256, 256, RingPixel);
            Texture2D lineTexture = WriteTexture(Folder + "/T_VFX_ArqueroLinea.png", 128, 32, LinePixel);
            Texture2D dotTexture = WriteTexture(Folder + "/T_VFX_ArqueroPunto.png", 64, 64, SoftDotPixel);
            Texture2D trailTexture = WriteTexture(Folder + "/T_VFX_ArqueroEstela.png", 8, 32, TrailPixel);

            Material ringMaterial = WriteMaterial(Folder + "/M_VFX_ArqueroAro.mat", ringTexture, false);
            Material lineMaterial = WriteMaterial(Folder + "/M_VFX_ArqueroLinea.mat", lineTexture, false);
            Material dustMaterial = WriteMaterial(Folder + "/M_VFX_ArqueroPolvo.mat", dotTexture, false);
            Material sparkMaterial = WriteMaterial(Folder + "/M_VFX_ArqueroChispa.mat", dotTexture, true);
            Material trailMaterial = WriteMaterial(Folder + "/M_VFX_ArqueroEstela.mat", trailTexture, true);
            if (ringMaterial == null || lineMaterial == null || dustMaterial == null || sparkMaterial == null || trailMaterial == null) return false;

            // ----- Limpia un montaje anterior -----
            ModelSetupUtils.DestroyNamed(root.transform, RootName);

            GameObject vfx = CreateChild(root.transform, RootName);
            DetachedEffects detached = vfx.AddComponent<DetachedEffects>();
            SetReference(detached, "owner", root.transform);

            // ----- 1. Flecha apuntada -----
            LineRenderer aimLine = CreateAimLine(vfx.transform, lineMaterial);
            ParticleSystem impact = CreateImpact(vfx.transform, sparkMaterial, dustMaterial);
            ArrowFlightVfx aimedArrow = CreateFlightArrow(vfx.transform, "FlechaVuelo", arrowAsset, arrowMaterial, trailMaterial, impact);

            ArcherAimedShotVfx aimed = vfx.AddComponent<ArcherAimedShotVfx>();
            var aimedObject = new SerializedObject(aimed);
            aimedObject.FindProperty("bow").objectReferenceValue = bow;
            aimedObject.FindProperty("aimLine").objectReferenceValue = aimLine;
            aimedObject.FindProperty("arrow").objectReferenceValue = aimedArrow;
            aimedObject.FindProperty("range").floatValue = AimedRange;
            aimedObject.FindProperty("arrowSpeed").floatValue = ArrowSpeed;
            aimedObject.FindProperty("widthAtStart").floatValue = AimLineWidth;
            aimedObject.ApplyModifiedPropertiesWithoutUndo();

            // ----- 2. Lluvia de flechas -----
            ArrowFlightVfx skyArrow = CreateFlightArrow(vfx.transform, "FlechaCielo", arrowAsset, arrowMaterial, trailMaterial, null);
            GameObject rainRoot = CreateChild(vfx.transform, "Lluvia");
            Renderer ring = CreateGroundQuad(rainRoot.transform, "Aro", ringMaterial, -2);
            ParticleSystem rainArrows = CreateRainArrows(rainRoot.transform, stuckMesh, arrowMaterial, trailMaterial);
            ParticleSystem rainDust = CreateRainDust(rainRoot.transform, dustMaterial);

            ArcherArrowRainVfx rain = vfx.AddComponent<ArcherArrowRainVfx>();
            var rainObject = new SerializedObject(rain);
            rainObject.FindProperty("bow").objectReferenceValue = bow;
            rainObject.FindProperty("skyArrow").objectReferenceValue = skyArrow;
            rainObject.FindProperty("rainRoot").objectReferenceValue = rainRoot.transform;
            rainObject.FindProperty("ring").objectReferenceValue = ring;
            rainObject.FindProperty("arrows").objectReferenceValue = rainArrows;
            rainObject.FindProperty("dust").objectReferenceValue = rainDust;
            rainObject.FindProperty("radius").floatValue = RainRadius;
            rainObject.FindProperty("warningTime").floatValue = RainWarning;
            rainObject.FindProperty("rainDuration").floatValue = RainDuration;
            rainObject.FindProperty("arrowCount").intValue = RainArrows;
            rainObject.FindProperty("fallTime").floatValue = FallTime;
            rainObject.FindProperty("previewDistance").floatValue = PreviewDistance;
            rainObject.FindProperty("ringTextureRadius").floatValue = RingTextureRadius;
            rainObject.ApplyModifiedPropertiesWithoutUndo();

            return true;
        }

        // ---------------------------------------------------------------- Objetos del prefab

        /// <summary>
        /// Línea de aviso: LineRenderer de dos puntos en el mundo. El objeto se tumba para que su eje Z mire al cielo
        /// y la línea quede plana en el suelo. ArcherAimedShotVfx la enciende, la coloca y le cambia ancho y color.
        /// </summary>
        private static LineRenderer CreateAimLine(Transform parent, Material material)
        {
            GameObject go = CreateChild(parent, "LineaApuntado");
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(0f, 0.06f, 0.7f));
            line.SetPosition(1, new Vector3(0f, 0.06f, AimedRange));
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.widthMultiplier = AimLineWidth;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = -1;   // los del suelo se dibujan antes que las partículas
            line.enabled = false;
            return line;
        }

        /// <summary>
        /// Flecha que vuela: la malla de Flecha.fbx bajo un objeto con la estela y ArrowFlightVfx. Apagada hasta que
        /// se lanza. Con impact, al llegar suelta ese efecto.
        /// </summary>
        private static ArrowFlightVfx CreateFlightArrow(Transform parent, string name, GameObject arrowAsset, Material arrowMaterial,
            Material trailMaterial, ParticleSystem impact)
        {
            GameObject go = CreateChild(parent, name);

            var mesh = (GameObject)PrefabUtility.InstantiatePrefab(arrowAsset, go.transform);
            mesh.name = "Flecha";
            mesh.transform.localPosition = Vector3.zero;
            ModelSetupUtils.UseMaterial(mesh, arrowMaterial);
            Renderer[] renderers = mesh.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;
            }

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = TrailSeconds;
            trail.minVertexDistance = 0.15f;
            trail.widthMultiplier = TrailWidth;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = Fade(GoldPale, Gold, 0.9f);
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCapVertices = 0;
            trail.sharedMaterial = trailMaterial;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.autodestruct = false;
            trail.emitting = false;

            ArrowFlightVfx flight = go.AddComponent<ArrowFlightVfx>();
            var serialized = new SerializedObject(flight);
            SerializedProperty list = serialized.FindProperty("arrowRenderers");
            list.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            serialized.FindProperty("trail").objectReferenceValue = trail;
            serialized.FindProperty("impact").objectReferenceValue = impact;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return flight;
        }

        /// <summary>
        /// Impacto de la flecha: chispas doradas que saltan hacia atrás (ArrowFlightVfx orienta el eje Z) y un poco de
        /// polvo. No suena solo: lo lanza la flecha al llegar.
        /// </summary>
        private static ParticleSystem CreateImpact(Transform parent, Material sparkMaterial, Material dustMaterial)
        {
            ParticleSystem sparks = NewSystem(parent, "Impacto", Vector3.zero);
            ParticleSystem.MainModule main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(Gold, GoldPale);
            main.gravityModifier = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = ImpactSparks * 3;

            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)ImpactSparks) });

            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.05f;

            FadeOut(sparks);
            Shrink(sparks, 0.3f);
            SetupRenderer(sparks, sparkMaterial, 3);

            ParticleSystem dust = NewSystem(sparks.transform, "Polvo", Vector3.zero);
            ParticleSystem.MainModule dustMain = dust.main;
            dustMain.playOnAwake = false;
            dustMain.loop = false;
            dustMain.duration = 0.5f;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            dustMain.startColor = new ParticleSystem.MinMaxGradient(WithAlpha(DustColor, 0.55f));
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dustMain.maxParticles = 16;

            ParticleSystem.EmissionModule dustEmission = dust.emission;
            dustEmission.enabled = true;
            dustEmission.rateOverTime = 0f;
            dustEmission.rateOverDistance = 0f;
            dustEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)5) });

            ParticleSystem.ShapeModule dustShape = dust.shape;
            dustShape.enabled = true;
            dustShape.shapeType = ParticleSystemShapeType.Sphere;
            dustShape.radius = 0.1f;

            FadeOut(dust);
            Grow(dust, 1.8f);
            SetupRenderer(dust, dustMaterial, 2);
            return sparks;
        }

        /// <summary>
        /// Las flechas de la lluvia: partículas con la malla de la flecha clavada. Nacen repartidas en un disco a
        /// FallHeight metros, bajan rectas con una estela dorada, se paran en el plano del suelo (el del padre, que
        /// ArcherArrowRainVfx coloca en el centro del aro) y se quedan clavadas hasta que encogen y desaparecen.
        /// El plano es del propio efecto: no depende de los colliders del nivel.
        /// </summary>
        private static ParticleSystem CreateRainArrows(Transform parent, Mesh stuckMesh, Material arrowMaterial, Material trailMaterial)
        {
            ParticleSystem system = NewSystem(parent, "Flechas", Vector3.zero);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = RainDuration;                       // ArcherArrowRainVfx.Restart lo vuelve a poner
            main.startDelay = RainWarning - FallTime;
            main.startLifetime = FallTime + StayTime;
            main.startSpeed = FallHeight / FallTime;
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = RainArrows * 2;

            // Cada flecha cae con su giro y un poco ladeada (radianes).
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = RainArrows / RainDuration;
            emission.rateOverDistance = 0f;

            // Cono sin apertura apuntando al suelo: todas bajan rectas, repartidas en el disco de su base.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = RainRadius * 0.92f;                   // ArcherArrowRainVfx.Restart lo ajusta al radio real
            shape.radiusThickness = 1f;
            shape.position = new Vector3(0f, FallHeight, 0f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            // Se paran en seco al tocar el plano del suelo y no pierden vida.
            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.AddPlane(parent);
            collision.dampen = 1f;
            collision.bounce = 0f;
            collision.lifetimeLoss = 0f;
            collision.radiusScale = 0.0001f;                      // el origen de la malla queda justo en el suelo
            collision.minKillSpeed = 0f;
            collision.sendCollisionMessages = false;

            // Desaparecen encogiendo en el último tramo de su vida.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f)));

            // Estela dorada de cada flecha mientras baja; al clavarse se recoge sola.
            ParticleSystem.TrailModule trails = system.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.05f);   // fracción de la vida de la partícula
            trails.minVertexDistance = 0.3f;
            trails.worldSpace = true;
            trails.dieWithParticles = true;
            trails.sizeAffectsWidth = false;
            trails.sizeAffectsLifetime = false;
            trails.inheritParticleColor = false;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(TrailWidth * 0.7f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(Fade(GoldPale, Gold, 0.85f));

            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = stuckMesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = false;
            renderer.sharedMaterial = arrowMaterial;
            renderer.trailMaterial = trailMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>Polvo de las flechas al clavarse: nubecitas repartidas por el disco, al ritmo de la lluvia.</summary>
        private static ParticleSystem CreateRainDust(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Polvo", new Vector3(0f, 0.12f, 0f));

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = RainDuration;
            main.startDelay = RainWarning;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(WithAlpha(DustColor, 0.5f), WithAlpha(DustColor, 0.75f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = RainArrows * 2;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = RainArrows / RainDuration;
            emission.rateOverDistance = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = RainRadius * 0.92f;
            shape.radiusThickness = 1f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.randomDirectionAmount = 1f;

            // Sube un poco, en ejes del mundo. Las tres curvas deben ser del mismo tipo (dos constantes).
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            FadeOut(system);
            Grow(system, 1.9f);
            SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>Quad plano en el suelo, apagado: lo enciende y lo coloca el script del efecto.</summary>
        private static Renderer CreateGroundQuad(Transform parent, string name, Material material, int sortingOrder)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(RainRadius * 2f / RingTextureRadius, RainRadius * 2f / RingTextureRadius, 1f);

            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = sortingOrder;

            go.SetActive(false);
            return renderer;
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = CreateChild(parent, name);
            go.transform.localPosition = localPosition;
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return system;
        }

        private static void SetupRenderer(ParticleSystem system, Material material, int sortingOrder)
        {
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void FadeOut(ParticleSystem system)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private static void Shrink(ParticleSystem system, float endScale)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endScale));
        }

        private static void Grow(ParticleSystem system, float endScale)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(endScale, AnimationCurve.Linear(0f, 1f / endScale, 1f, 1f));
        }

        /// <summary>Degradado de la cabeza a la cola de una estela: del primer color al segundo, apagándose.</summary>
        private static Gradient Fade(Color head, Color tail, float headAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 0.4f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(headAlpha, 0f), new GradientAlphaKey(headAlpha * 0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static void SetReference(Object component, string propertyName, Object value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogWarning($"[{Tag}] {component.GetType().Name} no tiene el campo '{propertyName}'.");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- Texturas y materiales

        private delegate Color PixelFunction(float u, float v);

        private static float Smooth(float from, float to, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
        }

        /// <summary>
        /// Aro de aviso: filo fino casi blanco en RingTextureRadius, resplandor rojo a los dos lados y un relleno rojo
        /// suave por dentro, algo más marcado hacia el borde.
        /// </summary>
        private static Color RingPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float offset = Mathf.Abs(d - RingTextureRadius);

            float core = Mathf.Clamp01(1f - offset / 0.03f);
            float glow = Mathf.Clamp01(1f - offset / 0.135f);
            glow *= glow;
            float fill = d < RingTextureRadius ? Mathf.Lerp(0.14f, 0.30f, Smooth(0.15f, RingTextureRadius, d)) : 0f;

            Color color = Color.Lerp(WarnRed, WarnHot, core * core);
            color.a = Mathf.Clamp01(core + glow * 0.8f + fill) * Smooth(1f, 0.985f, d);
            return color;
        }

        /// <summary>
        /// Línea de aviso: a lo ancho (v), un filo claro con resplandor rojo; a lo largo (u), entra y sale suave.
        /// </summary>
        private static Color LinePixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float core = Mathf.Clamp01(1f - across / 0.2f);
            float glow = Mathf.Clamp01(1f - across);
            glow *= glow;
            float ends = Smooth(0f, 0.05f, u) * Smooth(1f, 0.92f, u);

            Color color = Color.Lerp(WarnRed, WarnHot, core * core);
            color.a = Mathf.Clamp01(core * 0.9f + glow * 0.6f) * ends;
            return color;
        }

        /// <summary>Punto suave blanco: opaco en el centro y transparente en el borde. El color lo pone la partícula.</summary>
        private static Color SoftDotPixel(float u, float v)
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a);
        }

        /// <summary>Estela: barra blanca suave a lo ancho. El color y el desvanecido a lo largo los pone el degradado.</summary>
        private static Color TrailPixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float a = Mathf.Clamp01(1f - across);
            return new Color(1f, 1f, 1f, a * a);
        }

        /// <summary>Genera la textura con una función por píxel y la guarda como PNG. Se reescribe en cada ejecución.</summary>
        private static Texture2D WriteTexture(string path, int width, int height, PixelFunction pixel)
        {
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
            }

            var generated = new Texture2D(width, height, TextureFormat.RGBA32, false);
            generated.SetPixels(pixels);
            generated.Apply();
            File.WriteAllBytes(path, generated.EncodeToPNG());
            Object.DestroyImmediate(generated);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = !importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp ||
                               importer.filterMode != FilterMode.Bilinear || !importer.mipmapEnabled;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) Debug.LogWarning($"[{Tag}] No se pudo cargar la textura {path}.");
            return texture;
        }

        /// <summary>
        /// Material de partículas de URP, transparente y sin iluminación; con mezcla alfa o, si additive, sumando
        /// luz (chispas y estelas). Se reconfigura en cada ejecución. El color se deja en blanco: lo ponen la
        /// textura, la partícula o el script del efecto.
        /// </summary>
        private static Material WriteMaterial(string path, Texture2D texture, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogError($"[{Tag}] No encuentro el shader 'Universal Render Pipeline/Particles/Unlit'.");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);
            else material.shader = shader;

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);

            // Lo mismo que hace el Inspector con Surface Type = Transparent y Blending Mode = Alpha o Additive.
            SetFloat(material, "_Surface", 1f);
            SetFloat(material, "_Blend", additive ? 2f : 0f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_Cull", (float)CullMode.Off);
            SetFloat(material, "_AlphaClip", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);

            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }
    }
}
