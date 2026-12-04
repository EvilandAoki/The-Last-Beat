using UnityEngine;

namespace TheLastBeat.Companions.Abilities
{
    /// <summary>
    /// Base de toda habilidad de compañero (tarea 51). CompanionAbilityCaster decide cuándo se puede lanzar (recarga, casteo
    /// en curso, aturdimiento, caída) y llama a las tres fases; la habilidad solo pone su efecto:
    ///  · OnCastStart: empieza el casteo (marca en el suelo, efecto de carga).
    ///  · OnRelease: sale el efecto (daño, proyectil, muro).
    ///  · OnCancel: se cortó el casteo (apaga la marca).
    /// Eventos y VFX de la línea C se enganchan al caster (CastStarted, Released, Cancelled) sin tocar la habilidad.
    /// </summary>
    public abstract class CompanionAbility : MonoBehaviour
    {
        [Tooltip("Orden en el caster (0 = la primera). Las habilidades se ofrecen a la IA en este orden.")]
        [SerializeField, Min(0)] private int slot;

        public int Slot => slot;
        public abstract CompanionAbilityData BaseData { get; }
        protected CompanionAbilityCaster Caster { get; private set; }
        protected CompanionBrain Brain => Caster != null ? Caster.Brain : null;

        internal void Bind(CompanionAbilityCaster caster) => Caster = caster;

        /// <summary>Comprobaciones propias antes de lanzarse (por ejemplo, que haya un blanco en alcance).</summary>
        public virtual bool CanStart(Vector3 aim) => BaseData != null;

        internal void StartCast(Vector3 aim) => OnCastStart(aim);
        internal void Release(Vector3 aim) => OnRelease(aim);
        internal void CancelCast() => OnCancel();

        protected abstract void OnCastStart(Vector3 aim);
        protected abstract void OnRelease(Vector3 aim);
        protected virtual void OnCancel() { }
    }
}
