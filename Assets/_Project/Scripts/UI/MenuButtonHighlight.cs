using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Resaltado de un botón del menú principal con marco dorado. Al pasar el cursor por encima, o al llegarle la
    /// selección del teclado o del mando, el marco se aclara, el texto se vuelve dorado, aparece un resplandor detrás y
    /// el botón crece un poco. Si el cursor está sobre otro botón, el seleccionado se apaga: solo hay uno resaltado a
    /// la vez. Lo agrega MainMenuUI. Usa tiempo sin escalar, así que también funciona con el juego en pausa.
    /// </summary>
    public class MenuButtonHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private const float Speed = 9f;          // 1 / segundos que tarda en encenderse o apagarse
        private const float GrownScale = 1.04f;

        private static readonly Color FrameIdle = new Color(0.86f, 0.84f, 0.82f, 1f);
        private static readonly Color LabelIdle = new Color(0.99f, 0.95f, 0.85f, 1f);
        private static readonly Color LabelLit = new Color(1f, 0.92f, 0.6f, 1f);

        private static MenuButtonHighlight hovered;

        private Graphic frame;
        private Text label;
        private Graphic glow;
        private bool selected;
        private float amount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => hovered = null;

        /// <summary>frameGraphic es el marco del botón, labelText su texto y glowGraphic el resplandor de detrás (puede ser null).</summary>
        public void Setup(Graphic frameGraphic, Text labelText, Graphic glowGraphic)
        {
            frame = frameGraphic;
            label = labelText;
            glow = glowGraphic;
            Apply(0f);
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = this;

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hovered == this) hovered = null;
        }

        public void OnSelect(BaseEventData eventData) => selected = true;

        public void OnDeselect(BaseEventData eventData) => selected = false;

        private void OnDisable()
        {
            if (hovered == this) hovered = null;
            selected = false;
            amount = 0f;
            Apply(0f);
        }

        private void Update()
        {
            float target = hovered == this || (selected && hovered == null) ? 1f : 0f;
            if (Mathf.Approximately(amount, target)) return;
            amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime * Speed);
            Apply(amount);
        }

        private void Apply(float value)
        {
            float t = value * value * (3f - 2f * value);
            if (frame != null) frame.color = Color.Lerp(FrameIdle, Color.white, t);
            if (label != null) label.color = Color.Lerp(LabelIdle, LabelLit, t);
            if (glow != null)
            {
                Color color = glow.color;
                color.a = t;
                glow.color = color;
            }

            float scale = Mathf.Lerp(1f, GrownScale, t);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
