using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>Datos de la Cortina de fuego de Brasa (tarea 54): una línea de fuego que ralentiza y quema.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Brasa/Cortina de fuego", fileName = "CortinaDeFuego")]
    public class FlameCurtainAbilityData : CompanionAbilityData
    {
        [Header("Cortina de fuego")]
        [Tooltip("Largo de la línea, en metros.")]
        [Min(1f)] public float length = 8f;
        [Min(0.2f)] public float width = 1.2f;
        [Tooltip("Segundos que dura la cortina.")]
        [Min(0.5f)] public float duration = 5f;
        [Tooltip("Daño por segundo de la quemadura.")]
        [Min(0f)] public float burnDps = 8f;
        [Tooltip("Segundos que sigue quemando cuando el enemigo sale de la cortina.")]
        [Min(0.1f)] public float burnSeconds = 3f;
        [Tooltip("Cuánto baja la velocidad dentro de la cortina (0,5 = a la mitad).")]
        [Range(0f, 0.95f)] public float slowFraction = 0.5f;
        [Min(0.1f)] public float slowSeconds = 1f;
        [Tooltip("Cada cuántos segundos aplica sus efectos a quien está dentro.")]
        [Min(0.05f)] public float tickInterval = 0.25f;
        [Tooltip("Material provisional de la línea de fuego.")]
        public Material material;
    }
}
