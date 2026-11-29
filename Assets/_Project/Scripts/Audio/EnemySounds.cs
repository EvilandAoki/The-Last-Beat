using UnityEngine;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Sonidos propios de un tipo de enemigo (tarea 62). Va en el prefab (Soldado, Bruto, Teniente) y GameSfx los usa en
    /// lugar de los genéricos del soldado; un campo vacío deja el genérico. El aviso (windup) es el más importante:
    /// suena al empezar a cargar el golpe y es lo que deja esquivar, así que cada enemigo tiene el suyo.
    /// Los enemigos del mismo prefab comparten el intervalo mínimo de cada sonido (GameSfx), así una horda que aparece
    /// junta no suena diez veces a la vez. Se arma con The Last Beat > Audio > Sonidos de enemigos.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySounds : MonoBehaviour
    {
        [Tooltip("Al aparecer: su voz o su grito.")]
        public SfxCue spawn = new SfxCue();
        [Tooltip("Aviso antes del golpe (EnemySoldier.AnyWindup).")]
        public SfxCue windup = new SfxCue();
        [Tooltip("El golpe (EnemySoldier.AnySwing).")]
        public SfxCue swing = new SfxCue();
        [Tooltip("Al morir (EnemySoldier.AnyDied).")]
        public SfxCue death = new SfxCue();
    }
}
