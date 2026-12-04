using TheLastBeat.Combat;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Core;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>Datos del golpe de prueba (tarea 51): sirve para probar el casteo, la recarga y la cancelación en Test_Fase2.</summary>
    [CreateAssetMenu(menuName = "The Last Beat/Compañeros/Golpe de prueba", fileName = "GolpeDePrueba")]
    public class DebugAreaAbilityData : CompanionAbilityData
    {
    }

    /// <summary>
    /// Habilidad de prueba: tras el casteo golpea en un área alrededor del punto apuntado. No es de ningún personaje; los
    /// héroes reales (Brasa, Gromm) escriben sus propias subclases de CompanionAbility con este mismo patrón.
    /// </summary>
    public class DebugAreaAbility : CompanionAbility
    {
        [SerializeField] private DebugAreaAbilityData data;
        private readonly Collider[] hits = new Collider[32];

        public override CompanionAbilityData BaseData => data;
        public DebugAreaAbilityData Data => data;

        protected override void OnCastStart(Vector3 aim) { }

        protected override void OnRelease(Vector3 aim)
        {
            float radius = data.radius * Caster.AreaMultiplier;
            int count = Physics.OverlapSphereNonAlloc(aim, radius, hits, GameLayers.EnemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable target = hits[i].GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead) continue;
                Vector3 direction = target.Transform.position - aim;
                direction.y = 0f;
                target.TakeDamage(DamageInfo.Create(data.damage, gameObject, Team.Heroes,
                    target.Transform.position + Vector3.up, direction, 0f, data.interrupts));
            }
        }
    }
}
