using System;
using TheLastBeat.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Panel de opciones con un slider de volumen por grupo del mixer (tarea 64): general, música, efectos y ambiente.
    /// Lo usan el menú principal y el menú de pausa. No es un MonoBehaviour: lo construye por código dentro del Canvas
    /// que le pasen y queda oculto hasta Open(). Funciona con el juego pausado (los sliders no usan Time.deltaTime).
    /// </summary>
    public class OptionsPanel
    {
        private readonly GameObject root;
        private readonly Slider[] sliders = new Slider[VolumeSettings.Count];
        private readonly Text[] percents = new Text[VolumeSettings.Count];
        private readonly Action onClosed;

        public bool IsOpen => root != null && root.activeSelf;

        private OptionsPanel(Transform parent, Action onClosed)
        {
            this.onClosed = onClosed;
            UiTheme theme = UiTheme.Current;
            Color gold = theme != null ? theme.gold : new Color(1f, 0.85f, 0.35f);

            // Velo que oscurece y bloquea los clics hacia lo que haya detrás.
            RectTransform veil = UiKit.Stretch(parent, "Opciones");
            UiKit.Fill(veil, new Color(0.03f, 0.02f, 0.01f, 0.7f), true);
            root = veil.gameObject;

            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform panel = UiKit.Rect(veil, "Panel", center, center, center, Vector2.zero, new Vector2(820f, 640f));
            UiKit.Panel(panel, true);

            UiKit.Label(UiKit.Rect(panel, "Titulo", center, center, center, new Vector2(0f, 250f), new Vector2(700f, 90f)),
                "OPCIONES", 64, TextAnchor.MiddleCenter, gold, UiFont.Title);

            for (int i = 0; i < VolumeSettings.Count; i++)
            {
                int index = i;
                float y = 130f - i * 90f;
                UiKit.Label(UiKit.Rect(panel, "Etiqueta" + i, center, center, center, new Vector2(-270f, y), new Vector2(220f, 50f)),
                    VolumeSettings.Labels[i], 30, TextAnchor.MiddleLeft, Color.white);
                sliders[i] = UiKit.CreateSlider(panel, "Volumen" + i, new Vector2(30f, y), new Vector2(360f, 44f),
                    VolumeSettings.Get(i), value => OnSlider(index, value));
                percents[i] = UiKit.Label(UiKit.Rect(panel, "Valor" + i, center, center, center, new Vector2(300f, y), new Vector2(110f, 50f)),
                    string.Empty, 30, TextAnchor.MiddleRight, Color.white, UiFont.Number);
            }

            UiKit.CreateButton(panel, "Volver", "VOLVER", new Vector2(0f, -250f), new Vector2(360f, 80f), Close);
            root.SetActive(false);
        }

        /// <summary>Crea el panel (oculto) dentro de parent. onClosed se llama al volver (por ejemplo para reseleccionar un botón).</summary>
        public static OptionsPanel Create(Transform parent, Action onClosed = null) => new OptionsPanel(parent, onClosed);

        public void Open()
        {
            for (int i = 0; i < VolumeSettings.Count; i++)
            {
                sliders[i].SetValueWithoutNotify(VolumeSettings.Get(i));
                ShowPercent(i, sliders[i].value);
            }

            root.SetActive(true);
            root.transform.SetAsLastSibling();
            UiKit.Select(sliders[0]);
        }

        public void Close()
        {
            if (!IsOpen) return;
            VolumeSettings.Save();
            root.SetActive(false);
            onClosed?.Invoke();
        }

        private void OnSlider(int index, float value)
        {
            VolumeSettings.Set(index, value);
            ShowPercent(index, value);
        }

        private void ShowPercent(int index, float value) => percents[index].text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
