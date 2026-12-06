using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>Lo que el bruto está haciendo, según el estado del Animator.</summary>
    public enum BrutePhase
    {
        None,
        Smash,          // Mazazo (estado Attack)
        ChargeWindup,   // Arremetida: el segundo de aviso
        Charge,         // Arremetida: la carrera
        Crash,          // Arremetida: choque contra un muro
        Stunned,        // aturdido
    }

    /// <summary>
    /// Sabe en qué momento de sus ataques va el bruto, para los efectos y para la IA. Lee el estado del Animator por
    /// las etiquetas de sus estados y recibe los eventos de animación, por eso va en el objeto del Animator:
    ///  - <see cref="Phase"/> y <see cref="Windup01"/>: qué está haciendo y cuánto le falta al aviso.
    ///  - <see cref="PhaseStarted"/>: empieza un Mazazo, el aviso de la Arremetida, la carrera, el choque o el aturdimiento.
    ///  - <see cref="SmashLanded"/>: la maza golpea el suelo. Es el evento OnHit del clip Smash.
    ///  - <see cref="Crashed"/>: choca contra el muro. Es el evento OnCrash del clip Crash.
    ///  - <see cref="MaceHead"/>: el centro de la cabeza de la maza.
    /// No lee ni escribe nada del combate.
    /// </summary>
    public class BruteAttackVisual : MonoBehaviour
    {
        /// <summary>Etiquetas de los estados del Animator Controller.</summary>
        public const string SmashTag = "Smash";
        public const string ChargeWindupTag = "ChargeWindup";
        public const string ChargeTag = "Charge";
        public const string CrashTag = "Crash";
        public const string StunnedTag = "Stunned";

        private static readonly int SmashHash = Animator.StringToHash(SmashTag);
        private static readonly int ChargeWindupHash = Animator.StringToHash(ChargeWindupTag);
        private static readonly int ChargeHash = Animator.StringToHash(ChargeTag);
        private static readonly int CrashHash = Animator.StringToHash(CrashTag);
        private static readonly int StunnedHash = Animator.StringToHash(StunnedTag);

        [SerializeField] private Animator animator;
        [Tooltip("Centro de la cabeza de la maza.")]
        [SerializeField] private Transform maceHead;

        [Header("Momentos del clip del Mazazo (0 = empieza, 1 = termina)")]
        [Tooltip("Cuando la maza toca el suelo: ahí va el evento OnHit.")]
        [SerializeField, Range(0.05f, 1f)] private float smashHitAt = 0.5f;

        /// <summary>Empieza una fase: Mazazo, aviso de la Arremetida, carrera, choque o aturdimiento.</summary>
        public event Action<BrutePhase> PhaseStarted;

        /// <summary>La maza golpea el suelo: evento OnHit del clip Smash.</summary>
        public event Action SmashLanded;

        /// <summary>Choca contra el muro: evento OnCrash del clip Crash.</summary>
        public event Action Crashed;

        /// <summary>Centro de la cabeza de la maza.</summary>
        public Transform MaceHead => maceHead;

        /// <summary>Lo que hace ahora. None mientras está en reposo, camina, recibe un golpe o muere.</summary>
        public BrutePhase Phase { get; private set; }

        /// <summary>Avance del estado actual: 0 al empezar y 1 al terminar el clip. En los bucles sigue subiendo.</summary>
        public float PhaseTime { get; private set; }

        /// <summary>
        /// Cuánto lleva del aviso: en el Mazazo, 0 al empezar y 1 cuando la maza toca el suelo; en el aviso de la
        /// Arremetida, 0 al agacharse y 1 al salir corriendo. En las demás fases vale 1.
        /// </summary>
        public float Windup01 { get; private set; }

        /// <summary>Momento del clip del Mazazo en que la maza toca el suelo, de 0 a 1.</summary>
        public float SmashHitAt => smashHitAt;

        private float lastTime = -1f;

        private void Reset()
        {
            animator = GetComponent<Animator>();
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
        }

        private void OnDisable()
        {
            // Si vuelve al pool a medio ataque, los efectos lo ven en reposo y se apagan.
            Phase = BrutePhase.None;
            PhaseTime = 0f;
            Windup01 = 0f;
            lastTime = -1f;
        }

        /// <summary>Animation Event del clip Smash, en el instante en que la maza toca el suelo.</summary>
        public void OnHit()
        {
            SmashLanded?.Invoke();
        }

        /// <summary>Animation Event del clip Crash, en el instante en que choca contra el muro.</summary>
        public void OnCrash()
        {
            Crashed?.Invoke();
        }

        private void LateUpdate()
        {
            float time = ReadPhase(out BrutePhase phase);

            // Fase nueva: antes no había ninguna, era otra, o el mismo estado volvió a empezar.
            bool started = phase != BrutePhase.None && (phase != Phase || time < lastTime - 0.2f);
            Phase = phase;
            PhaseTime = Mathf.Max(0f, time);
            lastTime = time;

            if (phase == BrutePhase.None) Windup01 = 0f;
            else if (phase == BrutePhase.Smash) Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, smashHitAt));
            else if (phase == BrutePhase.ChargeWindup) Windup01 = Mathf.Clamp01(time);
            else Windup01 = 1f;

            if (started) PhaseStarted?.Invoke(phase);
        }

        /// <summary>Fase del Animator y su avance (tiempo normalizado), o None y -1 si no está en ninguna.</summary>
        private float ReadPhase(out BrutePhase phase)
        {
            phase = BrutePhase.None;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return -1f;

            // Durante la mezcla de entrada, el estado nuevo todavía es el "siguiente".
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                BrutePhase nextPhase = PhaseOf(next);
                if (nextPhase != BrutePhase.None)
                {
                    phase = nextPhase;
                    return Mathf.Max(0f, next.normalizedTime);
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            phase = PhaseOf(current);
            return phase == BrutePhase.None ? -1f : Mathf.Max(0f, current.normalizedTime);
        }

        private static BrutePhase PhaseOf(AnimatorStateInfo state)
        {
            int hash = state.tagHash;
            if (hash == SmashHash) return BrutePhase.Smash;
            if (hash == ChargeWindupHash) return BrutePhase.ChargeWindup;
            if (hash == ChargeHash) return BrutePhase.Charge;
            if (hash == CrashHash) return BrutePhase.Crash;
            if (hash == StunnedHash) return BrutePhase.Stunned;
            return BrutePhase.None;
        }
    }
}
