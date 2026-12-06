using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Menú principal (tarea 35): el título del juego, Jugar (carga Pueblo) y Salir (cierra el juego; en el editor sale
    /// de Play). Construye su propio Canvas por código con el estilo del HUD y crea un EventSystem si la escena no tiene.
    /// Jugar queda seleccionado para poder empezar con Enter o con el mando.
    ///
    /// Arte (opcional, pack de arte): si se asignan fondo, logo, sprites de botón o fuentes, los usa; si se dejan vacíos
    /// el menú se ve igual que antes. Los asigna solo "The Last Beat > Arte > 4. Aplicar arte al menú principal".
    ///
    /// Estilo ornamentado (opcional): con el marco de los botones asignado (buttonFrame), el logo va más grande, los
    /// botones llevan el marco dorado con sus puntas sin deformar y un resaltado propio (MenuButtonHighlight), los
    /// controles se separan con estrellas y el pie va entre dos líneas doradas. Sin el marco, nada de esto cambia.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Tooltip("Nombre exacto de la escena del nivel en Build Profiles.")]
        [SerializeField] private string gameSceneName = "Pueblo";

        [Header("Textos")]
        [SerializeField] private string title = "EL ÚLTIMO COMPÁS";
        [SerializeField] private string subtitle = "The Last Beat";
        [SerializeField] private string controls = "Mover: WASD o flechas   ·   Atacar: J o clic   ·   Golpe fuerte: K   ·   Habilidades: Q y E";
        [SerializeField] private string footer = "Desarrollo de Videojuegos · Univalle";
        [SerializeField] private Color titleColor = new Color(0.85f, 0.6f, 1f);

        [Header("Arte (opcional)")]
        [Tooltip("Fondo a pantalla completa (Art/UI/Menu/fondo_menu.png).")]
        [SerializeField] private Sprite background;
        [Tooltip("Logo con el título. Si está, reemplaza los textos de título y subtítulo (Art/UI/Menu/logo_titulo.png).")]
        [SerializeField] private Sprite logo;
        [Tooltip("Sprite 9-slice del botón (Art/UI/Menu/boton_normal.png).")]
        [SerializeField] private Sprite buttonSprite;
        [Tooltip("Sprite del botón resaltado o seleccionado (Art/UI/Menu/boton_hover.png).")]
        [SerializeField] private Sprite buttonHoverSprite;
        [Tooltip("Fuente de títulos y botones (Art/Fonts/Anton-Regular.ttf).")]
        [SerializeField] private Font titleFont;
        [Tooltip("Fuente de textos pequeños (Art/Fonts/FiraSans-SemiBold.ttf).")]
        [SerializeField] private Font bodyFont;
        [Tooltip("Logo y botones a la izquierda, para fondos con los personajes a la derecha (como la portada JRPG). " +
                 "Apagado: todo centrado, como antes.")]
        [SerializeField] private bool logoOnLeft;

        [Header("Estilo ornamentado (opcional)")]
        [Tooltip("Marco dorado de los botones (Art/UI/Menu/marco_boton.png). Si está, el menú usa el estilo ornamentado.")]
        [SerializeField] private Sprite buttonFrame;
        [Tooltip("Parte de la imagen que ocupa el marco, de 0 a 1: x, y (desde abajo), ancho y alto. El resto es margen transparente.")]
        [SerializeField] private Rect buttonFrameArea = new Rect(0f, 0.335f, 1f, 0.33f);
        [Tooltip("Ancho de cada punta del marco, como fracción del ancho de la imagen. Las puntas no se estiran; el tramo central sí.")]
        [SerializeField, Range(0.02f, 0.45f)] private float buttonFrameCap = 0.149f;
        [Tooltip("Resplandor que aparece detrás del botón resaltado o seleccionado (Art/UI/Menu/brillo_boton.png).")]
        [SerializeField] private Sprite buttonGlow;
        [Tooltip("Estrella que separa los controles (Art/UI/Menu/estrella_menu.png).")]
        [SerializeField] private Sprite separator;
        [Tooltip("Línea dorada a cada lado del pie, con el rombo a la derecha (Art/UI/Menu/linea_pie.png).")]
        [SerializeField] private Sprite footerLine;
        [Tooltip("Fuente con serifa de los botones, los controles y el pie (Art/Fonts/Gupter-Bold.ttf).")]
        [SerializeField] private Font ornateFont;

        // Columna izquierda en coordenadas de la referencia 1920x1080 (relativas al centro).
        private const float LeftColumnX = -480f;
        // Estilo ornamentado, en las mismas coordenadas: centro del logo, columna de botones y, desde el borde de
        // abajo, la altura de los controles y la del pie.
        private const float OrnateLogoX = -470f;
        private const float OrnateColumnX = -478f;
        private const float ControlsY = 137f;
        private const float FooterY = 62f;

        private Button play;
        private OptionsPanel optionsPanel;
        private Sprite frameSprite;

        private void Awake()
        {
            Time.timeScale = 1f;
            UiKit.EnsureEventSystem();
            Build();
        }

        private void Start() => UiKit.Select(play);

        private void Play()
        {
            if (Application.CanStreamedLevelBeLoaded(gameSceneName)) SceneManager.LoadScene(gameSceneName);
            else Debug.LogError($"[MainMenuUI] La escena '{gameSceneName}' no está en Build Profiles. Ejecuta The Last Beat > Menús > Crear menú principal y pantallas de fin.", this);
        }

        private void OpenOptions() => optionsPanel.Open();

        private void CloseOptions() => UiKit.Select(play);

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            if (frameSprite != null) Destroy(frameSprite);
        }

        private void Build()
        {
            Transform canvas = UiKit.CreateCanvas(transform, "CanvasMenu", 0, true).transform;
            RectTransform root = UiKit.Stretch(canvas, "Menu");
            Image backgroundImage = UiKit.Fill(root, new Color(0.07f, 0.04f, 0.12f, 1f));
            if (background != null)
            {
                backgroundImage.sprite = background;
                backgroundImage.color = Color.white;
                backgroundImage.type = Image.Type.Simple;
                backgroundImage.preserveAspect = false;
            }

            bool ornate = buttonFrame != null;
            bool left = logoOnLeft && logo != null;
            if (logo != null)
            {
                Vector2 logoPos = ornate ? new Vector2(left ? OrnateLogoX : 0f, 300f) : left ? new Vector2(LeftColumnX, 290f) : new Vector2(0f, 255f);
                Vector2 logoSize = ornate ? new Vector2(900f, 386f) : left ? new Vector2(880f, 363f) : new Vector2(1100f, 454f);
                RectTransform logoRect = UiKit.Rect(root, "Logo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    logoPos, logoSize);
                Image logoImage = logoRect.gameObject.AddComponent<Image>();
                logoImage.sprite = logo;
                logoImage.preserveAspect = true;
                logoImage.raycastTarget = false;
            }
            else
            {
                Text titleLabel = UiKit.Label(UiKit.Rect(root, "Titulo", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 300f), new Vector2(-160f, 140f)), title, 110, TextAnchor.MiddleCenter, titleColor);
                Text subtitleLabel = UiKit.Label(UiKit.Rect(root, "Subtitulo", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 195f), new Vector2(-160f, 60f)), subtitle, 40, TextAnchor.MiddleCenter, Color.white);
                ApplyFont(titleLabel, titleFont);
                ApplyFont(subtitleLabel, titleFont);
            }

            // Con logo, los botones bajan para no tapar el ecualizador del logo. A la izquierda, van bajo el logo.
            float buttonX = !left ? 0f : ornate ? OrnateColumnX : LeftColumnX;
            float playY = ornate ? -17f : left ? -20f : logo != null ? -50f : 20f;
            float step = ornate ? 102f : 105f;
            Vector2 buttonSize = ornate ? new Vector2(450f, 88f) : new Vector2(420f, 90f);
            var positions = new[] { new Vector2(buttonX, playY), new Vector2(buttonX, playY - step), new Vector2(buttonX, playY - 2f * step) };

            // Los resplandores se crean antes que los botones para que queden dibujados detrás de ellos.
            var glows = new Image[positions.Length];
            if (ornate && buttonGlow != null)
                for (int i = 0; i < glows.Length; i++) glows[i] = CreateGlow(root, positions[i], buttonSize);

            play = UiKit.CreateButton(root, "Jugar", "JUGAR", positions[0], buttonSize, Play);
            Button options = UiKit.CreateButton(root, "Opciones", "OPCIONES", positions[1], buttonSize, OpenOptions);
            Button quit = UiKit.CreateButton(root, "Salir", "SALIR", positions[2], buttonSize, Quit);
            if (ornate)
            {
                frameSprite = CreateFrameSprite();
                FrameButton(play, glows[0]);
                FrameButton(options, glows[1]);
                FrameButton(quit, glows[2]);
            }
            else
            {
                StyleButton(play);
                StyleButton(options);
                StyleButton(quit);
            }

            optionsPanel = OptionsPanel.Create(root, CloseOptions);

            if (ornate)
            {
                BuildOrnateFooter(root);
                return;
            }

            if (background != null)
            {
                // Banda oscura detrás de los controles y el pie para que se lean sobre un fondo claro.
                RectTransform band = UiKit.Rect(root, "BandaInferior", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 170f));
                UiKit.Fill(band, new Color(0.12f, 0.07f, 0.03f, 0.6f));
            }

            Text controlsLabel = UiKit.Label(UiKit.Rect(root, "Controles", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 110f), new Vector2(-160f, 40f)), controls, 26, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.9f));
            Text footerLabel = UiKit.Label(UiKit.Rect(root, "Pie", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 40f), new Vector2(-160f, 40f)), footer, 24, TextAnchor.MiddleCenter, new Color(0.65f, 0.65f, 0.7f));
            ApplyFont(controlsLabel, bodyFont);
            ApplyFont(footerLabel, bodyFont);
        }

        // ---------------------------------------------------------------- Estilo ornamentado

        /// <summary>
        /// Recorta el marco de su imagen (que trae márgenes transparentes) y lo deja como sprite 9-slice solo en
        /// horizontal: las puntas, con su estrella, conservan su forma y el tramo central es el que se estira.
        /// </summary>
        private Sprite CreateFrameSprite()
        {
            Rect source = buttonFrame.rect;
            var area = new Rect(
                source.x + Mathf.Clamp01(buttonFrameArea.x) * source.width,
                source.y + Mathf.Clamp01(buttonFrameArea.y) * source.height,
                Mathf.Clamp01(buttonFrameArea.width) * source.width,
                Mathf.Clamp01(buttonFrameArea.height) * source.height);
            area.xMax = Mathf.Min(area.xMax, source.xMax);
            area.yMax = Mathf.Min(area.yMax, source.yMax);
            float cap = Mathf.Min(buttonFrameCap * source.width, area.width * 0.49f);
            Sprite sprite = Sprite.Create(buttonFrame.texture, area, new Vector2(0.5f, 0.5f), buttonFrame.pixelsPerUnit, 0,
                SpriteMeshType.FullRect, new Vector4(cap, 0f, cap, 0f));
            sprite.name = "MarcoBoton";
            return sprite;
        }

        /// <summary>Resplandor detrás de un botón: invisible hasta que MenuButtonHighlight lo enciende.</summary>
        private Image CreateGlow(RectTransform root, Vector2 position, Vector2 buttonSize)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform rect = UiKit.Rect(root, "Brillo", center, center, center, position,
                new Vector2(buttonSize.x * 1.38f, buttonSize.y * 2.5f));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = buttonGlow;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            return image;
        }

        /// <summary>Viste un botón de UiKit con el marco dorado, la letra con serifa y el resaltado del menú.</summary>
        private void FrameButton(Button button, Image glow)
        {
            var rect = (RectTransform)button.transform;
            if (button.targetGraphic is Image image)
            {
                image.sprite = frameSprite;
                image.type = Image.Type.Sliced;
                image.fillCenter = true;
                image.color = Color.white;
                // Las puntas se dibujan a la escala del alto del botón: ni se estiran ni se aplastan.
                float reference = image.canvas != null ? image.canvas.referencePixelsPerUnit : 100f;
                image.pixelsPerUnitMultiplier = frameSprite.rect.height / rect.sizeDelta.y * reference / frameSprite.pixelsPerUnit;
            }

            button.transition = Selectable.Transition.None; // el resaltado lo hace MenuButtonHighlight

            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                ApplyFont(label, ornateFont != null ? ornateFont : titleFont);
                label.fontSize = 52;
                label.rectTransform.localScale = new Vector3(0.88f, 1f, 1f); // letra algo condensada, como en el diseño
            }

            button.gameObject.AddComponent<MenuButtonHighlight>().Setup(button.targetGraphic, label, glow);
        }

        /// <summary>Controles separados por estrellas sobre una banda oscura y, debajo, el pie entre dos líneas doradas.</summary>
        private void BuildOrnateFooter(RectTransform root)
        {
            Font font = ornateFont != null ? ornateFont : bodyFont;

            RectTransform band = UiKit.Rect(root, "BandaInferior", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, ControlsY), new Vector2(0f, 70f));
            UiKit.Fill(band, new Color(0.1f, 0.05f, 0.02f, 0.55f));

            RectTransform controlsRow = Row(root, "Controles", ControlsY, 44f, 16f);
            string[] parts = controls.Split('·');
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) RowIcon(controlsRow, "Estrella" + i, separator, new Vector2(26f, 26f), false);
                RowLabel(controlsRow, "Control" + i, parts[i].Trim(), 30, new Color(0.98f, 0.95f, 0.88f), font);
            }

            RectTransform footerRow = Row(root, "Pie", FooterY, 40f, 18f);
            RowIcon(footerRow, "LineaIzquierda", footerLine, new Vector2(150f, 12f), false);
            RowLabel(footerRow, "Texto", footer, 27, new Color(0.95f, 0.91f, 0.82f), font);
            RowIcon(footerRow, "LineaDerecha", footerLine, new Vector2(150f, 12f), true);
        }

        /// <summary>Fila centrada a y unidades del borde inferior; su ancho sale de lo que tenga dentro.</summary>
        private static RectTransform Row(RectTransform root, string name, float y, float height, float spacing)
        {
            RectTransform row = UiKit.Rect(root, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, y), new Vector2(0f, height));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = row.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            return row;
        }

        private static void RowLabel(RectTransform row, string name, string text, int fontSize, Color color, Font font)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            Text label = UiKit.Label(UiKit.Rect(row, name, center, center, center, Vector2.zero, new Vector2(10f, 10f)),
                text, fontSize, TextAnchor.MiddleCenter, color);
            ApplyFont(label, font);
            label.horizontalOverflow = HorizontalWrapMode.Overflow; // una sola línea: el ancho lo da el texto
        }

        /// <summary>Imagen de tamaño fijo dentro de una fila. mirrored la voltea en horizontal. Sin sprite no crea nada.</summary>
        private static void RowIcon(RectTransform row, string name, Sprite sprite, Vector2 size, bool mirrored)
        {
            if (sprite == null) return;
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform rect = UiKit.Rect(row, name, center, center, center, Vector2.zero, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size.x;
            element.preferredHeight = size.y;
            if (mirrored) rect.localScale = new Vector3(-1f, 1f, 1f);
        }

        /// <summary>Pone los sprites del pack en un botón de UiKit. Sin sprites, el botón queda como lo dejó el tema (o como antes).</summary>
        private void StyleButton(Button button) =>
            UiKit.StyleButton(button, buttonSprite, buttonHoverSprite, titleFont, titleFont != null ? 42 : 0);

        private static void ApplyFont(Text label, Font font)
        {
            if (label == null || font == null) return;
            label.font = font;
            label.fontStyle = FontStyle.Normal; // Las fuentes del pack ya traen su peso; sin negrita sintética.
        }
    }
}
