using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Piezas de interfaz construidas por código con el mismo estilo que el HUD (tarea 34): Canvas escalado a 1920x1080,
    /// texto blanco en negrita con contorno negro y paneles oscuros. Las usan los mensajes del nivel (tarea 20), las
    /// pantallas de fin y el menú principal (tarea 35). No necesitan assets: todo sale de la fuente integrada de Unity.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color ButtonColor = new Color(0.16f, 0.12f, 0.22f, 0.95f);
        public static readonly Color ButtonHighlight = new Color(0.55f, 0.3f, 0.75f, 1f);

        private static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Canvas en pantalla. Con interactive=true lleva GraphicRaycaster para que funcionen los botones.</summary>
        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            if (interactive) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Un rectángulo que ocupa todo el padre.</summary>
        public static RectTransform Stretch(Transform parent, string name)
        {
            RectTransform rect = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rect;
        }

        /// <summary>Un color plano (sin sprite) que ocupa todo el rectángulo dado.</summary>
        public static Image Fill(RectTransform rect, Color color, bool raycastTarget = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        /// <summary>
        /// Panel del tema (madera oscura con filete dorado, 9-slice). Sin tema ni sprite, un color plano oscuro como antes.
        /// </summary>
        public static Image Panel(RectTransform rect, bool raycastTarget = false)
        {
            UiTheme theme = UiTheme.Current;
            if (theme == null || theme.panel == null) return Fill(rect, PanelColor, raycastTarget);

            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = theme.panel;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            image.raycastTarget = raycastTarget;
            return image;
        }

        /// <summary>
        /// Texto con contorno. Con tema usa la fuente del rol (Anton para títulos, Fira Sans para el resto) y un contorno
        /// marrón oscuro; sin tema, la fuente integrada en negrita con contorno negro.
        /// </summary>
        public static Text Label(RectTransform rect, string text, int fontSize, TextAnchor alignment, Color color, UiFont role = UiFont.Body)
        {
            UiTheme theme = UiTheme.Current;
            Font themed = theme != null ? theme.FontFor(role) : null;

            var label = rect.gameObject.AddComponent<Text>();
            label.font = themed != null ? themed : Font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = themed != null ? FontStyle.Normal : FontStyle.Bold; // las fuentes del tema ya traen su peso
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = theme != null ? theme.outline : Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
            return label;
        }

        /// <summary>
        /// Pone sprites 9-slice a un botón de CreateButton y cambia el tinte por cambio de sprite (el tinte morado
        /// ensuciaría los colores cálidos). Cualquier valor nulo se deja como estaba.
        /// </summary>
        public static void StyleButton(Button button, Sprite normal, Sprite hover, Font font, int fontSize = 0)
        {
            if (button == null) return;

            if (normal != null && button.targetGraphic is Image image)
            {
                image.sprite = normal;
                image.type = Image.Type.Sliced;
                image.color = Color.white;

                if (hover != null)
                {
                    button.transition = Selectable.Transition.SpriteSwap;
                    SpriteState state = button.spriteState;
                    state.highlightedSprite = hover;
                    state.selectedSprite = hover;
                    state.pressedSprite = hover;
                    button.spriteState = state;
                }
                else
                {
                    ColorBlock colors = button.colors;
                    colors.normalColor = Color.white;
                    colors.highlightedColor = new Color(1f, 0.92f, 0.75f, 1f);
                    colors.selectedColor = colors.highlightedColor;
                    colors.pressedColor = new Color(0.85f, 0.75f, 0.6f, 1f);
                    button.colors = colors;
                }
            }

            if (font == null && fontSize <= 0) return;
            foreach (Text label in button.GetComponentsInChildren<Text>(true))
            {
                if (font != null)
                {
                    label.font = font;
                    label.fontStyle = FontStyle.Normal;
                }

                if (fontSize > 0) label.fontSize = fontSize;
            }
        }

        /// <summary>
        /// Slider horizontal de 0 a 1 con pista oscura, relleno dorado y asa. Se maneja con ratón, flechas o mando.
        /// onChanged se llama solo cuando el jugador lo mueve, no al fijar el valor inicial.
        /// </summary>
        public static Slider CreateSlider(Transform parent, string name, Vector2 position, Vector2 size, float value, UnityAction<float> onChanged)
        {
            UiTheme theme = UiTheme.Current;
            Color gold = theme != null ? theme.gold : new Color(0.906f, 0.757f, 0.294f);
            Color track = theme != null ? theme.darkWood : new Color(0.12f, 0.07f, 0.03f);
            Vector2 center = new Vector2(0.5f, 0.5f);

            RectTransform rect = Rect(parent, name, center, center, center, position, size);
            var slider = rect.gameObject.AddComponent<Slider>();

            RectTransform background = Rect(rect, "Pista", new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), center, Vector2.zero, Vector2.zero);
            Fill(background, track, true);

            RectTransform fillArea = Rect(rect, "AreaRelleno", new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), center, Vector2.zero, Vector2.zero);
            fillArea.offsetMin = new Vector2(4f, 4f);
            fillArea.offsetMax = new Vector2(-4f, -4f);
            RectTransform fill = Rect(fillArea, "Relleno", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero);
            Fill(fill, gold);

            RectTransform handleArea = Rect(rect, "AreaAsa", Vector2.zero, Vector2.one, center, Vector2.zero, Vector2.zero);
            handleArea.offsetMin = new Vector2(16f, 0f);
            handleArea.offsetMax = new Vector2(-16f, 0f);
            RectTransform handle = Rect(handleArea, "Asa", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), center, Vector2.zero, new Vector2(32f, 32f));
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = HudSprites.Circle;
            handleImage.color = theme != null ? theme.stone : Color.white;

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        /// <summary>Botón con texto. Se resalta al pasar el ratón y al seleccionarlo con teclado o mando.</summary>
        public static Button CreateButton(Transform parent, string name, string text, Vector2 position, Vector2 size, UnityAction onClick)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            Image background = Fill(rect, Color.white, true);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = ButtonHighlight;
            colors.selectedColor = ButtonHighlight;
            colors.pressedColor = new Color(0.35f, 0.2f, 0.5f, 1f);
            colors.disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            Label(Stretch(rect, "Texto"), text, 34, TextAnchor.MiddleCenter, Color.white, UiFont.Title);

            UiTheme theme = UiTheme.Current;
            if (theme != null) StyleButton(button, theme.buttonNormal, theme.buttonHover, null, 40);
            button.gameObject.AddComponent<ButtonSfx>();
            return button;
        }

        /// <summary>
        /// Crea un EventSystem si la escena no tiene uno, con el módulo del Input System (el proyecto solo usa el Input
        /// System) y sus acciones por defecto: ratón, teclado y mando.
        /// </summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindFirstObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        /// <summary>Selecciona un botón para que el teclado y el mando tengan desde dónde empezar.</summary>
        public static void Select(Selectable selectable)
        {
            if (selectable == null) return;
            EventSystem system = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
            if (system != null) system.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
