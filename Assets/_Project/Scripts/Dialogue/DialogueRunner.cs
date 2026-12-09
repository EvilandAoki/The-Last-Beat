using System;
using System.Collections;
using TheLastBeat.Player;
using TheLastBeat.UI;
using TheLastBeat.Feedback;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheLastBeat.Dialogue
{
    /// <summary>
    /// Muestra una escena de diálogo (tarea 59): marco abajo con el retrato del que habla a la izquierda, su nombre en
    /// dorado y el texto apareciendo letra a letra. Espacio, Enter o el botón sur del mando completan la línea y luego
    /// pasan a la siguiente. Mientras dura, el juego queda en pausa (timeScale 0) y el control del caballero apagado.
    /// Uso: yield return DialogueRunner.Play("llegada"); (las escenas salen de docs/DIALOGOS.md).
    /// Arma su propio Canvas por código con el tema de la interfaz (UiTheme), como LevelBannerUI. Detrás del cuadro va una
    /// franja oscura de lado a lado (como el modo cinemático de Warcraft) que tapa el HUD de abajo mientras se habla.
    /// </summary>
    public class DialogueRunner : MonoBehaviour
    {
        [SerializeField, Min(5f)] private float charsPerSecond = 45f;

        private static DialogueRunner instance;
        private GameObject panel;
        private RawImage portrait;
        private Text initial;
        private Text nameText;
        private Text bodyText;
        private Text hint;

        public static bool IsPlaying { get; private set; }

        /// <summary>Empieza una escena (su id de docs/DIALOGOS.md): para el audio y las pruebas del guion.</summary>
        public static event Action<string> SceneStarted;

        /// <summary>Solo para las pruebas del editor (GuionProbe): cada línea pasa sola, como si se pulsara Espacio.</summary>
        internal static bool AutoAdvance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneStarted = null;
            AutoAdvance = false;
        }

        /// <summary>¿Existe la escena en la biblioteca? Si no, quien la pide sigue con su texto de respaldo.</summary>
        public static bool Has(string id)
        {
            DialogueLibrary lib = DialogueLibrary.Load();
            return lib != null && lib.Find(id) != null && lib.Find(id).lines.Count > 0;
        }

        /// <summary>
        /// Reproduce la escena y termina cuando el jugador pasa la última línea. restoreInput = false deja el control
        /// apagado al terminar (lo usa el final, que ya lo había apagado).
        /// </summary>
        public static IEnumerator Play(string id, bool restoreInput = true)
        {
            if (!Has(id)) yield break;
            if (instance == null) instance = new GameObject("DialogueRunner").AddComponent<DialogueRunner>();
            while (IsPlaying) yield return null;
            yield return instance.Run(DialogueLibrary.Load().Find(id), restoreInput);
        }

        private IEnumerator Run(DialogueLibrary.Scene scene, bool restoreInput)
        {
            IsPlaying = true;
            SceneStarted?.Invoke(scene.id);
            HitStopDriver.Cancel(); // un hit stop a medias no se guarda como el timeScale "normal"
            float timeScale = Time.timeScale >= 0.5f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            var input = FindFirstObjectByType<PlayerInputReader>();
            if (input != null) input.SetGameplayEnabled(false);
            if (panel == null) Build();
            panel.SetActive(true);

            DialogueLibrary lib = DialogueLibrary.Load();
            foreach (DialogueLibrary.Line line in scene.lines)
            {
                ShowSpeaker(lib.FindSpeaker(line.speaker), line.speaker);
                yield return Type(line.text);
                hint.enabled = true;
                yield return null;
                while (!Advance()) yield return null;
                hint.enabled = false;
                yield return null;
            }

            panel.SetActive(false);
            Time.timeScale = timeScale;
            if (input != null && restoreInput) input.SetGameplayEnabled(true);
            IsPlaying = false;
        }

        private IEnumerator Type(string text)
        {
            bodyText.text = "";
            float shown = 0f;
            yield return null; // que la tecla que abrió la línea no la complete
            while (shown < text.Length)
            {
                if (Advance()) break;
                shown += Time.unscaledDeltaTime * charsPerSecond;
                bodyText.text = text.Substring(0, Mathf.Min(text.Length, (int)shown));
                yield return null;
            }
            bodyText.text = text;
            yield return null;
        }

        private static bool Advance()
        {
            if (AutoAdvance) return true;
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        private void ShowSpeaker(DialogueLibrary.Speaker speaker, string name)
        {
            nameText.text = name;
            bool hasPortrait = speaker != null && speaker.portrait != null;
            portrait.enabled = hasPortrait;
            initial.enabled = !hasPortrait;
            if (hasPortrait)
            {
                portrait.texture = speaker.portrait;
                portrait.uvRect = speaker.portraitUv;
            }
            else initial.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
        }

        // ---------------------------------------------------------------- Interfaz
        private void Build()
        {
            UiTheme theme = UiTheme.Current;
            var canvasGo = new GameObject("DialogueCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = new GameObject("Dialogo", typeof(RectTransform));
            panel.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)panel.transform, 0f);
            // Franja cinemática: tapa las habilidades del HUD (abajo) sin tocar las barras de vida ni el minimapa (arriba).
            var band = Box(panel.transform, "Franja", null, new Color(0.03f, 0.02f, 0.01f, 0.9f));
            var bandRect = band.GetComponent<RectTransform>();
            bandRect.anchorMin = Vector2.zero;
            bandRect.anchorMax = new Vector2(1f, 0f);
            bandRect.pivot = new Vector2(0.5f, 0f);
            bandRect.anchoredPosition = Vector2.zero;
            bandRect.sizeDelta = new Vector2(0f, 330f);
            var box = Box(panel.transform, "Marco", theme != null ? theme.panel : null, new Color(0.12f, 0.08f, 0.05f, 0.94f));
            var pr = box.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0.08f, 0.03f);
            pr.anchorMax = new Vector2(0.92f, 0.03f);
            pr.pivot = new Vector2(0.5f, 0f);
            pr.sizeDelta = new Vector2(0f, 250f);

            // Retrato: marco oscuro con borde dorado a la izquierda.
            var frame = Box(box.transform, "Retrato", null, theme != null ? theme.gold : new Color(0.9f, 0.76f, 0.3f));
            Place(frame.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(206f, 206f), new Vector2(0f, 0.5f));
            var back = Box(frame.transform, "Fondo", null, theme != null ? theme.darkWood : new Color(0.12f, 0.07f, 0.03f));
            Stretch(back.GetComponent<RectTransform>(), 5f);
            portrait = new GameObject("Imagen").AddComponent<RawImage>();
            portrait.transform.SetParent(back.transform, false);
            Stretch(portrait.rectTransform, 2f);
            initial = MakeText(back.transform, "Inicial", theme, UiFont.Title, 110, TextAnchor.MiddleCenter, theme != null ? theme.gold : Color.yellow);
            Stretch(initial.rectTransform, 0f);

            nameText = MakeText(box.transform, "Nombre", theme, UiFont.Title, 42, TextAnchor.UpperLeft, theme != null ? theme.gold : Color.yellow);
            Place(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(262f, -22f), new Vector2(900f, 56f), new Vector2(0f, 1f));
            bodyText = MakeText(box.transform, "Texto", theme, UiFont.Body, 34, TextAnchor.UpperLeft, new Color(0.98f, 0.94f, 0.86f));
            var br = bodyText.rectTransform;
            br.anchorMin = new Vector2(0f, 0f);
            br.anchorMax = new Vector2(1f, 1f);
            br.offsetMin = new Vector2(262f, 46f);
            br.offsetMax = new Vector2(-40f, -84f);
            hint = MakeText(box.transform, "Continuar", theme, UiFont.Body, 22, TextAnchor.LowerRight, new Color(0.98f, 0.94f, 0.86f, 0.75f));
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-64f, 20f), new Vector2(420f, 34f), new Vector2(1f, 0f));
            hint.text = "Espacio  »";
            hint.enabled = false;
            panel.SetActive(false);
        }

        private static GameObject Box(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = sprite != null ? Color.white : color;
            return go;
        }

        private static Text MakeText(Transform parent, string name, UiTheme theme, UiFont role, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = theme != null ? theme.FontFor(role) : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static void Place(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                if (IsPlaying) Time.timeScale = 1f;
                IsPlaying = false;
                instance = null;
            }
        }
    }
}
