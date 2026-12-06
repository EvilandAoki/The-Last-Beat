using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Va en el prefab de modelo del aldeano (Prefabs/Modelos/Aldeano.prefab). El nivel instancia ese mismo prefab para
    /// todos los aldeanos, así que cada copia decide aquí en qué se diferencia de las demás:
    ///  · el color: tres materiales sobre la misma malla (roja, verde y amarilla);
    ///  · cuál de las tres celebraciones hace cuando llega el trigger Celebrate;
    ///  · en qué punto del ciclo arrancan sus animaciones, para que no se muevan todos a la vez.
    /// Sin tocar nada lo decide con su puesto entre sus hermanos (Aldeano_1, Aldeano_2...): así cada aldeano sale igual
    /// en todas las partidas. Las celebraciones se desfasan por tiempos enteros de la canción, de modo que los que dan
    /// palmas las dan a la vez. Solo escribe parámetros que el controller tenga.
    /// </summary>
    [DisallowMultipleComponent]
    public class VillagerLook : MonoBehaviour
    {
        /// <summary>Float del Animator: 0, 1 o 2, la celebración que hace con el trigger Celebrate.</summary>
        public const string CelebrationParameter = "Celebration";

        /// <summary>Float del Animator, de 0 a 1: desde qué punto del ciclo empiezan el reposo, el andar y el miedo.</summary>
        public const string CycleOffsetParameter = "CycleOffset";

        /// <summary>Float del Animator, de 0 a 1: desde qué punto empieza su celebración (siempre en un tiempo entero).</summary>
        public const string BeatOffsetParameter = "BeatOffset";

        public const string CelebrateParameter = "Celebrate";

        /// <summary>Cuántas celebraciones distintas tiene el controller.</summary>
        public const int Celebrations = 3;

        [SerializeField] private Animator animator;
        [Tooltip("El renderer del cuerpo, al que se le cambia el material.")]
        [SerializeField] private Renderer body;
        [Tooltip("Un material por variante de color, sobre la misma malla.")]
        [SerializeField] private Material[] variants = new Material[0];
        [Tooltip("Variante de color. -1: la elige sola, según su puesto entre los aldeanos.")]
        [SerializeField] private int variant = -1;
        [Tooltip("Celebración: 0 vítores, 1 palmas, 2 mano al aire. -1: la elige sola, según su puesto.")]
        [SerializeField] private int celebration = -1;
        [Tooltip("Tiempos que dura cada celebración (a 120 BPM), para desfasarlas por tiempos enteros.")]
        [SerializeField] private int[] celebrationBeats = { 6, 4, 4 };
        [Tooltip("Celebra nada más aparecer. Para escenas de prueba.")]
        [SerializeField] private bool celebrateOnStart;

        private static readonly int CelebrationHash = Animator.StringToHash(CelebrationParameter);
        private static readonly int CycleOffsetHash = Animator.StringToHash(CycleOffsetParameter);
        private static readonly int BeatOffsetHash = Animator.StringToHash(BeatOffsetParameter);
        private static readonly int CelebrateHash = Animator.StringToHash(CelebrateParameter);

        private float cycleOffset;
        private float beatOffset;
        private bool chosen;

        /// <summary>Variante de color que lleva (índice de Variants).</summary>
        public int Variant { get; private set; }

        /// <summary>Celebración que hace: 0, 1 o 2.</summary>
        public int Celebration { get; private set; }

        public int VariantCount => variants != null ? variants.Length : 0;

        private void Awake()
        {
            Choose();
        }

        private void OnEnable()
        {
            // Al desactivarse, el Animator olvida sus parámetros: se vuelven a escribir cada vez que se enciende.
            if (!chosen) Choose();
            WriteParameters();
        }

        private void Start()
        {
            WriteParameters();
            // El estado inicial ya arrancó, antes de que existiera el desfase: se le pone ahora.
            if (Has(CycleOffsetHash)) animator.Play(0, 0, cycleOffset);
            if (celebrateOnStart && Has(CelebrateHash)) animator.SetTrigger(CelebrateHash);
        }

        /// <summary>
        /// Fija la variante de color y la celebración desde código (por ejemplo, para repartirlas de otra forma).
        /// Un valor negativo deja que ese dato lo elija su puesto, como al principio.
        /// </summary>
        public void Set(int newVariant, int newCelebration)
        {
            variant = newVariant;
            celebration = newCelebration;
            Choose();
            WriteParameters();
        }

        private void Choose()
        {
            chosen = true;
            int seat = Seat();
            int count = VariantCount;
            Variant = count == 0 ? 0 : (variant >= 0 ? variant : seat) % count;
            // Con el puesto solo, la celebración iría siempre con el mismo color: se corre una cada tres aldeanos.
            Celebration = (celebration >= 0 ? celebration : seat + seat / Celebrations) % Celebrations;

            if (body != null && count > 0 && variants[Variant] != null) body.sharedMaterial = variants[Variant];

            // 0,382 es la razón áurea: reparte los arranques sin que dos aldeanos seguidos coincidan.
            cycleOffset = Mathf.Repeat(seat * 0.382f, 1f);
            int beats = celebrationBeats != null && Celebration < celebrationBeats.Length ? celebrationBeats[Celebration] : 0;
            beatOffset = beats > 0 ? (float)(seat % beats) / beats : 0f;
        }

        /// <summary>Puesto del aldeano entre sus hermanos. El modelo es el hijo "Modelo" del aldeano, así que cuenta el padre.</summary>
        private int Seat()
        {
            Transform owner = transform.parent != null ? transform.parent : transform;
            return Mathf.Max(0, owner.GetSiblingIndex());
        }

        private void WriteParameters()
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized) return;
            if (Has(CelebrationHash)) animator.SetFloat(CelebrationHash, Celebration);
            if (Has(CycleOffsetHash)) animator.SetFloat(CycleOffsetHash, cycleOffset);
            if (Has(BeatOffsetHash)) animator.SetFloat(BeatOffsetHash, beatOffset);
        }

        private bool Has(int hash)
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null) return false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.nameHash == hash) return true;
            return false;
        }

#if UNITY_EDITOR
        // En el editor, al fijar una variante a mano se ve al momento sin dar Play.
        private void OnValidate()
        {
            if (Application.isPlaying || body == null || variants == null || variant < 0 || variants.Length == 0) return;
            Material chosenMaterial = variants[variant % variants.Length];
            if (chosenMaterial != null && body.sharedMaterial != chosenMaterial) body.sharedMaterial = chosenMaterial;
        }
#endif
    }
}
