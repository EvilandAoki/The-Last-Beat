using UnityEngine;

namespace TheLastBeat.Companions.Abilities
{
    /// <summary>
    /// Datos comunes de una habilidad de compañero (tarea 51), guardados como asset para ajustar valores sin tocar código.
    /// Cada habilidad concreta (Bola de fuego, Temblor...) tiene su subclase con sus datos extra. Valores de partida en
    /// docs/DISENO_COMBATE.md. Crear: Create > The Last Beat > Compañeros (cada subclase añade su entrada).
    /// </summary>
    public abstract class CompanionAbilityData : ScriptableObject
    {
        [Header("Presentación")]
        public string displayName = "Habilidad";
        [TextArea] public string description;
        [Tooltip("Ícono para el HUD (tarea 64).")]
        public Sprite icon;

        [Header("Tiempos")]
        [Tooltip("Segundos de casteo antes de que salga el efecto. 0 = instantánea.")]
        [Min(0f)] public float castTime = 1f;
        [Tooltip("Segundos de recarga desde que sale el efecto.")]
        [Min(0f)] public float cooldown = 8f;
        [Tooltip("Recarga que queda si un golpe cancela el casteo.")]
        [Min(0f)] public float cancelCooldown = 2f;

        [Header("Valores")]
        [Min(0f)] public float damage = 20f;
        [Min(0f)] public float radius = 3f;
        [Tooltip("Hasta dónde llega desde el compañero.")]
        [Min(0f)] public float range = 10f;
        [Tooltip("Si el daño corta la canción de la bardo y el casteo del enemigo que lo recibe.")]
        public bool interrupts = true;

        [Header("Casteo")]
        [Tooltip("Un golpe que interrumpe (DamageInfo.Interrupts) cancela el casteo.")]
        public bool cancelledByHit = true;
        [Tooltip("Se queda quieto mientras castea.")]
        public bool rootsCaster = true;

        [Header("Animación (opcional)")]
        [Tooltip("Trigger del Animator que se dispara al empezar el casteo. Vacío = ninguno.")]
        public string animTrigger;
        [Tooltip("Trigger del Animator que se dispara cuando sale el efecto (por ejemplo, el lanzamiento de la Bola de fuego).")]
        public string releaseAnimTrigger;
    }
}
