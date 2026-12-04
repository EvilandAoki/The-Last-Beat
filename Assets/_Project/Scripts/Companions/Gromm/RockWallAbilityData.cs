using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>Datos del Muro de roca de Gromm (tarea 53). Valores de partida en docs/DISENO_COMBATE.md.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Gromm/Muro de roca", fileName = "MuroDeRoca")]
    public class RockWallAbilityData : CompanionAbilityData
    {
        [Header("Muro")]
        [Tooltip("Largo del muro, en metros.")]
        [Min(0.5f)] public float length = 5f;
        [Min(0.5f)] public float height = 2f;
        [Min(0.2f)] public float thickness = 0.8f;
        [Tooltip("Segundos que dura de pie.")]
        [Min(0.5f)] public float duration = 5f;
        [Tooltip("Segundos extra de duración cuando la canción de Lira lo potencia.")]
        [Min(0f)] public float songBonusDuration = 2f;
        [Min(0.05f)] public float riseTime = 0.25f;
        [Min(0.05f)] public float crumbleTime = 0.5f;
        [Tooltip("Material provisional del muro (el modelo definitivo lo cambia la línea C).")]
        public Material material;
    }
}
