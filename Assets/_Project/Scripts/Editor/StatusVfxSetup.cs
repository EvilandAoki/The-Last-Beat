using TheLastBeat.Companions;
using TheLastBeat.DebugTools;
using TheLastBeat.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Efectos de los tres estados de #63, como prefabs con pooling en VFX/Prefabs y registrados en VfxLibrary.asset:
    ///  1. VFX_Aturdido (VfxKind.StunStars): tres estrellas doradas que giran sobre la cabeza.
    ///  2. VFX_Ralentizado (VfxKind.SlowFrost): flechas hacia abajo y escarcha que cae despacio alrededor de la cabeza.
    ///  3. VFX_Silenciado (VfxKind.Silenced): nota tachada sobre Lira y notas apagadas que se caen.
    /// Son de Vfx.Follow: quedan encendidos hasta Vfx.Stop y se apagan solos en menos de 1,2 s. Aturdido y ralentizado
    /// los pone StatusEffectVfx al empezar el estado; el silencio de Lira lo pone SongSilenceVfx, que este menú ofrece
    /// añadir al prefab de la bardo. Texturas y materiales se generan por código en VFX/Estados.
    ///
    /// Menú: The Last Beat > Arte > Estados. Es repetible: rehace los prefabs y conserva sus GUID.
    /// </summary>
    public static class StatusVfxSetup
    {
        private const string Tag = "StatusVfxSetup";
        private const string Title = "Estados";
        private const string Folder = "Assets/_Project/VFX/Estados";
        private const string PrefabFolder = "Assets/_Project/VFX/Prefabs";
        private const string LibraryPath = "Assets/_Project/VFX/Resources/VfxLibrary.asset";
        private const string BardPrefabPath = "Assets/_Project/Prefabs/Heroes/Bardo.prefab";
        private const string PreviewName = "Estados_Prueba";

        // ---------- Ajustes (cambiar aquí y volver a ejecutar el menú) ----------
        private const float StunRadius = 0.34f;          // radio del giro de las estrellas, en metros
        private const float StunTurnsPerSecond = 1.1f;
        private const float StunLift = 0.16f;            // lo que el giro queda por encima del anclaje de la cabeza
        private const float SlowRadius = 0.42f;
        private const float SilenceLift = 0.32f;

        // Cuántos se crean de antemano: el Temblor puede aturdir a un grupo entero y la Cortina ralentiza a los que la cruzan.
        private const int StunPrewarm = 8;
        private const int SlowPrewarm = 8;
        private const int SilencePrewarm = 1;

        private static readonly Vector3 PreviewPosition = new Vector3(6f, 0f, -6.5f);   // a la derecha de la fila de Gromm

        private static readonly Color StarGold = new Color(1.00f, 0.84f, 0.22f, 1f);
        private static readonly Color StarCore = new Color(1.00f, 0.97f, 0.78f, 1f);
        private static readonly Color Frost = new Color(0.62f, 0.88f, 1.00f, 1f);
        private static readonly Color FrostLight = new Color(0.90f, 0.97f, 1.00f, 1f);
        private static readonly Color NoteLilac = new Color(0.86f, 0.76f, 0.98f, 1f);
        private static readonly Color NoteGrey = new Color(0.60f, 0.55f, 0.70f, 1f);
        private static readonly Color SlashRed = new Color(1.00f, 0.27f, 0.22f, 1f);

        [MenuItem("The Last Beat/Arte/Estados: crear los efectos (aturdimiento, ralentización y silencio)")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;

            VfxLibrary library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (library == null)
            {
                EditorUtility.DisplayDialog(Title, "No encuentro " + LibraryPath + ".\nEjecuta primero \"The Last Beat > VFX > Crear efectos (tarea 33)\".", "Entendido");
                return;
            }

            // ----- Texturas y materiales -----
            SetupUtils.EnsureFolder(Folder);
            SetupUtils.EnsureFolder(PrefabFolder);
            Texture2D starTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoEstrella.png", 64, 64, StarPixel);
            Texture2D dotTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoPunto.png", 32, 32, ModelVfxUtils.SoftDotPixel);
            Texture2D chevronTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoFlechas.png", 64, 64, ChevronPixel);
            Texture2D flakeTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoEscarcha.png", 32, 32, FlakePixel);
            Texture2D muteTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoNotaTachada.png", 128, 128, MutedNotePixel);
            Texture2D noteTexture = ModelVfxUtils.WriteTexture(Folder + "/T_VFX_EstadoNota.png", 64, 64, NotePixel);

            Material starMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoEstrella.mat", starTexture, false);
            Material glintMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoDestello.mat", dotTexture, true);
            Material chevronMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoFlechas.mat", chevronTexture, false);
            Material flakeMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoEscarcha.mat", flakeTexture, true);
            Material muteMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoNotaTachada.mat", muteTexture, false);
            Material noteMaterial = ModelVfxUtils.WriteMaterial(Folder + "/M_VFX_EstadoNota.mat", noteTexture, false);
            if (starMaterial == null || glintMaterial == null || chevronMaterial == null || flakeMaterial == null ||
                muteMaterial == null || noteMaterial == null) return;

            // ----- Prefabs -----
            PooledEffect stun = SavePrefab("VFX_Aturdido", go => BuildStun(go, starMaterial, glintMaterial));
            PooledEffect slow = SavePrefab("VFX_Ralentizado", go => BuildSlow(go, flakeMaterial, chevronMaterial));
            PooledEffect silence = SavePrefab("VFX_Silenciado", go => BuildSilence(go, muteMaterial, noteMaterial));
            if (stun == null || slow == null || silence == null)
            {
                Debug.LogError($"[{Tag}] No se pudo guardar alguno de los prefabs en {PrefabFolder}.");
                return;
            }

            // ----- Biblioteca -----
            library.EnsureExtras();
            bool registered = Register(library, VfxKind.StunStars, stun, StunPrewarm)
                              & Register(library, VfxKind.SlowFrost, slow, SlowPrewarm)
                              & Register(library, VfxKind.Silenced, silence, SilencePrewarm);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            if (!registered) return;

            Debug.Log($"[{Tag}] Estados listos: VFX_Aturdido, VFX_Ralentizado y VFX_Silenciado en {PrefabFolder}, registrados en {LibraryPath} " +
                      "como StunStars, SlowFrost y Silenced.");

            OfferBardHook();

            if (EditorUtility.DisplayDialog(Title, "Los tres efectos quedaron en " + PrefabFolder + " y en la biblioteca.\n\n" +
                                                   "¿Abrir la escena de prueba para verlos?", "Abrir", "Ahora no"))
                OpenTestScene();
        }

        [MenuItem("The Last Beat/Arte/Estados: verlos en la escena de prueba Test_47_Personajes")]
        public static void OpenTestScene()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ModelSetupUtils.TestScenePath) == null)
            {
                EditorUtility.DisplayDialog(Title, "Todavía no existe " + ModelSetupUtils.TestScenePath +
                                                   ".\nSe crea al montar cualquier personaje (por ejemplo, \"Gromm: verlo en la escena de prueba\").", "Entendido");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ModelSetupUtils.TestScenePath, OpenSceneMode.Single);

            GameObject preview = SetupUtils.FindRoot(PreviewName);
            if (preview == null) preview = new GameObject(PreviewName);
            preview.transform.SetPositionAndRotation(PreviewPosition, Quaternion.identity);
            if (preview.GetComponent<StatusVfxPreview>() == null) preview.AddComponent<StatusVfxPreview>();

            SetupUtils.SaveScene();
            Selection.activeGameObject = preview;
            Debug.Log($"[{Tag}] {PreviewName} en {ModelSetupUtils.TestScenePath}. Dale Play: de izquierda a derecha, aturdido, ralentizado y silenciada; " +
                      "se encienden 5 s y se apagan 1,5 s. Si quedan fuera de la cámara, mueve el objeto.");
        }

        // ---------------------------------------------------------------- Prefabs y biblioteca

        private static PooledEffect SavePrefab(string name, System.Action<GameObject> build)
        {
            string path = PrefabFolder + "/" + name + ".prefab";
            var go = new GameObject(name, typeof(ParticleSystem), typeof(PooledEffect));
            try
            {
                go.GetComponent<ParticleSystem>().Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                build(go);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
                return saved != null ? saved.GetComponent<PooledEffect>() : null;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool Register(VfxLibrary library, VfxKind kind, PooledEffect prefab, int prewarm)
        {
            VfxLibrary.Entry entry = library.Get(kind);
            if (entry == null)
            {
                Debug.LogError($"[{Tag}] La biblioteca no tiene la entrada {kind}: ejecuta \"The Last Beat > Fase 2 > 3\" y repite.");
                return false;
            }

            entry.prefab = prefab;
            entry.prewarm = Mathf.Max(1, prewarm);
            return true;
        }

        /// <summary>
        /// El silencio de Lira no es un StatusEffects: lo lleva su SongBuff. Si el prefab de la bardo todavía no tiene
        /// quien lo dibuje, pregunta antes de añadirle SongSilenceVfx (es un prefab de juego, no de arte).
        /// </summary>
        private static void OfferBardHook()
        {
            var bard = AssetDatabase.LoadAssetAtPath<GameObject>(BardPrefabPath);
            if (bard == null || bard.GetComponentInChildren<SongBuff>(true) == null) return;
            if (bard.GetComponentInChildren<SongSilenceVfx>(true) != null) return;

            if (!EditorUtility.DisplayDialog(Title,
                    "El silencio de Lira lo dibuja el componente SongSilenceVfx, junto a su SongBuff.\n\n" +
                    "¿Añadirlo ahora a " + BardPrefabPath + "?\n\nSi prefieres que lo haga quien lleva ese prefab, elige \"Ahora no\": " +
                    "es añadir el componente al objeto que tiene el SongBuff.", "Añadir", "Ahora no")) return;

            GameObject root = PrefabUtility.LoadPrefabContents(BardPrefabPath);
            try
            {
                SongBuff song = root.GetComponentInChildren<SongBuff>(true);
                if (song == null) return;
                SongSilenceVfx vfx = song.gameObject.AddComponent<SongSilenceVfx>();
                ModelVfxUtils.SetReference(vfx, "song", song);
                PrefabUtility.SaveAsPrefabAsset(root, BardPrefabPath);
                Debug.Log($"[{Tag}] SongSilenceVfx añadido a {BardPrefabPath}, en el objeto \"{song.gameObject.name}\".");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- 1. Aturdido

        /// <summary>
        /// Tres estrellas que giran en un aro sobre la cabeza. Cada una es un emisor que da vueltas dejando partículas
        /// que encogen: se lee como una estrella con una cola corta. La raíz pone los destellos del aro.
        /// </summary>
        private static void BuildStun(GameObject go, Material starMaterial, Material glintMaterial)
        {
            ParticleSystem root = go.GetComponent<ParticleSystem>();
            Looping(root, 0.5f, 0.62f, 0.05f, 0.11f, 14, 9f);
            ParticleSystem.MainModule main = root.main;
            main.startColor = new ParticleSystem.MinMaxGradient(StarGold, StarCore);
            Ring(root, StunRadius * 1.05f, StunLift, false);
            ModelVfxUtils.FadeOut(root);
            ModelVfxUtils.SetupRenderer(root, glintMaterial, 5);

            for (int i = 0; i < 3; i++)
            {
                ParticleSystem star = ModelVfxUtils.NewSystem(go.transform, "Estrella" + (i + 1), Vector3.zero);
                star.transform.localRotation = Quaternion.Euler(0f, 120f * i, 0f);   // repartidas en el aro
                Looping(star, 0.15f, 0.19f, 0.26f, 0.3f, 12, 30f);    // vida corta: la cola ocupa un sexto del aro
                ParticleSystem.MainModule starMain = star.main;
                starMain.startColor = new ParticleSystem.MinMaxGradient(StarCore, StarGold);
                starMain.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                Ring(star, StunRadius, StunLift, true);
                ModelVfxUtils.Shrink(star, 0.15f);
                ModelVfxUtils.SetupRenderer(star, starMaterial, 6);
            }
        }

        // ---------------------------------------------------------------- 2. Ralentizado

        /// <summary>Escarcha que cae despacio alrededor de la cabeza (la raíz) y dos flechas hacia abajo que bajan y se repiten.</summary>
        private static void BuildSlow(GameObject go, Material flakeMaterial, Material chevronMaterial)
        {
            ParticleSystem root = go.GetComponent<ParticleSystem>();
            Looping(root, 0.95f, 1.2f, 0.09f, 0.16f, 18, 10f);
            ParticleSystem.MainModule main = root.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Frost, FrostLight);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Ring(root, SlowRadius, 0.12f, false);
            Fall(root, 0.5f);
            FadeInOut(root, 0.15f);
            ModelVfxUtils.SetupRenderer(root, flakeMaterial, 5);

            ParticleSystem arrows = ModelVfxUtils.NewSystem(go.transform, "Flechas", new Vector3(0f, 0.5f, 0f));
            Looping(arrows, 0.75f, 0.75f, 0.44f, 0.44f, 4, 1.7f);
            ParticleSystem.MainModule arrowsMain = arrows.main;
            arrowsMain.startColor = Frost;
            Point(arrows);
            Fall(arrows, 0.5f);
            FadeInOut(arrows, 0.25f);
            ModelVfxUtils.SetupRenderer(arrows, chevronMaterial, 6);
        }

        // ---------------------------------------------------------------- 3. Silenciada

        /// <summary>Nota tachada que late sobre la cabeza de Lira (la raíz) y notas apagadas que se le caen.</summary>
        private static void BuildSilence(GameObject go, Material muteMaterial, Material noteMaterial)
        {
            ParticleSystem root = go.GetComponent<ParticleSystem>();
            Looping(root, 0.9f, 0.9f, 0.62f, 0.62f, 4, 1.7f);
            ParticleSystem.MainModule main = root.main;
            main.startColor = Color.white;                    // los colores vienen de la textura: nota lila y raya roja
            Point(root);
            ParticleSystem.ShapeModule shape = root.shape;
            shape.position = new Vector3(0f, SilenceLift, 0f);
            FadeInOut(root, 0.2f);
            ModelVfxUtils.Grow(root, 1.12f);
            ModelVfxUtils.SetupRenderer(root, muteMaterial, 6);

            ParticleSystem notes = ModelVfxUtils.NewSystem(go.transform, "NotasApagadas", Vector3.zero);
            Looping(notes, 0.7f, 0.85f, 0.17f, 0.24f, 6, 2.6f);
            ParticleSystem.MainModule notesMain = notes.main;
            notesMain.startColor = new ParticleSystem.MinMaxGradient(NoteGrey, NoteLilac);
            notesMain.startRotation = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            Ring(notes, 0.3f, 0.1f, false);
            Fall(notes, 0.45f);
            FadeInOut(notes, 0.2f);
            ModelVfxUtils.SetupRenderer(notes, noteMaterial, 5);
        }

        // ---------------------------------------------------------------- Partículas

        /// <summary>
        /// Sistema en bucle, quieto y en espacio local (sigue al que lo lleva). Las vidas son cortas a propósito: al
        /// pedir Stop deja de emitir y el efecto vuelve al pool cuando muere la última partícula de la raíz.
        /// </summary>
        private static void Looping(ParticleSystem system, float minLife, float maxLife, float minSize, float maxSize, int maxParticles, float rate)
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;     // Vfx.Follow da el tamaño con la escala de la raíz
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            emission.rateOverDistance = 0f;
        }

        /// <summary>
        /// Aro horizontal de radio radius, lift metros por encima del sistema. Con orbit, el punto de emisión recorre el
        /// aro a StunTurnsPerSecond vueltas por segundo en lugar de salir al azar.
        /// </summary>
        private static void Ring(ParticleSystem system, float radius, float lift, bool orbit)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0f;
            shape.arc = 360f;
            shape.position = new Vector3(0f, lift, 0f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            if (!orbit) return;

            shape.arcMode = ParticleSystemShapeMultiModeValue.Loop;
            shape.arcSpread = 0f;
            shape.arcSpeed = StunTurnsPerSecond;
        }

        /// <summary>Todas las partículas nacen en el mismo punto.</summary>
        private static void Point(ParticleSystem system)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.001f;
            shape.radiusThickness = 0f;
        }

        /// <summary>Caen a velocidad constante, sin gravedad: el estado frena, no tira.</summary>
        private static void Fall(ParticleSystem system, float metresPerSecond)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0f;
            velocity.y = -metresPerSecond;
            velocity.z = 0f;
        }

        /// <summary>Aparecen, se sostienen y se apagan: peakAt es la parte de su vida en la que ya se ven enteras.</summary>
        private static void FadeInOut(ParticleSystem system, float peakAt)
        {
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, Mathf.Clamp(peakAt, 0.02f, 0.5f)),
                    new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f),
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        // ---------------------------------------------------------------- Texturas

        /// <summary>Estrella de cinco puntas, con el centro claro y el borde dorado.</summary>
        private static Color StarPixel(float u, float v)
        {
            float x = u * 2f - 1f;
            float y = v * 2f - 1f;
            float distance = Mathf.Sqrt(x * x + y * y);
            float slice = Mathf.PI * 2f / 5f;
            float angle = Mathf.Repeat(Mathf.Atan2(y, x) - Mathf.PI * 0.5f + slice * 0.5f, slice) / slice;   // 0.5 en cada punta
            float tip = 1f - Mathf.Abs(angle - 0.5f) * 2f;
            float edge = Mathf.Lerp(0.4f, 0.94f, tip * tip);

            float body = 1f - ModelVfxUtils.Smooth(edge - 0.1f, edge, distance);
            Color color = Color.Lerp(Color.white, new Color(1f, 0.82f, 0.45f, 1f), Mathf.Clamp01(distance / Mathf.Max(0.01f, edge)));
            color.a = body;
            return color;
        }

        /// <summary>Dos flechas hacia abajo, una sobre otra.</summary>
        private static Color ChevronPixel(float u, float v)
        {
            float x = Mathf.Abs(u * 2f - 1f);
            float y = v * 2f - 1f;
            if (x > 0.78f) return new Color(1f, 1f, 1f, 0f);

            float alpha = 0f;
            for (int i = 0; i < 2; i++)
            {
                float apex = -0.72f + 0.6f * i;                              // la punta, abajo
                float distance = Mathf.Abs(y - (apex + x * 0.75f)) * 0.8f;     // 0.8: grosor medido de través, no en vertical
                alpha = Mathf.Max(alpha, 1f - ModelVfxUtils.Smooth(0.1f, 0.17f, distance));
            }

            alpha *= 1f - ModelVfxUtils.Smooth(0.62f, 0.78f, x);
            return new Color(1f, 1f, 1f, alpha);
        }

        /// <summary>Copo pequeño: tres rayas cruzadas con el centro encendido.</summary>
        private static Color FlakePixel(float u, float v)
        {
            float x = u * 2f - 1f;
            float y = v * 2f - 1f;
            float distance = Mathf.Sqrt(x * x + y * y);
            float lines = 0f;
            for (int i = 0; i < 3; i++)
            {
                float angle = Mathf.PI / 3f * i;
                float across = Mathf.Abs(x * Mathf.Sin(angle) - y * Mathf.Cos(angle));
                lines = Mathf.Max(lines, 1f - ModelVfxUtils.Smooth(0.06f, 0.2f, across));
            }

            float alpha = lines * (1f - ModelVfxUtils.Smooth(0.6f, 0.92f, distance));
            alpha = Mathf.Max(alpha, 1f - ModelVfxUtils.Smooth(0.05f, 0.4f, distance));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        }

        /// <summary>Corchea blanca: el color lo pone la partícula.</summary>
        private static Color NotePixel(float u, float v)
        {
            return new Color(1f, 1f, 1f, NoteAlpha(u * 2f - 1f, v * 2f - 1f));
        }

        /// <summary>Corchea lila tachada con una raya roja: el icono de "silenciada".</summary>
        private static Color MutedNotePixel(float u, float v)
        {
            float x = u * 2f - 1f;
            float y = v * 2f - 1f;
            float note = NoteAlpha(x * 1.15f, y * 1.15f);
            float slashDistance = DistanceToSegment(new Vector2(x, y), new Vector2(-0.66f, 0.66f), new Vector2(0.66f, -0.66f));
            float slash = 1f - ModelVfxUtils.Smooth(0.08f, 0.13f, slashDistance);
            float outline = 1f - ModelVfxUtils.Smooth(0.13f, 0.2f, slashDistance);

            Color color = Color.Lerp(NoteLilac, new Color(0.2f, 0.06f, 0.08f, 1f), outline);
            color = Color.Lerp(color, SlashRed, slash);
            color.a = Mathf.Clamp01(Mathf.Max(note, outline));
            return color;
        }

        /// <summary>Corchea en coordenadas de -1 a 1: cabeza ovalada, plica y un corchete que cae hacia la derecha.</summary>
        private static float NoteAlpha(float x, float y)
        {
            // Cabeza: óvalo inclinado, abajo a la izquierda.
            float hx = x + 0.2f;
            float hy = y + 0.5f;
            float rx = hx * 0.94f + hy * 0.34f;
            float ry = -hx * 0.34f + hy * 0.94f;
            float head = 1f - ModelVfxUtils.Smooth(0.85f, 1.05f, Mathf.Sqrt(rx * rx / (0.3f * 0.3f) + ry * ry / (0.21f * 0.21f)));

            var point = new Vector2(x, y);
            float stem = 1f - ModelVfxUtils.Smooth(0.045f, 0.075f, DistanceToSegment(point, new Vector2(0.06f, -0.44f), new Vector2(0.06f, 0.66f)));
            float flagTop = 1f - ModelVfxUtils.Smooth(0.06f, 0.1f, DistanceToSegment(point, new Vector2(0.08f, 0.64f), new Vector2(0.42f, 0.28f)));
            float flagEnd = 1f - ModelVfxUtils.Smooth(0.05f, 0.09f, DistanceToSegment(point, new Vector2(0.42f, 0.28f), new Vector2(0.4f, 0.02f)));
            return Mathf.Clamp01(Mathf.Max(Mathf.Max(head, stem), Mathf.Max(flagTop, flagEnd)));
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 line = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, line) / Mathf.Max(0.0001f, line.sqrMagnitude));
            return (point - (start + line * t)).magnitude;
        }
    }
}
