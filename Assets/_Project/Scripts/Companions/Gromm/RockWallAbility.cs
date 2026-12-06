using TheLastBeat.Buffs;
using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>
    /// Muro de roca: levanta un muro de 5 m que dura 5 s y frena enemigos y flechas. Con la canción dura 2 s más. Lo pide
    /// la IA de Gromm con el punto donde va (aim) y, opcionalmente, hacia dónde mira (PreferredFacing: la dirección desde el
    /// aliado hacia la amenaza). Si no se da, mira desde Gromm hacia el punto.
    /// </summary>
    public class RockWallAbility : CompanionAbility
    {
        [SerializeField] private RockWallAbilityData data;

        public override CompanionAbilityData BaseData => data;
        public RockWallAbilityData Data => data;

        /// <summary>Dirección (en el plano) que mira el muro: de los aliados hacia el enemigo. Cero = de Gromm hacia el punto.</summary>
        public Vector3 PreferredFacing { get; set; }

        private Feedback.GrommRockWallVfx modelVfx; // las rocas del modelo de Kevin (opcional)

        private void Awake()
        {
            RockWall.Prewarm(2);
            modelVfx = GetComponentInChildren<Feedback.GrommRockWallVfx>(true); // antes de que el efecto se suelte a la raíz
        }

        protected override void OnCastStart(Vector3 aim)
        {
            if (modelVfx == null) return;
            Vector3 facing = PreferredFacing.sqrMagnitude < 0.01f ? aim - transform.position : PreferredFacing;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = transform.forward;
            BuffReceiver buffs = GetComponent<BuffReceiver>();
            // El muro sale con el evento OnWallRaise de la animación (a los 0,5 s). El largo va perpendicular a hacia donde mira.
            modelVfx.Length = data.length * Caster.AreaMultiplier;
            modelVfx.Duration = data.duration + (buffs != null && buffs.IsBuffed ? data.songBonusDuration : 0f);
            modelVfx.Aim(aim, Vector3.Cross(Vector3.up, facing.normalized));
        }

        protected override void OnRelease(Vector3 aim)
        {
            Vector3 facing = PreferredFacing;
            if (facing.sqrMagnitude < 0.01f) facing = aim - transform.position;
            BuffReceiver buffs = GetComponent<BuffReceiver>();
            float duration = data.duration + (buffs != null && buffs.IsBuffed ? data.songBonusDuration : 0f);
            RockWall.Raise(aim, facing, data.length * Caster.AreaMultiplier, data.height, data.thickness, duration,
                           data.riseTime, data.crumbleTime, data.material, modelVfx == null);
            PreferredFacing = Vector3.zero;
        }

        protected override void OnCancel() => PreferredFacing = Vector3.zero;
    }
}
