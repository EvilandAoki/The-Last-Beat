using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>Lo que Varkas está haciendo, según el estado del Animator.</summary>
    public enum VarkasPhase
    {
        None,
        Sweep,          // Barrido (estado Attack)
        LungeWindup,    // Lanzada: el segundo de aviso
        Lunge,          // Lanzada: la embestida, mientras el código lo mueve por la línea
        LungePlant,     // Lanzada: la punta se clava en el suelo
        Stuck,          // Lanzada: clavado, tirando de la alabarda
        LungeRecover,   // Lanzada: la arranca y vuelve al reposo
        Silence,        // Orden de silencio
        Leap,           // Salto
        PhaseChange,    // cambio de fase
    }

    /// <summary>
    /// Sabe en qué momento de sus ataques va Varkas, para los efectos y para la IA. Lee el estado del Animator por
    /// las etiquetas de sus estados y recibe los eventos de animación, por eso va en el objeto del Animator:
    ///  - <see cref="Phase"/>, <see cref="PhaseTime"/> y <see cref="Windup01"/>: qué hace y cuánto le falta al aviso.
    ///  - <see cref="PhaseStarted"/>: empieza una fase de cualquiera de sus ataques.
    ///  - <see cref="SweepHit"/>: la hoja cruza el frente en el Barrido (evento OnSweepHit).
    ///  - <see cref="LungePlanted"/>: la punta se clava en el suelo (evento OnPlant).
    ///  - <see cref="SilenceStarted"/>: da la Orden de silencio y el anillo empieza a crecer (evento OnSilence).
    ///  - <see cref="LeapLanded"/>: cae del Salto (evento OnLand).
    ///  - <see cref="PhaseSlammed"/>: golpea el suelo con la contera en el cambio de fase (evento OnPhaseSlam).
    ///  - <see cref="Blade"/> y <see cref="BladeTip"/>: el centro del hacha y la punta de la alabarda.
    /// No lee ni escribe nada del combate.
    /// </summary>
    public class VarkasAttackVisual : MonoBehaviour
    {
        /// <summary>Etiquetas de los estados del Animator Controller.</summary>
        public const string SweepTag = "Sweep";
        public const string LungeWindupTag = "LungeWindup";
        public const string LungeTag = "Lunge";
        public const string LungePlantTag = "LungePlant";
        public const string StuckTag = "Stuck";
        public const string LungeRecoverTag = "LungeRecover";
        public const string SilenceTag = "Silence";
        public const string LeapTag = "Leap";
        public const string PhaseChangeTag = "PhaseChange";

        private static readonly int[] TagHashes =
        {
            0,
            Animator.StringToHash(SweepTag),
            Animator.StringToHash(LungeWindupTag),
            Animator.StringToHash(LungeTag),
            Animator.StringToHash(LungePlantTag),
            Animator.StringToHash(StuckTag),
            Animator.StringToHash(LungeRecoverTag),
            Animator.StringToHash(SilenceTag),
            Animator.StringToHash(LeapTag),
            Animator.StringToHash(PhaseChangeTag),
        };

        [SerializeField] private Animator animator;
        [Tooltip("Centro de la hoja del hacha.")]
        [SerializeField] private Transform blade;
        [Tooltip("Punta de la alabarda.")]
        [SerializeField] private Transform bladeTip;

        [Header("Momentos de los clips (0 = empieza, 1 = termina)")]
        [Tooltip("Barrido: cuando la hoja empieza a moverse, cuando cruza el frente (evento OnSweepHit) y cuando termina.")]
        [SerializeField, Range(0f, 1f)] private float sweepFrom = 24f / 66f;
        [SerializeField, Range(0.05f, 1f)] private float sweepHitAt = 27f / 66f;
        [SerializeField, Range(0f, 1f)] private float sweepTo = 31f / 66f;
        [Tooltip("Orden de silencio: cuando la da (evento OnSilence) y cuando baja la alabarda.")]
        [SerializeField, Range(0.05f, 1f)] private float silenceFrom = 16f / 84f;
        [SerializeField, Range(0f, 1f)] private float silenceTo = 61f / 84f;
        [Tooltip("Salto: cuando despega y cuando cae (evento OnLand).")]
        [SerializeField, Range(0f, 1f)] private float leapOffAt = 15f / 78f;
        [SerializeField, Range(0.05f, 1f)] private float leapLandAt = 36f / 78f;

        /// <summary>Empieza una fase de alguno de sus ataques.</summary>
        public event Action<VarkasPhase> PhaseStarted;

        /// <summary>Barrido: la hoja cruza el frente. Evento OnSweepHit del clip Sweep.</summary>
        public event Action SweepHit;

        /// <summary>Lanzada: la punta se clava en el suelo. Evento OnPlant del clip LungePlant.</summary>
        public event Action LungePlanted;

        /// <summary>Orden de silencio: la da y el anillo empieza a crecer. Evento OnSilence del clip Silence.</summary>
        public event Action SilenceStarted;

        /// <summary>Salto: cae al suelo. Evento OnLand del clip Leap.</summary>
        public event Action LeapLanded;

        /// <summary>Cambio de fase: golpea el suelo con la contera. Evento OnPhaseSlam del clip PhaseChange.</summary>
        public event Action PhaseSlammed;

        public Transform Blade => blade;
        public Transform BladeTip => bladeTip;

        /// <summary>Lo que hace ahora. None mientras está en reposo, camina, recibe un golpe o muere.</summary>
        public VarkasPhase Phase { get; private set; }

        /// <summary>Avance del estado actual: 0 al empezar y 1 al terminar el clip. En los bucles sigue subiendo.</summary>
        public float PhaseTime { get; private set; }

        /// <summary>
        /// Cuánto lleva del aviso, de 0 a 1: en el Barrido llega a 1 cuando la hoja cruza el frente; en el aviso de la
        /// Lanzada, cuando sale disparado; en el Salto, cuando cae; en la Orden de silencio, cuando la da. En las
        /// demás fases vale 1.
        /// </summary>
        public float Windup01 { get; private set; }

        public float SweepFrom => sweepFrom;
        public float SweepHitAt => sweepHitAt;
        public float SweepTo => sweepTo;
        public float SilenceFrom => silenceFrom;
        public float SilenceTo => silenceTo;
        public float LeapOffAt => leapOffAt;
        public float LeapLandAt => leapLandAt;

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
            Phase = VarkasPhase.None;
            PhaseTime = 0f;
            Windup01 = 0f;
            lastTime = -1f;
        }

        /// <summary>Animation Event del clip Sweep, cuando la hoja cruza el frente.</summary>
        public void OnSweepHit()
        {
            SweepHit?.Invoke();
        }

        /// <summary>Animation Event del clip LungePlant, cuando la punta entra en el suelo.</summary>
        public void OnPlant()
        {
            LungePlanted?.Invoke();
        }

        /// <summary>Animation Event del clip Silence, cuando termina de alzar la alabarda.</summary>
        public void OnSilence()
        {
            SilenceStarted?.Invoke();
        }

        /// <summary>Animation Event del clip Leap, cuando cae.</summary>
        public void OnLand()
        {
            LeapLanded?.Invoke();
        }

        /// <summary>Animation Event del clip PhaseChange, cuando la contera golpea el suelo.</summary>
        public void OnPhaseSlam()
        {
            PhaseSlammed?.Invoke();
        }

        private void LateUpdate()
        {
            float time = ReadPhase(out VarkasPhase phase);

            // Fase nueva: antes no había ninguna, era otra, o el mismo estado volvió a empezar. Los bucles (embestida
            // y clavado) suben sin parar, así que nunca "vuelven a empezar".
            bool started = phase != VarkasPhase.None && (phase != Phase || time < lastTime - 0.2f);
            Phase = phase;
            PhaseTime = Mathf.Max(0f, time);
            lastTime = time;

            if (phase == VarkasPhase.None) Windup01 = 0f;
            else if (phase == VarkasPhase.Sweep) Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, sweepHitAt));
            else if (phase == VarkasPhase.LungeWindup) Windup01 = Mathf.Clamp01(time);
            else if (phase == VarkasPhase.Leap) Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, leapLandAt));
            else if (phase == VarkasPhase.Silence) Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, silenceFrom));
            else Windup01 = 1f;

            if (started) PhaseStarted?.Invoke(phase);
        }

        /// <summary>Fase del Animator y su avance (tiempo normalizado), o None y -1 si no está en ninguna.</summary>
        private float ReadPhase(out VarkasPhase phase)
        {
            phase = VarkasPhase.None;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return -1f;

            // Durante la mezcla de entrada, el estado nuevo todavía es el "siguiente".
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                VarkasPhase nextPhase = PhaseOf(next);
                if (nextPhase != VarkasPhase.None)
                {
                    phase = nextPhase;
                    return Mathf.Max(0f, next.normalizedTime);
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            phase = PhaseOf(current);
            return phase == VarkasPhase.None ? -1f : Mathf.Max(0f, current.normalizedTime);
        }

        private static VarkasPhase PhaseOf(AnimatorStateInfo state)
        {
            int hash = state.tagHash;
            for (int i = 1; i < TagHashes.Length; i++)
                if (TagHashes[i] == hash) return (VarkasPhase)i;
            return VarkasPhase.None;
        }
    }
}
