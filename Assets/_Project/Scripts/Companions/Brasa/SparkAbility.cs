using TheLastBeat.Buffs;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Feedback;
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
        private BrasaSparkVfx modelVfx; // el efecto de la Chispa del modelo de Kevin (opcional)
        private BuffReceiver buffs;

        public override CompanionAbilityData BaseData => data;
        public SparkAbilityData Data => data;

        /// <summary>A quién apunta el disparo en curso. La Chispa sale tras el casteo corto del modelo (0,43 s): sale hacia donde está ahora, no hacia donde estaba.</summary>
        public Combat.Health Target { get; set; }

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

        private void Awake()
        {
            SparkProjectile.Prewarm(8);
            modelVfx = GetComponentInChildren<BrasaSparkVfx>(true); // antes de que el efecto se suelte a la raíz de la escena
        }

        // El efecto del modelo sale con el evento OnSparkFire de la animación y vuela hacia el punto que se le dé antes.
        protected override void OnCastStart(Vector3 aim)
        {
            if (modelVfx != null) modelVfx.Aim(aim);
        }

        protected override void OnRelease(Vector3 aim)
        {
            if (buffs == null) buffs = GetComponent<BuffReceiver>();
            Vector3 origin = MuzzlePosition;
            if (Target != null && !Target.IsDead) aim = Target.transform.position + Vector3.up;
            Target = null;
            Vector3 direction = aim - origin;
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            float damage = data.damage * (buffs != null ? buffs.DamageMultiplier : 1f);
            SparkProjectile.Fire(origin, direction, gameObject, damage, data.range, data.projectileSpeed, data.projectileRadius,
                                 data.interrupts, data.material, modelVfx == null);
        }
    }
}
