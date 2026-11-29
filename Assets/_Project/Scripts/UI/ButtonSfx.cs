using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Sonido de un botón (tarea 32): uno al pasar el cursor por encima o al llegarle la selección con el mando o
    /// el teclado, y otro al pulsarlo. Va en el mismo objeto que el Button (UiKit.CreateButton lo añade solo). Los
    /// clips salen de UiTheme. Usa su propia fuente de audio, que sobrevive al cambio de escena y a la pausa: así
    /// suena en el menú principal (sin SfxPlayer) y el clic se oye aunque el botón cargue otra escena.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ButtonSfx : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        private const string MixerGroup = "Efectos";

        private static AudioSource source;

        private Button button;
        private float enabledAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => source = null;

        private void Awake() => button = GetComponent<Button>();

        private void OnEnable()
        {
            enabledAt = Time.unscaledTime;
            button.onClick.AddListener(OnClick);
        }

        private void OnDisable() => button.onClick.RemoveListener(OnClick);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button.interactable) Play(UiTheme.Current != null ? UiTheme.Current.uiHover : null);
        }

        public void OnSelect(BaseEventData eventData)
        {
            // Al abrirse una pantalla, el primer botón queda seleccionado solo: eso no debe sonar.
            if (Time.unscaledTime - enabledAt > 0.2f) Play(UiTheme.Current != null ? UiTheme.Current.uiHover : null);
        }

        private void OnClick() => Play(UiTheme.Current != null ? UiTheme.Current.uiClick : null);

        private static void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (source == null) source = CreateSource();
            source.PlayOneShot(clip);
        }

        private static AudioSource CreateSource()
        {
            var holder = new GameObject("SonidoUI");
            DontDestroyOnLoad(holder);
            AudioSource created = holder.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.spatialBlend = 0f;
            created.ignoreListenerPause = true; // los menús de pausa pausan el AudioListener

            UiTheme theme = UiTheme.Current;
            if (theme != null && theme.mixer != null)
            {
                var groups = theme.mixer.FindMatchingGroups(MixerGroup);
                if (groups.Length > 0) created.outputAudioMixerGroup = groups[0];
            }

            return created;
        }
    }
}
