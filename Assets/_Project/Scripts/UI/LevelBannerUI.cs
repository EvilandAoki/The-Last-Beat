using System.Collections;
using TheLastBeat.Level;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Lo que se ve del flujo del nivel (tarea 20; rediseñado en la tarea 117), con el estilo del HUD y sin tocarlo:
    ///  - Arriba al centro (a 236 px del borde), los mensajes de LevelFlow ("El pueblo está en silencio...", el nombre de
    ///    cada horda, "¡Horda superada!"): sin franja de lado a lado, con dos filetes dorados y un rombo a cada lado del
    ///    texto. Aparecen, se quedan un momento y se desvanecen, entre el marco del grupo y el minimapa, sin taparlos.
    ///  - La horda y los enemigos que quedan: en los niveles con minimapa (Nivel1Director) los muestra el minimapa debajo
    ///    del objetivo; en los demás, una placa pequeña arriba a la derecha. Al final, "PUEBLO LIBERADO".
    /// Construye su propio Canvas por código. Usa tiempo real para no congelarse en la derrota (timeScale 0).
    /// </summary>
    public class LevelBannerUI : MonoBehaviour
    {
        [SerializeField] private LevelFlow flow;

        [Header("Mensaje central")]
        [SerializeField, Min(0f)] private float fadeIn = 0.25f;
        [SerializeField, Min(0f)] private float hold = 2.2f;
        [SerializeField, Min(0f)] private float fadeOut = 0.6f;

        [Header("Hordas")]
        [SerializeField] private Color waveColor = new Color(1f, 0.85f, 0.35f);
        [SerializeField] private string clearedText = "PUEBLO LIBERADO";

        private const int BannerSize = 40;
        private const float MaxTextWidth = 1100f;

        private WaveSpawner spawner;
        private CanvasGroup bannerGroup;
        private Text bannerText;
        private RectTransform lineLeft, lineRight, gemLeft, gemRight;
        private GameObject wavePanel;
        private Text waveText;
        private Text enemiesText;
        private Coroutine running;
        private int shownAlive = -1;
        private bool subscribed;

        private void Awake()
        {
            if (flow == null) flow = FindFirstObjectByType<LevelFlow>();
            spawner = flow != null ? flow.Spawner : FindFirstObjectByType<WaveSpawner>();
            Build();
        }

        private void OnEnable() => Subscribe(true);
        private void OnDisable() => Subscribe(false);

        private void Subscribe(bool on)
        {
            if (on == subscribed) return;
            subscribed = on;

            if (flow != null)
            {
                if (on)
                {
                    flow.Message += Show;
                    flow.SpawnerChanged += ChangeSpawner;
                }
                else
                {
                    flow.Message -= Show;
                    flow.SpawnerChanged -= ChangeSpawner;
                }
            }

            SubscribeSpawner(on);
        }

        private void SubscribeSpawner(bool on)
        {
            if (spawner == null) return;
            if (on)
            {
                spawner.OnWaveStarted += HandleWaveStarted;
                spawner.OnAllWavesCleared += HandleAllCleared;
            }
            else
            {
                spawner.OnWaveStarted -= HandleWaveStarted;
                spawner.OnAllWavesCleared -= HandleAllCleared;
            }
        }

        /// <summary>Con varias arenas, el contador pasa a seguir al spawner que va saliendo.</summary>
        private void ChangeSpawner(WaveSpawner next)
        {
            SubscribeSpawner(false);
            spawner = next;
            shownAlive = -1;
            SubscribeSpawner(subscribed);
        }

        /// <summary>Muestra un mensaje arriba al centro de la pantalla.</summary>
        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            bannerText.text = message;
            LayoutBanner();
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(PlayBanner());
        }

        /// <summary>Ajusta el tamaño del texto si es muy largo y pega los filetes y los rombos a sus lados.</summary>
        private void LayoutBanner()
        {
            bannerText.fontSize = BannerSize;
            float width = bannerText.preferredWidth;
            if (width > MaxTextWidth)
            {
                bannerText.fontSize = Mathf.Max(24, Mathf.FloorToInt(BannerSize * MaxTextWidth / width));
                width = bannerText.preferredWidth;
            }

            float half = width / 2f;
            gemLeft.anchoredPosition = new Vector2(-(half + 20f), 0f);
            gemRight.anchoredPosition = new Vector2(half + 20f, 0f);
            lineLeft.anchoredPosition = new Vector2(-(half + 40f + 50f), 0f);
            lineRight.anchoredPosition = new Vector2(half + 40f + 50f, 0f);
        }

        private void HandleWaveStarted(int index, Wave wave)
        {
            if (wavePanel == null) return;
            wavePanel.SetActive(true);
            waveText.text = $"HORDA {index + 1} / {spawner.WaveCount}";
            shownAlive = -1;
        }

        private void HandleAllCleared()
        {
            if (wavePanel == null) return;
            if (flow != null && flow.UseEncounters) return; // con arenas, "pueblo liberado" lo decide el director
            wavePanel.SetActive(true);
            waveText.text = clearedText;
            enemiesText.text = string.Empty;
        }

        private void Update()
        {
            // El contador cambia muchas veces por segundo en combate: solo se reescribe cuando cambia el número.
            if (wavePanel == null || spawner == null || !spawner.IsRunning || !wavePanel.activeSelf) return;
            int alive = spawner.AliveCount;
            if (alive == shownAlive) return;
            shownAlive = alive;
            enemiesText.text = "Enemigos: " + alive;
        }

        private IEnumerator PlayBanner()
        {
            yield return Fade(bannerGroup.alpha, 1f, fadeIn);
            yield return new WaitForSecondsRealtime(hold);
            yield return Fade(1f, 0f, fadeOut);
            running = null;
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                bannerGroup.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }

            bannerGroup.alpha = to;
        }

        // ---------------------------------------------------------------- Construcción

        private void Build()
        {
            Transform root = UiKit.CreateCanvas(transform, "CanvasNivel", 20, false).transform;

            // Mensaje: arriba al centro, a 236 px del borde, 72 de alto. Sin fondo: el texto lleva sombra y contorno suave.
            RectTransform band = HudKit.At(root, "Mensaje", HudKit.TopCenter, new Vector2(0f, -236f), new Vector2(1400f, 72f));
            bannerGroup = band.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;

            lineLeft = Ornament(band, "FileteIzq", new Vector2(100f, 1f), false);
            gemLeft = Ornament(band, "RomboIzq", new Vector2(11f, 11f), true);
            gemRight = Ornament(band, "RomboDer", new Vector2(11f, 11f), true);
            lineRight = Ornament(band, "FileteDer", new Vector2(100f, 1f), false);

            bannerText = HudKit.Label(HudKit.At(band, "Texto", HudKit.Center, Vector2.zero, new Vector2(MaxTextWidth, 72f)), string.Empty,
                BannerSize, TextAnchor.MiddleCenter, HudKit.Ink, UiFont.Title, 3f);
            var soft = bannerText.gameObject.AddComponent<Outline>();
            soft.effectColor = new Color(0f, 0f, 0f, 0.45f);
            soft.effectDistance = new Vector2(2f, -2f);

            // Con minimapa, la horda va debajo del objetivo: aquí no se repite.
            if (FindFirstObjectByType<Nivel1Director>() != null) return;

            // Placa de hordas arriba a la derecha (para los niveles sin minimapa).
            RectTransform panel = HudKit.At(root, "Hordas", HudKit.TopRight, new Vector2(-20f, -20f), new Vector2(300f, 84f));
            HudKit.Plate(panel);
            waveText = HudKit.Label(HudKit.At(panel, "Horda", HudKit.TopCenter, new Vector2(0f, -8f), new Vector2(280f, 36f)), string.Empty,
                26, TextAnchor.UpperCenter, waveColor, UiFont.Title);
            enemiesText = HudKit.Label(HudKit.At(panel, "Enemigos", HudKit.TopCenter, new Vector2(0f, -48f), new Vector2(280f, 26f)), string.Empty,
                18, TextAnchor.UpperCenter, HudKit.Ink, UiFont.Number);
            wavePanel = panel.gameObject;
            wavePanel.SetActive(false);
        }

        private static RectTransform Ornament(RectTransform parent, string name, Vector2 size, bool diamond)
        {
            RectTransform rect = HudKit.At(parent, name, HudKit.Center, Vector2.zero, size);
            if (diamond) HudKit.Diamond(rect, true, HudKit.Gold);
            else HudKit.Picture(rect, HudSprites.Square, new Color(HudKit.Gold.r, HudKit.Gold.g, HudKit.Gold.b, 0.8f));
            return rect;
        }
    }
}
