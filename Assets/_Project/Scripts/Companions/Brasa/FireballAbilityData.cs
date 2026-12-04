using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>Datos de la Bola de fuego de Brasa (tarea 54): casteo con marca en el suelo y explosión en área.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Brasa/Bola de fuego", fileName = "BolaDeFuego")]
    public class FireballAbilityData : CompanionAbilityData
    {
        [Header("Bola de fuego")]
        [Tooltip("Metros por segundo de la bola en vuelo.")]
        [Min(1f)] public float flightSpeed = 14f;
        [Tooltip("Altura del arco que dibuja al volar.")]
        [Min(0f)] public float arcHeight = 1.5f;
        [Tooltip("Material provisional de la bola.")]
        public Material fireballMaterial;
        [Tooltip("Material provisional de la marca en el suelo (se esquiva mientras castea).")]
        public Material markMaterial;
    }
}
