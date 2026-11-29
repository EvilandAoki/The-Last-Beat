using UnityEngine;
using UnityEngine.Audio;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Estilo cálido de la interfaz (dirección de arte de noviembre 2026): madera oscura, bronce y oro, con Anton para
    /// títulos y botones y Fira Sans para el resto. Es un asset en Resources/UiTheme.asset que lee UiKit.
    /// Si el asset no existe, UiKit se ve como antes (texto blanco con contorno negro y paneles oscuros).
    /// Lo crea y lo llena "The Last Beat > Arte > 5. Crear tema de UI".
    /// El mixer vive aquí para que las opciones de volumen funcionen desde cualquier escena sin referencias extra.
    /// </summary>
    [CreateAssetMenu(fileName = "UiTheme", menuName = "The Last Beat/Tema de UI")]
    public class UiTheme : ScriptableObject
    {
        public const string ResourceName = "UiTheme";

        [Header("Sprites")]
        [Tooltip("Panel 9-slice de madera oscura con filete dorado (Art/UI/Menu/panel.png).")]
        public Sprite panel;
        [Tooltip("Botón 9-slice (Art/UI/Menu/boton_normal.png).")]
        public Sprite buttonNormal;
        [Tooltip("Botón resaltado o seleccionado (Art/UI/Menu/boton_hover.png).")]
        public Sprite buttonHover;

        [Header("Fuentes")]
        [Tooltip("Títulos, botones y banners (Anton).")]
        public Font titleFont;
        [Tooltip("HUD y diálogos (Fira Sans SemiBold).")]
        public Font bodyFont;
        [Tooltip("Números y contadores (Fira Sans Bold).")]
        public Font numberFont;

        [Header("Paleta")]
        public Color gold = new Color(0.906f, 0.757f, 0.294f);       // #E7C14B
        public Color wood = new Color(0.549f, 0.353f, 0.196f);       // #8C5A32
        public Color roof = new Color(0.706f, 0.325f, 0.180f);       // #B4532E
        public Color stone = new Color(0.780f, 0.706f, 0.561f);      // #C7B48F
        public Color darkWood = new Color(0.118f, 0.071f, 0.031f);   // #1E1208
        [Tooltip("Color del contorno de los textos.")]
        public Color outline = new Color(0.118f, 0.071f, 0.031f);

        [Header("Audio")]
        [Tooltip("Sonido al pasar por un botón o seleccionarlo (Audio/SFX/UI_Hover.wav).")]
        public AudioClip uiHover;
        [Tooltip("Sonido al pulsar un botón (Audio/SFX/UI_Click.wav).")]
        public AudioClip uiClick;
        [Tooltip("MainMixer con los parámetros VolMaster, VolMusica, VolEfectos y VolAmbiente expuestos.")]
        public AudioMixer mixer;

        private static UiTheme current;
        private static bool searched;

        /// <summary>El tema en Resources, o null si no hay (entonces UiKit usa su estilo anterior).</summary>
        public static UiTheme Current
        {
            get
            {
                if (current == null && !searched)
                {
                    searched = true;
                    current = Resources.Load<UiTheme>(ResourceName);
                }

                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            current = null;
            searched = false;
        }

        public Font FontFor(UiFont role)
        {
            Font font = role == UiFont.Title ? titleFont : role == UiFont.Number ? numberFont : bodyFont;
            return font != null ? font : bodyFont;
        }
    }

    /// <summary>Para qué se usa un texto: decide la fuente del tema.</summary>
    public enum UiFont
    {
        Body,
        Title,
        Number,
    }
}
