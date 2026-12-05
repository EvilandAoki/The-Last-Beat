using TheLastBeat.Buffs;
using TheLastBeat.Companions.Abilities;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Chispa, el ataque básico de Brasa (tarea 54): un proyectil rápido, sin casteo. 12 de daño, 10 m de alcance, uno cada 1,2 s
    /// (la recarga la lleva el caster). Sale de la punta del báculo (hijo Anclaje_PuntaBaculo del modelo).
    /// </summary>
    public class SparkAbility : CompanionAbility
    {
        public const string MuzzleName = "Anclaje_PuntaBaculo";

        [SerializeField] private SparkAbilityData data;
        private Transform muzzle;
        private BuffReceiver buffs;

        public override CompanionAbilityData BaseData => data;
        public SparkAbilityData Data => data;

        /// <summary>De dónde sale el disparo: la punta del báculo del modelo, o el pecho si el modelo no la trae.</summary>
        public Vector3 MuzzlePosition
        {
            get
            {
                if (muzzle == null)
                    foreach (Transform t in GetComponentsInChildren<Transform>(true))
                        if (t.name == MuzzleName) { muzzle = t; break; }
                return muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.4f;
            }
        }

        private void Awake() => SparkProjectile.Prewarm(8);

        protected override void OnCastStart(Vector3 aim) { }

        protected override void OnRelease(Vector3 aim)
        {
            if (buffs == null) buffs = GetComponent<BuffReceiver>();
            Vector3 origin = MuzzlePosition;
            Vector3 direction = aim - origin;
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            float damage = data.damage * (buffs != null ? buffs.DamageMultiplier : 1f);
            SparkProjectile.Fire(origin, direction, gameObject, damage, data.range, data.projectileSpeed, data.projectileRadius,
                                 data.interrupts, data.material);
        }
    }
}
