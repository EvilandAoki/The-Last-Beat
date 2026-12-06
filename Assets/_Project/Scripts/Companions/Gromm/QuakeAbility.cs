using TheLastBeat.Buffs;
using TheLastBeat.Combat;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Core;
using TheLastBeat.Enemies;
using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>
    /// Temblor: golpea el suelo con los dos puños y aturde a los enemigos en 4 m. No hace daño (o muy poco). Con la canción
    /// el aturdimiento dura más. El efecto visual es VfxKind.QuakeRing y las grietas QuakeCracks (línea C).
    /// </summary>
    public class QuakeAbility : CompanionAbility
    {
        [SerializeField] private QuakeAbilityData data;
        private readonly Collider[] hits = new Collider[48];

        public override CompanionAbilityData BaseData => data;
        public QuakeAbilityData Data => data;

        private Feedback.GrommSlamVfx modelVfx; // el Temblor del modelo de Kevin (opcional)

        private void Awake()
        {
            foreach (Feedback.GrommSlamVfx slam in GetComponentsInChildren<Feedback.GrommSlamVfx>(true)) // antes de que se suelten a la raíz
                if (slam.name == "Temblor") modelVfx = slam;
        }

        protected override void OnCastStart(Vector3 aim)
        {
            if (modelVfx == null) return;
            modelVfx.Radius = data.radius * Caster.AreaMultiplier;
            modelVfx.Aim(transform.position);
        }

        protected override void OnRelease(Vector3 aim)
        {
            Vector3 center = transform.position;
            float radius = data.radius * Caster.AreaMultiplier;
            BuffReceiver buffs = GetComponent<BuffReceiver>();
            float stun = data.stunSeconds + (buffs != null && buffs.IsBuffed ? data.songBonusStun : 0f);

            if (modelVfx == null)
            {
                Vfx.Play(VfxKind.QuakeRing, center + Vector3.up * 0.05f, radius);
                Vfx.Play(VfxKind.QuakeCracks, center + Vector3.up * 0.03f, radius);
            }

            int count = Physics.OverlapSphereNonAlloc(center, radius, hits, GameLayers.EnemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health enemy = hits[i].GetComponentInParent<Health>();
                if (enemy == null || enemy.IsDead) continue;

                StatusEffects effects = enemy.GetComponent<StatusEffects>();
                if (effects != null) effects.Stun(stun);
                else
                {
                    EnemySoldier soldier = enemy.GetComponent<EnemySoldier>();
                    if (soldier != null) soldier.Stun(stun);
                }

                if (data.damage > 0f)
                {
                    Vector3 direction = enemy.transform.position - center;
                    direction.y = 0f;
                    enemy.TakeDamage(DamageInfo.Create(data.damage, gameObject, Team.Heroes, enemy.transform.position + Vector3.up,
                        direction, 0f, data.interrupts));
                }
            }
        }
    }
}
