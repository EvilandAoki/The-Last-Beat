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

        // Columna izquierda en coordenadas de la referencia 1920x1080 (relativas al centro).
        private const float LeftColumnX = -480f;

        private Button play;
        private OptionsPanel optionsPanel;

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

            bool left = logoOnLeft && logo != null;
            if (logo != null)
            {
                Vector2 logoPos = left ? new Vector2(LeftColumnX, 290f) : new Vector2(0f, 255f);
                Vector2 logoSize = left ? new Vector2(880f, 363f) : new Vector2(1100f, 454f);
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
            float buttonX = left ? LeftColumnX : 0f;
            float playY = left ? -20f : logo != null ? -50f : 20f;
            float optionsY = playY - 105f;
            float quitY = playY - 210f;
            play = UiKit.CreateButton(root, "Jugar", "JUGAR", new Vector2(buttonX, playY), new Vector2(420f, 90f), Play);
            Button options = UiKit.CreateButton(root, "Opciones", "OPCIONES", new Vector2(buttonX, optionsY), new Vector2(420f, 90f), OpenOptions);
            Button quit = UiKit.CreateButton(root, "Salir", "SALIR", new Vector2(buttonX, quitY), new Vector2(420f, 90f), Quit);
            StyleButton(play);
            StyleButton(options);
            StyleButton(quit);

            optionsPanel = OptionsPanel.Create(root, CloseOptions);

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
