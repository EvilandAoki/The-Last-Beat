using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta los efectos de los hechizos de Brasa (#63) en su prefab de modelo, siguiendo los videos de referencia y
    /// en naranja, que es su color:
    ///  - Báculo: resplandor y ascuas en el cristal, llama mientras castea y destello de rayos cuando sale un hechizo.
    ///  - Chispa: proyectil recto con estela, y destello, chispas y ascuas al llegar.
    ///  - Bola de fuego: círculo de runas en el suelo durante el casteo, bola que cae en arco, explosión con fuego,
    ///    humo y brasas, onda, marca quemada y sacudida de cámara.
    ///  - Cortina de fuego: línea de aviso durante el casteo y muro de llamas de 8 m con la base encendida, humo y
    ///    ascuas, que arde 5 s y deja la marca quemada.
    /// Genera sus texturas y materiales en VFX/Brasa y cuelga todo de "VFX_Brasa", que se suelta del modelo al empezar
    /// (DetachedEffects): lo que ya salió del báculo termina aunque Brasa muera.
    /// Lo llama BrasaModelSetup; el menú de aquí rehace solo los efectos sobre el prefab que ya existe.
    /// </summary>
    public static class BrasaVfxSetup
    {
        private const string Tag = "BrasaVfxSetup";
        private const string Title = "Brasa";
        private const string Folder = "Assets/_Project/VFX/Brasa";
        private const string RootName = "VFX_Brasa";

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú) ----------
        private static readonly Color FireWhite = new Color(1.00f, 0.96f, 0.78f, 1f);
        private static readonly Color FireYellow = new Color(1.00f, 0.84f, 0.34f, 1f);
        private static readonly Color FireOrange = new Color(1.00f, 0.48f, 0.10f, 1f);
        private static readonly Color FireRed = new Color(0.80f, 0.14f, 0.04f, 1f);
        private static readonly Color SmokeColor = new Color(0.17f, 0.13f, 0.11f, 1f);
        private static readonly Color RuneHot = new Color(1.00f, 0.95f, 0.70f, 1f);
        private static readonly Color RuneOrange = new Color(1.00f, 0.50f, 0.10f, 1f);

        // Tabla de combate (#42).
        private const float SparkRange = 10f;
        private const float FireballRadius = 3f;
        private const float CurtainLength = 8f;
        private const float CurtainSeconds = 5f;

        private const float TextureRadius = 0.86f;      // parte del quad que ocupan los círculos en sus texturas
        private const float SparkSpeed = 32f;           // m/s: cruza 6 m en menos de dos décimas, como en el video
        private const float FireballFlight = 0.55f;     // segundos del báculo al suelo
        private const float FireballArc = 2.2f;         // metros que sube la bola a mitad de camino
        private const float BlastSpawn = 0.4f;          // parte del radio de la que salen el fuego y el humo de la explosión

        [MenuItem("The Last Beat/Arte/Brasa: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BrasaModelSetup.PrefabPath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + BrasaModelSetup.PrefabPath +
                                                   ".\nEjecuta primero \"Brasa: montar el modelo\".", "Entendido");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(BrasaModelSetup.PrefabPath);
            try
            {
                if (!Mount(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, BrasaModelSetup.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos de Brasa montados en {BrasaModelSetup.PrefabPath}. Se ven en Test_47_Personajes al dar Play.");
        }

        internal static bool Mount(GameObject root)
        {
            BrasaSpellVisual brasa = root.GetComponent<BrasaSpellVisual>();
            if (brasa == null || brasa.Crystal == null)
            {
                Debug.LogError($"[{Tag}] El modelo no tiene BrasaSpellVisual con el cristal del báculo: ejecuta \"Brasa: montar el modelo\".");
                return false;
            }

            SetupUtils.EnsureFolder(Folder);
            Material glow = Make("Destello", 64, 64, ModelVfxUtils.SoftDotPixel, true);
            Material flare = Make("Rayos", 128, 128, FlarePixel, true);
            Material flame = Make("Llama", 64, 64, FlamePixel, true);
            Material fire = Make("Fuego", 64, 64, BruteVfxSetup.PuffPixel, true);
            Material smoke = Make("Humo", 64, 64, BruteVfxSetup.PuffPixel, false);
            Material rune = Make("Circulo", 512, 512, RunePixel, true);
            Material fill = Make("Relleno", 128, 128, FillPixel, false);
            Material wave = Make("Onda", 256, 256, BruteVfxSetup.WavePixel, true);
            Material scorch = Make("Quemado", 256, 256, ScorchPixel, false);
            Material strip = Make("Franja", 128, 32, StripPixel, true);
            Material stripDark = Make("FranjaQuemada", 128, 32, StripPixel, false);
            Material trail = Make("Estela", 8, 32, BruteVfxSetup.TrailPixel, true);
            if (glow == null || flare == null || flame == null || fire == null || smoke == null || rune == null || fill == null ||
                wave == null || scorch == null || strip == null || stripDark == null || trail == null) return false;

            ModelSetupUtils.DestroyNamed(root.transform, RootName);
            GameObject vfx = ModelVfxUtils.CreateChild(root.transform, RootName);
            DetachedEffects detached = vfx.AddComponent<DetachedEffects>();
            ModelVfxUtils.SetReference(detached, "owner", root.transform);

            // ---- Báculo
            Transform staffRoot = ModelVfxUtils.CreateChild(vfx.transform, "Baculo").transform;
            BrasaStaffVfx staff = vfx.AddComponent<BrasaStaffVfx>();
            ModelVfxUtils.SetReference(staff, "brasa", brasa);
            ModelVfxUtils.SetReference(staff, "glow", ModelVfxUtils.CreateQuad(staffRoot, "Resplandor", glow, 5, true));
            ModelVfxUtils.SetReference(staff, "flare", ModelVfxUtils.CreateQuad(staffRoot, "Rayos", flare, 6, true));
            ModelVfxUtils.SetReference(staff, "flame", CreateStaffFlame(staffRoot, flame));
            ModelVfxUtils.SetReference(staff, "embers", CreateStaffEmbers(staffRoot, glow));

            // ---- Chispa
            Transform sparkRoot = ModelVfxUtils.CreateChild(vfx.transform, "Chispa").transform;
            ParticleSystem sparkImpact = CreateSparkImpact(sparkRoot, glow, flare);
            GameObject boltObject = ModelVfxUtils.CreateChild(sparkRoot, "Proyectil");
            ParticleSystem boltHead = CreateHead(boltObject.transform, glow, 0.12f, 0.22f, 0.22f, 0.4f, FireWhite, FireOrange, 80);
            BrasaProjectileVfx bolt = CreateProjectile(boltObject, boltHead, 5f, trail, 0.36f, 0.14f,
                ModelVfxUtils.Fade(FireWhite, FireOrange, 0.95f), sparkImpact);
            BrasaSparkVfx spark = vfx.AddComponent<BrasaSparkVfx>();
            ModelVfxUtils.SetReference(spark, "brasa", brasa);
            ModelVfxUtils.SetReference(spark, "bolt", bolt);
            SetupUtils.SetFloat(spark, "range", SparkRange);
            SetupUtils.SetFloat(spark, "boltSpeed", SparkSpeed);

            // ---- Bola de fuego
            Transform fireballRoot = ModelVfxUtils.CreateChild(vfx.transform, "BolaDeFuego").transform;
            Transform blastRoot = ModelVfxUtils.CreateChild(fireballRoot, "Explosion").transform;
            GameObject ballObject = ModelVfxUtils.CreateChild(fireballRoot, "Bola");
            ParticleSystem ballHead = CreateHead(ballObject.transform, fire, 0.3f, 0.55f, 0.5f, 0.95f, FireYellow, FireRed, 96);
            BrasaProjectileVfx ball = CreateProjectile(ballObject, ballHead, 7f, trail, 0.7f, 0.3f,
                ModelVfxUtils.Fade(FireYellow, FireRed, 0.9f), null);
            BrasaFireballVfx fireball = vfx.AddComponent<BrasaFireballVfx>();
            ModelVfxUtils.SetReference(fireball, "brasa", brasa);
            ModelVfxUtils.SetReference(fireball, "marker", ModelVfxUtils.CreateQuad(fireballRoot, "Circulo", rune, -2, true));
            ModelVfxUtils.SetReference(fireball, "markerFill", ModelVfxUtils.CreateQuad(fireballRoot, "CirculoRelleno", fill, -3, true));
            ModelVfxUtils.SetReference(fireball, "ball", ball);
            ModelVfxUtils.SetReference(fireball, "blastRoot", blastRoot);
            ModelVfxUtils.SetReference(fireball, "scorch", ModelVfxUtils.CreateQuad(blastRoot, "Quemado", scorch, -4, true));
            ModelVfxUtils.SetReference(fireball, "blastGlow", ModelVfxUtils.CreateQuad(blastRoot, "Resplandor", glow, -1, true));
            ModelVfxUtils.SetReference(fireball, "shockwave", ModelVfxUtils.CreateQuad(blastRoot, "Onda", wave, 0, true));
            ModelVfxUtils.SetReference(fireball, "burst", CreateExplosion(blastRoot, fire, smoke, glow));
            SetupUtils.SetFloat(fireball, "radius", FireballRadius);
            SetupUtils.SetFloat(fireball, "flightSeconds", FireballFlight);
            SetupUtils.SetFloat(fireball, "arcHeight", FireballArc);
            SetupUtils.SetFloat(fireball, "textureRadius", TextureRadius);
            SetupUtils.SetFloat(fireball, "blastSpawn", BlastSpawn);

            // ---- Cortina de fuego
            Transform curtainRoot = ModelVfxUtils.CreateChild(vfx.transform, "CortinaDeFuego").transform;
            Transform fireRoot = ModelVfxUtils.CreateChild(curtainRoot, "Fuego").transform;
            BrasaFireCurtainVfx curtain = vfx.AddComponent<BrasaFireCurtainVfx>();
            ModelVfxUtils.SetReference(curtain, "brasa", brasa);
            ModelVfxUtils.SetReference(curtain, "warningLine", CreateStrip(curtainRoot, "LineaAviso", strip, -2));
            ModelVfxUtils.SetReference(curtain, "scorchLine", CreateStrip(curtainRoot, "FranjaQuemada", stripDark, -4));
            ModelVfxUtils.SetReference(curtain, "glowLine", CreateStrip(curtainRoot, "FranjaResplandor", strip, -3));
            ModelVfxUtils.SetReference(curtain, "coreLine", CreateStrip(curtainRoot, "FranjaEncendida", strip, -1));
            ModelVfxUtils.SetReference(curtain, "fireRoot", fireRoot);
            ModelVfxUtils.SetReference(curtain, "flames", CreateWall(fireRoot, flame, fire, smoke, glow));
            ModelVfxUtils.SetReference(curtain, "ignition", CreateIgnition(fireRoot, flame));
            SetupUtils.SetFloat(curtain, "length", CurtainLength);
            SetupUtils.SetFloat(curtain, "duration", CurtainSeconds);
            SetupUtils.SetFloat(curtain, "designLength", CurtainLength);
            return true;
        }

        private static Material Make(string name, int width, int height, ModelVfxUtils.PixelFunction pixel, bool additive)
        {
            Texture2D texture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_Brasa" + name + ".png", width, height, pixel);
            return texture == null ? null : ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_Brasa" + name + ".mat", texture, additive);
        }

        // ---------------------------------------------------------------- Piezas comunes

        /// <summary>Color a lo largo de la vida de una llama: nace en hot, pasa por mid y se apaga en end.</summary>
        private static void Burn(ParticleSystem system, Color hot, Color mid, Color end, float peakAlpha)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(hot, 0f), new GradientColorKey(mid, 0.45f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.12f), new GradientAlphaKey(peakAlpha * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        /// <summary>Sube en ejes del mundo, con algo de deriva hacia los lados. Las tres curvas son del mismo tipo (dos constantes).</summary>
        private static void Rise(ParticleSystem system, float minSpeed, float maxSpeed, float drift)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            velocity.y = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(-drift, drift);
        }

        /// <summary>Sistema siempre en marcha y sin emisión: sus partículas las suelta un script con Emit.</summary>
        private static ParticleSystem.MainModule Manual(ParticleSystem system, int maxParticles)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            return main;
        }

        /// <summary>Tanda única que sale con Play, sin repetirse.</summary>
        private static ParticleSystem.MainModule OneShot(ParticleSystem system, float duration, int count)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = duration;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            ModelVfxUtils.SingleBurst(system, count);
            return main;
        }

        /// <summary>Una sola partícula grande que se abre y se apaga en un instante.</summary>
        private static ParticleSystem CreateFlash(Transform parent, string name, Material material, float size, float seconds, Color color, int sortingOrder)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, name, Vector3.zero);
            ParticleSystem.MainModule main = OneShot(system, 0.3f, 1);
            main.startLifetime = seconds;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = new ParticleSystem.MinMaxGradient(color);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 1.6f);
            ModelVfxUtils.SetupRenderer(system, material, sortingOrder);
            return system;
        }

        /// <summary>Brasas o chispas que saltan en todas direcciones, caen un poco y se apagan.</summary>
        private static ParticleSystem CreateEmberBurst(Transform parent, string name, Material material, int count, float minLife, float maxLife,
            float minSpeed, float maxSpeed, float minSize, float maxSize, float gravity, Vector3 localPosition)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, name, localPosition);
            ParticleSystem.MainModule main = OneShot(system, 0.5f, count);
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(FireWhite, FireOrange);
            main.gravityModifier = gravity;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Shrink(system, 0.25f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            return system;
        }

        // ---------------------------------------------------------------- Proyectiles

        /// <summary>
        /// Partículas de la cabeza de un proyectil, hijas suyas: BrasaProjectileVfx las va soltando por donde pasa, y
        /// cada una se queda en su sitio, encoge y se apaga.
        /// </summary>
        private static ParticleSystem CreateHead(Transform projectile, Material material, float minLife, float maxLife,
            float minSize, float maxSize, Color hot, Color cool, int maxParticles)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(projectile, "Cabeza", Vector3.zero);
            ParticleSystem.MainModule main = Manual(system, maxParticles);
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            Burn(system, hot, Color.Lerp(hot, cool, 0.6f), cool, 0.9f);
            ModelVfxUtils.Shrink(system, 0.25f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            return system;
        }

        /// <summary>Le pone al objeto del proyectil la estela y BrasaProjectileVfx, con las partículas de su cabeza y su impacto.</summary>
        private static BrasaProjectileVfx CreateProjectile(GameObject go, ParticleSystem head, float headPerMetre, Material trailMaterial,
            float trailWidth, float trailSeconds, Gradient trailColors, ParticleSystem impact)
        {
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = trailSeconds;
            trail.minVertexDistance = 0.12f;
            trail.widthMultiplier = trailWidth;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = trailColors;
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCapVertices = 0;
            trail.sharedMaterial = trailMaterial;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.sortingOrder = 3;

            BrasaProjectileVfx projectile = go.AddComponent<BrasaProjectileVfx>();
            ModelVfxUtils.SetReference(projectile, "trail", trail);
            ModelVfxUtils.SetReference(projectile, "head", head);
            ModelVfxUtils.SetReference(projectile, "impact", impact);
            SetupUtils.SetFloat(projectile, "headPerMetre", headPerMetre);
            return projectile;
        }

        // ---------------------------------------------------------------- Báculo

        /// <summary>Llama del casteo: lenguas de fuego que nacen en el cristal, suben y se afinan.</summary>
        private static ParticleSystem CreateStaffFlame(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "Llama", Vector3.zero);
            ParticleSystem.MainModule main = Manual(system, 64);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            Rise(system, 1f, 2f, 0.25f);
            Burn(system, FireYellow, FireOrange, FireRed, 0.75f);
            ModelVfxUtils.Shrink(system, 0.3f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            system.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.35f, 0f);   // la base de la llama, en el cristal
            return system;
        }

        /// <summary>Ascuas del cristal: puntos que suben despacio y se apagan.</summary>
        private static ParticleSystem CreateStaffEmbers(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "Ascuas", Vector3.zero);
            ParticleSystem.MainModule main = Manual(system, 40);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(FireWhite, FireOrange);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            Rise(system, 0.5f, 1.4f, 0.3f);
            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Shrink(system, 0.3f);
            ModelVfxUtils.SetupRenderer(system, material, 5);
            return system;
        }

        // ---------------------------------------------------------------- Chispa

        /// <summary>
        /// Impacto de la Chispa: chispas que saltan del punto, con tres hijos que salen a la vez: el destello de
        /// rayos, un resplandor redondo y unas ascuas que se quedan flotando. Lo lanza el proyectil al llegar.
        /// </summary>
        private static ParticleSystem CreateSparkImpact(Transform parent, Material glow, Material flare)
        {
            ParticleSystem sparks = CreateEmberBurst(parent, "Impacto", glow, 22, 0.2f, 0.45f, 3f, 9f, 0.07f, 0.16f, 0.9f, Vector3.zero);
            CreateFlash(sparks.transform, "Rayos", flare, 1.5f, 0.16f, FireWhite, 6);
            CreateFlash(sparks.transform, "Resplandor", glow, 1.2f, 0.26f, ModelVfxUtils.WithAlpha(FireOrange, 0.8f), 5);

            ParticleSystem embers = CreateEmberBurst(sparks.transform, "Ascuas", glow, 9, 0.6f, 1.1f, 0.3f, 1.3f, 0.05f, 0.1f, 0f, Vector3.zero);
            Rise(embers, 0.3f, 0.9f, 0.2f);
            return sparks;
        }

        // ---------------------------------------------------------------- Bola de fuego

        /// <summary>
        /// Explosión: bolas de fuego que se abren desde el centro y se apagan, con cuatro hijos que salen con ellas:
        /// el humo oscuro que queda, rescoldos que siguen brillando dentro del humo, brasas que saltan y el destello.
        /// BrasaFireballVfx ajusta el radio de salida al de la explosión.
        /// </summary>
        private static ParticleSystem CreateExplosion(Transform parent, Material fire, Material smoke, Material glow)
        {
            ParticleSystem balls = ModelVfxUtils.NewSystem(parent, "Fuego", new Vector3(0f, 0.4f, 0f));
            ParticleSystem.MainModule main = OneShot(balls, 1f, 22);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            Dome(balls, FireballRadius * BlastSpawn);
            BruteVfxSetup.Drag(balls, 3f);
            Burn(balls, FireWhite, FireYellow, FireOrange, 0.9f);
            ModelVfxUtils.Grow(balls, 1.5f);
            ModelVfxUtils.SetupRenderer(balls, fire, 3);

            ParticleSystem clouds = ModelVfxUtils.NewSystem(balls.transform, "Humo", new Vector3(0f, 0.2f, 0f));
            ParticleSystem.MainModule cloudMain = OneShot(clouds, 1f, 16);
            cloudMain.startDelay = 0.12f;
            cloudMain.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            cloudMain.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            cloudMain.startSize = new ParticleSystem.MinMaxCurve(2f, 3.2f);
            cloudMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cloudMain.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(SmokeColor, 0.6f), ModelVfxUtils.WithAlpha(SmokeColor, 0.8f));
            Dome(clouds, FireballRadius * BlastSpawn);
            BruteVfxSetup.Drag(clouds, 2f);
            BruteVfxSetup.RiseSlowly(clouds, 0.5f, 1.2f);
            ModelVfxUtils.FadeOut(clouds);
            ModelVfxUtils.Grow(clouds, 1.6f);
            ModelVfxUtils.SetupRenderer(clouds, smoke, 2);

            ParticleSystem coals = ModelVfxUtils.NewSystem(balls.transform, "Rescoldos", new Vector3(0f, 0.3f, 0f));
            ParticleSystem.MainModule coalMain = OneShot(coals, 1f, 14);
            coalMain.startDelay = 0.3f;
            coalMain.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            coalMain.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            coalMain.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            coalMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            coalMain.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            Dome(coals, FireballRadius * 0.6f);
            BruteVfxSetup.RiseSlowly(coals, 0.4f, 1f);
            Burn(coals, FireYellow, FireOrange, FireRed, 0.7f);
            ModelVfxUtils.SetupRenderer(coals, fire, 4);

            ParticleSystem embers = CreateEmberBurst(balls.transform, "Brasas", glow, 34, 0.9f, 1.9f, 2f, 7f, 0.07f, 0.16f, 0.5f, Vector3.zero);
            ParticleSystem.ShapeModule emberShape = embers.shape;
            emberShape.shapeType = ParticleSystemShapeType.Cone;
            emberShape.angle = 50f;
            emberShape.radius = 0.8f;
            emberShape.rotation = new Vector3(-90f, 0f, 0f);

            CreateFlash(balls.transform, "Destello", glow, FireballRadius * 2.4f, 0.2f, ModelVfxUtils.WithAlpha(FireWhite, 0.9f), 5);
            return balls;
        }

        /// <summary>Salida en media esfera hacia arriba, desde el suelo.</summary>
        private static void Dome(ParticleSystem system, float radius)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        // ---------------------------------------------------------------- Cortina de fuego

        /// <summary>
        /// Franja tumbada en el suelo (LineRenderer de dos puntos en el mundo), apagada: BrasaFireCurtainVfx le da los
        /// puntos, el ancho y el color.
        /// </summary>
        private static LineRenderer CreateStrip(Transform parent, string name, Material material, int sortingOrder)
        {
            LineRenderer line = BruteVfxSetup.CreateLine(parent, material);
            line.gameObject.name = name;
            line.sortingOrder = sortingOrder;
            return line;
        }

        /// <summary>Caja larga y estrecha de la que salen las partículas del muro: 8 m por el eje X del padre.</summary>
        private static void AlongLine(ParticleSystem system, float thickness)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(CurtainLength, 0.05f, thickness);
        }

        /// <summary>
        /// Muro de llamas, en bucle: lenguas de fuego que suben y se afinan, con tres hijos que arrancan y paran con
        /// ellas: un núcleo de bolas claras pegado al suelo, humo por encima y ascuas. Emite solo mientras
        /// BrasaFireCurtainVfx lo tiene encendido.
        /// </summary>
        private static ParticleSystem CreateWall(Transform parent, Material flame, Material fire, Material smoke, Material glow)
        {
            ParticleSystem flames = ModelVfxUtils.NewSystem(parent, "Llamas", Vector3.zero);
            ParticleSystem.MainModule main = Looping(flames, 240, 130f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            AlongLine(flames, 0.35f);
            Rise(flames, 0.9f, 1.8f, 0.2f);
            Burn(flames, FireYellow, FireOrange, FireRed, 0.55f);
            ModelVfxUtils.Shrink(flames, 0.4f);
            ModelVfxUtils.SetupRenderer(flames, flame, 3);
            flames.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.4f, 0f);   // la base de cada llama, en el suelo

            ParticleSystem core = ModelVfxUtils.NewSystem(flames.transform, "Nucleo", new Vector3(0f, 0.25f, 0f));
            ParticleSystem.MainModule coreMain = Looping(core, 84, 60f);
            coreMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            coreMain.startSpeed = 0f;
            coreMain.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            coreMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            coreMain.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            AlongLine(core, 0.2f);
            Rise(core, 0.3f, 0.8f, 0.1f);
            Burn(core, FireWhite, FireYellow, FireOrange, 0.32f);
            ModelVfxUtils.Shrink(core, 0.6f);
            ModelVfxUtils.SetupRenderer(core, fire, 4);

            ParticleSystem clouds = ModelVfxUtils.NewSystem(flames.transform, "Humo", new Vector3(0f, 0.9f, 0f));
            ParticleSystem.MainModule cloudMain = Looping(clouds, 32, 9f);
            cloudMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            cloudMain.startSpeed = 0f;
            cloudMain.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            cloudMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cloudMain.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(SmokeColor, 0.2f), ModelVfxUtils.WithAlpha(SmokeColor, 0.32f));
            AlongLine(clouds, 0.5f);
            Rise(clouds, 0.9f, 1.7f, 0.25f);
            ModelVfxUtils.FadeOut(clouds);
            ModelVfxUtils.Grow(clouds, 1.7f);
            ModelVfxUtils.SetupRenderer(clouds, smoke, 2);

            ParticleSystem embers = ModelVfxUtils.NewSystem(flames.transform, "Ascuas", new Vector3(0f, 0.3f, 0f));
            ParticleSystem.MainModule emberMain = Looping(embers, 56, 22f);
            emberMain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
            emberMain.startSpeed = 0f;
            emberMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            emberMain.startColor = new ParticleSystem.MinMaxGradient(FireWhite, FireOrange);
            AlongLine(embers, 0.5f);
            Rise(embers, 1.2f, 2.6f, 0.4f);
            ModelVfxUtils.FadeOut(embers);
            ModelVfxUtils.Shrink(embers, 0.3f);
            ModelVfxUtils.SetupRenderer(embers, glow, 5);
            return flames;
        }

        /// <summary>Sistema en bucle que emite a ritmo fijo mientras está en marcha (Play y Stop los da el script).</summary>
        private static ParticleSystem.MainModule Looping(ParticleSystem system, int maxParticles, float perSecond)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = perSecond;
            emission.rateOverDistance = 0f;
            return main;
        }

        /// <summary>Fogonazo al encenderse la cortina: una tanda de llamas altas por toda la línea, que sube deprisa.</summary>
        private static ParticleSystem CreateIgnition(Transform parent, Material flame)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "Fogonazo", Vector3.zero);
            ParticleSystem.MainModule main = OneShot(system, 0.6f, 44);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            AlongLine(system, 0.3f);
            Rise(system, 2.4f, 4f, 0.2f);
            Burn(system, FireWhite, FireYellow, FireOrange, 0.6f);
            ModelVfxUtils.Shrink(system, 0.3f);
            ModelVfxUtils.SetupRenderer(system, flame, 4);
            system.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.4f, 0f);
            return system;
        }

        // ---------------------------------------------------------------- Texturas propias

        private static float Band(float d, float radius, float width)
        {
            return Mathf.Clamp01(1f - Mathf.Abs(d - radius) / width);
        }

        /// <summary>Número fijo entre 0 y 1 para cada casilla del anillo de runas.</summary>
        private static float Hash(float cell)
        {
            return Mathf.Repeat(Mathf.Sin(cell * 12.9898f + 4.137f) * 437.585f, 1f);
        }

        private static float DistanceToSegment(float x, float y, Vector2 start, Vector2 end)
        {
            Vector2 point = new Vector2(x, y);
            Vector2 along = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, along) / along.sqrMagnitude);
            return Vector2.Distance(point, start + along * t);
        }

        /// <summary>Distancia al triángulo inscrito en ese radio, con una punta en ese ángulo (en grados).</summary>
        private static float DistanceToTriangle(float x, float y, float radius, float firstAngle)
        {
            float distance = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float a = (firstAngle + i * 120f) * Mathf.Deg2Rad;
                float b = (firstAngle + (i + 1) * 120f) * Mathf.Deg2Rad;
                distance = Mathf.Min(distance, DistanceToSegment(x, y,
                    new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius));
            }

            return distance;
        }

        /// <summary>
        /// Círculo de runas de la Bola de fuego: dos aros por fuera con una banda de marcas entre ellos, un aro
        /// interior con dos triángulos cruzados y un aro pequeño en el centro. Trazo casi blanco con resplandor naranja.
        /// El aro de fuera cae en TextureRadius, como en los avisos redondos.
        /// </summary>
        private static Color RunePixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);

            const float second = TextureRadius - 0.115f;
            const float third = TextureRadius - 0.36f;
            float core = Mathf.Max(Mathf.Max(Band(d, TextureRadius, 0.018f), Band(d, second, 0.013f)),
                Mathf.Max(Band(d, third, 0.013f), Band(d, 0.15f, 0.011f)));

            // Banda de marcas: 28 casillas, cada una con un trazo radial de su largo y algunas con un travesaño.
            const int cells = 28;
            float f = (angle / (Mathf.PI * 2f) + 0.5f) * cells;
            float cell = Mathf.Floor(f);
            float across = Mathf.Abs(f - cell - 0.5f) * (Mathf.PI * 2f / cells) * d;
            float h1 = Hash(cell);
            float h2 = Hash(cell + 57f);
            float middle = second + 0.0575f;
            float low = middle - 0.018f - 0.028f * h1;
            float high = middle + 0.018f + 0.028f * h2;
            float tick = Mathf.Clamp01(1f - across / 0.011f) * ModelVfxUtils.Smooth(low - 0.006f, low, d) * ModelVfxUtils.Smooth(high + 0.006f, high, d);
            float bar = h1 > 0.45f ? Band(d, middle + (h2 - 0.5f) * 0.04f, 0.009f) * ModelVfxUtils.Smooth(0.03f, 0.022f, across) : 0f;
            core = Mathf.Max(core, Mathf.Max(tick, bar));

            float triangle = DistanceToTriangle(x, y, third, 90f);
            float inverted = DistanceToTriangle(x, y, third, 270f);
            core = Mathf.Max(core, Mathf.Clamp01(1f - triangle / 0.012f));
            core = Mathf.Max(core, Mathf.Clamp01(1f - inverted / 0.010f) * 0.6f);

            float glow = Mathf.Max(Band(d, TextureRadius, 0.10f) * Band(d, TextureRadius, 0.10f) * 0.8f,
                Band(d, second, 0.07f) * Band(d, second, 0.07f) * 0.55f);
            glow = Mathf.Max(glow, Band(d, third, 0.07f) * Band(d, third, 0.07f) * 0.5f);
            float nearTriangle = Mathf.Clamp01(1f - triangle / 0.05f);
            glow = Mathf.Max(glow, nearTriangle * nearTriangle * 0.4f);

            Color color = Color.Lerp(RuneOrange, RuneHot, core * core);
            color.a = Mathf.Clamp01(core + glow * 0.75f) * ModelVfxUtils.Smooth(1f, 0.985f, d);
            return color;
        }

        /// <summary>Relleno del círculo: disco blanco translúcido, más marcado hacia el borde. El color lo pone el script.</summary>
        private static Color FillPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float inside = ModelVfxUtils.Smooth(TextureRadius, TextureRadius - 0.03f, d);
            return new Color(1f, 1f, 1f, inside * Mathf.Lerp(0.35f, 1f, ModelVfxUtils.Smooth(0.15f, TextureRadius, d)));
        }

        /// <summary>Destello de rayos: centro encendido, cuatro rayos largos en cruz y cuatro cortos en diagonal.</summary>
        private static Color FlarePixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);

            float centre = Mathf.Clamp01(1f - d / 0.55f);
            centre = centre * centre * centre;

            const float diagonal = 0.70710678f;
            float xr = (x + y) * diagonal;
            float yr = (y - x) * diagonal;
            float rays = Mathf.Max(Mathf.Max(Beam(x, y, 0.05f, 0.98f), Beam(y, x, 0.05f, 0.98f)),
                Mathf.Max(Beam(xr, yr, 0.035f, 0.6f), Beam(yr, xr, 0.035f, 0.6f)) * 0.7f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(centre + rays) * ModelVfxUtils.Smooth(1f, 0.9f, d));
        }

        /// <summary>Un rayo del destello a lo largo de un eje: fino a lo ancho y apagándose hacia la punta.</summary>
        private static float Beam(float along, float across, float width, float length)
        {
            float thin = Mathf.Clamp01(1f - Mathf.Abs(across) / width);
            float reach = Mathf.Clamp01(1f - Mathf.Abs(along) / length);
            return thin * thin * reach * Mathf.Sqrt(reach);
        }

        /// <summary>Lengua de fuego: gota redonda por abajo y en punta por arriba, algo torcida, con el borde suave.</summary>
        private static Color FlamePixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float width = 0.72f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(v), 0.62f)), 0.85f);
            float lean = 0.10f * Mathf.Sin(v * 5f) * v;
            float r = Mathf.Clamp01(Mathf.Abs(x - lean) / Mathf.Max(width, 0.0001f));
            float body = Mathf.Pow(1f - r * r, 1.5f);
            return new Color(1f, 1f, 1f, body * ModelVfxUtils.Smooth(0f, 0.12f, v) * ModelVfxUtils.Smooth(1f, 0.86f, v));
        }

        /// <summary>Marca quemada de la explosión: mancha de borde irregular, más cargada en el centro. El tono lo pone el script.</summary>
        private static Color ScorchPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float edge = 0.82f + 0.04f * Mathf.Sin(angle * 3f + 0.6f) + 0.025f * Mathf.Sin(angle * 7f + 2.1f) + 0.015f * Mathf.Sin(angle * 13f + 4f);
            float patches = 0.8f + 0.2f * Mathf.Sin(x * 9f + 1.3f) * Mathf.Sin(y * 7f + 0.4f) + 0.1f * Mathf.Sin(x * 17f - y * 13f + 2f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(ModelVfxUtils.Smooth(edge, edge - 0.42f, d) * patches));
        }

        /// <summary>Franja para las líneas del suelo: filo encendido con resplandor a lo ancho (v) y puntas suaves a lo largo (u). Blanca: el color lo pone el script.</summary>
        private static Color StripPixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float core = Mathf.Clamp01(1f - across / 0.22f);
            float glow = Mathf.Clamp01(1f - across);
            glow *= glow;
            float ends = ModelVfxUtils.Smooth(0f, 0.06f, u) * ModelVfxUtils.Smooth(1f, 0.94f, u);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(core + glow * 0.7f) * ends);
        }
    }
}
