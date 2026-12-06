using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Piezas del HUD nuevo (tarea 117, diseño "El Último Compás · Nuevo HUD"): paleta, placas de madera, retratos
    /// circulares, barras de vida y ranuras de habilidad. Todo se arma por código con las formas de HudSprites y el arte de
    /// Resources/Hud (retratos, insignia de la canción y ataque básico). Las medidas son de la referencia 1920x1080 del
    /// Canvas: coinciden 1 a 1 con las del diseño.
    ///
    /// Convención de posiciones: HudKit.At pone el ancla y el pivote en el mismo punto, así que para algo anclado arriba a
    /// la izquierda la posición es (x, -y) medida desde esa esquina, igual que en el diseño.
    /// </summary>
    public static class HudKit
    {
        public static readonly Color Gold = new Color32(231, 193, 75, 255);        // #E7C14B
        public static readonly Color Ink = new Color32(243, 233, 210, 255);        // #F3E9D2 (texto)
        public static readonly Color DarkWood = new Color32(30, 18, 8, 255);       // #1E1208
        public static readonly Color TrackColor = new Color32(18, 11, 5, 255);     // #120B05 (fondo de las barras)
        public static readonly Color TrackBorder = new Color(231f / 255f, 193f / 255f, 75f / 255f, 0.55f);
        public static readonly Color Cooling = new Color32(110, 106, 100, 255);    // #6E6A64 (recargando)
        public static readonly Color Bright = new Color32(255, 211, 77, 255);      // #FFD34D (recién lista / lanzando)
        public static readonly Color DownGray = new Color32(90, 90, 96, 255);      // #5A5A60 (fuera de combate)
        public static readonly Color DownText = new Color32(255, 179, 168, 255);   // #FFB3A8
        public static readonly Color MutedName = new Color32(154, 149, 144, 255);  // #9A9590
        public static readonly Color TrailColor = new Color32(255, 235, 200, 255); // estela del daño
        public static readonly Color CooldownShade = new Color(10f / 255f, 6f / 255f, 3f / 255f, 0.75f);
        public static readonly Color OffIcon = new Color(0.35f, 0.35f, 0.38f, 1f);

        private static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => art.Clear();

        /// <summary>Un sprite de Resources/Hud (retrato_caballero, cancion_insignia...). Null si no está.</summary>
        public static Sprite Art(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!art.TryGetValue(name, out Sprite sprite) || sprite == null)
            {
                sprite = Resources.Load<Sprite>("Hud/" + name);
                art[name] = sprite;
            }

            return sprite;
        }

        // ---------------------------------------------------------------- Rectángulos

        /// <summary>Rect con ancla y pivote en el mismo punto (esquina, borde o centro del padre).</summary>
        public static RectTransform At(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size) =>
            UiKit.Rect(parent, name, anchor, anchor, anchor, position, size);

        /// <summary>Rect que llena el padre, con un margen igual por los cuatro lados.</summary>
        public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            RectTransform rect = UiKit.Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        public static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        // ---------------------------------------------------------------- Gráficos

        public static Image Picture(RectTransform rect, Sprite sprite, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Rectángulo redondeado del radio pedido (9-slice).</summary>
        public static Image Rounded(RectTransform rect, Color color, float radius)
        {
            Image image = Picture(rect, HudSprites.Rounded, color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = HudSprites.RoundedRadius / Mathf.Max(0.5f, radius);
            return image;
        }

        /// <summary>Placa de madera translúcida con filete dorado y sombra de 3 px.</summary>
        public static Image Plate(RectTransform rect)
        {
            Image image = Picture(rect, HudSprites.Plate, Color.white);
            image.type = Image.Type.Sliced;
            DropShadow(image, 3f, 0.35f);
            return image;
        }

        public static void DropShadow(Graphic graphic, float distance, float alpha)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, alpha);
            shadow.effectDistance = new Vector2(0f, -distance);
        }

        /// <summary>Relleno radial que empieza arriba y avanza en sentido horario (recargas y temporizadores).</summary>
        public static Image Radial(RectTransform rect, Sprite shape, Color color)
        {
            Image image = Picture(rect, shape, color);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = true;
            image.fillAmount = 0f;
            return image;
        }

        /// <summary>
        /// Texto con la fuente del tema (Anton para títulos, Fira Sans para el resto) y una sombra dura de madera oscura
        /// hacia abajo, como en el diseño. outline = contorno negro fino para números sobre las barras.
        /// </summary>
        public static Text Label(RectTransform rect, string text, int size, TextAnchor alignment, Color color, UiFont role,
            float shadow = 2f, bool outline = false)
        {
            UiTheme theme = UiTheme.Current;
            Font themed = theme != null ? theme.FontFor(role) : null;

            var label = rect.gameObject.AddComponent<Text>();
            label.font = themed != null ? themed : UiKit.Font;
            label.fontStyle = themed != null ? FontStyle.Normal : FontStyle.Bold;
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            if (shadow > 0f)
            {
                var drop = rect.gameObject.AddComponent<Shadow>();
                drop.effectColor = DarkWood;
                drop.effectDistance = new Vector2(0f, -shadow);
            }

            if (outline)
            {
                var line = rect.gameObject.AddComponent<Outline>();
                line.effectColor = new Color(0f, 0f, 0f, 0.85f);
                line.effectDistance = new Vector2(1f, -1f);
            }

            return label;
        }

        /// <summary>Rombo (relleno o hueco) del tamaño dado: las zonas liberadas y los adornos del mensaje.</summary>
        public static Image Diamond(RectTransform rect, bool filled, Color color) =>
            Picture(rect, filled ? HudSprites.Diamond : HudSprites.DiamondOutline, color);
    }

    // ==================================================================== Barra de vida

    /// <summary>
    /// Barra de vida del HUD: fondo oscuro con filete dorado, estela clara que baja con retraso (cuánto daño entró) y el
    /// valor en el centro. Solo reescribe el texto cuando cambia el número entero.
    /// </summary>
    public class HudBar
    {
        private const float TrailHold = 0.35f;
        private const float TrailSpeed = 0.8f; // barras por segundo

        public RectTransform Root { get; }
        private readonly Image fill, ghost;
        private readonly Text value;
        private float holdUntil;
        private int shownCurrent = -1, shownMax = -1;

        public HudBar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color, bool trail, int valueSize)
        {
            Root = HudKit.At(parent, name, anchor, position, size);
            HudKit.Rounded(Root, HudKit.TrackBorder, 4f);
            HudKit.Rounded(HudKit.Stretch(Root, "Fondo", 1f), HudKit.TrackColor, 3f);
            RectTransform area = HudKit.Stretch(Root, "Area", 1f);

            if (trail)
            {
                ghost = HudKit.Picture(HudKit.Stretch(area, "Estela"), HudSprites.Square, HudKit.TrailColor);
                SetupFill(ghost);
            }

            fill = HudKit.Picture(HudKit.Stretch(area, "Relleno"), HudSprites.Square, color);
            SetupFill(fill);

            // Brillo de 1 px arriba del relleno: se llena igual que la barra.
            RectTransform shine = UiKit.Rect(area, "Brillo", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f));
            shineFill = HudKit.Picture(shine, HudSprites.Square, new Color(1f, 1f, 1f, 0.35f));
            SetupFill(shineFill);

            if (valueSize > 0)
                value = HudKit.Label(HudKit.Stretch(Root, "Valor"), string.Empty, valueSize, TextAnchor.MiddleCenter, Color.white, UiFont.Number, 0f, true);
        }

        private readonly Image shineFill;

        private static void SetupFill(Image image)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
        }

        public float Fill => fill.fillAmount;

        public void SetColor(Color color)
        {
            if (fill.color != color) fill.color = color;
        }

        /// <summary>Pone la vida. Con estela, la parte perdida queda clara un momento y luego baja.</summary>
        public void Set(float current, float max)
        {
            float before = fill.fillAmount;
            float amount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (!Mathf.Approximately(before, amount))
            {
                fill.fillAmount = amount;
                shineFill.fillAmount = amount;
            }

            if (ghost != null)
            {
                if (amount >= ghost.fillAmount) ghost.fillAmount = amount; // curación: sin estela
                else if (amount < before) holdUntil = Time.unscaledTime + TrailHold;
            }

            int c = Mathf.CeilToInt(current), m = Mathf.CeilToInt(max);
            if (value != null && (c != shownCurrent || m != shownMax))
            {
                shownCurrent = c;
                shownMax = m;
                value.text = c + " / " + m;
            }
        }

        /// <summary>Mueve la estela. Devuelve true mientras quede estela por bajar.</summary>
        public bool Tick()
        {
            if (ghost == null || ghost.fillAmount <= fill.fillAmount) return false;
            if (Time.unscaledTime >= holdUntil)
                ghost.fillAmount = Mathf.MoveTowards(ghost.fillAmount, fill.fillAmount, TrailSpeed * Time.unscaledDeltaTime);
            return ghost.fillAmount > fill.fillAmount;
        }

        public void SetValueVisible(bool visible)
        {
            if (value != null && value.enabled != visible) value.enabled = visible;
        }
    }

    // ==================================================================== Retrato

    /// <summary>Retrato circular con aro de color, versión gris para "fuera de combate" y aura opcional.</summary>
    public class HudPortrait
    {
        public RectTransform Root { get; }
        private readonly Image aura, ring, picture;
        private readonly Sprite normal, grey;
        private readonly Color ringColor;
        private bool down;

        public HudPortrait(Transform parent, string name, Vector2 anchor, Vector2 position, float size, float ringWidth, Color ringColor, string artName)
        {
            this.ringColor = ringColor;
            normal = HudKit.Art(artName);
            grey = HudKit.Art(artName + "_gris");

            Root = HudKit.At(parent, name, anchor, position, new Vector2(size, size));
            aura = HudKit.Picture(HudKit.At(Root, "Aura", HudKit.Center, Vector2.zero, new Vector2(size + 28f, size + 28f)), HudSprites.SoftCircle, Color.clear);
            aura.enabled = false;
            ring = HudKit.Picture(HudKit.Stretch(Root, "Aro"), HudSprites.Circle, ringColor);
            picture = HudKit.Picture(HudKit.Stretch(Root, "Retrato", ringWidth),
                normal != null ? normal : HudSprites.Circle, normal != null ? Color.white : new Color(0.16f, 0.1f, 0.05f));
        }

        public void SetDown(bool value)
        {
            if (down == value) return;
            down = value;
            ring.color = down ? HudKit.DownGray : ringColor;
            if (normal == null) return;
            if (grey != null) picture.sprite = down ? grey : normal;
            else picture.color = down ? new Color(0.45f, 0.45f, 0.48f) : Color.white;
        }

        /// <summary>Aura de color detrás del retrato (alpha 0 = apagada).</summary>
        public void SetAura(Color color)
        {
            bool on = color.a > 0.001f;
            if (aura.enabled != on) aura.enabled = on;
            if (on && aura.color != color) aura.color = color;
        }
    }

    // ==================================================================== Ranura de habilidad

    /// <summary>
    /// Ranura de habilidad: borde redondeado (dorado lista, gris recargando, amarillo brillante recién lista o lanzándose),
    /// ícono, recarga radial con los segundos y, si se pide, la tecla en una pestaña sobre el borde de abajo.
    /// Solo toca los componentes cuando algo cambia, para no ensuciar el Canvas cada frame.
    /// </summary>
    public class HudSlot
    {
        public const float FlashSeconds = 0.4f;

        private enum Look { None, Ready, Cooling, Bright, Off }

        public RectTransform Root { get; }
        private readonly Image glow, border, icon, overlay;
        private readonly Text seconds;
        private readonly Image keyBorder;
        private Color iconColor = Color.white;
        private Look look = Look.None;
        private int shownSeconds = int.MinValue;
        private float flashUntil = -1f;
        private bool wasCooling;

        public HudSlot(Transform parent, string name, Vector2 anchor, Vector2 position, float size, float radius, int secondsSize,
            string key = null, float keyWidth = 28f)
        {
            Root = HudKit.At(parent, name, anchor, position, new Vector2(size, size));
            glow = HudKit.Picture(HudKit.At(Root, "Brillo", HudKit.Center, Vector2.zero, new Vector2(size + 24f, size + 24f)), HudSprites.Glow, HudKit.Bright);
            glow.type = Image.Type.Sliced;
            glow.enabled = false;
            border = HudKit.Rounded(HudKit.Stretch(Root, "Borde"), HudKit.Gold, radius);
            HudKit.DropShadow(border, size >= 60f ? 4f : 2f, 0.4f);
            HudKit.Rounded(HudKit.Stretch(Root, "Fondo", 2f), HudKit.DarkWood, radius - 2f);
            icon = HudKit.Picture(HudKit.Stretch(Root, "Icono", 2f), HudSprites.IconMask, new Color(0.25f, 0.28f, 0.34f));
            overlay = HudKit.Radial(HudKit.Stretch(Root, "Recarga", 2f), HudSprites.IconMask, HudKit.CooldownShade);
            seconds = secondsSize > 0
                ? HudKit.Label(HudKit.Stretch(Root, "Segundos"), string.Empty, secondsSize, TextAnchor.MiddleCenter, Color.white, UiFont.Number, 2f, true)
                : null;

            if (key != null)
            {
                RectTransform tab = UiKit.Rect(Root, "Tecla", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(keyWidth, 20f));
                keyBorder = HudKit.Rounded(tab, HudKit.Gold, 5f);
                HudKit.Rounded(HudKit.Stretch(tab, "Fondo", 1f), HudKit.DarkWood, 4f);
                HudKit.Label(HudKit.Stretch(tab, "Texto"), key, 13, TextAnchor.MiddleCenter, HudKit.Ink, UiFont.Title, 0f);
            }
        }

        /// <summary>Ícono de la habilidad. Sin ícono queda un recuadro oscuro.</summary>
        public void SetIcon(Sprite sprite)
        {
            bool has = sprite != null;
            icon.sprite = has ? sprite : HudSprites.IconMask;
            iconColor = has ? Color.white : new Color(0.25f, 0.28f, 0.34f);
            icon.color = look == Look.Off ? HudKit.OffIcon : iconColor;
        }

        /// <summary>
        /// Pone el estado de la ranura. remaining = segundos de recarga, normalized = parte de la recarga que falta (1 a 0),
        /// casting = la habilidad se está lanzando, off = el dueño está fuera de combate. Devuelve true mientras necesite
        /// animarse (recarga o destello de "recién lista").
        /// </summary>
        public bool Apply(float remaining, float normalized, bool casting, bool off)
        {
            float now = Time.unscaledTime;
            bool cooling = !off && remaining > 0f;
            if (wasCooling && !cooling && !off) flashUntil = now + FlashSeconds; // terminó la recarga: destello
            wasCooling = cooling;

            bool flashing = !off && !cooling && now < flashUntil;
            Look next = off ? Look.Off : cooling ? Look.Cooling : casting || flashing ? Look.Bright : Look.Ready;
            if (next != look)
            {
                look = next;
                Color edge = look == Look.Off ? HudKit.DownGray : look == Look.Cooling ? HudKit.Cooling : look == Look.Bright ? HudKit.Bright : HudKit.Gold;
                border.color = edge;
                if (keyBorder != null) keyBorder.color = look == Look.Cooling || look == Look.Off ? HudKit.Cooling : HudKit.Gold;
                icon.color = look == Look.Off ? HudKit.OffIcon : iconColor;
                if (look != Look.Cooling && overlay.fillAmount != 0f) overlay.fillAmount = 0f;
            }

            // Halo: fijo mientras se lanza, y se apaga en 0,4 s en el destello.
            float glowAlpha = look != Look.Bright ? 0f : casting ? 0.75f : Mathf.Clamp01((flashUntil - now) / FlashSeconds) * 0.9f;
            bool glowOn = glowAlpha > 0.01f;
            if (glow.enabled != glowOn) glow.enabled = glowOn;
            if (glowOn) glow.color = new Color(HudKit.Bright.r, HudKit.Bright.g, HudKit.Bright.b, glowAlpha);

            if (look == Look.Cooling)
            {
                float fillAmount = Mathf.Clamp01(normalized);
                if (!Mathf.Approximately(overlay.fillAmount, fillAmount)) overlay.fillAmount = fillAmount;
            }

            int secs = look == Look.Cooling ? Mathf.CeilToInt(remaining) : -1;
            if (seconds != null && secs != shownSeconds)
            {
                shownSeconds = secs;
                seconds.text = secs >= 0 ? secs.ToString() : string.Empty;
            }

            return cooling || flashing;
        }
    }
}
