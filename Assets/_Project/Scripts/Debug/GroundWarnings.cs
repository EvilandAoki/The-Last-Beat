#if UNITY_EDITOR
using TheLastBeat.Feedback;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Para las pruebas: ¿hay algún aviso de ataque en el suelo dibujándose? Con el modelo de Kevin es el de su efecto (línea del arquero,
    /// aro de la lluvia, avisos del bruto y de Varkas); sin modelo, el genérico de A1 (Telegraph, que se cuenta aparte).
    /// </summary>
    internal static class GroundWarnings
    {
        public static bool Any()
        {
            foreach (var e in Object.FindObjectsByType<ArcherAimedShotVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<ArcherArrowRainVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<BruteSmashVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<BruteChargeVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<VarkasSweepVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<VarkasLungeVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<VarkasLeapVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            foreach (var e in Object.FindObjectsByType<VarkasSilenceVfx>(FindObjectsSortMode.None)) if (e.IsWarning) return true;
            return false;
        }
    }
}
#endif
