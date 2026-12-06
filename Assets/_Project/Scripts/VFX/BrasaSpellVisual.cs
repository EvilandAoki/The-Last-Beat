using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>Lo que Brasa está haciendo, según el estado del Animator.</summary>
    public enum BrasaPhase
    {
        None,
        Spark,           // Chispa, el ataque básico (estado Spark)
        FireballCast,    // Bola de fuego: el casteo, con el báculo en alto
        FireballThrow,   // Bola de fuego: la lanza y se recupera
        CurtainCast,     // Cortina de fuego: el casteo, reuniendo el fuego delante del pecho
        CurtainRaise,    // Cortina de fuego: abre los brazos, la levanta y se recupera
    }

    /// <summary>
    /// Sabe en qué momento de sus hechizos va Brasa, para los efectos y para la IA. Lee el estado del Animator por las
    /// etiquetas de sus estados y recibe los eventos de animación, por eso va en el objeto del Animator:
    ///  - <see cref="Phase"/>, <see cref="PhaseTime"/> y <see cref="Windup01"/>: qué hace y cuánto le falta al hechizo para salir.
    ///  - <see cref="IsCasting"/>: está en el casteo de la Bola o de la Cortina, que es cuando un golpe lo cancela.
    ///  - <see cref="PhaseStarted"/>: empieza una fase de cualquiera de sus hechizos.
    ///  - <see cref="SparkFired"/>: sale la Chispa (evento OnSparkFire).
    ///  - <see cref="FireballThrown"/>: lanza la Bola de fuego (evento OnFireballThrow).
    ///  - <see cref="CurtainRaised"/>: levanta la Cortina de fuego (evento OnCurtainRaise).
    ///  - <see cref="CastInterrupted"/>: el casteo se cortó antes de que el hechizo saliera (un golpe, la muerte u otro hechizo).
    ///  - <see cref="Crystal"/> y <see cref="StaffTop"/>: el cristal del báculo y su extremo de arriba.
    /// No lee ni escribe nada del combate.
    /// </summary>
    public class BrasaSpellVisual : MonoBehaviour
    {
        /// <summary>Etiquetas de los estados del Animator Controller.</summary>
        public const string SparkTag = "Spark";
        public const string FireballCastTag = "FireballCast";
        public const string FireballThrowTag = "FireballThrow";
        public const string CurtainCastTag = "CurtainCast";
        public const string CurtainRaiseTag = "CurtainRaise";

        // En el mismo orden que BrasaPhase.
        private static readonly int[] TagHashes =
        {
            0,
            Animator.StringToHash(SparkTag),
            Animator.StringToHash(FireballCastTag),
            Animator.StringToHash(FireballThrowTag),
            Animator.StringToHash(CurtainCastTag),
            Animator.StringToHash(CurtainRaiseTag),
        };

        [SerializeField] private Animator animator;
        [Tooltip("Centro del cristal del báculo: de ahí salen la Chispa y la Bola de fuego.")]
        [SerializeField] private Transform crystal;
        [Tooltip("Extremo de arriba del báculo.")]
        [SerializeField] private Transform staffTop;

        [Header("Momentos de los clips (0 = empieza, 1 = termina)")]
        [Tooltip("Chispa: cuando sale (evento OnSparkFire).")]
        [SerializeField, Range(0.05f, 1f)] private float sparkFireAt = 13f / 33f;
        [Tooltip("Bola de fuego: qué parte del tiempo de casteo ocupa el estado FireballCast. El resto, hasta que la lanza, ya es del estado FireballThrow.")]
        [SerializeField, Range(0.05f, 1f)] private float fireballCastShare = 0.911f;
        [Tooltip("Bola de fuego: cuando la lanza dentro de FireballThrow (evento OnFireballThrow).")]
        [SerializeField, Range(0.01f, 1f)] private float fireballThrowAt = 4f / 49f;
        [Tooltip("Cortina de fuego: qué parte del tiempo de casteo ocupa el estado CurtainCast.")]
        [SerializeField, Range(0.05f, 1f)] private float curtainCastShare = 0.867f;
        [Tooltip("Cortina de fuego: cuando la levanta dentro de CurtainRaise (evento OnCurtainRaise).")]
        [SerializeField, Range(0.01f, 1f)] private float curtainRaiseAt = 4f / 49f;

        /// <summary>Empieza una fase de alguno de sus hechizos.</summary>
        public event Action<BrasaPhase> PhaseStarted;

        /// <summary>Chispa: sale del cristal. Evento OnSparkFire del clip Spark.</summary>
        public event Action SparkFired;

        /// <summary>Bola de fuego: la lanza. Evento OnFireballThrow del clip FireballThrow.</summary>
        public event Action FireballThrown;

        /// <summary>Cortina de fuego: abre los brazos y la levanta. Evento OnCurtainRaise del clip CurtainRaise.</summary>
        public event Action CurtainRaised;

        /// <summary>
        /// El casteo de la Bola o de la Cortina terminó sin que el hechizo saliera: la golpearon, murió o empezó otro
        /// hechizo. Llega con la fase que se cortó (FireballCast o CurtainCast).
        /// </summary>
        public event Action<BrasaPhase> CastInterrupted;

        public Transform Crystal => crystal;
        public Transform StaffTop => staffTop;

        /// <summary>Lo que hace ahora. None mientras está en reposo, se mueve, recibe un golpe o muere.</summary>
        public BrasaPhase Phase { get; private set; }

        /// <summary>Avance del estado actual: 0 al empezar y 1 al terminar su clip.</summary>
        public float PhaseTime { get; private set; }

        /// <summary>
        /// Cuánto lleva del hechizo hasta que sale, de 0 a 1: en la Chispa llega a 1 cuando sale del cristal; en la Bola
        /// de fuego, cuando la lanza; en la Cortina de fuego, cuando la levanta. Después se queda en 1 hasta que vuelve
        /// al reposo. Sube parejo entre el estado de casteo y el de lanzamiento.
        /// </summary>
        public float Windup01 { get; private set; }

        /// <summary>Está en el casteo de la Bola de fuego o de la Cortina de fuego, antes de que el hechizo salga.</summary>
        public bool IsCasting => IsCast(Phase);

        public float SparkFireAt => sparkFireAt;
        public float FireballThrowAt => fireballThrowAt;
        public float CurtainRaiseAt => curtainRaiseAt;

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
            // Si la desactivan a medio hechizo (cambio de escena, pool), los efectos la ven en reposo y se apagan.
            Phase = BrasaPhase.None;
            PhaseTime = 0f;
            Windup01 = 0f;
            lastTime = -1f;
        }

        /// <summary>Animation Event del clip Spark, cuando la Chispa sale del cristal.</summary>
        public void OnSparkFire()
        {
            SparkFired?.Invoke();
        }

        /// <summary>Animation Event del clip FireballThrow, cuando lanza la Bola de fuego.</summary>
        public void OnFireballThrow()
        {
            FireballThrown?.Invoke();
        }

        /// <summary>Animation Event del clip CurtainRaise, cuando abre los brazos y la Cortina sube.</summary>
        public void OnCurtainRaise()
        {
            CurtainRaised?.Invoke();
        }

        private void LateUpdate()
        {
            BrasaPhase previous = Phase;
            float time = ReadPhase(out BrasaPhase phase);

            // Fase nueva: antes no había ninguna, era otra, o el mismo estado volvió a empezar (dos Chispas seguidas).
            bool started = phase != BrasaPhase.None && (phase != previous || time < lastTime - 0.2f);
            Phase = phase;
            PhaseTime = Mathf.Max(0f, time);
            lastTime = time;

            switch (phase)
            {
                case BrasaPhase.Spark:
                    Windup01 = Mathf.Clamp01(time / Mathf.Max(0.01f, sparkFireAt));
                    break;
                case BrasaPhase.FireballCast:
                    Windup01 = Mathf.Clamp01(time) * fireballCastShare;
                    break;
                case BrasaPhase.FireballThrow:
                    Windup01 = Mathf.Lerp(fireballCastShare, 1f, Mathf.Clamp01(time / Mathf.Max(0.01f, fireballThrowAt)));
                    break;
                case BrasaPhase.CurtainCast:
                    Windup01 = Mathf.Clamp01(time) * curtainCastShare;
                    break;
                case BrasaPhase.CurtainRaise:
                    Windup01 = Mathf.Lerp(curtainCastShare, 1f, Mathf.Clamp01(time / Mathf.Max(0.01f, curtainRaiseAt)));
                    break;
                default:
                    Windup01 = 0f;
                    break;
            }

            // Estaba casteando y lo que sigue no es el lanzamiento de ese mismo hechizo: el casteo se cortó.
            if (IsCast(previous) && phase != previous && phase != ReleaseOf(previous)) CastInterrupted?.Invoke(previous);
            if (started) PhaseStarted?.Invoke(phase);
        }

        private static bool IsCast(BrasaPhase phase)
        {
            return phase == BrasaPhase.FireballCast || phase == BrasaPhase.CurtainCast;
        }

        /// <summary>La fase en la que el hechizo sale, para cada casteo.</summary>
        private static BrasaPhase ReleaseOf(BrasaPhase cast)
        {
            if (cast == BrasaPhase.FireballCast) return BrasaPhase.FireballThrow;
            if (cast == BrasaPhase.CurtainCast) return BrasaPhase.CurtainRaise;
            return BrasaPhase.None;
        }

        /// <summary>Fase del Animator y su avance (tiempo normalizado), o None y -1 si no está en ninguna.</summary>
        private float ReadPhase(out BrasaPhase phase)
        {
            phase = BrasaPhase.None;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return -1f;

            // Durante la mezcla de entrada, el estado nuevo todavía es el "siguiente".
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                BrasaPhase nextPhase = PhaseOf(next);
                if (nextPhase != BrasaPhase.None)
                {
                    phase = nextPhase;
                    return Mathf.Max(0f, next.normalizedTime);
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            phase = PhaseOf(current);
            return phase == BrasaPhase.None ? -1f : Mathf.Max(0f, current.normalizedTime);
        }

        private static BrasaPhase PhaseOf(AnimatorStateInfo state)
        {
            int hash = state.tagHash;
            for (int i = 1; i < TagHashes.Length; i++)
                if (TagHashes[i] == hash) return (BrasaPhase)i;
            return BrasaPhase.None;
        }
    }
}
