using TheLastBeat.Buffs;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Bola de fuego de Brasa (tarea 54): castea 1,5 s mostrando una marca en el suelo (que se puede esquivar), lanza una bola en arco
    /// y explota en un radio de 3 m con 45 de daño. Con la canción de Lira castea un 40 % más rápido y con un 30 % más de área.
    /// Un golpe que interrumpe durante el casteo la cancela (la marca desaparece).
    /// </summary>
    public class FireballAbility : CompanionAbility
    {
        [SerializeField] private FireballAbilityData data;
        private GroundMark mark;
        private BuffReceiver buffs;

        public override CompanionAbilityData BaseData => data;
        public FireballAbilityData Data => data;

        private void Awake()
        {
            FireballProjectile.Prewarm(3);
            GroundMark.Prewarm(3);
        }

        public override bool CanStart(Vector3 aim) =>
            data != null && Vector3.Distance(new Vector3(aim.x, 0f, aim.z), new Vector3(transform.position.x, 0f, transform.position.z)) <= data.range + 0.5f;

        protected override void OnCastStart(Vector3 aim)
        {
            mark = GroundMark.Show(aim, data.radius * Caster.AreaMultiplier, data.markMaterial);
            Vfx.Play(VfxKind.FireballMark, aim + Vector3.up * 0.05f, data.radius * Caster.AreaMultiplier);
        }

        protected override void OnRelease(Vector3 aim)
        {
            if (buffs == null) buffs = GetComponent<BuffReceiver>();
            var spark = GetComponent<SparkAbility>();
            Vector3 from = spark != null ? spark.MuzzlePosition : transform.position + Vector3.up * 1.4f;
            float damage = data.damage * (buffs != null ? buffs.DamageMultiplier : 1f);
            FireballProjectile.Throw(from, aim, gameObject, damage, data.radius * Caster.AreaMultiplier, data.flightSpeed, data.arcHeight,
                                     data.interrupts, data.fireballMaterial, mark); // la bola esconde la marca al explotar
            mark = null;
        }

        protected override void OnCancel()
        {
            if (mark != null) mark.Hide();
            mark = null;
        }
    }
}
