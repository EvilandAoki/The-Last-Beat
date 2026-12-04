using System.Collections.Generic;
using TheLastBeat.Combat;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies;
using UnityEngine;

namespace TheLastBeat.Companions.Gromm
{
    /// <summary>
    /// Decide cuándo Gromm usa el Temblor y el Muro de roca (tarea 53). CompanionBrain lo mueve; el Golpe de compás sale
    /// solo con la canción. Reglas, revisadas cada Think Interval y por prioridad:
    ///
    ///  1. Temblor: con 3 o más enemigos cerca de él, o si un enemigo prepara un golpe contra Lira o Brasa y hay uno al
    ///     alcance del Temblor (para aturdirlo antes de que pegue).
    ///  2. Muro de roca: cuando un enemigo a distancia apunta a un aliado (arquero que apunta, bruto que arremete, Varkas que
    ///     grita): esos enemigos avisan con GrommAI.BroadcastThreat(origen, objetivo). Sin aviso, también lo levanta si un
    ///     grupo de 4 o más enemigos se acerca a un aliado frágil.
    ///
    /// Solo actúa en Following. Los enemigos nuevos de la línea B avisan de su ataque con BroadcastThreat.
    /// </summary>
    [RequireComponent(typeof(GrommCompanion), typeof(CompanionAbilityCaster))]
    public class GrommAI : MonoBehaviour
    {
        private static readonly List<GrommAI> instances = new List<GrommAI>(2);

        [SerializeField, Min(0.05f)] private float thinkInterval = 0.15f;
        [Header("Temblor")]
        [SerializeField, Min(0)] private int quakeSlot = 0;
        [SerializeField, Min(1)] private int enemiesToQuake = 3;
        [Header("Muro de roca")]
        [SerializeField, Min(0)] private int wallSlot = 1;
        [Tooltip("Enemigos acercándose a un aliado frágil a partir de los cuales levanta el muro por su cuenta.")]
        [SerializeField, Min(2)] private int enemiesToWall = 4;
        [Tooltip("A qué distancia delante del aliado va el muro.")]
        [SerializeField, Min(1f)] private float wallDistance = 3f;
        [Tooltip("Lo más lejos de Gromm que puede quedar el muro.")]
        [SerializeField, Min(1f)] private float wallReach = 12f;
        [Tooltip("Segundos que sigue valiendo un aviso de amenaza.")]
        [SerializeField, Min(0.1f)] private float threatLifetime = 1.5f;

        private GrommCompanion gromm;
        private CompanionBrain brain;
        private CompanionAbilityCaster caster;
        private RockWallAbility wall;
        private float timer;
        private Vector3 threatFrom;
        private Health threatTarget;
        private float threatUntil;

        /// <summary>
        /// Aviso de un ataque a distancia (arquero que apunta, bruto que arremete, Varkas que grita): desde dónde viene y a quién
        /// va. Gromm decide si levanta el muro. Lo llaman los enemigos de la línea B.
        /// </summary>
        public static void BroadcastThreat(Vector3 attackerPosition, Health target)
        {
            for (int i = 0; i < instances.Count; i++)
                if (instances[i] != null) instances[i].NotifyThreat(attackerPosition, target);
        }

        public void NotifyThreat(Vector3 attackerPosition, Health target)
        {
            threatFrom = attackerPosition;
            threatTarget = target;
            threatUntil = Time.time + threatLifetime;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instances.Clear();

        private void Awake()
        {
            gromm = GetComponent<GrommCompanion>();
            brain = GetComponent<CompanionBrain>();
            caster = GetComponent<CompanionAbilityCaster>();
            CompanionAbility a = caster.GetAbility(wallSlot);
            wall = a as RockWallAbility;
        }

        private void OnEnable()
        {
            if (!instances.Contains(this)) instances.Add(this);
            if (wall == null) wall = GetComponent<RockWallAbility>();
        }

        private void OnDisable() => instances.Remove(this);

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = thinkInterval;
            Think();
        }

        private void Think()
        {
            if (gromm.State != GrommCompanion.GrommState.Following || brain.IsDown || !caster.CanAct) return;

            // 1. Temblor.
            CompanionAbility quake = caster.GetAbility(quakeSlot);
            if (quake != null && caster.IsReady(quakeSlot))
            {
                float radius = quake.BaseData.radius * caster.AreaMultiplier;
                int near = brain.CountEnemiesNear(transform.position, radius);
                bool someoneTargeted = near > 0 && (WindingUpAgainstFragile());
                if (near >= enemiesToQuake || someoneTargeted)
                {
                    caster.TryUse(quakeSlot, transform.position);
                    return;
                }
            }

            // 2. Muro de roca.
            if (wall != null && caster.IsReady(wallSlot)) TryWall();
        }

        private bool WindingUpAgainstFragile()
        {
            Health bard = HeroTargets.Bard;
            if (HeroTargets.IsAlive(bard) && brain.AnyoneWindingUpAgainst(bard)) return true;
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain other = all[i];
                if (other == null || other == brain || other.IsDown || other.Role.behavior == CompanionRole.Behavior.Tank) continue;
                if (brain.AnyoneWindingUpAgainst(other.Health)) return true;
            }

            return false;
        }

        private void TryWall()
        {
            // Aviso de un ataque a distancia: el muro va entre el atacante y el aliado amenazado.
            if (Time.time < threatUntil && HeroTargets.IsAlive(threatTarget))
            {
                PlaceWall(threatTarget.transform.position, threatFrom);
                return;
            }

            // Sin aviso: un grupo grande acercándose a un aliado frágil.
            Health bard = HeroTargets.Bard;
            if (HeroTargets.IsAlive(bard) && TryGroupAgainst(bard.transform)) return;
            var all = CompanionBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                CompanionBrain other = all[i];
                if (other == null || other == brain || other.IsDown || other.Role.behavior == CompanionRole.Behavior.Tank) continue;
                if (TryGroupAgainst(other.transform)) return;
            }
        }

        private bool TryGroupAgainst(Transform ally)
        {
            int n = brain.CountEnemiesNear(ally.position, 8f);
            if (n < enemiesToWall) return false;
            // El grupo se acerca desde el lado del enemigo más cercano a quien protegemos.
            if (!brain.NearestEnemy(12f, out Vector3 nearest)) return false;
            // Si ya están encima del aliado, el muro llega tarde: mejor el Temblor.
            Vector3 toEnemy = nearest - ally.position;
            toEnemy.y = 0f;
            if (toEnemy.magnitude < wallDistance * 0.8f) return false;
            PlaceWall(ally.position, nearest);
            return true;
        }

        private void PlaceWall(Vector3 allyPosition, Vector3 attackerPosition)
        {
            Vector3 toAttacker = attackerPosition - allyPosition;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.01f) return;
            Vector3 dir = toAttacker.normalized;
            Vector3 center = allyPosition + dir * Mathf.Min(wallDistance, toAttacker.magnitude * 0.6f);
            if ((center - transform.position).magnitude > wallReach) return;
            wall.PreferredFacing = dir;
            if (!caster.TryUse(wallSlot, center)) wall.PreferredFacing = Vector3.zero;
        }
    }
}
