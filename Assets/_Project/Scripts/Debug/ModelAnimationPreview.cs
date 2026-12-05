using System;
using TheLastBeat.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Pasarela de animaciones de la escena Test_47_Personajes: recorre en bucle una lista de pasos, cada uno con un
    /// parámetro del Animator, y escribe sobre el modelo cuál está sonando. Sirve para revisar un modelo sin el nivel
    /// ni su IA. Al terminar la lista reinicia el Animator, igual que el pool cuando un enemigo vuelve a salir.
    /// Teclas: Espacio pausa o sigue, flecha derecha pasa al siguiente paso y L alterna la cámara lenta.
    /// La lista la llena el menú del personaje (The Last Beat > Arte).
    /// </summary>
    public class ModelAnimationPreview : MonoBehaviour
    {
        public enum StepKind
        {
            Float,
            Trigger,
            Bool,
        }

        [Serializable]
        public struct Step
        {
            [Tooltip("Texto que se ve sobre el modelo mientras dura el paso.")]
            public string label;
            public StepKind kind;
            [Tooltip("Parámetro del Animator. Vacío: el paso solo espera.")]
            public string parameter;
            [Tooltip("Valor para Float; en Bool, 1 es verdadero.")]
            public float value;
            public float seconds;
        }

        [SerializeField] private Animator animator;
        [SerializeField] private string title = "Modelo";
        [SerializeField] private Step[] steps = Array.Empty<Step>();
        [SerializeField] private float labelHeight = 2.3f;
        [SerializeField, Range(0.05f, 1f)] private float slowMotionScale = 0.25f;

        private static bool slowMotion;
        private static int slowMotionFrame = -1;

        private int index = -1;
        private float timer;
        private bool paused;

        private void OnEnable()
        {
            index = -1;
            timer = 0f;
            paused = false;
        }

        private void OnDisable()
        {
            if (animator != null) animator.speed = 1f;
            if (!slowMotion) return;
            slowMotion = false;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (animator == null || steps.Length == 0) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    paused = !paused;
                    animator.speed = paused ? 0f : 1f;
                }

                if (keyboard.rightArrowKey.wasPressedThisFrame) timer = 0f;

                // La cámara lenta es de toda la escena: si hay varios modelos, solo la alterna el primero que lee la tecla.
                if (keyboard.lKey.wasPressedThisFrame && slowMotionFrame != Time.frameCount)
                {
                    slowMotionFrame = Time.frameCount;
                    slowMotion = !slowMotion;
                    Time.timeScale = slowMotion ? slowMotionScale : 1f;
                }
            }

            if (paused) return;
            timer -= Time.deltaTime;
            if (timer <= 0f) NextStep();
        }

        private void NextStep()
        {
            index++;
            if (index >= steps.Length)
            {
                index = 0;
                animator.Rebind();
                animator.Update(0f);
            }

            Step step = steps[index];
            timer = Mathf.Max(0.02f, step.seconds);
            if (string.IsNullOrEmpty(step.parameter)) return;

            switch (step.kind)
            {
                case StepKind.Float:
                    animator.SetFloat(step.parameter, step.value);
                    break;
                case StepKind.Trigger:
                    animator.SetTrigger(step.parameter);
                    break;
                case StepKind.Bool:
                    animator.SetBool(step.parameter, step.value > 0.5f);
                    break;
            }
        }

        private void OnGUI()
        {
            Camera view = Camera.main;
            if (view == null) return;

            Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * labelHeight);
            if (screen.z <= 0f) return;

            string text = title;
            if (index >= 0 && index < steps.Length && !string.IsNullOrEmpty(steps[index].label)) text += "\n" + steps[index].label;
            if (paused) text += "\n(en pausa)";
            else if (slowMotion) text += "\n(cámara lenta)";

            var area = new Rect(screen.x - 220f, Screen.height - screen.y - 45f, 440f, 90f);
            GuiText.DrawOutlined(area, text, 18, Color.white, Color.black);
        }
    }
}
