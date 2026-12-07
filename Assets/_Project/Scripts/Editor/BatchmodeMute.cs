using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Las pruebas en batchmode (Nivel1V2Probe, GuionProbe, HordasProbe, Fase2Probe...) juegan el nivel con pantalla y sonaban por
    /// los parlantes. En batchmode, al entrar en Play, el volumen general del juego (AudioListener.volume) queda en 0: el audio
    /// sigue funcionando (las fuentes suenan, los eventos llegan), solo que no se oye. No cambia nada al abrir Unity normal y no
    /// se guarda en ningún lado.
    /// </summary>
    [InitializeOnLoad]
    internal static class BatchmodeMute
    {
        static BatchmodeMute()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) AudioListener.volume = 0f;
        }
    }
}
