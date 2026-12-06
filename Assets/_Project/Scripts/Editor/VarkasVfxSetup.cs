using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta los efectos de los ataques de Varkas (K4) en su prefab de modelo, siguiendo los videos de referencia:
    ///  - Barrido: media luna roja que se dibuja de un lado al otro, tajo, chispas y marca quemada.
    ///  - Lanzada: línea roja de aviso, polvo de la embestida y grietas donde se clava la alabarda.
    ///  - Orden de silencio: anillo oscuro que crece por el suelo y resplandor morado en la hoja.
    ///  - Salto: círculo de aviso, onda, grietas, polvo y escombros al caer.
    ///  - Cambio de fase: ondas rojas y brasas desde la contera.
    ///  - Estela de la alabarda en el Barrido, la Lanzada y el Salto.
    /// Genera sus texturas y materiales en VFX/Varkas (las formas comunes salen de las mismas funciones que las del
    /// bruto) y cuelga todo de "VFX_Varkas", que se suelta del modelo al empezar (DetachedEffects).
    /// Lo llama VarkasModelSetup; el menú de aquí rehace solo los efectos sobre el prefab que ya existe.
    /// </summary>
    public static class VarkasVfxSetup
    {
        private const string Tag = "VarkasVfxSetup";
        private const string Title = "Varkas";
        private const string Folder = "Assets/_Project/VFX/Varkas";
        private const string RootName = "VFX_Varkas";

        private static readonly Color WarnRed = new Color(1.00f, 0.14f, 0.10f, 1f);
        private static readonly Color DustColor = new Color(0.74f, 0.64f, 0.50f, 1f);
        private static readonly Color SparkHot = new Color(1.00f, 0.95f, 0.80f, 1f);
        private static readonly Color SparkRed = new Color(1.00f, 0.35f, 0.15f, 1f);
        private static readonly Color TrailHead = new Color(1.00f, 0.95f, 0.92f, 1f);
        private static readonly Color TrailTail = new Color(1.00f, 0.22f, 0.16f, 1f);

        // Tabla de combate (#42).
        private const float SweepRadius = 4.5f;
        private const float SweepInnerRadius = 1.2f;
        private const float LungeDistance = 9f;
        private const float SilenceRadius = 9f;
        private const float SilenceSeconds = 1.5f;
        private const float LeapRadius = 3f;

        private const float TextureRadius = 0.86f;      // parte del quad que ocupan los círculos en sus texturas
        private const float TrailWidth = 0.95f;
        private const float TrailSeconds = 0.2f;

        [MenuItem("The Last Beat/Arte/Varkas: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(VarkasModelSetup.PrefabPath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + VarkasModelSetup.PrefabPath +
                                                   ".\nEjecuta primero \"Varkas: montar el modelo\".", "Entendido");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(VarkasModelSetup.PrefabPath);
            try
            {
                if (!Mount(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, VarkasModelSetup.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos de Varkas montados en {VarkasModelSetup.PrefabPath}. Se ven en Test_47_Personajes al dar Play.");
        }

        internal static bool Mount(GameObject root)
        {
            VarkasAttackVisual varkas = root.GetComponent<VarkasAttackVisual>();
            Animator animator = root.GetComponent<Animator>();
            if (varkas == null || animator == null || varkas.Blade == null || varkas.BladeTip == null)
            {
                Debug.LogError($"[{Tag}] El modelo no tiene VarkasAttackVisual con la hoja y la punta de la alabarda: ejecuta \"Varkas: montar el modelo\".");
                return false;
            }

            Transform hand = ModelSetupUtils.FindDeep(root.transform, ":RightHand");

            SetupUtils.EnsureFolder(Folder);
            Material ring = Make("Aro", 256, 256, BruteVfxSetup.RingPixel, false);
            Material fill = Make("Relleno", 128, 128, BruteVfxSetup.FillPixel, false);
            Material crescent = Make("MediaLuna", 256, 256, CrescentPixel, false);
            Material slash = Make("Tajo", 256, 256, SlashPixel, true);
            Material scorch = Make("Quemado", 256, 256, ScorchPixel, false);
            Material wave = Make("Onda", 256, 256, BruteVfxSetup.WavePixel, true);
            Material darkWave = Make("OndaOscura", 256, 256, BruteVfxSetup.WavePixel, false);
            Material cracks = Make("Grietas", 512, 512, BruteVfxSetup.FloorCracksPixel, false);
            Material line = Make("Linea", 128, 32, BruteVfxSetup.LinePixel, false);
            Material dust = Make("Polvo", 64, 64, BruteVfxSetup.PuffPixel, false);
            Material glow = Make("Destello", 64, 64, ModelVfxUtils.SoftDotPixel, true);
            Material rock = Make("Roca", 32, 32, BruteVfxSetup.RockPixel, false);
            Material trail = Make("Estela", 8, 32, BruteVfxSetup.TrailPixel, true);
            if (ring == null || fill == null || crescent == null || slash == null || scorch == null || wave == null || darkWave == null ||
                cracks == null || line == null || dust == null || glow == null || rock == null || trail == null) return false;

            ModelSetupUtils.DestroyNamed(root.transform, RootName);
            GameObject vfx = ModelVfxUtils.CreateChild(root.transform, RootName);
            DetachedEffects detached = vfx.AddComponent<DetachedEffects>();
            ModelVfxUtils.SetReference(detached, "owner", root.transform);

            // ---- Barrido
            Transform sweepRoot = ModelVfxUtils.CreateChild(vfx.transform, "Barrido").transform;
            VarkasSweepVfx sweep = vfx.AddComponent<VarkasSweepVfx>();
            ModelVfxUtils.SetReference(sweep, "varkas", varkas);
            ModelVfxUtils.SetReference(sweep, "outerArc", CreateArc(sweepRoot, "ArcoFuera", line));
            ModelVfxUtils.SetReference(sweep, "innerArc", CreateArc(sweepRoot, "ArcoDentro", line));
            ModelVfxUtils.SetReference(sweep, "fill", ModelVfxUtils.CreateQuad(sweepRoot, "MediaLuna", crescent, -3, true));
            ModelVfxUtils.SetReference(sweep, "scorch", ModelVfxUtils.CreateQuad(sweepRoot, "Quemado", scorch, -4, true));
            ModelVfxUtils.SetReference(sweep, "slash", ModelVfxUtils.CreateQuad(sweepRoot, "Tajo", slash, 0, true));
            ModelVfxUtils.SetReference(sweep, "sparks", CreateSparks(sweepRoot, "Chispas", glow, 26, SparkHot, SparkRed));
            SetupUtils.SetFloat(sweep, "radius", SweepRadius);
            SetupUtils.SetFloat(sweep, "innerRadius", SweepInnerRadius);
            SetupUtils.SetFloat(sweep, "textureRadius", TextureRadius);

            // ---- Lanzada
            Transform lungeRoot = ModelVfxUtils.CreateChild(vfx.transform, "Lanzada").transform;
            Transform plantRoot = ModelVfxUtils.CreateChild(lungeRoot, "Clavado").transform;
            ParticleSystem plantBurst = CreateDustBurst(plantRoot, "Polvo", dust, 14, 2.5f, 5f, 0.5f, 0.9f, 0.3f);
            BruteVfxSetup.CreateRocks(plantBurst.transform, "Escombros", rock, 9, new Vector3(-90f, 0f, 0f), 40f, 0.2f, 3f, 6f);
            VarkasLungeVfx lunge = vfx.AddComponent<VarkasLungeVfx>();
            ModelVfxUtils.SetReference(lunge, "varkas", varkas);
            ModelVfxUtils.SetReference(lunge, "lane", BruteVfxSetup.CreateLine(lungeRoot, line));
            ModelVfxUtils.SetReference(lunge, "dashDust", BruteVfxSetup.CreateTrailDust(lungeRoot, dust));
            ModelVfxUtils.SetReference(lunge, "plantRoot", plantRoot);
            ModelVfxUtils.SetReference(lunge, "plantCracks", ModelVfxUtils.CreateQuad(plantRoot, "Grietas", cracks, -1, true));
            ModelVfxUtils.SetReference(lunge, "plantBurst", plantBurst);
            SetupUtils.SetFloat(lunge, "distance", LungeDistance);

            // ---- Orden de silencio
            Transform silenceRoot = ModelVfxUtils.CreateChild(vfx.transform, "Silencio").transform;
            VarkasSilenceVfx silence = vfx.AddComponent<VarkasSilenceVfx>();
            ModelVfxUtils.SetReference(silence, "varkas", varkas);
            ModelVfxUtils.SetReference(silence, "echo", ModelVfxUtils.CreateQuad(silenceRoot, "Eco", darkWave, -3, true));
            ModelVfxUtils.SetReference(silence, "ring", ModelVfxUtils.CreateQuad(silenceRoot, "Anillo", darkWave, -2, true));
            ModelVfxUtils.SetReference(silence, "ringGlow", ModelVfxUtils.CreateQuad(silenceRoot, "AnilloBrillo", wave, -1, true));
            ModelVfxUtils.SetReference(silence, "bladeGlow", ModelVfxUtils.CreateQuad(silenceRoot, "ResplandorHoja", glow, 5, true));
            SetupUtils.SetFloat(silence, "maxRadius", SilenceRadius);
            SetupUtils.SetFloat(silence, "growSeconds", SilenceSeconds);
            SetupUtils.SetFloat(silence, "textureRadius", TextureRadius);

            // ---- Salto
            Transform leapRoot = ModelVfxUtils.CreateChild(vfx.transform, "Salto").transform;
            Transform impactRoot = ModelVfxUtils.CreateChild(leapRoot, "Impacto").transform;
            VarkasLeapVfx leap = vfx.AddComponent<VarkasLeapVfx>();
            ModelVfxUtils.SetReference(leap, "varkas", varkas);
            ModelVfxUtils.SetReference(leap, "warningRing", ModelVfxUtils.CreateQuad(leapRoot, "AvisoAro", ring, -2, true));
            ModelVfxUtils.SetReference(leap, "warningFill", ModelVfxUtils.CreateQuad(leapRoot, "AvisoRelleno", fill, -3, true));
            ModelVfxUtils.SetReference(leap, "impactRoot", impactRoot);
            ModelVfxUtils.SetReference(leap, "cracks", ModelVfxUtils.CreateQuad(impactRoot, "Grietas", cracks, -1, true));
            ModelVfxUtils.SetReference(leap, "shockwave", ModelVfxUtils.CreateQuad(impactRoot, "Onda", wave, 0, true));
            ModelVfxUtils.SetReference(leap, "burst", BruteVfxSetup.CreateSmashBurst(impactRoot, dust, rock, glow));
            SetupUtils.SetFloat(leap, "radius", LeapRadius);
            SetupUtils.SetFloat(leap, "ringTextureRadius", TextureRadius);

            // ---- Cambio de fase
            Transform phaseRoot = ModelVfxUtils.CreateChild(vfx.transform, "Fase").transform;
            VarkasPhaseVfx phase = vfx.AddComponent<VarkasPhaseVfx>();
            ModelVfxUtils.SetReference(phase, "varkas", varkas);
            ModelVfxUtils.SetReference(phase, "shockwave", ModelVfxUtils.CreateQuad(phaseRoot, "Onda", wave, 0, true));
            ModelVfxUtils.SetReference(phase, "embers", CreateEmbers(phaseRoot, glow));
            ModelVfxUtils.SetReference(phase, "hand", hand);
            SetupUtils.SetFloat(phase, "textureRadius", TextureRadius);

            // ---- Estela de la alabarda
            TrailRenderer bladeTrail = BruteVfxSetup.CreateMaceTrail(varkas.Blade, trail);
            bladeTrail.time = TrailSeconds;
            bladeTrail.widthMultiplier = TrailWidth;
            bladeTrail.colorGradient = ModelVfxUtils.Fade(TrailHead, TrailTail, 0.8f);
            VarkasHalberdTrail halberdTrail = vfx.AddComponent<VarkasHalberdTrail>();
            ModelVfxUtils.SetReference(halberdTrail, "varkas", varkas);
            ModelVfxUtils.SetReference(halberdTrail, "trail", bladeTrail);
            return true;
        }

        private static Material Make(string name, int width, int height, ModelVfxUtils.PixelFunction pixel, bool additive)
        {
            Texture2D texture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_Varkas" + name + ".png", width, height, pixel);
            return texture == null ? null : ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_Varkas" + name + ".mat", texture, additive);
        }

        /// <summary>Línea tumbada en el suelo para un arco de la media luna: el script le da los puntos.</summary>
        private static LineRenderer CreateArc(Transform parent, string name, Material material)
        {
            LineRenderer arc = BruteVfxSetup.CreateLine(parent, material);
            arc.gameObject.name = name;
            arc.numCornerVertices = 2;
            arc.sortingOrder = -2;
            return arc;
        }

        /// <summary>Chispas del tajo: salen hacia delante en abanico, caen y se apagan.</summary>
        private static ParticleSystem CreateSparks(Transform parent, string name, Material material, int count, Color hot, Color cool)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, name, Vector3.zero);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(hot, cool);
            main.gravityModifier = 1.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            ModelVfxUtils.SingleBurst(system, count);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 1.2f;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Shrink(system, 0.3f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            return system;
        }

        /// <summary>Nube de polvo de un golpe pequeño: sale del punto hacia fuera, se frena y sube despacio.</summary>
        private static ParticleSystem CreateDustBurst(Transform parent, string name, Material material, int count,
            float minSpeed, float maxSpeed, float minSize, float maxSize, float spawnRadius)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, name, new Vector3(0f, 0.2f, 0f));
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(DustColor, 0.5f), ModelVfxUtils.WithAlpha(DustColor, 0.75f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            ModelVfxUtils.SingleBurst(system, count);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = spawnRadius;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            BruteVfxSetup.Drag(system, 2.4f);
            BruteVfxSetup.RiseSlowly(system, 0.15f, 0.6f);
            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 1.8f);
            ModelVfxUtils.SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>Brasas del cambio de fase: suben desde el suelo alrededor de Varkas durante un par de segundos.</summary>
        private static ParticleSystem CreateEmbers(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "Brasas", Vector3.zero);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(SparkHot, SparkRed);
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 45f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)30) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.6f;
            shape.radiusThickness = 1f;
            shape.arc = 360f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Shrink(system, 0.2f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            return system;
        }

        // ---------------------------------------------------------------- Texturas propias

        // Las tres comparten la forma: la mitad de delante del círculo (arriba en la textura), entre el arco de dentro
        // y el de fuera, que cae en TextureRadius como en los avisos redondos.
        private static float InnerEdge => TextureRadius * SweepInnerRadius / SweepRadius;

        private static void Polar(float u, float v, out float d, out float y, out float angle)
        {
            float x = (u - 0.5f) * 2f;
            y = (v - 0.5f) * 2f;
            d = Mathf.Sqrt(x * x + y * y);
            angle = Mathf.Atan2(y, x);
        }

        /// <summary>Relleno rojo de la media luna, algo más cargado hacia el borde de fuera.</summary>
        private static Color CrescentPixel(float u, float v)
        {
            Polar(u, v, out float d, out float y, out float angle);
            float band = ModelVfxUtils.Smooth(TextureRadius, TextureRadius - 0.03f, d) * ModelVfxUtils.Smooth(InnerEdge - 0.02f, InnerEdge + 0.02f, d);
            float front = ModelVfxUtils.Smooth(0f, 0.05f, y);
            Color color = WarnRed;
            color.a = band * front * Mathf.Lerp(0.26f, 0.52f, ModelVfxUtils.Smooth(InnerEdge, TextureRadius, d));
            return color;
        }

        /// <summary>El tajo: una franja blanca ancha junto al arco de fuera, afilada en las dos puntas.</summary>
        private static Color SlashPixel(float u, float v)
        {
            Polar(u, v, out float d, out float y, out float angle);
            float outer = ModelVfxUtils.Smooth(TextureRadius + 0.03f, TextureRadius - 0.05f, d);
            float inner = ModelVfxUtils.Smooth(InnerEdge + 0.05f, TextureRadius - 0.12f, d);
            float tips = ModelVfxUtils.Smooth(0f, 0.55f, Mathf.Sin(Mathf.Clamp(angle, 0f, Mathf.PI)));
            return new Color(1f, 1f, 1f, outer * inner * inner * tips * ModelVfxUtils.Smooth(0f, 0.04f, y));
        }

        /// <summary>La marca quemada: la misma franja, con los bordes irregulares y más floja hacia dentro.</summary>
        private static Color ScorchPixel(float u, float v)
        {
            Polar(u, v, out float d, out float y, out float angle);
            float wobble = 0.018f * Mathf.Sin(angle * 11f + 0.7f) + 0.012f * Mathf.Sin(angle * 23f + 2.1f);
            float outer = ModelVfxUtils.Smooth(TextureRadius + wobble, TextureRadius - 0.07f + wobble, d);
            float inner = ModelVfxUtils.Smooth(InnerEdge + 0.1f, TextureRadius - 0.1f, d);
            float patches = 0.75f + 0.25f * Mathf.Sin(angle * 7f + d * 19f);
            return new Color(1f, 1f, 1f, outer * inner * patches * ModelVfxUtils.Smooth(0f, 0.06f, y));
        }
    }
}
