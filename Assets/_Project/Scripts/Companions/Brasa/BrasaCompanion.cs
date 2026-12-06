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
    /// Animator (opcional, solo se escriben los parámetros que el controller tenga; son los de Brasa.controller de la línea C): Speed
    /// (float, m/s), Hit y Die (triggers). Los de cada hechizo (Spark, Fireball, FireCurtain y CastSpeed) los escribe el caster.
    /// Un golpe corta el casteo con el trigger Hit. Anclajes de los efectos: BaculoSocket (Cristal y Punta) del modelo.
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
            anim.SetFloat(SpeedHash, agent.velocity.magnitude, 0.1f, Time.deltaTime); // m/s, como pide Brasa.controller (camina > 0,1 y corre > 1,8)
        }

        private void OnDamaged(Health source, DamageInfo info)
        {
            if (health.CurrentHealth > 0f) anim.SetTrigger(HitHash);
        }

        private void OnFell(CompanionBrain b) => anim.SetTrigger(DieHash);
    }
}
