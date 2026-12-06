using TheLastBeat.Combat;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Core;
using TheLastBeat.Enemies;
using UnityEngine;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Decide cuándo Brasa usa sus hechizos (tarea 54). CompanionBrain la mueve; el CompanionAbilityCaster lleva casteo y recargas.
    /// Reglas, revisadas cada Think Interval y por prioridad:
    ///
    ///  · Con un enemigo a menos de No Cast Distance (4 m) no castea Bola de fuego ni Cortina (CompanionBrain la hace alejarse): solo
    ///    dispara la Chispa, que no tiene casteo.
    ///  1. Bola de fuego: al centro del grupo más grande (3 o más), o a los enemigos que Gromm aturdió.
    ///  2. Cortina de fuego: entre los enemigos que se acercan y Lira, con un grupo de 3 o más y sin otra cortina encendida ahí.
    ///  3. Chispa: al enemigo más cercano a su alcance, si ninguna pared lo tapa.
    /// </summary>
    [RequireComponent(typeof(CompanionBrain), typeof(CompanionAbilityCaster))]
    public class BrasaAI : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float thinkInterval = 0.15f;
        [Header("Ranuras del caster")]
        [SerializeField, Min(0)] private int sparkSlot = 0;
        [SerializeField, Min(0)] private int fireballSlot = 1;
        [SerializeField, Min(0)] private int curtainSlot = 2;
        [Header("Bola de fuego")]
        [SerializeField, Min(1)] private int enemiesToFireball = 3;
        [Header("Cortina de fuego")]
        [SerializeField, Min(2)] private int enemiesToCurtain = 3;
        [Tooltip("A qué distancia delante de Lira va la cortina.")]
        [SerializeField, Min(1f)] private float curtainDistance = 4f;
        [Header("Seguridad")]
        [Tooltip("Con un enemigo más cerca que esto no castea (se aleja).")]
        [SerializeField, Min(1f)] private float noCastDistance = 4f;

        private CompanionBrain brain;
        private CompanionAbilityCaster caster;
        private SparkAbility spark;
        private FlameCurtainAbility curtain;
        private float timer;

        private void Awake()
        {
            brain = GetComponent<CompanionBrain>();
            caster = GetComponent<CompanionAbilityCaster>();
            spark = GetComponent<SparkAbility>();
            curtain = GetComponent<FlameCurtainAbility>();
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = thinkInterval;
            Think();
        }

        private void Think()
        {
            if (brain.IsDown || brain.Paused || !caster.CanAct) return;

            bool crowded = brain.NearestEnemy(noCastDistance, out _);

            if (!crowded && caster.IsReady(fireballSlot) && TryFireball()) return;
            if (!crowded && curtain != null && caster.IsReady(curtainSlot) && TryCurtain()) return;
            if (caster.IsReady(sparkSlot)) TrySpark();
        }

        // ---------------------------------------------------------------- Bola de fuego

        private bool TryFireball()
        {
            CompanionAbility ability = caster.GetAbility(fireballSlot);
            if (ability == null) return false;
            float radius = ability.BaseData.radius * caster.AreaMultiplier;
            float range = ability.BaseData.range;

            // Prefiere a los enemigos aturdidos (por ejemplo por el Temblor de Gromm): no se mueven, no se escapan de la marca.
            if (TryStunnedTarget(range, radius, out Vector3 stunned))
                return caster.TryUse(fireballSlot, stunned);

            if (brain.BestCluster(range, radius, out Vector3 center) >= enemiesToFireball)
                return caster.TryUse(fireballSlot, center);
            return false;
        }

        private bool TryStunnedTarget(float range, float radius, out Vector3 point)
        {
            point = default;
            int best = 0;
            var enemies = brain.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health e = enemies[i];
                if (e == null || e.IsDead || !IsStunned(e)) continue;
                if (Flat(e.transform.position - transform.position).magnitude > range) continue;
                int n = 0;
                for (int j = 0; j < enemies.Count; j++)
                {
                    Health o = enemies[j];
                    if (o != null && !o.IsDead && IsStunned(o) && Flat(o.transform.position - e.transform.position).magnitude <= radius) n++;
                }

                if (n <= best) continue;
                best = n;
                point = e.transform.position;
            }

            return best > 0;
        }

        private static bool IsStunned(Health e)
        {
            StatusEffects s = e.GetComponent<StatusEffects>();
            return s != null && s.IsStunned;
        }

        // ---------------------------------------------------------------- Cortina de fuego

        private bool TryCurtain()
        {
            Transform ally = AllyToProtect();
            if (ally == null) return false;
            if (brain.CountEnemiesNear(ally.position, 10f) < enemiesToCurtain) return false;

            // El enemigo más cercano a Lira marca de qué lado viene el grupo.
            Vector3 nearest = default;
            float best = float.MaxValue;
            var enemies = brain.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null || enemies[i].IsDead) continue;
                float d = Flat(enemies[i].transform.position - ally.position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = enemies[i].transform.position;
            }

            float distance = Mathf.Sqrt(best);
            if (best == float.MaxValue || distance < curtainDistance * 0.8f) return false; // ya están encima: la cortina llega tarde
            Vector3 dir = Flat(nearest - ally.position).normalized;
            Vector3 center = ally.position + dir * Mathf.Min(curtainDistance, distance * 0.6f);
            if (Flat(center - transform.position).magnitude > caster.GetAbility(curtainSlot).BaseData.range) return false;

            var active = FlameCurtain.Active;
            for (int i = 0; i < active.Count; i++)
                if (active[i] != null && Flat(active[i].transform.position - center).magnitude < 3f) return false; // ya arde una ahí

            curtain.PreferredFacing = dir;
            if (caster.TryUse(curtainSlot, center)) return true;
            curtain.PreferredFacing = Vector3.zero;
            return false;
        }

        private Transform AllyToProtect()
        {
            Health bard = HeroTargets.Bard;
            if (HeroTargets.IsAlive(bard)) return bard.transform;
            return brain.Leader;
        }

        // ---------------------------------------------------------------- Chispa

        private void TrySpark()
        {
            CompanionAbility ability = caster.GetAbility(sparkSlot);
            if (ability == null || spark == null) return;
            float range = ability.BaseData.range;
            Vector3 origin = spark.MuzzlePosition;

            Health target = null;
            float best = range * range;
            var enemies = brain.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Health e = enemies[i];
                if (e == null || e.IsDead) continue;
                float sqr = (e.transform.position - transform.position).sqrMagnitude;
                if (sqr >= best) continue;
                Vector3 chest = e.transform.position + Vector3.up;
                if (Physics.Linecast(origin, chest, GameLayers.ObstacleMask)) continue; // una pared o un muro lo tapa
                best = sqr;
                target = e;
            }

            if (target == null) return;
            spark.Target = target;
            if (!caster.TryUse(sparkSlot, target.transform.position + Vector3.up)) spark.Target = null;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
