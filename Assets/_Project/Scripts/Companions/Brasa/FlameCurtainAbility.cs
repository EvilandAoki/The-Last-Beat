using TheLastBeat.Buffs;
using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Cortina de fuego de Brasa (tarea 54): castea 1 s y enciende una línea de 8 m durante 5 s que ralentiza y quema a los enemigos que la
    /// cruzan (8 por segundo durante 3 s). La IA la pone entre los enemigos y Lira (PreferredFacing: la dirección desde los aliados hacia
    /// los enemigos). Con la canción tiene un 30 % más de largo.
    /// </summary>
    public class FlameCurtainAbility : CompanionAbility
    {
        [SerializeField] private FlameCurtainAbilityData data;
        private BuffReceiver buffs;

        public override CompanionAbilityData BaseData => data;
        public FlameCurtainAbilityData Data => data;

        /// <summary>Dirección (en el plano) hacia donde mira la cortina. Cero = de Brasa hacia el punto.</summary>
        public Vector3 PreferredFacing { get; set; }

        private Feedback.BrasaFireCurtainVfx modelVfx; // el efecto de la Cortina del modelo de Kevin (opcional)

        private void Awake()
        {
            FlameCurtain.Prewarm(2);
            modelVfx = GetComponentInChildren<Feedback.BrasaFireCurtainVfx>(true); // antes de que el efecto se suelte a la raíz
        }

        public override bool CanStart(Vector3 aim) =>
            data != null && Vector3.Distance(new Vector3(aim.x, 0f, aim.z), new Vector3(transform.position.x, 0f, transform.position.z)) <= data.range + 0.5f;

        protected override void OnCastStart(Vector3 aim)
        {
            if (modelVfx == null) return;
            Vector3 facing = PreferredFacing.sqrMagnitude < 0.01f ? aim - transform.position : PreferredFacing;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = transform.forward;
            // La línea corre perpendicular a hacia dónde mira la cortina.
            modelVfx.Length = data.length * Caster.AreaMultiplier;
            modelVfx.Duration = data.duration;
            modelVfx.Aim(aim, Vector3.Cross(Vector3.up, facing.normalized));
        }

        protected override void OnRelease(Vector3 aim)
        {
            if (buffs == null) buffs = GetComponent<BuffReceiver>();
            Vector3 facing = PreferredFacing;
            if (facing.sqrMagnitude < 0.01f) facing = aim - transform.position;
            FlameCurtain.Ignite(aim, facing, data.length * Caster.AreaMultiplier, data, gameObject, buffs != null ? buffs.DamageMultiplier : 1f, modelVfx == null);
            PreferredFacing = Vector3.zero;
        }

        protected override void OnCancel() => PreferredFacing = Vector3.zero;
    }
}
