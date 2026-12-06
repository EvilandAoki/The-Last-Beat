using System.Collections.Generic;
using System.IO;
using TheLastBeat.Dialogue;
using TheLastBeat.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Prólogo y epílogo en historieta. Menú The Last Beat/Historieta/Crear prólogo y epílogo:
    ///  1. Prepara las viñetas de Art/UI/Prologo (Prologo_1 … Prologo_6 y Epilogo): tamaño original, sin mipmaps y con
    ///     compresión de alta calidad.
    ///  2. Vuelve a importar docs/DIALOGOS.md, de donde salen las escenas prologo_1 … prologo_6 y epilogo.
    ///  3. Crea Scenes/Prologo.unity y Scenes/Epilogo.unity: una cámara en negro y el objeto "Historieta" con
    ///     ComicSequence (viñetas, paneos, capas de música y escena siguiente).
    ///  4. El botón Jugar del menú pasa a abrir el prólogo, y el prólogo carga Nivel1_v2. Si en la escena Prologo ya hay
    ///     otra escena puesta a mano en Next Scene, la conserva.
    ///  5. Build Profiles: Prologo detrás de MainMenu y Epilogo al final.
    /// Las viñetas, los paneos y las capas de cada una se definen en las tablas de abajo: para cambiarlos, edita la tabla
    /// y vuelve a ejecutar el menú. Es repetible; si falta una imagen, esa viñeta queda en negro hasta que llegue.
    /// </summary>
    public static class ComicSetup
    {
        private const string Tag = "ComicSetup";
        public const string ProloguePath = "Assets/_Project/Scenes/Prologo.unity";
        public const string EpiloguePath = "Assets/_Project/Scenes/Epilogo.unity";
        private const string ArtFolder = "Assets/_Project/Art/UI/Prologo";
        private const string MusicFolder = "Assets/_Project/Audio/Music";
        private const string MixerPath = "Assets/_Project/Audio/MainMixer.mixer";
        private const string MusicGroup = "Música";
        private const string AmbienceGroup = "Ambiente";
        private const string RootName = "Historieta";
        private const string LevelPath = "Assets/_Project/Scenes/Nivel1_v2.unity";

        /// <summary>Una viñeta: su diálogo, su imagen, hacia dónde mira la cámara, el aumento y cuánto suena cada capa.</summary>
        private readonly struct PanelSpec
        {
            public readonly string dialogueId;
            public readonly string image;
            public readonly Vector2 panFrom;
            public readonly Vector2 panTo;
            public readonly float zoomFrom;
            public readonly float zoomTo;
            public readonly float[] volumes;
            public readonly float silenceAfter;

            public PanelSpec(string dialogueId, string image, Vector2 panFrom, Vector2 panTo, float zoomFrom, float zoomTo,
                float[] volumes, float silenceAfter = -1f)
            {
                this.dialogueId = dialogueId;
                this.image = image;
                this.panFrom = panFrom;
                this.panTo = panTo;
                this.zoomFrom = zoomFrom;
                this.zoomTo = zoomTo;
                this.volumes = volumes;
                this.silenceAfter = silenceAfter;
            }
        }

        // Capas de la canción de la bardo, en el orden de los volúmenes de cada viñeta: bajo, batería, laúd, melodía.
        private static readonly string[] PrologueLayers =
            { "Bardo_Cancion_Bajo", "Bardo_Cancion_Bateria", "Bardo_Cancion_Laud", "Bardo_Cancion_Melodia" };
        private const string PrologueEnding = "Ambiente_Pueblo";

        // Paneo: x de -1 (borde izquierdo de la viñeta) a 1 (borde derecho); y de -1 (abajo) a 1 (arriba).
        private static readonly PanelSpec[] Prologue =
        {
            // El mundo sonaba: recorre el valle de izquierda a derecha. Canción completa.
            new PanelSpec("prologo_1", "Prologo_1", new Vector2(-1f, 0f), new Vector2(1f, 0f), 1.08f, 1.14f, new[] { 1f, 1f, 1f, 1f }),
            // El Gran Silencio: sube del valle gris al rey. Se va la batería.
            new PanelSpec("prologo_2", "Prologo_2", new Vector2(0f, -1f), new Vector2(0f, 1f), 1.08f, 1.16f, new[] { 1f, 0f, 1f, 1f }),
            // La última que recuerda: de la escuela muda a Lira. Se va el bajo.
            new PanelSpec("prologo_3", "Prologo_3", new Vector2(1f, 0.5f), new Vector2(-1f, 0.5f), 1.08f, 1.14f, new[] { 0f, 0f, 1f, 1f }),
            // El caballero sin reino: del castillo a Aldren. Siguen el laúd y la melodía.
            new PanelSpec("prologo_4", "Prologo_4", new Vector2(1f, 0.6f), new Vector2(-1f, 0.6f), 1.08f, 1.14f, new[] { 0f, 0f, 1f, 1f }),
            // La bruja y su fuego: de la fogata a Brasa, que está aparte. Se va la melodía.
            new PanelSpec("prologo_5", "Prologo_5", new Vector2(-1f, 0f), new Vector2(1f, 0f), 1.08f, 1.14f, new[] { 0f, 0f, 1f, 0f }),
            // El pueblo que no se oía: de los tres al pueblo, alejándose. El laúd se apaga a los 6 s y entra el viento.
            new PanelSpec("prologo_6", "Prologo_6", new Vector2(-1f, 0.4f), new Vector2(1f, 0.6f), 1.14f, 1.08f, new[] { 0f, 0f, 1f, 0f }, 6f),
        };

        private static readonly string[] EpilogueLayers = { "Pueblo_Liberado" };

        private static readonly PanelSpec[] Epilogue =
        {
            // Los cuatro salen de Retumbar al amanecer: de la puerta del pueblo al grupo.
            new PanelSpec("epilogo", "Epilogo", new Vector2(-1f, 0.8f), new Vector2(0.6f, 0.8f), 1.08f, 1.14f, new[] { 1f }),
        };

        [MenuItem("The Last Beat/Historieta/Crear prólogo y epílogo")]
        public static void Run()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuSetup.MainMenuPath) == null)
            {
                Debug.LogError($"[{Tag}] Falta la escena MainMenu. Ejecuta antes The Last Beat > Menús > Crear menú principal y pantallas de fin.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PrepareImages();
            DialogueImporter.Import();

            string menuName = Path.GetFileNameWithoutExtension(MenuSetup.MainMenuPath);
            string prologueName = Path.GetFileNameWithoutExtension(ProloguePath);

            MainMenuUI menu = OpenMenu();
            if (menu == null)
            {
                Debug.LogError($"[{Tag}] MainMenu no tiene MainMenuUI. Vuelve a crearla con The Last Beat > Menús > Crear menú principal y pantallas de fin.");
                return;
            }

            // El prólogo carga el nivel de la fase 2. Si esa escena no existiera, el nivel que hoy abre el botón Jugar.
            string menuTarget = new SerializedObject(menu).FindProperty("gameSceneName").stringValue;
            string level = Path.GetFileNameWithoutExtension(LevelPath);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LevelPath) == null && !string.IsNullOrEmpty(menuTarget) && menuTarget != prologueName)
                level = menuTarget;

            var missing = new List<string>();
            level = BuildScene(ProloguePath, null, level, Prologue, PrologueLayers, PrologueEnding, missing);
            BuildScene(EpiloguePath, menuName, menuName, Epilogue, EpilogueLayers, null, missing);

            menu = OpenMenu();
            var serializedMenu = new SerializedObject(menu);
            serializedMenu.FindProperty("gameSceneName").stringValue = prologueName;
            serializedMenu.ApplyModifiedPropertiesWithoutUndo();
            SetupUtils.SaveScene();

            SetupUtils.EnsureInBuild(ProloguePath, 1);
            SetupUtils.EnsureInBuild(EpiloguePath);

            bool levelInBuild = false;
            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
                if (buildScene.enabled && Path.GetFileNameWithoutExtension(buildScene.path) == level) levelInBuild = true;
            if (!levelInBuild)
                Debug.LogWarning($"[{Tag}] El prólogo carga '{level}', pero esa escena no está en Build Profiles. Agrégala o cambia Next Scene en Historieta (escena Prologo).");

            Debug.Log($"[{Tag}] Listo: Jugar abre Prologo, Prologo carga {level} y la victoria abre Epilogo, que vuelve a {menuName}. " +
                      (missing.Count == 0 ? "No falta nada." : "Falta: " + string.Join("; ", missing) + ".") +
                      " Para probar todo, dale Play en MainMenu (queda abierta).");
        }

        // ---------------------------------------------------------------- Escenas

        /// <summary>
        /// Abre la escena (o la crea vacía), le pone la cámara y el objeto Historieta y lo llena. next = null conserva la
        /// escena siguiente que ya tuviera guardada (o fallback si es nueva). Devuelve la escena siguiente que quedó.
        /// </summary>
        private static string BuildScene(string path, string next, string fallback, PanelSpec[] specs, string[] layerNames,
            string endingName, List<string> missing)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
            Scene scene = exists
                ? EditorSceneManager.OpenScene(path, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (SetupUtils.FindInScene<Camera>() == null) CreateCamera();

            GameObject root = SetupUtils.GetOrCreateRoot(RootName);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            ComicSequence comic = SetupUtils.GetOrAdd<ComicSequence>(root);
            var serialized = new SerializedObject(comic);

            SerializedProperty nextScene = serialized.FindProperty("nextScene");
            if (string.IsNullOrEmpty(next)) next = exists && !string.IsNullOrEmpty(nextScene.stringValue) ? nextScene.stringValue : fallback;
            nextScene.stringValue = next;

            SerializedProperty panels = serialized.FindProperty("panels");
            panels.arraySize = specs.Length;
            for (int i = 0; i < specs.Length; i++)
            {
                PanelSpec spec = specs[i];
                string imagePath = $"{ArtFolder}/{spec.image}.png";
                var image = AssetDatabase.LoadAssetAtPath<Texture2D>(imagePath);
                if (image == null) missing.Add($"la imagen {imagePath}");
                if (!DialogueRunner.Has(spec.dialogueId)) missing.Add($"el diálogo '{spec.dialogueId}' en docs/DIALOGOS.md");

                SerializedProperty panel = panels.GetArrayElementAtIndex(i);
                panel.FindPropertyRelative("dialogueId").stringValue = spec.dialogueId;
                panel.FindPropertyRelative("image").objectReferenceValue = image;
                panel.FindPropertyRelative("panFrom").vector2Value = spec.panFrom;
                panel.FindPropertyRelative("panTo").vector2Value = spec.panTo;
                panel.FindPropertyRelative("zoomFrom").floatValue = spec.zoomFrom;
                panel.FindPropertyRelative("zoomTo").floatValue = spec.zoomTo;
                panel.FindPropertyRelative("silenceAfter").floatValue = spec.silenceAfter;
                SerializedProperty volumes = panel.FindPropertyRelative("layerVolumes");
                volumes.arraySize = spec.volumes.Length;
                for (int v = 0; v < spec.volumes.Length; v++) volumes.GetArrayElementAtIndex(v).floatValue = spec.volumes[v];
            }

            SerializedProperty layers = serialized.FindProperty("layers");
            layers.arraySize = layerNames.Length;
            for (int i = 0; i < layerNames.Length; i++)
                layers.GetArrayElementAtIndex(i).objectReferenceValue = LoadClip(layerNames[i], missing);
            serialized.FindProperty("ending").objectReferenceValue = string.IsNullOrEmpty(endingName) ? null : LoadClip(endingName, missing);

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            serialized.FindProperty("musicGroup").objectReferenceValue = FindGroup(mixer, MusicGroup);
            serialized.FindProperty("ambienceGroup").objectReferenceValue = FindGroup(mixer, AmbienceGroup);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            return next;
        }

        /// <summary>Cámara en negro (la historieta se dibuja en un Canvas encima) con el AudioListener de la escena.</summary>
        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            cameraObject.AddComponent<AudioListener>();
        }

        private static MainMenuUI OpenMenu()
        {
            EditorSceneManager.OpenScene(MenuSetup.MainMenuPath, OpenSceneMode.Single);
            return SetupUtils.FindInScene<MainMenuUI>();
        }

        // ---------------------------------------------------------------- Recursos

        /// <summary>
        /// Importación de las viñetas: textura normal (no sprite), sin redondear a potencia de dos, sin mipmaps, sin canal
        /// alfa y con compresión de alta calidad, para que los degradados del cielo no se vean en escalones.
        /// </summary>
        private static void PrepareImages()
        {
            AssetDatabase.Refresh();
            var names = new List<string>();
            foreach (PanelSpec spec in Prologue) names.Add(spec.image);
            foreach (PanelSpec spec in Epilogue) names.Add(spec.image);

            foreach (string name in names)
            {
                var importer = AssetImporter.GetAtPath($"{ArtFolder}/{name}.png") as TextureImporter;
                if (importer == null) continue;
                bool ready = importer.textureType == TextureImporterType.Default
                             && importer.npotScale == TextureImporterNPOTScale.None
                             && !importer.mipmapEnabled
                             && importer.wrapMode == TextureWrapMode.Clamp
                             && importer.alphaSource == TextureImporterAlphaSource.None
                             && importer.maxTextureSize == 4096
                             && importer.textureCompression == TextureImporterCompression.CompressedHQ;
                if (ready) continue;

                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        private static AudioClip LoadClip(string name, List<string> missing)
        {
            string path = $"{MusicFolder}/{name}.ogg";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) missing.Add($"el audio {path}");
            return clip;
        }

        private static AudioMixerGroup FindGroup(AudioMixer mixer, string groupName)
        {
            if (mixer == null) return null;
            foreach (AudioMixerGroup candidate in mixer.FindMatchingGroups(groupName))
                if (candidate.name == groupName) return candidate;
            return null;
        }
    }
}
