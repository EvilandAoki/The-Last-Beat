using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>Datos de la Chispa de Brasa (tarea 54): el disparo básico, sin casteo. Valores de partida en docs/DISENO_COMBATE.md.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Brasa/Chispa", fileName = "Chispa")]
    public class SparkAbilityData : CompanionAbilityData
    {
        [Header("Chispa")]
        [Tooltip("Metros por segundo del proyectil.")]
        [Min(1f)] public float projectileSpeed = 18f;
        [Tooltip("Radio del proyectil, para acertar sin apuntar perfecto.")]
        [Min(0.05f)] public float projectileRadius = 0.2f;
        [Tooltip("Material provisional del proyectil (los efectos de la línea C lo reemplazan).")]
        public Material material;
    }
}
