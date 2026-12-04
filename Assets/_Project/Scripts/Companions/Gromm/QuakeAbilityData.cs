using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>Datos del Temblor de Gromm (tarea 53): aturde en área. Valores de partida en docs/DISENO_COMBATE.md.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Gromm/Temblor", fileName = "Temblor")]
    public class QuakeAbilityData : CompanionAbilityData
    {
        [Header("Temblor")]
        [Tooltip("Segundos que aturde a los enemigos del área.")]
        [Min(0f)] public float stunSeconds = 1.5f;
        [Tooltip("Segundos de aturdimiento de más cuando la canción de Lira lo potencia.")]
        [Min(0f)] public float songBonusStun = 0.5f;
    }
}
