using System.IO;
using TheLastBeat.Abilities;
using TheLastBeat.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Configuración de importación del pack de arte. Solo actúa la primera vez que se importa cada archivo (cuando
    /// todavía no tiene .meta), así que los ajustes que se hagan a mano después se respetan.
    ///  - Art/UI/**: Sprite (2D y UI), sin mipmaps, alfa transparente. Botones y panel con bordes 9-slice.
    ///  - Art/Environment/**: textura con Repeat, mipmaps, filtro trilineal y anisotropía 8; los *_normal como Normal Map.
    /// "The Last Beat > Arte > 0. Reaplicar importación" lo fuerza en todos los archivos.
    /// </summary>
    public class ArtPackImporter : AssetPostprocessor
    {
        internal static bool forceSettings;

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            bool ui = path.StartsWith(ArtPackSetup.UiRoot + "/");
            bool env = path.StartsWith(ArtPackSetup.EnvRoot + "/");
            if (!ui && !env) return;
            if (!forceSettings && !assetImporter.importSettingsMissing) return;

            var importer = (TextureImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(path);

            if (ui)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 2048;
                if (file.StartsWith("boton_")) importer.spriteBorder = new Vector4(32f, 32f, 32f, 32f);
                else if (file == "panel") importer.spriteBorder = new Vector4(40f, 40f, 40f, 40f);
            }
            else
            {
                importer.textureType = file.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear; // sin saltos entre mipmaps cuando el suelo se aleja
                importer.anisoLevel = 8;                    // la cámara ve el suelo inclinado: con menos se emborrona a lo lejos
                importer.maxTextureSize = 1024;
            }
        }
    }

    /// <summary>
    /// Pack de arte cálido (menú, íconos, texturas del pueblo). Menú The Last Beat/Arte:
    ///  1. Asigna los íconos a los ScriptableObjects de habilidades (el HUD los muestra solo).
    ///  2. Crea los materiales URP Lit del pueblo con su tiling en metros (UVs de ProBuilder: 1 unidad = 1 m).
    ///  3. Viste el blockout de Pueblo: materiales en suelos, muros, casas, tarima y escombros, y dos quads encima del
    ///     suelo para la calle de tierra y la plaza empedrada (sin collider, 1 y 2 cm sobre el suelo).
    ///  4. Asigna fondo, logo, botones y fuentes al MainMenuUI de MainMenu. Si están el logo ornamentado, el marco de
    ///     los botones y sus adornos (logo_menu, marco_boton, brillo_boton, estrella_menu, linea_pie y la fuente
    ///     Gupter), también los asigna y el menú pasa al estilo ornamentado.
    /// Todo es repetible y se puede deshacer con Ctrl+Z (o con git).
    /// </summary>
    public static class ArtPackSetup
    {
        private const string Tag = "ArtPackSetup";
        public const string UiRoot = "Assets/_Project/Art/UI";
        public const string EnvRoot = "Assets/_Project/Art/Environment";
        private const string IconsPath = UiRoot + "/Icons";
        private const string MenuArtPath = UiRoot + "/Menu";
        private const string TexPath = EnvRoot + "/Pueblo/Textures";
        private const string MatPath = EnvRoot + "/Pueblo/Materials";
        private const string FontsPath = "Assets/_Project/Art/Fonts";
        private const string AbilitiesPath = "Assets/_Project/ScriptableObjects/Abilities";
        private const string OverlaysName = "Suelos_Vestidos";
        private const string ThemeFolder = "Assets/_Project/Resources";
        private const string MixerPath = "Assets/_Project/Audio/MainMixer.mixer";

        private static readonly (string asset, string icon)[] AbilityIcons =
        {
            ("Embestida", "hab_embestida"),
            ("GiroConExplosion", "hab_giro"),
            ("GolpeDeSuelo", "hab_golpe_suelo"),
            ("OndaGiratoria", "hab_onda_giratoria"),
            ("Bard/Ability_GolpeDeBajo", "hab_golpe_de_bajo"),
            ("Bard/Ability_PistaDeBaile", "hab_pista_de_baile"),
        };

        // nombre, textura, metros que cubre una repetición, suavidad
        private static readonly (string name, string texture, float tileMeters, float smoothness)[] Materials =
        {
            ("Mat_Pasto", "pasto", 6f, 0.05f),
            ("Mat_Tierra", "tierra_camino", 5f, 0.1f),
            ("Mat_Empedrado", "plaza_empedrado", 4f, 0.2f),
            ("Mat_Madera", "madera_tablones", 3f, 0.15f),
            ("Mat_MuroPiedra", "muro_piedra", 2f, 0.1f),
            ("Mat_Tejas", "techo_tejas", 2.5f, 0.25f),
            ("Mat_Yeso", "yeso_pared", 3f, 0.1f),   // casas del Nivel 1 v2 (docs/arte/kits/kit_casas.json)
            ("Mat_Agua", "agua_rio", 3f, 0.85f),    // río del Nivel 1 v2
        };

        [MenuItem("The Last Beat/Arte/Todo (íconos, materiales, pueblo y menú)")]
        public static void RunAll()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            CreateUiTheme();
            AssignAbilityIcons();
            CreateMaterials();
            DressPueblo();
            ApplyMenuArt();
        }

        [MenuItem("The Last Beat/Arte/0. Reaplicar importación del pack de arte")]
        public static void ReapplyImportSettings()
        {
            ArtPackImporter.forceSettings = true;
            try
            {
                int count = 0;
                foreach (string folder in new[] { UiRoot, EnvRoot })
                {
                    if (!AssetDatabase.IsValidFolder(folder)) continue;
                    foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                    {
                        AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                        count++;
                    }
                }
                Debug.Log($"[{Tag}] Configuración de importación aplicada a {count} texturas.");
            }
            finally
            {
                ArtPackImporter.forceSettings = false;
            }
        }

        [MenuItem("The Last Beat/Arte/1. Asignar íconos de habilidades")]
        public static void AssignAbilityIcons()
        {
            int assigned = 0;
            foreach (var (asset, icon) in AbilityIcons)
            {
                var data = AssetDatabase.LoadAssetAtPath<AbilityData>($"{AbilitiesPath}/{asset}.asset");
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconsPath}/{icon}.png");
                if (data == null || sprite == null)
                {
                    Debug.LogWarning($"[{Tag}] No encontré {(data == null ? asset + ".asset" : icon + ".png como Sprite")}. " +
                                     "Si el PNG existe, ejecuta Arte > 0. Reaplicar importación.");
                    continue;
                }
                Undo.RecordObject(data, "Ícono de habilidad");
                data.icon = sprite;
                EditorUtility.SetDirty(data);
                assigned++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Íconos asignados: {assigned} de {AbilityIcons.Length}.");
        }

        [MenuItem("The Last Beat/Arte/2. Crear materiales URP del pueblo")]
        public static void CreateMaterials()
        {
            int made = 0;
            foreach (var m in Materials)
                if (GetOrCreateMaterial(m.name, m.texture, Vector2.one / m.tileMeters, m.smoothness) != null) made++;
            // Copias para los quads de calle y plaza: su UV va de 0 a 1, así que el tiling es tamaño / metros por repetición.
            GetOrCreateMaterial("Mat_Tierra_Calle", "tierra_camino", new Vector2(10f / 5f, 28f / 5f), 0.1f);
            GetOrCreateMaterial("Mat_Empedrado_Plaza", "plaza_empedrado", new Vector2(25f / 4f, 28f / 4f), 0.2f);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Materiales listos en {MatPath} ({made + 2}).");
        }

        [MenuItem("The Last Beat/Arte/3. Vestir el blockout del Pueblo")]
        public static void DressPueblo()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!SetupUtils.OpenPueblo()) return;
            CreateMaterials();

            GameObject blockout = SetupUtils.FindRoot("Blockout");
            if (blockout == null)
            {
                Debug.LogError($"[{Tag}] Pueblo no tiene el objeto raíz 'Blockout'.");
                return;
            }

            Material pasto = Load("Mat_Pasto"), tierra = Load("Mat_Tierra"), muro = Load("Mat_MuroPiedra");
            Material tejas = Load("Mat_Tejas"), madera = Load("Mat_Madera");
            int count = 0;
            foreach (MeshRenderer renderer in blockout.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.parent != null && renderer.transform.parent.name == OverlaysName) continue;
                string n = renderer.gameObject.name;
                Material target =
                    n == "Suelo_Pueblo" ? pasto :
                    n == "Suelo_Entrada" ? tierra :
                    n.StartsWith("Muro_") ? muro :
                    n.StartsWith("Casa_") ? tejas :
                    n == "Tarima" || n.StartsWith("Escombro_") ? madera : null;
                if (target == null) continue;

                Undo.RecordObject(renderer, "Material del pack de arte");
                Material[] slots = renderer.sharedMaterials;
                if (slots.Length == 0) slots = new Material[1];
                for (int i = 0; i < slots.Length; i++) slots[i] = target;
                renderer.sharedMaterials = slots;
                EditorUtility.SetDirty(renderer);
                count++;
            }

            // Calle (x -5..5, z -25..3) y plaza (x -12.5..12.5, z 2..30), según el blockout de la tarea 5.
            GameObject overlays = SetupUtils.GetOrCreateChild(blockout, OverlaysName);
            Floor(overlays, "Calle_Tierra", new Vector3(0f, 0.01f, -11f), new Vector2(10f, 28f), Load("Mat_Tierra_Calle"));
            Floor(overlays, "Plaza_Empedrado", new Vector3(0f, 0.02f, 16f), new Vector2(25f, 28f), Load("Mat_Empedrado_Plaza"));

            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Pueblo vestido: {count} objetos del blockout con material y 2 suelos encima (calle y plaza).");
        }

        [MenuItem("The Last Beat/Arte/4. Aplicar arte al menú principal")]
        public static void ApplyMenuArt()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuSetup.MainMenuPath) == null)
            {
                Debug.LogError($"[{Tag}] No existe {MenuSetup.MainMenuPath}. Ejecuta antes The Last Beat > Menús > Crear menú principal.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.OpenScene(MenuSetup.MainMenuPath, OpenSceneMode.Single);

            var menu = Object.FindFirstObjectByType<MainMenuUI>();
            if (menu == null)
            {
                Debug.LogError($"[{Tag}] MainMenu no tiene MainMenuUI.");
                return;
            }

            var so = new SerializedObject(menu);
            int ok = 0;
            ok += SetRef(so, "background", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/fondo_menu.png"));
            // El logo ornamentado, si está; si no, el del pack.
            Sprite logo = AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/logo_menu.png");
            if (logo == null) logo = AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/logo_titulo.png");
            ok += SetRef(so, "logo", logo);
            ok += SetRef(so, "buttonSprite", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/boton_normal.png"));
            ok += SetRef(so, "buttonHoverSprite", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/boton_hover.png"));
            ok += SetRef(so, "titleFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/Anton-Regular.ttf"));
            ok += SetRef(so, "bodyFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/FiraSans-SemiBold.ttf"));
            // La portada tiene a los personajes a la derecha: logo y botones a la izquierda.
            SerializedProperty left = so.FindProperty("logoOnLeft");
            if (left != null) left.boolValue = true;
            else Debug.LogWarning($"[{Tag}] MainMenuUI no tiene 'logoOnLeft'. Usa el MainMenuUI.cs del pack de arte v2.");

            // Estilo ornamentado: marco de los botones, resplandor, estrella, línea del pie y fuente con serifa. Lo que
            // falte se deja vacío; sin el marco, el menú vuelve solo al estilo del pack.
            int ornate = 0;
            ornate += SetOptional(so, "buttonFrame", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/marco_boton.png"));
            ornate += SetOptional(so, "buttonGlow", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/brillo_boton.png"));
            ornate += SetOptional(so, "separator", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/estrella_menu.png"));
            ornate += SetOptional(so, "footerLine", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/linea_pie.png"));
            ornate += SetOptional(so, "ornateFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/Gupter-Bold.ttf"));
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[{Tag}] Menú principal: {ok} de 6 campos de arte asignados y {ornate} de 5 del estilo ornamentado.");
        }

        [MenuItem("The Last Beat/Arte/5. Crear tema de UI")]
        public static void CreateUiTheme()
        {
            SetupUtils.EnsureFolder(ThemeFolder);
            string path = $"{ThemeFolder}/{UiTheme.ResourceName}.asset";
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(path);
            bool isNew = theme == null;
            if (isNew) theme = ScriptableObject.CreateInstance<UiTheme>();

            int ok = 0;
            ok += SetField(theme, "panel", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/panel.png"));
            ok += SetField(theme, "buttonNormal", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/boton_normal.png"));
            ok += SetField(theme, "buttonHover", AssetDatabase.LoadAssetAtPath<Sprite>($"{MenuArtPath}/boton_hover.png"));
            ok += SetField(theme, "titleFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/Anton-Regular.ttf"));
            ok += SetField(theme, "bodyFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/FiraSans-SemiBold.ttf"));
            ok += SetField(theme, "numberFont", AssetDatabase.LoadAssetAtPath<Font>($"{FontsPath}/FiraSans-Bold.ttf"));
            ok += SetField(theme, "mixer", AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath));

            if (isNew) AssetDatabase.CreateAsset(theme, path);
            else EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Tema de UI en {path}: {ok} de 7 campos asignados. Sin tema, la interfaz se ve como antes.");
        }

        // ------------------------------------------------------------------------------------------------------

        private static int SetField(UiTheme theme, string field, Object value)
        {
            var so = new SerializedObject(theme);
            SerializedProperty property = so.FindProperty(field);
            if (property == null || value == null)
            {
                Debug.LogWarning($"[{Tag}] UiTheme: no pude asignar '{field}'" + (value == null ? " (no encontré el asset; ¿ya importó Unity?)." : "."));
                return 0;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        private static Material GetOrCreateMaterial(string name, string texture, Vector2 tiling, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"[{Tag}] No encontré el shader 'Universal Render Pipeline/Lit'.");
                return null;
            }
            SetupUtils.EnsureFolder(MatPath);
            string path = $"{MatPath}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);

            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexPath}/{texture}.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexPath}/{texture}_normal.png");
            if (baseMap == null) Debug.LogWarning($"[{Tag}] Falta {TexPath}/{texture}.png");

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.SetTexture("_BumpMap", null);
                material.DisableKeyword("_NORMALMAP");
            }

            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatPath}/{name}.mat");

        /// <summary>Quad horizontal sin collider (no cambia la física ni el NavMesh por colisión). Repetible.</summary>
        private static void Floor(GameObject parent, string name, Vector3 position, Vector2 size, Material material)
        {
            Transform existing = parent.transform.Find(name);
            GameObject quad;
            if (existing != null) quad = existing.gameObject;
            else
            {
                quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = name;
                Undo.RegisterCreatedObjectUndo(quad, "Suelo vestido");
                quad.transform.SetParent(parent.transform, false);
            }

            Collider collider = quad.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);

            Undo.RecordObject(quad.transform, "Suelo vestido");
            quad.transform.position = position;
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // mira hacia arriba; la parte de arriba de la textura queda al norte
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        /// <summary>Asigna un campo opcional: si el asset no existe lo deja vacío, sin avisar. Devuelve 1 si quedó asignado.</summary>
        private static int SetOptional(SerializedObject so, string field, Object value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property == null) return 0;
            property.objectReferenceValue = value;
            return value != null ? 1 : 0;
        }

        private static int SetRef(SerializedObject so, string field, Object value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[{Tag}] MainMenuUI no tiene el campo '{field}'. Usa el MainMenuUI.cs del pack de arte.");
                return 0;
            }
            if (value == null)
            {
                Debug.LogWarning($"[{Tag}] No encontré el asset para '{field}'.");
                return 0;
            }
            property.objectReferenceValue = value;
            return 1;
        }
    }
}
