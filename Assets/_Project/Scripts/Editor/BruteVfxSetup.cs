using System.Collections.Generic;
using TheLastBeat.Feedback;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta en el prefab de modelo del bruto los efectos de sus dos ataques (K4), con el mismo esquema que los del
    /// arquero: genera por código las texturas y los materiales en VFX/Bruto y crea los objetos y componentes.
    ///  - Mazazo: círculo rojo de aviso que se va encendiendo, estela de la maza al bajar y, al golpear, onda por el
    ///    suelo, grietas al rojo que se enfrían, polvareda y escombros.
    ///  - Arremetida: línea roja de aviso que crece, polvo del pie que raspa, polvareda de la carrera, choque contra
    ///    el muro (polvo, escombros y grietas) y estrellas sobre la cabeza mientras está aturdido.
    /// Todo cuelga de un hijo "VFX_Bruto" que al empezar se suelta del bruto (DetachedEffects), para que el polvo y
    /// las grietas se queden en su sitio aunque el bruto se mueva, muera o vuelva al pool. La estela es la excepción:
    /// va en la cabeza de la maza.
    /// Lo llama "Bruto: montar el modelo"; también tiene su menú para rehacer solo los efectos.
    /// Los objetos se rehacen en cada ejecución: para cambiar el aspecto, edita las constantes y vuelve a ejecutar.
    /// </summary>
    public static class BruteVfxSetup
    {
        private const string Tag = "BruteVfxSetup";
        private const string Title = "Bruto";
        private const string Folder = "Assets/_Project/VFX/Bruto";
        private const string RootName = "VFX_Bruto";

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú) ----------
        private static readonly Color WarnRed = new Color(1.00f, 0.14f, 0.10f, 1f);     // rojo de los avisos, como el disco del soldado
        private static readonly Color WarnHot = new Color(1.00f, 0.93f, 0.88f, 1f);     // filo casi blanco
        private static readonly Color DustColor = new Color(0.74f, 0.64f, 0.50f, 1f);    // polvo claro, como el de los videos
        private static readonly Color RockDark = new Color(0.30f, 0.26f, 0.23f, 1f);
        private static readonly Color RockLight = new Color(0.52f, 0.47f, 0.42f, 1f);
        private static readonly Color FlashColor = new Color(1.00f, 0.90f, 0.72f, 0.85f);
        private static readonly Color TrailHead = new Color(1.00f, 0.95f, 0.85f, 1f);
        private static readonly Color TrailTail = new Color(1.00f, 0.55f, 0.20f, 1f);
        private static readonly Color StarColor = new Color(1.00f, 0.84f, 0.20f, 1f);
        private static readonly Color StarCore = new Color(1.00f, 0.98f, 0.80f, 1f);

        // Mazazo. La tabla de #42 no fija el radio: es el del círculo del video de referencia.
        internal const float SmashRadius = 3.5f;
        private const float SmashReach = 1.03f;          // metros por delante del bruto donde cae la maza (medido en el clip)
        private const float RingTextureRadius = 0.86f;   // parte del quad que ocupa el círculo en su textura
        private const int SmashDust = 40;
        private const int SmashRocks = 20;
        private const float MaceTrailWidth = 0.5f;
        private const float MaceTrailSeconds = 0.16f;

        // Arremetida (tabla de #42: corre 10 m).
        private const float ChargeDistance = 10f;
        private const float LineWidth = 0.3f;            // línea fina y encendida, como la del video de referencia
        private const float TrailDustPerMetre = 2.6f;
        private const int CrashDust = 28;
        private const int CrashRocks = 18;
        private const int StarCount = 6;

        // Grosor de las grietas: finas en el suelo, donde el quad es grande, y marcadas en el muro.
        private const float FloorCrackWidth = 0.55f;
        private const float WallCrackWidth = 1.5f;

        [MenuItem("The Last Beat/Arte/Bruto: montar solo los efectos")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BruteModelSetup.PrefabPath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + BruteModelSetup.PrefabPath +
                                                   ".\nEjecuta primero \"Bruto: montar el modelo\".", "Entendido");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(BruteModelSetup.PrefabPath);
            try
            {
                if (!Mount(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, BruteModelSetup.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Efectos del bruto montados en {BruteModelSetup.PrefabPath}. Se ven en Test_47_Personajes al dar Play.");
        }

        /// <summary>Monta los efectos en el modelo abierto (el contenido del prefab). Lo llama BruteModelSetup.</summary>
        internal static bool Mount(GameObject root)
        {
            BruteAttackVisual brute = root.GetComponent<BruteAttackVisual>();
            Animator animator = root.GetComponent<Animator>();
            if (brute == null || animator == null || brute.MaceHead == null)
            {
                Debug.LogError($"[{Tag}] El modelo no tiene BruteAttackVisual con la cabeza de la maza: ejecuta \"Bruto: montar el modelo\".");
                return false;
            }

            Transform head = ModelSetupUtils.FindDeep(root.transform, ":Head");
            if (head == null) head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform scrapeFoot = ModelSetupUtils.FindDeep(root.transform, ":LeftToeBase");
            if (scrapeFoot == null) scrapeFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (head == null || scrapeFoot == null)
            {
                Debug.LogError($"[{Tag}] No encuentro los huesos de la cabeza y del pie izquierdo (Head y LeftToeBase).");
                return false;
            }

            // ----- Texturas y materiales -----
            SetupUtils.EnsureFolder(Folder);
            Texture2D ringTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoAro.png", 256, 256, RingPixel);
            Texture2D fillTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoRelleno.png", 128, 128, FillPixel);
            Texture2D waveTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoOnda.png", 256, 256, WavePixel);
            Texture2D cracksTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoGrietas.png", 512, 512, FloorCracksPixel);
            Texture2D wallCracksTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoGrietasMuro.png", 256, 256, WallCracksPixel);
            Texture2D lineTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoLinea.png", 128, 32, LinePixel);
            Texture2D dotTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoPunto.png", 64, 64, ModelVfxUtils.SoftDotPixel);
            Texture2D puffTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoNube.png", 64, 64, PuffPixel);
            Texture2D rockTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoRoca.png", 32, 32, RockPixel);
            Texture2D starTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoEstrella.png", 64, 64, StarPixel);
            Texture2D trailTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_BrutoEstela.png", 8, 32, TrailPixel);

            Material ringMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoAro.mat", ringTexture, false);
            Material fillMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoRelleno.mat", fillTexture, false);
            Material waveMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoOnda.mat", waveTexture, true);
            Material cracksMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoGrietas.mat", cracksTexture, false);
            Material wallCracksMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoGrietasMuro.mat", wallCracksTexture, false);
            Material lineMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoLinea.mat", lineTexture, false);
            Material dustMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoPolvo.mat", puffTexture, false);
            Material flashMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoDestello.mat", dotTexture, true);
            Material rockMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoRoca.mat", rockTexture, false);
            Material starMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoEstrella.mat", starTexture, false);
            Material trailMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_BrutoEstela.mat", trailTexture, true);
            if (ringMaterial == null || fillMaterial == null || waveMaterial == null || cracksMaterial == null ||
                wallCracksMaterial == null || lineMaterial == null || dustMaterial == null || flashMaterial == null ||
                rockMaterial == null || starMaterial == null || trailMaterial == null) return false;

            // ----- Limpia un montaje anterior -----
            ModelSetupUtils.DestroyNamed(root.transform, RootName);

            GameObject vfx = ModelVfxUtils.CreateChild(root.transform, RootName);
            DetachedEffects detached = vfx.AddComponent<DetachedEffects>();
            ModelVfxUtils.SetReference(detached, "owner", root.transform);

            // ----- 1. Mazazo -----
            GameObject smashRoot = ModelVfxUtils.CreateChild(vfx.transform, "Mazazo");
            Renderer warningRing = ModelVfxUtils.CreateQuad(smashRoot.transform, "AvisoAro", ringMaterial, -2, true);
            Renderer warningFill = ModelVfxUtils.CreateQuad(smashRoot.transform, "AvisoRelleno", fillMaterial, -3, true);
            GameObject impactRoot = ModelVfxUtils.CreateChild(smashRoot.transform, "Impacto");
            Renderer cracks = ModelVfxUtils.CreateQuad(impactRoot.transform, "Grietas", cracksMaterial, -1, true);
            Renderer shockwave = ModelVfxUtils.CreateQuad(impactRoot.transform, "Onda", waveMaterial, 0, true);
            ParticleSystem smashBurst = CreateSmashBurst(impactRoot.transform, dustMaterial, rockMaterial, flashMaterial);
            TrailRenderer maceTrail = CreateMaceTrail(brute.MaceHead, trailMaterial);

            BruteSmashVfx smash = vfx.AddComponent<BruteSmashVfx>();
            var smashObject = new SerializedObject(smash);
            smashObject.FindProperty("brute").objectReferenceValue = brute;
            smashObject.FindProperty("warningRing").objectReferenceValue = warningRing;
            smashObject.FindProperty("warningFill").objectReferenceValue = warningFill;
            smashObject.FindProperty("impactRoot").objectReferenceValue = impactRoot.transform;
            smashObject.FindProperty("shockwave").objectReferenceValue = shockwave;
            smashObject.FindProperty("cracks").objectReferenceValue = cracks;
            smashObject.FindProperty("burst").objectReferenceValue = smashBurst;
            smashObject.FindProperty("maceTrail").objectReferenceValue = maceTrail;
            smashObject.FindProperty("radius").floatValue = SmashRadius;
            smashObject.FindProperty("reach").floatValue = SmashReach;
            smashObject.FindProperty("ringTextureRadius").floatValue = RingTextureRadius;
            smashObject.ApplyModifiedPropertiesWithoutUndo();

            // ----- 2. Arremetida -----
            GameObject chargeRoot = ModelVfxUtils.CreateChild(vfx.transform, "Arremetida");
            LineRenderer lane = CreateLine(chargeRoot.transform, lineMaterial);
            ParticleSystem scrapeDust = CreateScrapeDust(chargeRoot.transform, dustMaterial);
            ParticleSystem trailDust = CreateTrailDust(chargeRoot.transform, dustMaterial);
            GameObject crashRoot = ModelVfxUtils.CreateChild(chargeRoot.transform, "Choque");
            Renderer wallCracks = ModelVfxUtils.CreateQuad(crashRoot.transform, "GrietasMuro", wallCracksMaterial, 0, false);
            ParticleSystem crashBurst = CreateCrashBurst(crashRoot.transform, dustMaterial, rockMaterial, flashMaterial);

            GameObject starsRoot = ModelVfxUtils.CreateChild(chargeRoot.transform, "Estrellas");
            var stars = new Transform[StarCount];
            for (int i = 0; i < StarCount; i++)
            {
                Renderer star = ModelVfxUtils.CreateQuad(starsRoot.transform, "Estrella" + (i + 1), starMaterial, 4, false);
                star.gameObject.SetActive(true);   // se encienden y apagan todas juntas, con su padre
                stars[i] = star.transform;
            }

            starsRoot.SetActive(false);

            BruteChargeVfx chargeVfx = vfx.AddComponent<BruteChargeVfx>();
            var chargeObject = new SerializedObject(chargeVfx);
            chargeObject.FindProperty("brute").objectReferenceValue = brute;
            chargeObject.FindProperty("lane").objectReferenceValue = lane;
            chargeObject.FindProperty("scrapeDust").objectReferenceValue = scrapeDust;
            chargeObject.FindProperty("trailDust").objectReferenceValue = trailDust;
            chargeObject.FindProperty("scrapeFoot").objectReferenceValue = scrapeFoot;
            chargeObject.FindProperty("crashRoot").objectReferenceValue = crashRoot.transform;
            chargeObject.FindProperty("crashBurst").objectReferenceValue = crashBurst;
            chargeObject.FindProperty("wallCracks").objectReferenceValue = wallCracks;
            chargeObject.FindProperty("starsRoot").objectReferenceValue = starsRoot.transform;
            chargeObject.FindProperty("head").objectReferenceValue = head;
            chargeObject.FindProperty("distance").floatValue = ChargeDistance;
            chargeObject.FindProperty("laneWidth").floatValue = LineWidth;
            SerializedProperty starList = chargeObject.FindProperty("stars");
            starList.arraySize = stars.Length;
            for (int i = 0; i < stars.Length; i++) starList.GetArrayElementAtIndex(i).objectReferenceValue = stars[i];
            chargeObject.ApplyModifiedPropertiesWithoutUndo();

            return true;
        }

        // ---------------------------------------------------------------- Mazazo

        /// <summary>
        /// Golpe del Mazazo: polvo que corre por el suelo desde el centro hacia el borde del círculo, con dos hijos
        /// que salen a la vez: escombros que saltan y un destello. BruteSmashVfx ajusta el radio al del ataque.
        /// </summary>
        internal static ParticleSystem CreateSmashBurst(Transform parent, Material dustMaterial, Material rockMaterial, Material flashMaterial)
        {
            ParticleSystem dust = ModelVfxUtils.NewSystem(parent, "Polvo", new Vector3(0f, 0.25f, 0f));
            ParticleSystem.MainModule main = dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(DustColor, 0.55f), ModelVfxUtils.WithAlpha(DustColor, 0.8f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = SmashDust * 2;
            ModelVfxUtils.SingleBurst(dust, SmashDust);

            // Círculo tumbado: las partículas salen de su borde hacia fuera, a ras de suelo, y el rozamiento las
            // frena cerca del borde del círculo de aviso.
            ParticleSystem.ShapeModule shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = SmashRadius * 0.3f;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            Drag(dust, 2.4f);
            RiseSlowly(dust, 0.15f, 0.6f);
            ModelVfxUtils.FadeOut(dust);
            ModelVfxUtils.Grow(dust, 1.8f);
            ModelVfxUtils.SetupRenderer(dust, dustMaterial, 1);

            CreateRocks(dust.transform, "Escombros", rockMaterial, SmashRocks, new Vector3(-90f, 0f, 0f), 55f, 0.4f, 4f, 8f);
            CreateFlash(dust.transform, flashMaterial, SmashRadius * 1.2f);
            return dust;
        }

        /// <summary>
        /// Estela de la cabeza de la maza: TrailRenderer en su anclaje, apagado. BruteSmashVfx lo enciende mientras
        /// la maza baja. Si el anclaje ya tenía uno de un montaje anterior, se reutiliza.
        /// </summary>
        internal static TrailRenderer CreateMaceTrail(Transform maceHead, Material material)
        {
            TrailRenderer trail = maceHead.GetComponent<TrailRenderer>();
            if (trail == null) trail = maceHead.gameObject.AddComponent<TrailRenderer>();

            trail.time = MaceTrailSeconds;
            trail.minVertexDistance = 0.08f;
            trail.widthMultiplier = MaceTrailWidth;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = ModelVfxUtils.Fade(TrailHead, TrailTail, 0.75f);
            trail.textureMode = LineTextureMode.Stretch;
            trail.numCapVertices = 0;
            trail.sharedMaterial = material;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.autodestruct = false;
            trail.emitting = false;
            return trail;
        }

        // ---------------------------------------------------------------- Arremetida

        /// <summary>
        /// Línea de aviso: LineRenderer de dos puntos en el mundo. El objeto se tumba para que su eje Z mire al cielo
        /// y la línea quede plana en el suelo. BruteChargeVfx la enciende, la coloca y le cambia el color.
        /// </summary>
        internal static LineRenderer CreateLine(Transform parent, Material material)
        {
            GameObject go = ModelVfxUtils.CreateChild(parent, "LineaAviso");
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(0f, 0.06f, 0.6f));
            line.SetPosition(1, new Vector3(0f, 0.06f, ChargeDistance));
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.widthMultiplier = LineWidth;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = -2;   // los del suelo se dibujan antes que las partículas
            line.enabled = false;
            return line;
        }

        /// <summary>
        /// Polvo del pie que raspa el suelo durante el aviso. Está siempre en marcha pero sin emisión: BruteChargeVfx
        /// lo lleva al pie, lo orienta hacia atrás y suelta las partículas con Emit.
        /// </summary>
        private static ParticleSystem CreateScrapeDust(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "PolvoRaspado", Vector3.zero);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(DustColor, 0.45f), ModelVfxUtils.WithAlpha(DustColor, 0.7f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.08f;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 1.8f);
            ModelVfxUtils.SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>
        /// Polvareda de la carrera: emite por metro recorrido, así que BruteChargeVfx solo tiene que llevarla con el
        /// bruto y encender la emisión mientras corre. Las nubes se quedan donde nacieron.
        /// </summary>
        internal static ParticleSystem CreateTrailDust(Transform parent, Material material)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "PolvoCarrera", Vector3.zero);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(DustColor, 0.45f), ModelVfxUtils.WithAlpha(DustColor, 0.7f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = TrailDustPerMetre;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            RiseSlowly(system, 0.3f, 0.9f);
            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 2f);
            ModelVfxUtils.SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>
        /// Choque contra el muro: polvo que sale del muro (el eje Z del padre, que BruteChargeVfx orienta), con
        /// escombros y un destello que salen a la vez.
        /// </summary>
        private static ParticleSystem CreateCrashBurst(Transform parent, Material dustMaterial, Material rockMaterial, Material flashMaterial)
        {
            ParticleSystem dust = ModelVfxUtils.NewSystem(parent, "Polvo", Vector3.zero);
            ParticleSystem.MainModule main = dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(ModelVfxUtils.WithAlpha(DustColor, 0.55f), ModelVfxUtils.WithAlpha(DustColor, 0.8f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = CrashDust * 2;
            ModelVfxUtils.SingleBurst(dust, CrashDust);

            // Cono muy abierto: la nube se extiende por el muro y hacia el bruto, y el rozamiento la frena enseguida.
            ParticleSystem.ShapeModule shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 70f;
            shape.radius = 0.6f;

            Drag(dust, 3f);
            ModelVfxUtils.FadeOut(dust);
            ModelVfxUtils.Grow(dust, 1.8f);
            ModelVfxUtils.SetupRenderer(dust, dustMaterial, 2);

            CreateRocks(dust.transform, "Escombros", rockMaterial, CrashRocks, Vector3.zero, 60f, 0.3f, 3f, 7.5f);
            CreateFlash(dust.transform, flashMaterial, 3f);
            return dust;
        }

        // ---------------------------------------------------------------- Piezas comunes

        /// <summary>
        /// Trozos de roca que saltan en cono, giran y caen. localEuler orienta el cono respecto al padre: sin giro
        /// sale por su eje Z; con (-90, 0, 0), hacia arriba.
        /// </summary>
        internal static ParticleSystem CreateRocks(Transform parent, string name, Material material, int count, Vector3 localEuler,
            float coneAngle, float coneRadius, float minSpeed, float maxSpeed)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, name, Vector3.zero);
            system.transform.localRotation = Quaternion.Euler(localEuler);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(RockDark, RockLight);
            main.gravityModifier = 2.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            ModelVfxUtils.SingleBurst(system, count);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = coneRadius;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Shrink(system, 0.6f);
            ModelVfxUtils.SetupRenderer(system, material, 3);
            return system;
        }

        /// <summary>Destello del impacto: una sola partícula grande que se abre y se apaga en un instante.</summary>
        private static ParticleSystem CreateFlash(Transform parent, Material material, float size)
        {
            ParticleSystem system = ModelVfxUtils.NewSystem(parent, "Destello", Vector3.zero);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.3f;
            main.startLifetime = 0.16f;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = new ParticleSystem.MinMaxGradient(FlashColor);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2;
            ModelVfxUtils.SingleBurst(system, 1);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ModelVfxUtils.FadeOut(system);
            ModelVfxUtils.Grow(system, 1.6f);
            ModelVfxUtils.SetupRenderer(system, material, 4);
            return system;
        }

        /// <summary>El polvo sube un poco, en ejes del mundo. Las tres curvas deben ser del mismo tipo (dos constantes).</summary>
        internal static void RiseSlowly(ParticleSystem system, float minSpeed, float maxSpeed)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        /// <summary>Rozamiento: las partículas salen rápido y se van frenando, como una nube que se abre y se queda.</summary>
        internal static void Drag(ParticleSystem system, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0f;     // sin tope de velocidad: solo frena el rozamiento
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        // ---------------------------------------------------------------- Texturas

        /// <summary>Borde del círculo de aviso: filo fino casi blanco en RingTextureRadius y resplandor rojo a los dos lados.</summary>
        internal static Color RingPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float offset = Mathf.Abs(d - RingTextureRadius);

            float core = Mathf.Clamp01(1f - offset / 0.03f);
            float glow = Mathf.Clamp01(1f - offset / 0.135f);
            glow *= glow;

            Color color = Color.Lerp(WarnRed, WarnHot, core * core);
            color.a = Mathf.Clamp01(core + glow * 0.8f) * ModelVfxUtils.Smooth(1f, 0.985f, d);
            return color;
        }

        /// <summary>Relleno del círculo de aviso: disco rojo translúcido, algo más marcado hacia el borde.</summary>
        internal static Color FillPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);

            float inside = ModelVfxUtils.Smooth(RingTextureRadius, RingTextureRadius - 0.03f, d);
            float towardEdge = ModelVfxUtils.Smooth(0.2f, RingTextureRadius, d);
            Color color = WarnRed;
            color.a = inside * Mathf.Lerp(0.26f, 0.5f, towardEdge);
            return color;
        }

        /// <summary>Onda del golpe: banda blanca con el frente nítido y una cola suave hacia dentro. El color lo pone el script.</summary>
        internal static Color WavePixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);

            float front = ModelVfxUtils.Smooth(RingTextureRadius + 0.04f, RingTextureRadius - 0.02f, d);
            float tail = ModelVfxUtils.Smooth(RingTextureRadius - 0.34f, RingTextureRadius, d);
            return new Color(1f, 1f, 1f, front * tail * tail);
        }

        // Trazos de las grietas, en el cuadrado de -1 a 1: xy = principio, zw = final; su grosor va aparte.
        private static Vector4[] crackSegments;
        private static float[] crackWidths;

        /// <summary>Grietas del suelo: finas, porque el quad mide varios metros.</summary>
        internal static Color FloorCracksPixel(float u, float v)
        {
            return CracksPixel(u, v, FloorCrackWidth);
        }

        /// <summary>Grietas del muro: más marcadas.</summary>
        private static Color WallCracksPixel(float u, float v)
        {
            return CracksPixel(u, v, WallCrackWidth);
        }

        /// <summary>
        /// Grietas que salen del centro en zigzag, con alguna rama. Blancas: el color (al rojo o frías) lo pone el
        /// script. Siempre salen iguales, porque la semilla es fija. thickness multiplica el grosor de los trazos.
        /// </summary>
        private static Color CracksPixel(float u, float v, float thickness)
        {
            if (crackSegments == null) BuildCracks();

            var point = new Vector2((u - 0.5f) * 2f, (v - 0.5f) * 2f);
            float best = 0f;
            for (int i = 0; i < crackSegments.Length; i++)
            {
                Vector4 segment = crackSegments[i];
                float d = DistanceToSegment(point, new Vector2(segment.x, segment.y), new Vector2(segment.z, segment.w));
                float strength = 1f - d / (crackWidths[i] * thickness);
                if (strength > best) best = strength;
            }

            // Hueco machacado en el centro, donde cae el golpe.
            float centre = 1f - point.magnitude / (0.07f * Mathf.Max(1f, thickness));
            if (centre > best) best = centre;

            float alpha = Mathf.Clamp01(best * 1.8f) * ModelVfxUtils.Smooth(1f, 0.9f, point.magnitude);
            return new Color(1f, 1f, 1f, alpha);
        }

        private static void BuildCracks()
        {
            var random = new System.Random(11);
            var segments = new List<Vector4>();
            var widths = new List<float>();

            const int arms = 9;
            for (int arm = 0; arm < arms; arm++)
            {
                float heading = (arm + Next(random, 0f, 0.6f)) * Mathf.PI * 2f / arms;
                float length = Next(random, 0.55f, 0.95f);
                Vector2 point = Direction(heading) * 0.05f;
                float travelled = 0.05f;

                for (int step = 0; step < 12 && travelled < length; step++)
                {
                    float stepLength = Next(random, 0.08f, 0.16f);
                    float angle = heading + Next(random, -0.5f, 0.5f);
                    Vector2 next = point + Direction(angle) * stepLength;
                    float width = Mathf.Lerp(0.03f, 0.009f, travelled / length);
                    segments.Add(new Vector4(point.x, point.y, next.x, next.y));
                    widths.Add(width);

                    if (step > 0 && random.NextDouble() < 0.35)
                    {
                        float side = random.NextDouble() < 0.5 ? -1f : 1f;
                        Vector2 tip = next + Direction(angle + side * Next(random, 0.5f, 1f)) * Next(random, 0.08f, 0.18f);
                        segments.Add(new Vector4(next.x, next.y, tip.x, tip.y));
                        widths.Add(width * 0.6f);
                    }

                    point = next;
                    travelled += stepLength;
                }
            }

            crackSegments = segments.ToArray();
            crackWidths = widths.ToArray();
        }

        private static float Next(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        private static Vector2 Direction(float angle)
        {
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 along = end - start;
            float lengthSquared = along.sqrMagnitude;
            float t = lengthSquared > 0.000001f ? Mathf.Clamp01(Vector2.Dot(point - start, along) / lengthSquared) : 0f;
            return (point - (start + along * t)).magnitude;
        }

        /// <summary>
        /// Línea de aviso: a lo ancho (v), un filo casi blanco con resplandor rojo; a lo largo (u), entra y sale suave.
        /// </summary>
        internal static Color LinePixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float core = Mathf.Clamp01(1f - across / 0.25f);
            float glow = Mathf.Clamp01(1f - across);
            glow *= glow;
            float ends = ModelVfxUtils.Smooth(0f, 0.03f, u) * ModelVfxUtils.Smooth(1f, 0.97f, u);

            Color color = Color.Lerp(WarnRed, WarnHot, core * core);
            color.a = Mathf.Clamp01(core + glow * 0.7f) * ends;
            return color;
        }

        /// <summary>
        /// Nube de polvo: bola casi lisa con el borde suave y algo más clara arriba, como las de los videos de
        /// referencia. El color lo pone la partícula.
        /// </summary>
        internal static Color PuffPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);

            float shade = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(0.5f + y * 0.5f - x * 0.2f));
            return new Color(shade, shade, shade, ModelVfxUtils.Smooth(0.95f, 0.6f, d));
        }

        /// <summary>Trozo de roca: mancha irregular con el borde nítido y algo más clara arriba. El tono lo pone la partícula.</summary>
        internal static Color RockPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float edge = 0.72f + 0.14f * Mathf.Sin(angle * 3f + 1f) + 0.08f * Mathf.Sin(angle * 5f + 2.3f);

            float shade = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(0.5f + y * 0.6f - x * 0.25f));
            return new Color(shade, shade, shade, ModelVfxUtils.Smooth(edge, edge - 0.12f, d));
        }

        /// <summary>Estrella de cinco puntas, amarilla con el centro más claro.</summary>
        private static Color StarPixel(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float d = Mathf.Sqrt(x * x + y * y);

            // Borde de la estrella en esta dirección: una recta de cada punta al valle de al lado.
            const float outer = 0.92f;
            const float inner = 0.42f;
            float half = Mathf.PI / 5f;
            float local = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + half, half * 2f) - half);   // 0 en una punta, 36 grados en un valle
            float edge = outer * inner * Mathf.Sin(half) /
                         (inner * Mathf.Sin(half) * Mathf.Cos(local) + (outer - inner * Mathf.Cos(half)) * Mathf.Sin(local));

            Color color = Color.Lerp(StarCore, StarColor, ModelVfxUtils.Smooth(0f, edge * 0.8f, d));
            color.a = ModelVfxUtils.Smooth(edge, edge - 0.09f, d);
            return color;
        }

        /// <summary>Estela: barra blanca suave a lo ancho. El color y el desvanecido a lo largo los pone el degradado.</summary>
        internal static Color TrailPixel(float u, float v)
        {
            float across = Mathf.Abs(v - 0.5f) * 2f;
            float a = Mathf.Clamp01(1f - across);
            return new Color(1f, 1f, 1f, a * a);
        }
    }
}
