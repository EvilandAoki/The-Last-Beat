using TheLastBeat.Combat;
using TheLastBeat.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastBeat.Companions.Brasa
{
    /// <summary>
    /// Brasa, la bruja de fuego (tarea 54): daño a distancia y poca vida (90). CompanionBrain la mueve con el rol de distancia (se queda
    /// atrás y se aleja de quien se le acerca), CompanionAbilityCaster lleva sus hechizos y BrasaAI decide cuál usar. Este componente solo
    /// escribe la animación y avisa de su caída: queda fuera de combate, no es derrota.
    ///
    /// Animator (opcional, solo se escriben los parámetros que el controller tenga): Speed (float), Hit y Die (triggers). Los de cada
    /// hechizo (Spark, FireballCast, FireballThrow, CurtainCast, CastInterrupted) los dispara el caster. Anclajes para los efectos:
    /// Anclaje_PuntaBaculo y Anclaje_Cabeza.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(CompanionBrain))]
    public class BrasaCompanion : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private CompanionBrain brain;
        private NavMeshAgent agent;
        private Health health;
        private AnimatorParams anim;

        public CompanionBrain Brain => brain;
        public Health Health => health;
        public bool IsDown => brain.IsDown;

        private void Awake()
        {
            brain = GetComponent<CompanionBrain>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            anim = new AnimatorParams(GetComponentInChildren<Animator>());
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            brain.Fell += OnFell;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            brain.Fell -= OnFell;
        }

        private void Update()
        {
            if (!anim.IsValid || !agent.enabled || brain.IsDown) return;
            anim.SetFloat(SpeedHash, agent.speed > 0f ? agent.velocity.magnitude / agent.speed : 0f, 0.1f, Time.deltaTime);
        }

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) anim.SetTrigger(HitHash);
        }

        private void OnFell(CompanionBrain b) => anim.SetTrigger(DieHash);
    }
}
