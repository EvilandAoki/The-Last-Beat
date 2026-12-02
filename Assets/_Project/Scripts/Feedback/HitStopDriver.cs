using System.Collections;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Pausa breve del juego al golpear (hit stop). Baja Time.timeScale unos milisegundos y lo restaura. No se acumula:
    /// si llega otro golpe mientras hay una pausa, o antes del intervalo mínimo, se ignora. Respeta una pausa del juego
    /// (timeScale 0) y no pisa un cambio de timeScale hecho por otro sistema mientras dura.
    /// </summary>
    public class HitStopDriver : MonoBehaviour
    {
        private static HitStopDriver instance;

        private bool active;
        private float endsAt;
        private float lastEnd = float.NegativeInfinity;
        private float previousScale = 1f;
        private float appliedScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        internal static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("HitStop");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitStopDriver>();
        }

        /// <summary>Pide una pausa de duration segundos (tiempo real). No hace nada si ya hay una o es demasiado pronto.</summary>
        public static void Request(float duration, float timeScale, float minInterval)
        {
            if (duration <= 0f) return;
            Ensure();
            instance.Begin(duration, timeScale, minInterval);
        }

        /// <summary>
        /// Termina ya un hit stop en curso y devuelve el timeScale normal. Lo llaman los sistemas que van a guardar y
        /// restaurar el timeScale (diálogos): si guardaran el valor bajo de un hit stop, al terminar dejarían el juego
        /// "congelado" a cámara lenta para siempre.
        /// </summary>
        public static void Cancel()
        {
            if (instance != null) instance.End();
        }

        private void Begin(float duration, float timeScale, float minInterval)
        {
            float now = Time.unscaledTime;
            if (active || now < lastEnd + minInterval) return;   // no se acumula
            if (Time.timeScale <= 0f) return;                     // el juego ya está en pausa

            // Si el juego ya estaba casi detenido (un hit stop que se quedó a medias), no se guarda ese valor como "normal".
            previousScale = Time.timeScale >= 0.5f ? Time.timeScale : 1f;
            appliedScale = timeScale;
            Time.timeScale = timeScale;
            endsAt = now + duration;
            active = true;
            StartCoroutine(Run());
        }

        // Red de seguridad: la pausa dura décimas de segundo. Si por cualquier motivo la corrutina no la terminó, se restaura aquí
        // y queda un aviso en la consola (un hit stop que no termina deja el juego "congelado" a timeScale 0.02).
        private void Update()
        {
            if (!active || Time.unscaledTime <= endsAt + 1f) return;
            Debug.LogWarning($"[HitStop] La pausa no terminó a tiempo (timeScale {Time.timeScale}): se restaura.", this);
            End();
        }

        private IEnumerator Run()
        {
            while (Time.unscaledTime < endsAt) yield return null;
            End();
        }

        private void End()
        {
            if (!active) return;
            active = false;
            lastEnd = Time.unscaledTime;
            if (Mathf.Approximately(Time.timeScale, appliedScale)) Time.timeScale = previousScale;
            else if (Time.timeScale > 0f) Debug.LogWarning($"[HitStop] timeScale cambió durante la pausa ({appliedScale} -> {Time.timeScale}): no se restaura.", this);
            // Con timeScale 0 (pausa, diálogo o derrota) es lo normal: quien lo puso es dueño de volver a subirlo.
        }

        private void OnDisable() => End();
        private void OnDestroy() => End();
    }
}
