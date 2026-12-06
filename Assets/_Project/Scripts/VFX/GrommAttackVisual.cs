using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>En qué ataque va Gromm, leído de las etiquetas de los estados de su Animator.</summary>
    public enum GrommPhase
    {
        None,
        BeatStrikeRight,   // Golpe de compás con el puño derecho (estado BeatStrikeR)
        BeatStrikeLeft,    // Golpe de compás con el puño izquierdo (estado BeatStrikeL)
        Quake,             // Temblor: sube los dos puños y los clava
        RockWall,          // Muro de roca: paso al frente y empuje con las palmas
    }

    /// <summary>
    /// Va en el objeto del Animator de Gromm (lo pone GrommModelSetup). No decide nada del juego: dice en qué ataque
    /// va, cuánto falta para su momento clave y avisa cuando llega, para que los efectos y la IA no dependan de los
    /// nombres de los estados. Recibe los eventos de animación OnBeatStrike, OnQuake y OnWallRaise.
    ///
    /// El Golpe de compás alterna los puños solo: cada vez que empieza uno, deja el parámetro LeftFist listo para que
    /// el siguiente trigger BeatStrike salga con el otro. Con Alternate Fists apagado, lo decide quien ponga LeftFist.
    /// </summary>
    public class GrommAttackVisual : MonoBehaviour
    {
        public const string BeatStrikeRightTag = "BeatStrikeRight";
        public const string BeatStrikeLeftTag = "BeatStrikeLeft";
        public const string QuakeTag = "Quake";
        public const string RockWallTag = "RockWall";

        /// <summary>Bool del Animator: con true, el próximo BeatStrike sale con el puño izquierdo.</summary>
        public const string LeftFistParameter = "LeftFist";

        // En el mismo orden que GrommPhase.
        private static readonly int[] TagHashes =
        {
            0,
            Animator.StringToHash(BeatStrikeRightTag),
            Animator.StringToHash(BeatStrikeLeftTag),
            Animator.StringToHash(QuakeTag),
            Animator.StringToHash(RockWallTag),
        };

        private static readonly int LeftFistId = Animator.StringToHash(LeftFistParameter);

        [SerializeField] private Animator animator;
        [Tooltip("Nudillos de la mano izquierda.")]
        [SerializeField] private Transform leftFist;
        [Tooltip("Nudillos de la mano derecha.")]
        [SerializeField] private Transform rightFist;

        [Header("Momentos de los clips (0 = empieza, 1 = termina)")]
        [Tooltip("Golpe de compás: cuando el puño toca el suelo (evento OnBeatStrike).")]
        [SerializeField, Range(0.05f, 1f)] private float beatHitAt = 13f / 30f;
        [Tooltip("Temblor: cuando los dos puños tocan el suelo (evento OnQuake).")]
        [SerializeField, Range(0.05f, 1f)] private float quakeHitAt = 36f / 84f;
        [Tooltip("Muro de roca: cuando termina el empuje y sale el muro (evento OnWallRaise).")]
        [SerializeField, Range(0.05f, 1f)] private float wallRaiseAt = 15f / 66f;

        [Tooltip("Alterna los puños del Golpe de compás sin que nadie se lo pida.")]
        [SerializeField] private bool alternateFists = true;

        /// <summary>Empieza un ataque (también cuando el mismo se repite).</summary>
        public event Action<GrommPhase> PhaseStarted;

        /// <summary>El puño del Golpe de compás toca el suelo. El dato es true si fue el izquierdo.</summary>
        public event Action<bool> BeatStruck;

        /// <summary>Los dos puños del Temblor tocan el suelo.</summary>
        public event Action QuakeLanded;

        /// <summary>Termina el empuje del Muro de roca: el muro sale ahora.</summary>
        public event Action WallRaised;

        /// <summary>El ataque se cortó antes de su momento clave (un golpe, la muerte u otro trigger).</summary>
        public event Action<GrommPhase> Interrupted;

        public Transform LeftFist => leftFist;
        public Transform RightFist => rightFist;

        public GrommPhase Phase { get; private set; }

        /// <summary>Avance del estado actual, de 0 a 1.</summary>
        public float PhaseTime { get; private set; }

        /// <summary>0 al empezar el ataque y 1 en su momento clave (el puño en el suelo o el empuje del muro).</summary>
        public float Windup01 { get; private set; }

        public bool IsAttacking => Phase != GrommPhase.None;

        /// <summary>El puño que golpea en el Golpe de compás en curso; el derecho si no hay ninguno.</summary>
        public Transform StrikingFist => Phase == GrommPhase.BeatStrikeLeft ? leftFist : rightFist;

        public float BeatHitAt => beatHitAt;
        public float QuakeHitAt => quakeHitAt;
        public float WallRaiseAt => wallRaiseAt;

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
            // Si lo desactivan a medio ataque (cambio de escena, pool), los efectos lo ven en reposo y se apagan.
            Phase = GrommPhase.None;
            PhaseTime = 0f;
            Windup01 = 0f;
            lastTime = -1f;
        }

        // ---------------------------------------------------------------- Eventos de animación

        public void OnBeatStrike()
        {
            ReadPhase(out GrommPhase now);
            BeatStruck?.Invoke(now == GrommPhase.BeatStrikeLeft);
        }

        public void OnQuake()
        {
            QuakeLanded?.Invoke();
        }

        public void OnWallRaise()
        {
            WallRaised?.Invoke();
        }

        // ---------------------------------------------------------------- Fase

        private void LateUpdate()
        {
            GrommPhase previous = Phase;
            float previousWindup = Windup01;
            float time = ReadPhase(out GrommPhase phase);

            // Fase nueva: antes no había ninguna, era otra, o el mismo estado volvió a empezar.
            bool started = phase != GrommPhase.None && (phase != previous || time < lastTime - 0.2f);
            Phase = phase;
            PhaseTime = Mathf.Max(0f, time);
            lastTime = time;

            switch (phase)
            {
                case GrommPhase.BeatStrikeRight:
                case GrommPhase.BeatStrikeLeft:
                    Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, beatHitAt));
                    break;
                case GrommPhase.Quake:
                    Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, quakeHitAt));
                    break;
                case GrommPhase.RockWall:
                    Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, wallRaiseAt));
                    break;
                default:
                    Windup01 = 0f;
                    break;
            }

            if (previous != GrommPhase.None && phase != previous && previousWindup < 1f) Interrupted?.Invoke(previous);

            if (!started) return;

            // El siguiente Golpe de compás sale con el otro puño.
            bool strike = phase == GrommPhase.BeatStrikeRight || phase == GrommPhase.BeatStrikeLeft;
            if (strike && alternateFists && animator != null) animator.SetBool(LeftFistId, phase == GrommPhase.BeatStrikeRight);
            PhaseStarted?.Invoke(phase);
        }

        private float ReadPhase(out GrommPhase phase)
        {
            phase = GrommPhase.None;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return -1f;

            // Durante la mezcla de entrada, el estado nuevo todavía es el "siguiente".
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                GrommPhase nextPhase = PhaseOf(next);
                if (nextPhase != GrommPhase.None)
                {
                    phase = nextPhase;
                    return Mathf.Max(0f, next.normalizedTime);
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            phase = PhaseOf(current);
            return phase == GrommPhase.None ? -1f : Mathf.Max(0f, current.normalizedTime);
        }

        private static GrommPhase PhaseOf(AnimatorStateInfo state)
        {
            int hash = state.tagHash;
            for (int i = 1; i < TagHashes.Length; i++)
                if (TagHashes[i] == hash) return (GrommPhase)i;
            return GrommPhase.None;
        }
    }
}
