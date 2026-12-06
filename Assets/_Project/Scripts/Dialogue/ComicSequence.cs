using System.Collections;
using System.Collections.Generic;
using TheLastBeat.UI;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastBeat.Dialogue
{
    /// <summary>
    /// Historieta a pantalla completa: el prólogo y el epílogo. Muestra una viñeta tras otra con un paneo lento, deja
    /// que DialogueRunner narre la escena de diálogo de cada una y, al terminar, carga la escena siguiente.
    ///  - Cada viñeta dice cuánto suena cada capa de la canción: así la música va perdiendo capas hasta el silencio.
    ///  - Esc (o Start en el mando) salta la historieta completa.
    ///  - Si una viñeta no tiene imagen se ve el fondo negro, y si su diálogo no está en la biblioteca espera
    ///    Hold Without Dialogue segundos: funciona con imágenes y textos provisionales.
    /// Todo corre con tiempo sin escalar, porque DialogueRunner pone Time.timeScale en 0 mientras habla.
    /// La interfaz se crea al iniciar. Las escenas las monta el menú The Last Beat > Historieta > Crear prólogo y epílogo.
    /// </summary>
    public class ComicSequence : MonoBehaviour
    {
        [System.Serializable]
        public class Panel
        {
            [Tooltip("Escena de docs/DIALOGOS.md que narra esta viñeta (por ejemplo prologo_1).")]
            public string dialogueId;
            public Texture2D image;
            [Tooltip("Hacia dónde mira la cámara al empezar: x de -1 (borde izquierdo de la viñeta) a 1 (borde derecho), y de -1 (abajo) a 1 (arriba).")]
            public Vector2 panFrom = new Vector2(-1f, 0f);
            [Tooltip("Hacia dónde mira la cámara al terminar el paneo.")]
            public Vector2 panTo = new Vector2(1f, 0f);
            [Tooltip("Aumento al empezar. Con 1 la viñeta cabe justa en pantalla y no queda margen para panear.")]
            [Min(1f)] public float zoomFrom = 1.08f;
            [Tooltip("Aumento al terminar el paneo.")]
            [Min(1f)] public float zoomTo = 1.14f;
            [Tooltip("Volumen de cada capa de música en esta viñeta (0 a 1), en el mismo orden que Layers.")]
            public float[] layerVolumes = new float[0];
            [Tooltip("Segundos desde que aparece la viñeta hasta que la música se apaga y entra el sonido final. Negativo: no se apaga.")]
            public float silenceAfter = -1f;
        }

        /// <summary>Una de las dos imágenes que se cruzan al cambiar de viñeta.</summary>
        private class Slot
        {
            public RectTransform mover;
            public CanvasGroup group;
            public RawImage image;
            public AspectRatioFitter fitter;
            public Panel panel;
            public float shownAt;
        }

        [Header("Viñetas")]
        [SerializeField] private List<Panel> panels = new List<Panel>();
        [Tooltip("Escena que se carga al terminar o al saltar la historieta.")]
        [SerializeField] private string nextScene = "Nivel1_v2";

        [Header("Ritmo")]
        [Tooltip("Segundos que tarda el paneo de cada viñeta.")]
        [SerializeField, Min(1f)] private float panSeconds = 12f;
        [Tooltip("Segundos del cruce entre dos viñetas y del fundido a negro del final.")]
        [SerializeField, Min(0.05f)] private float fadeSeconds = 0.8f;
        [Tooltip("Segundos que la viñeta se ve entera antes de que aparezca el cuadro de diálogo.")]
        [SerializeField, Min(0f)] private float introHold = 0.7f;
        [Tooltip("Segundos que se queda una viñeta cuando su diálogo no existe.")]
        [SerializeField, Min(0.5f)] private float holdWithoutDialogue = 6f;

        [Header("Música")]
        [Tooltip("Capas de la canción. Arrancan todas a la vez y solo suben y bajan de volumen.")]
        [SerializeField] private AudioClip[] layers = new AudioClip[0];
        [Tooltip("Sonido que queda cuando la música se apaga (el viento del pueblo). Opcional.")]
        [SerializeField] private AudioClip ending;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float endingVolume = 0.6f;
        [Tooltip("Segundos que tarda una capa en entrar o salir.")]
        [SerializeField, Min(0.05f)] private float layerFade = 1.5f;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;

        private readonly Slot[] slots = new Slot[2];
        private int front;
        private CanvasGroup blackout;
        private AudioSource[] sources = new AudioSource[0];
        private float[] targets = new float[0];
        private AudioSource endingSource;
        private float endingTarget;
        private Panel current;
        private float panelStart;
        private bool silenced;
        private bool leaving;

        private void Awake()
        {
            Time.timeScale = 1f; // puede venir de una pantalla de fin, con el juego detenido
            BuildUi();
            BuildAudio();
        }

        private void Start() => StartCoroutine(Run());

        private void Update()
        {
            if (!leaving && SkipPressed()) Skip();

            for (int i = 0; i < slots.Length; i++)
                if (slots[i].panel != null) Place(slots[i]);

            if (!leaving && !silenced && current != null && current.silenceAfter >= 0f &&
                Time.unscaledTime - panelStart >= current.silenceAfter)
            {
                silenced = true;
                SetLayerTargets(null);
                endingTarget = endingVolume;
                if (endingSource != null && !endingSource.isPlaying) endingSource.Play();
            }

            float step = Time.unscaledDeltaTime / layerFade;
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) sources[i].volume = Mathf.MoveTowards(sources[i].volume, targets[i] * musicVolume, step);
            if (endingSource != null) endingSource.volume = Mathf.MoveTowards(endingSource.volume, endingTarget, step);
        }

        // ---------------------------------------------------------------- Secuencia

        private IEnumerator Run()
        {
            for (int i = 0; i < panels.Count; i++)
            {
                Panel panel = panels[i];
                if (panel == null) continue;
                yield return Show(panel);
                if (introHold > 0f) yield return new WaitForSecondsRealtime(introHold);

                if (!string.IsNullOrEmpty(panel.dialogueId) && DialogueRunner.Has(panel.dialogueId))
                    yield return DialogueRunner.Play(panel.dialogueId);
                else
                    yield return Hold(holdWithoutDialogue);
            }

            yield return Leave();
        }

        /// <summary>Cruza a la viñeta nueva y pone la música como ella pide.</summary>
        private IEnumerator Show(Panel panel)
        {
            current = panel;
            panelStart = Time.unscaledTime;
            silenced = false;
            SetLayerTargets(panel.layerVolumes);

            Slot incoming = slots[1 - front];
            incoming.panel = panel;
            incoming.shownAt = Time.unscaledTime;
            incoming.image.texture = panel.image;
            incoming.image.enabled = panel.image != null;
            if (panel.image != null) incoming.fitter.aspectRatio = (float)panel.image.width / Mathf.Max(1, panel.image.height);
            incoming.mover.SetAsLastSibling();
            Place(incoming);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / fadeSeconds;
                incoming.group.alpha = Mathf.Clamp01(t);
                yield return null;
            }

            slots[front].group.alpha = 0f;
            front = 1 - front;
        }

        /// <summary>Espera sin diálogo: el tiempo indicado, o menos si se pulsa Espacio o Enter.</summary>
        private static IEnumerator Hold(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            yield return null;
            while (Time.unscaledTime < until && !AdvancePressed()) yield return null;
        }

        /// <summary>Corta la historieta donde vaya y sale.</summary>
        private void Skip()
        {
            StopAllCoroutines();
            // Si había un diálogo a medias, se queda en pantalla y con el juego en pausa: al destruirlo él mismo lo deshace.
            DialogueRunner runner = FindFirstObjectByType<DialogueRunner>();
            if (runner != null) Destroy(runner.gameObject);
            StartCoroutine(Leave());
        }

        /// <summary>Funde a negro, apaga la música y carga la escena siguiente.</summary>
        private IEnumerator Leave()
        {
            leaving = true;
            SetLayerTargets(null);
            endingTarget = 0f;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / fadeSeconds;
                blackout.alpha = Mathf.Clamp01(t);
                yield return null;
            }

            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(nextScene)) SceneManager.LoadScene(nextScene);
            else Debug.LogError($"[ComicSequence] La escena '{nextScene}' no está en Build Profiles: no hay adónde ir al terminar la historieta.", this);
        }

        /// <summary>
        /// Paneo lento: la viñeta va un poco agrandada y la "cámara" se desliza dentro del margen que le sobra. Se mueve
        /// la imagen en sentido contrario al que mira la cámara.
        /// </summary>
        private void Place(Slot slot)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - slot.shownAt) / panSeconds);
            t = t * t * (3f - 2f * t);
            float zoom = Mathf.Max(1f, Mathf.Lerp(slot.panel.zoomFrom, slot.panel.zoomTo, t));
            Vector2 margin = slot.mover.rect.size * ((zoom - 1f) * 0.5f);
            Vector2 look = Vector2.Lerp(slot.panel.panFrom, slot.panel.panTo, t);
            slot.mover.localScale = new Vector3(zoom, zoom, 1f);
            slot.mover.anchoredPosition = new Vector2(-Mathf.Clamp(look.x, -1f, 1f) * margin.x, -Mathf.Clamp(look.y, -1f, 1f) * margin.y);
        }

        private void SetLayerTargets(float[] volumes)
        {
            for (int i = 0; i < targets.Length; i++)
                targets[i] = volumes != null && i < volumes.Length ? Mathf.Clamp01(volumes[i]) : 0f;
        }

        private static bool SkipPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.startButton.wasPressedThisFrame);
        }

        private static bool AdvancePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        // ---------------------------------------------------------------- Música

        /// <summary>Todas las capas arrancan en el mismo instante y en bucle, con volumen 0: así nunca se desfasan.</summary>
        private void BuildAudio()
        {
            sources = new AudioSource[layers.Length];
            targets = new float[layers.Length];
            double startAt = AudioSettings.dspTime + 0.25;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] == null) continue;
                AudioSource source = NewSource(layers[i], musicGroup);
                source.PlayScheduled(startAt);
                sources[i] = source;
            }

            if (ending != null) endingSource = NewSource(ending, ambienceGroup);
        }

        private AudioSource NewSource(AudioClip clip, AudioMixerGroup group)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = group;
            return source;
        }

        // ---------------------------------------------------------------- Interfaz

        private void BuildUi()
        {
            // Por debajo de la caja de diálogo (DialogueRunner usa el orden 500).
            Transform canvas = NewCanvas("HistorietaCanvas", 100);
            Image background = NewImage(canvas, "Fondo", Color.black);
            Stretch(background.rectTransform);

            var holder = new GameObject("Vinetas", typeof(RectTransform));
            holder.transform.SetParent(canvas, false);
            Stretch((RectTransform)holder.transform);
            for (int i = 0; i < slots.Length; i++) slots[i] = NewSlot(holder.transform, "Vineta_" + (i + 1));

            UiTheme theme = UiTheme.Current;
            var hintObject = new GameObject("Saltar", typeof(RectTransform));
            hintObject.transform.SetParent(canvas, false);
            var hint = hintObject.AddComponent<Text>();
            hint.font = theme != null ? theme.FontFor(UiFont.Body) : null;
            if (hint.font == null) hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hint.fontSize = 24;
            hint.alignment = TextAnchor.UpperRight;
            hint.color = new Color(1f, 1f, 1f, 0.7f);
            hint.raycastTarget = false;
            hint.text = "Esc  ·  saltar";
            var shadow = hintObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(2f, -2f);
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f, 1f);
            hintRect.anchoredPosition = new Vector2(-40f, -28f);
            hintRect.sizeDelta = new Vector2(420f, 40f);

            // El fundido a negro va por encima de todo, también de la caja de diálogo.
            Transform top = NewCanvas("FundidoCanvas", 600);
            Image black = NewImage(top, "Negro", Color.black);
            Stretch(black.rectTransform);
            blackout = black.gameObject.AddComponent<CanvasGroup>();
            blackout.alpha = 0f;
            blackout.blocksRaycasts = false;
        }

        private Transform NewCanvas(string canvasName, int order)
        {
            var go = new GameObject(canvasName);
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return go.transform;
        }

        private static Image NewImage(Transform parent, string imageName, Color color)
        {
            var go = new GameObject(imageName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Un marco a pantalla completa, que es el que se agranda y se desliza, con la imagen dentro cubriendo la pantalla
        /// sin deformarse (sea cual sea su proporción).
        /// </summary>
        private static Slot NewSlot(Transform parent, string slotName)
        {
            var moverObject = new GameObject(slotName, typeof(RectTransform));
            moverObject.transform.SetParent(parent, false);
            var mover = (RectTransform)moverObject.transform;
            Stretch(mover);
            var group = moverObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var imageObject = new GameObject("Imagen", typeof(RectTransform));
            imageObject.transform.SetParent(mover, false);
            var image = imageObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            var fitter = imageObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            return new Slot { mover = mover, group = group, image = image, fitter = fitter };
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
