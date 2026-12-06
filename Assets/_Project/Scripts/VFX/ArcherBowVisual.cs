using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>Disparo que el arquero tiene en marcha, según el estado del Animator.</summary>
    public enum ArcherShot
    {
        None,
        Aimed,   // Flecha apuntada (estado Attack)
        Sky,     // Lluvia de flechas (estado SkyShot)
    }

    /// <summary>
    /// Cuerda y flecha del arquero. El modelo del arco no trae cuerda: es un LineRenderer de tres puntos que va de
    /// punta a punta y, mientras el Animator está en un estado de disparo (los que llevan la etiqueta Shot), el punto
    /// del centro sigue a la mano derecha desde que monta la flecha hasta que la suelta. La flecha de la mano se ve
    /// desde que la saca del carcaj hasta ese mismo instante.
    ///
    /// También es quien sabe en qué momento del disparo va el arquero, para los efectos y para la IA:
    ///  - <see cref="Shot"/> y <see cref="Windup01"/>: qué disparo prepara y cuánto le falta para soltar.
    ///  - <see cref="ShotStarted"/>: empieza a preparar un disparo.
    ///  - <see cref="Released"/>: sale la flecha. Es el evento OnHit de los clips Shoot y SkyShot, por eso este
    ///    componente va en el objeto del Animator. <see cref="ArrowSpawn"/> es el punto de salida.
    /// No lee ni escribe nada del combate.
    /// </summary>
    public class ArcherBowVisual : MonoBehaviour
    {
        /// <summary>Etiqueta de los estados de disparo en el Animator Controller.</summary>
        public const string ShotTag = "Shot";

        [SerializeField] private Animator animator;
        [Tooltip("Cuerda: LineRenderer de 3 puntos en espacio local (punta, centro, punta).")]
        [SerializeField] private LineRenderer bowString;
        [Tooltip("Por donde sale la flecha. Su forward apunta hacia el blanco.")]
        [SerializeField] private Transform arrowSpawn;
        [Tooltip("Punto de la mano derecha que agarra la cuerda.")]
        [SerializeField] private Transform stringHand;
        [Tooltip("Flecha que se ve en la mano mientras prepara el disparo.")]
        [SerializeField] private Transform handArrow;

        [Header("Estados del Animator")]
        [Tooltip("Estado de la Lluvia de flechas. Cualquier otro estado con la etiqueta Shot es la Flecha apuntada.")]
        [SerializeField] private string skyShotState = "SkyShot";

        [Header("Momentos del clip de disparo (0 = empieza, 1 = termina)")]
        [SerializeField, Range(0f, 1f)] private float arrowTakenAt = 0.18f;
        [SerializeField, Range(0f, 1f)] private float nockedAt = 0.31f;
        [SerializeField, Range(0f, 1f)] private float releasedAt = 0.615f;

        /// <summary>Empieza a preparar un disparo.</summary>
        public event Action<ArcherShot> ShotStarted;

        /// <summary>Sale la flecha: evento OnHit de los clips Shoot y SkyShot. <see cref="Shot"/> dice cuál de los dos.</summary>
        public event Action Released;

        /// <summary>Punto de salida de la flecha; su forward apunta hacia donde mira el arco.</summary>
        public Transform ArrowSpawn => arrowSpawn;

        /// <summary>El disparo en marcha, desde que saca la flecha hasta que el Animator sale del estado.</summary>
        public ArcherShot Shot { get; private set; }

        /// <summary>Cuánto lleva de la preparación: 0 al empezar el disparo y 1 al soltar la flecha.</summary>
        public float Windup01 { get; private set; }

        /// <summary>true mientras la flecha está montada y la cuerda tensa.</summary>
        public bool IsDrawn { get; private set; }

        private Renderer[] arrowRenderers = Array.Empty<Renderer>();
        private Vector3 restMiddle;
        private bool hasString;
        private bool arrowShown;
        private int skyHash;
        private float lastTime = -1f;

        private void Reset()
        {
            animator = GetComponent<Animator>();
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            skyHash = Animator.StringToHash(skyShotState);

            if (bowString != null && bowString.positionCount >= 3)
            {
                restMiddle = (bowString.GetPosition(0) + bowString.GetPosition(2)) * 0.5f;
                hasString = true;
            }

            // La flecha se enciende y se apaga por su renderer, no con SetActive: así no se toca la jerarquía
            // mientras el pool activa o desactiva al arquero.
            if (handArrow != null) arrowRenderers = handArrow.GetComponentsInChildren<Renderer>(true);
            arrowShown = true;
            ShowArrow(false);
        }

        private void OnDisable()
        {
            // Si vuelve al pool a medio disparo, la próxima vez sale con la cuerda recta y sin flecha.
            Shot = ArcherShot.None;
            Windup01 = 0f;
            IsDrawn = false;
            lastTime = -1f;
            ShowArrow(false);
            if (hasString && bowString != null) bowString.SetPosition(1, restMiddle);
        }

        /// <summary>Animation Event de Shoot y SkyShot, en el instante en que suelta la flecha.</summary>
        public void OnHit()
        {
            Released?.Invoke();
        }

        private void LateUpdate()
        {
            float time = ShotTime(out ArcherShot shot);

            // Disparo nuevo: antes no había ninguno, era el otro, o el mismo estado volvió a empezar.
            bool started = shot != ArcherShot.None && (shot != Shot || time < lastTime - 0.2f);
            Shot = shot;
            lastTime = time;
            Windup01 = shot == ArcherShot.None ? 0f : Mathf.Clamp01(time / Mathf.Max(0.01f, releasedAt));
            if (started) ShotStarted?.Invoke(shot);

            bool holdsArrow = time >= arrowTakenAt && time < releasedAt;
            IsDrawn = time >= nockedAt && time < releasedAt;

            if (holdsArrow != arrowShown) ShowArrow(holdsArrow);
            if (holdsArrow && handArrow != null && stringHand != null && arrowSpawn != null)
            {
                // La flecha va de la mano hacia el arco: antes de montarla ya apunta a su sitio.
                Vector3 toBow = arrowSpawn.position - stringHand.position;
                if (toBow.sqrMagnitude > 0.0001f)
                    handArrow.SetPositionAndRotation(stringHand.position, Quaternion.LookRotation(toBow, arrowSpawn.up));
            }

            if (!hasString || bowString == null) return;
            Vector3 middle = IsDrawn && stringHand != null
                ? bowString.transform.InverseTransformPoint(stringHand.position)
                : restMiddle;
            bowString.SetPosition(1, middle);
        }

        /// <summary>Avance del clip de disparo, de 0 a 1, o -1 si el Animator no está en un estado de disparo.</summary>
        private float ShotTime(out ArcherShot shot)
        {
            shot = ArcherShot.None;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return -1f;

            // Durante la mezcla de entrada, el estado de disparo todavía es el "siguiente".
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                if (next.IsTag(ShotTag))
                {
                    shot = Kind(next);
                    return Mathf.Clamp01(next.normalizedTime);
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (!current.IsTag(ShotTag)) return -1f;
            shot = Kind(current);
            return Mathf.Clamp01(current.normalizedTime);
        }

        private ArcherShot Kind(AnimatorStateInfo state)
        {
            return state.shortNameHash == skyHash ? ArcherShot.Sky : ArcherShot.Aimed;
        }

        private void ShowArrow(bool show)
        {
            if (arrowShown == show) return;
            arrowShown = show;
            for (int i = 0; i < arrowRenderers.Length; i++)
                if (arrowRenderers[i] != null) arrowRenderers[i].enabled = show;
        }
    }
}
