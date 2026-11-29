using TheLastBeat.Level;
using TheLastBeat.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Menú de pausa (tarea 64). Esc o Start durante el combate o la exploración: Time.timeScale = 0, AudioListener.pause
    /// (la música de combate, los efectos y el ambiente se detienen) y se apagan los controles del jugador para que no
    /// se encolen ataques. Tiene Reanudar, Opciones (volumen por grupo) y Menú. Esc, Start o B vuelven al juego.
    ///
    /// No se abre en Victoria ni en Derrota (ahí manda EndScreenUI). Construye su Canvas por código y usa el tema de UI.
    /// Al reanudar fija timeScale en 1: es el único valor que usa el juego fuera de pausa, y así no hereda un hit stop
    /// que estuviera a medias al pausar (HitStopDriver respeta el cero y no lo pisa).
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("Referencias (vacío = se buscan en la escena)")]
        [SerializeField] private LevelFlow flow;
        [SerializeField] private PlayerInputReader input;

        [Header("Escenas")]
        [Tooltip("Menú principal. Se usa solo si la escena no tiene LevelFlow.")]
        [SerializeField] private string menuSceneName = "MainMenu";

        private GameObject screen;
        private GameObject menuGroup;
        private Button resumeButton;
        private OptionsPanel options;
        private InputAction closeAction;
        private bool paused;
        private int pausedFrame;
        private bool cursorWasVisible;
        private CursorLockMode cursorLock;

        public bool IsPaused => paused;

        private void Awake()
        {
            if (flow == null) flow = FindFirstObjectByType<LevelFlow>();
            if (input == null) input = FindFirstObjectByType<PlayerInputReader>();
            UiKit.EnsureEventSystem();
            Build();

            // Solo vive mientras el juego está en pausa, así no compite con la acción Pause del jugador.
            closeAction = new InputAction("CerrarPausa", InputActionType.Button);
            closeAction.AddBinding("<Keyboard>/escape");
            closeAction.AddBinding("<Gamepad>/start");
            closeAction.AddBinding("<Gamepad>/buttonEast");
            closeAction.performed += _ => OnClosePressed();
        }

        private void OnEnable()
        {
            if (input != null) input.PausePressed += Pause;
        }

        private void OnDisable()
        {
            if (input != null) input.PausePressed -= Pause;
            if (paused) Resume();
        }

        private void OnDestroy()
        {
            if (paused) Resume();
            closeAction?.Dispose();
        }

        // ---------------------------------------------------------------- Pausar y reanudar

        public void Pause()
        {
            if (paused) return;
            if (flow != null && flow.State != GameState.Exploring && flow.State != GameState.Combat) return;

            paused = true;
            pausedFrame = Time.frameCount;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (input != null) input.SetGameplayEnabled(false);

            cursorWasVisible = Cursor.visible;
            cursorLock = Cursor.lockState;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            menuGroup.SetActive(true);
            screen.SetActive(true);
            closeAction.Enable();
            UiKit.Select(resumeButton);
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;

            closeAction.Disable();
            options.Close();
            screen.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (input != null) input.SetGameplayEnabled(true);
            Cursor.visible = cursorWasVisible;
            Cursor.lockState = cursorLock;
        }

        private void OnClosePressed()
        {
            // La misma pulsación que abrió la pausa no la cierra.
            if (!paused || Time.frameCount == pausedFrame) return;
            if (options.IsOpen) options.Close();
            else Resume();
        }

        private void OpenOptions()
        {
            menuGroup.SetActive(false);
            options.Open();
        }

        private void OptionsClosed()
        {
            menuGroup.SetActive(true);
            UiKit.Select(resumeButton);
        }

        private void GoToMenu()
        {
            // Salir de la escena con la pausa puesta dejaría el menú principal mudo y congelado.
            paused = false;
            closeAction.Disable();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (flow != null) flow.GoToMenu();
            else SceneManager.LoadScene(menuSceneName);
        }

        // ---------------------------------------------------------------- Construcción

        private void Build()
        {
            Transform canvas = UiKit.CreateCanvas(transform, "CanvasPausa", 40, true).transform;
            RectTransform root = UiKit.Stretch(canvas, "Pausa");
            UiKit.Fill(root, new Color(0.03f, 0.02f, 0.01f, 0.6f), true); // oscurece y bloquea los clics hacia el juego
            screen = root.gameObject;

            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform group = UiKit.Rect(root, "Menu", center, center, center, Vector2.zero, new Vector2(560f, 620f));
            menuGroup = group.gameObject;
            UiKit.Panel(group, true);

            UiTheme theme = UiTheme.Current;
            Color gold = theme != null ? theme.gold : new Color(1f, 0.85f, 0.35f);
            UiKit.Label(UiKit.Rect(group, "Titulo", center, center, center, new Vector2(0f, 215f), new Vector2(480f, 100f)),
                "PAUSA", 76, TextAnchor.MiddleCenter, gold, UiFont.Title);

            resumeButton = UiKit.CreateButton(group, "Reanudar", "REANUDAR", new Vector2(0f, 70f), new Vector2(400f, 90f), Resume);
            UiKit.CreateButton(group, "Opciones", "OPCIONES", new Vector2(0f, -45f), new Vector2(400f, 90f), OpenOptions);
            UiKit.CreateButton(group, "Menu", "MENÚ", new Vector2(0f, -160f), new Vector2(400f, 90f), GoToMenu);

            options = OptionsPanel.Create(root, OptionsClosed);
            screen.SetActive(false);
        }
    }
}
