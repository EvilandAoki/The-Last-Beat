using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Core;
using TheLastBeat.Feedback;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Monta en Bardo.prefab los efectos de la Nota, el Golpe de bajo y la Pista de baile y el resplandor del laúd.
    /// Usa los materiales y texturas ya generados en VFX/Bard. Lo llama
    /// BardCombatSetup. Los objetos se rehacen en cada ejecución: para cambiar el aspecto, edita las constantes.
    /// </summary>
    public static class BardVfxSetup
    {
        private const string Folder = "Assets/_Project/VFX/Bard/";
        private const string Prefix = "VFX_";
        private const string SocketName = "LuteSocket";
        private static readonly Vector3 GlowOffset = new Vector3(0f, -0.22f, 0.05f);   // respecto a LuteSocket: entre la caja y el mástil
        private static Vector3 glowOffset;

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú) ----------
        private static readonly Color DeepPurple = new Color(0.45f, 0.12f, 0.95f, 1f);
        private static readonly Color Magenta = new Color(1.00f, 0.22f, 0.82f, 1f);
        private static readonly Color SoftPink = new Color(1.00f, 0.55f, 0.92f, 1f);
        private static readonly Color PalePink = new Color(1.00f, 0.86f, 0.98f, 1f);
        private static readonly Color Ink = new Color(0.22f, 0.05f, 0.38f, 1f);          // contorno de notas, píxeles y destellos
        private static readonly Color SparkleYellow = new Color(1.00f, 0.95f, 0.60f, 1f);
        private static readonly Color HealGreen = new Color(0.30f, 0.95f, 0.45f, 1f);    // destellos de curación
        private static readonly Color HealPale = new Color(0.80f, 1.00f, 0.75f, 1f);

        // Nota (ataque básico).
        private const float NoteRange = 7f;            // metros que recorren las notas
        private const float NoteFlightSpeed = 14f;     // metros por segundo
        // Segundos entre el inicio de la animación y la salida de la nota: el resplandor llega a su máximo ahí.
        private const float NoteChargeTime = 0.2f;
        private const float NoteSizeMin = 0.55f;       // tamaño de cada nota en metros
        private const float NoteSizeMax = 0.75f;
        private const int NoteCount = 5;               // notas por disparo
        private const float NoteSpacing = 0.05f;       // segundos entre una nota y la siguiente
        private static readonly Vector3 NoteOrigin = new Vector3(0f, 1.15f, 0.45f);   // de dónde salen, respecto a los pies
        private const int NoteBurstPixels = 9;         // píxeles en los que revienta cada nota
        private const float NoteTrailPerSecond = 36f;  // píxeles de estela por segundo y por nota

        // Resplandor de la guitarra (lo usan la Nota y el Golpe de bajo). Cuelga del pecho.
        private const float GlowSize = 1.3f;
        private static readonly Vector3 GlowPosition = new Vector3(0f, 1.1f, 0.3f);   // respecto a los pies

        // Golpe de bajo.
        private const float BassDropRadius = 4f;        // nivel 1
        private const float BassDropChargeTime = 0.39f; // hasta el pisotón
        private const int BassDropPixels = 30;

        // Pista de baile.
        private const float DanceFloorRadius = 3.5f;    // nivel 1
        private const float DanceFloorDuration = 6f;
        private const float DanceFloorBeat = 0.4f;      // segundos entre cambios de color
        private const float DanceFloorDisc = 0.94f;     // parte de la textura que ocupa el disco (el resto es margen)
        private const float InnerSparklesPerSecond = 10f;

        public static bool Mount(GameObject bard, Animator animator, BardActionMoments moments)
        {
            Material glowMaterial = Load<Material>("M_VFX_BardGlow.mat");
            Material noteMaterial = Load<Material>("M_VFX_BardNote.mat");
            Material pixelMaterial = Load<Material>("M_VFX_BardPixel.mat");
            Material starMaterial = Load<Material>("M_VFX_BardStar.mat");
            Material ringMaterial = Load<Material>("M_VFX_BardBassRing.mat");
            Material flashMaterial = Load<Material>("M_VFX_BardBassFlash.mat");
            Material floorMaterial = Load<Material>("M_VFX_BardDanceFloor.mat");
            if (glowMaterial == null || noteMaterial == null || pixelMaterial == null || starMaterial == null ||
                ringMaterial == null || flashMaterial == null || floorMaterial == null)
            {
                Debug.LogError("[BardVfxSetup] Faltan materiales en " + Folder);
                return false;
            }

            var floorFrames = new Texture2D[4];
            for (int i = 0; i < floorFrames.Length; i++) floorFrames[i] = Load<Texture2D>("T_VFX_BardDanceFloor_" + i + ".png");

            // El resplandor cuelga del laúd (LuteSocket), entre la caja y el mástil, y simula en local: lo sigue también
            // cuando sube sobre la cabeza. Sin laúd, cuelga del pecho.
            Transform socket = FindSocket(animator.transform);
            glowOffset = socket != null ? GlowOffset : Vector3.zero;
            if (socket == null) socket = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            if (socket == null) socket = bard.transform;

            // ----- Limpia un montaje anterior -----
            RemoveChildrenWithPrefix(socket);
            RemoveChildrenWithPrefix(bard.transform);
            DestroyComponent(bard.GetComponent<BardNoteVfx>());
            DestroyComponent(bard.GetComponent<BardBassDropVfx>());
            DestroyComponent(bard.GetComponent<BardDanceFloorVfx>());

            // ----- 1. Nota -----
            ParticleSystem glow = CreateGlow(bard.transform, socket, glowMaterial);
            ParticleSystem notes = CreateNotes(bard.transform, noteMaterial, pixelMaterial);

            BardNoteVfx noteVfx = bard.AddComponent<BardNoteVfx>();
            SerializedObject note = new SerializedObject(noteVfx);
            note.FindProperty("moments").objectReferenceValue = moments;
            note.FindProperty("glow").objectReferenceValue = glow;
            note.FindProperty("notes").objectReferenceValue = notes;
            note.FindProperty("attack").objectReferenceValue = bard.GetComponent<BardBasicAttack>();
            note.FindProperty("range").floatValue = NoteRange;
            note.FindProperty("speed").floatValue = NoteFlightSpeed;
            note.FindProperty("chargeTime").floatValue = NoteChargeTime;
            note.ApplyModifiedProperties();

            // ----- 2. Golpe de bajo -----
            GameObject bassRoot = CreateChild(bard.transform, Prefix + "BassDrop", Vector3.zero);
            Transform ring = CreateGroundQuad(bassRoot.transform, "Ring", ringMaterial, -1);
            Transform flash = CreateGroundQuad(bassRoot.transform, "Flash", flashMaterial, -2);
            ParticleSystem debris = CreateDebris(bassRoot.transform, pixelMaterial);

            BardBassDropVfx bassVfx = bard.AddComponent<BardBassDropVfx>();
            SerializedObject bass = new SerializedObject(bassVfx);
            bass.FindProperty("moments").objectReferenceValue = moments;
            bass.FindProperty("ring").objectReferenceValue = ring;
            bass.FindProperty("flash").objectReferenceValue = flash;
            bass.FindProperty("debris").objectReferenceValue = debris;
            bass.FindProperty("glow").objectReferenceValue = glow;
            bass.FindProperty("ability").objectReferenceValue = bard.GetComponent<BassDropAbility>();
            bass.FindProperty("radius").floatValue = BassDropRadius;
            bass.FindProperty("chargeTime").floatValue = BassDropChargeTime;
            bass.FindProperty("ringColor").colorValue = Color.white;   // el color ya va pintado en la textura del anillo
            bass.FindProperty("flashColor").colorValue = new Color(DeepPurple.r, DeepPurple.g, DeepPurple.b, 0.55f);
            bass.ApplyModifiedProperties();

            // ----- 3. Pista de baile -----
            GameObject floorRoot = CreateChild(bard.transform, Prefix + "DanceFloor", Vector3.zero);
            Transform floorQuad = CreateGroundQuad(floorRoot.transform, "Floor", floorMaterial, -3);
            floorQuad.gameObject.SetActive(true);   // lo que se apaga es la raíz entera
            ParticleSystem rimSparkles = CreateSparkles(floorRoot.transform, "RimSparkles", starMaterial, 0f, 10f);
            ParticleSystem innerSparkles = CreateSparkles(floorRoot.transform, "InnerSparkles", starMaterial, 1f, InnerSparklesPerSecond);
            ParticleSystem healSparkles = CreateHealSparkles(floorRoot.transform, starMaterial);
            floorRoot.SetActive(false);

            BardDanceFloorVfx floorVfx = bard.AddComponent<BardDanceFloorVfx>();
            SerializedObject dance = new SerializedObject(floorVfx);
            dance.FindProperty("moments").objectReferenceValue = moments;
            dance.FindProperty("root").objectReferenceValue = floorRoot.transform;
            dance.FindProperty("floor").objectReferenceValue = floorQuad.GetComponent<Renderer>();
            dance.FindProperty("rimSparkles").objectReferenceValue = rimSparkles;
            dance.FindProperty("innerSparkles").objectReferenceValue = innerSparkles;
            dance.FindProperty("healSparkles").objectReferenceValue = healSparkles;
            dance.FindProperty("ability").objectReferenceValue = bard.GetComponent<DanceFloorAbility>();
            SetArray(dance.FindProperty("frames"), floorFrames);
            dance.FindProperty("radius").floatValue = DanceFloorRadius;
            dance.FindProperty("duration").floatValue = DanceFloorDuration;
            dance.FindProperty("beat").floatValue = DanceFloorBeat;
            dance.FindProperty("discFraction").floatValue = DanceFloorDisc;
            dance.ApplyModifiedProperties();

            return true;
        }

        private static T Load<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Folder + file);

        // ---------- Objetos del prefab ----------

        private static Transform FindSocket(Transform root)
        {
            if (root.name == SocketName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindSocket(root.GetChild(i));
                if (found != null) return found;
            }

            return null;
        }

        /// <summary>
        /// Resplandor del laúd: una sola partícula grande y suave que BardNoteVfx.EmitGlow emite a mano. Cuelga del
        /// hueso del pecho y simula en local, así que sigue a la guitarra cuando la bardo se mueve.
        /// El sistema está siempre en marcha pero no emite nada por sí solo.
        /// </summary>
        private static ParticleSystem CreateGlow(Transform bard, Transform socket, Material material)
        {
            ParticleSystem system = NewSystem(socket, Prefix + "LuteGlow", glowOffset);
            system.transform.position = bard.TransformPoint(GlowPosition);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = 0.45f;   // EmitGlow lo cambia en cada uso
            main.startSpeed = 0f;
            main.startSize = GlowSize;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 4;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            // Crece despacio, destella en BardNoteVfx.GlowPeak (45 % de su vida) y se apaga.
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Magenta, 0f), new GradientColorKey(PalePink, BardNoteVfx.GlowPeak), new GradientColorKey(Magenta, 0.7f), new GradientColorKey(Magenta, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.30f), new GradientAlphaKey(0.92f, BardNoteVfx.GlowPeak), new GradientAlphaKey(0.45f, 0.62f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.38f, 0.80f), new Keyframe(BardNoteVfx.GlowPeak + 0.03f, 1.25f),
                new Keyframe(0.65f, 1.0f), new Keyframe(1f, 0.9f)));

            SetupRenderer(system, material, 1);
            return system;
        }

        /// <summary>
        /// Las notas: salen una tras otra por el eje Z del objeto (BardNoteVfx lo orienta al disparar), simulan en el
        /// mundo para ir en línea recta aunque la bardo se mueva, mueren al tocar un collider de la capa Enemy y,
        /// al morir, revientan en píxeles. Mientras vuelan dejan una estela de píxeles pequeños.
        /// </summary>
        private static ParticleSystem CreateNotes(Transform bard, Material noteMaterial, Material pixelMaterial)
        {
            ParticleSystem system = NewSystem(bard, Prefix + "NoteStream", NoteOrigin);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = NoteCount * NoteSpacing + 0.1f;
            main.startLifetime = NoteRange / NoteFlightSpeed;   // BardNoteVfx.Fire lo recalcula
            main.startSpeed = NoteFlightSpeed;
            main.startSize = new ParticleSystem.MinMaxCurve(NoteSizeMin, NoteSizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.28f, 0.28f);   // radianes: cada nota un poco ladeada
            main.startColor = new ParticleSystem.MinMaxGradient(Magenta, SoftPink);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = NoteCount * 3;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            ParticleSystem.Burst[] bursts = new ParticleSystem.Burst[NoteCount];
            for (int i = 0; i < NoteCount; i++) bursts[i] = new ParticleSystem.Burst(i * NoteSpacing, (short)1);
            emission.SetBursts(bursts);

            // Cono sin apertura: todas salen hacia delante, repartidas en un círculo pequeño.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 0.12f;

            // Aparecen de golpe y no se desvanecen: desaparecen al reventar.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f), new Keyframe(0.12f, 1.1f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1f)));

            // La textura trae dos notas; cada partícula se queda con una al azar.
            ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 2;
            sheet.numTilesY = 1;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.cycleCount = 1;

            // Mueren al tocar a un enemigo o una pared, para reventar ahí y no atravesarlos. Vuelan a más de un
            // metro del piso, así que la capa Ground solo las para contra muros.
            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.collidesWith = GameLayers.EnemyMask.value | GameLayers.ObstacleMask.value;
            collision.lifetimeLoss = 1f;
            collision.dampen = 0f;
            collision.bounce = 0f;
            collision.radiusScale = 0.4f;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.enableDynamicColliders = true;
            collision.sendCollisionMessages = false;

            SetupRenderer(system, noteMaterial, 3);

            // Estela: píxeles pequeños que se quedan atrás mientras la nota vive.
            ParticleSystem trail = NewSystem(system.transform, "Trail", Vector3.zero);
            ParticleSystem.MainModule trailMain = trail.main;
            trailMain.playOnAwake = false;
            trailMain.loop = false;
            trailMain.duration = 2f;
            trailMain.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            trailMain.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.5f);
            trailMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            trailMain.startColor = new ParticleSystem.MinMaxGradient(Magenta, PalePink);
            trailMain.simulationSpace = ParticleSystemSimulationSpace.World;
            trailMain.maxParticles = 200;
            ParticleSystem.EmissionModule trailEmission = trail.emission;
            trailEmission.enabled = true;
            trailEmission.rateOverTime = NoteTrailPerSecond;
            ParticleSystem.ShapeModule trailShape = trail.shape;
            trailShape.enabled = true;
            trailShape.shapeType = ParticleSystemShapeType.Sphere;
            trailShape.radius = 0.12f;
            FadeOut(trail);
            SetupRenderer(trail, pixelMaterial, 2);

            // Reventón: píxeles que saltan en todas direcciones y caen.
            ParticleSystem burst = NewSystem(system.transform, "Burst", Vector3.zero);
            ParticleSystem.MainModule burstMain = burst.main;
            burstMain.playOnAwake = false;
            burstMain.loop = false;
            burstMain.duration = 0.5f;
            burstMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            burstMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
            burstMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            burstMain.startColor = new ParticleSystem.MinMaxGradient(Magenta, PalePink);
            burstMain.gravityModifier = 0.6f;
            burstMain.simulationSpace = ParticleSystemSimulationSpace.World;
            burstMain.maxParticles = NoteCount * NoteBurstPixels * 2;
            ParticleSystem.EmissionModule burstEmission = burst.emission;
            burstEmission.enabled = true;
            burstEmission.rateOverTime = 0f;
            burstEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)NoteBurstPixels) });
            ParticleSystem.ShapeModule burstShape = burst.shape;
            burstShape.enabled = true;
            burstShape.shapeType = ParticleSystemShapeType.Sphere;
            burstShape.radius = 0.15f;
            FadeOut(burst);
            Shrink(burst, 0.35f);
            SetupRenderer(burst, pixelMaterial, 2);

            ParticleSystem.SubEmittersModule sub = system.subEmitters;
            sub.enabled = true;
            sub.AddSubEmitter(trail, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);
            sub.AddSubEmitter(burst, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);

            return system;
        }

        /// <summary>Píxeles que salen despedidos a ras de suelo con la onda del Golpe de bajo.</summary>
        private static ParticleSystem CreateDebris(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "Debris", new Vector3(0f, 0.25f, 0f));

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);   // BardBassDropVfx la recalcula con el radio real
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startColor = new ParticleSystem.MinMaxGradient(DeepPurple, Magenta);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = BassDropPixels * 2;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)BassDropPixels) });

            // Círculo horizontal: salen hacia fuera desde los pies.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            FadeOut(system);
            Shrink(system, 0.4f);
            SetupRenderer(system, material, 2);
            return system;
        }

        /// <summary>
        /// Destellos de la pista: nacen en un círculo horizontal (solo el borde con thickness 0, todo el disco con 1)
        /// y suben despacio. BardDanceFloorVfx ajusta el radio del círculo al abrir la pista.
        /// </summary>
        private static ParticleSystem CreateSparkles(Transform parent, string name, Material material, float thickness, float rate)
        {
            ParticleSystem system = NewSystem(parent, name, new Vector3(0f, 0.1f, 0f));

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startColor = new ParticleSystem.MinMaxGradient(SparkleYellow, PalePink);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            emission.rateOverDistance = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = DanceFloorRadius;
            shape.radiusThickness = thickness;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            // Hacia arriba, en ejes del mundo. Las tres curvas deben ser del mismo tipo (dos constantes).
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // Aparecen, brillan y se apagan.
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            SetupRenderer(system, material, 2);
            return system;
        }

        /// <summary>
        /// Destellos verdes de curación. No emiten por sí solos: BardDanceFloorVfx suelta unos cuantos sobre cada
        /// héroe curado, repartidos en una esfera pequeña alrededor del punto que le pasa.
        /// </summary>
        private static ParticleSystem CreateHealSparkles(Transform parent, Material material)
        {
            ParticleSystem system = NewSystem(parent, "HealSparkles", Vector3.zero);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(HealGreen, HealPale);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            FadeOut(system);
            SetupRenderer(system, material, 3);
            return system;
        }

        /// <summary>Quad plano en el suelo, apagado: lo enciende y lo coloca el script del efecto.</summary>
        private static Transform CreateGroundQuad(Transform parent, string name, Material material, int sortingOrder)
        {
            GameObject go = CreateChild(parent, name, new Vector3(0f, 0.06f, 0f));
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = sortingOrder;   // los del suelo se dibujan antes que las partículas

            go.SetActive(false);
            return go.transform;
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = CreateChild(parent, name, localPosition);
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
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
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

        private static GameObject CreateChild(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static void RemoveChildrenWithPrefix(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name.StartsWith(Prefix)) Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void DestroyComponent(Component component)
        {
            if (component != null) Object.DestroyImmediate(component);
        }

        private static void SetReference(Object component, string propertyName, Object value)
        {
            SerializedObject serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogWarning("[BardVfxSetup] " + component.GetType().Name + " no tiene el campo '" + propertyName + "'.");
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void SetArray(SerializedProperty array, Object[] values)
        {
            int count = values != null ? values.Length : 0;
            array.arraySize = count;
            for (int i = 0; i < count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
