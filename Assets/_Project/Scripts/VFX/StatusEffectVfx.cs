using TheLastBeat.Combat;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Pone el efecto visual de cada estado (aturdido, ralentizado, quemado, provocado) sobre quien lo tiene, con los
    /// prefabs de VfxLibrary: StunStars, SlowFrost, Burning y TauntMark. Para integrarlos solo hay que arrastrar el
    /// prefab a la entrada de la biblioteca: no hay que tocar código. Mientras una entrada no tenga prefab, el indicador
    /// provisional (StatusEffectDebugView) sigue mostrando un cartel dibujado por código en su lugar.
    /// El efecto se coloca en un hijo llamado Anclaje_Cabeza si existe; si no, sobre el objeto, a Fallback Height.
    /// </summary>
    [RequireComponent(typeof(StatusEffects))]
    public class StatusEffectVfx : MonoBehaviour
    {
        public const string AnchorName = "Anclaje_Cabeza";

        [Tooltip("Altura sobre el suelo si el modelo no trae un Anclaje_Cabeza.")]
        [SerializeField, Min(0f)] private float fallbackHeight = 2.4f;
        [Tooltip("Tamaño del efecto en el mundo.")]
        [SerializeField, Min(0.1f)] private float scale = 1f;

        private StatusEffects status;
        private readonly PooledEffect[] active = new PooledEffect[4];

        /// <summary>Qué efecto de la biblioteca corresponde a cada estado.</summary>
        public static VfxKind KindFor(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Stun: return VfxKind.StunStars;
                case StatusKind.Slow: return VfxKind.SlowFrost;
                case StatusKind.Burn: return VfxKind.Burning;
                default: return VfxKind.TauntMark;
            }
        }

        /// <summary>true si ese estado ya tiene su efecto definitivo en la biblioteca.</summary>
        public static bool HasEffect(StatusKind kind) => Vfx.Has(KindFor(kind));

        private void Awake() => status = GetComponent<StatusEffects>();

        private void OnEnable()
        {
            status.Started += OnStarted;
            status.Ended += OnEnded;
        }

        private void OnDisable()
        {
            status.Started -= OnStarted;
            status.Ended -= OnEnded;
            for (int i = 0; i < active.Length; i++) Vfx.Stop(ref active[i]);
        }

        private void OnStarted(StatusKind kind)
        {
            int i = (int)kind;
            if (active[i] != null) return;
            Transform anchor = FindAnchor(out Vector3 offset);
            active[i] = Vfx.Follow(KindFor(kind), anchor, offset, scale);
        }

        private void OnEnded(StatusKind kind)
        {
            int i = (int)kind;
            Vfx.Stop(ref active[i]);
        }

        private Transform FindAnchor(out Vector3 offset)
        {
            Transform anchor = FindDeep(transform, AnchorName);
            if (anchor != null)
            {
                offset = Vector3.zero;
                return anchor;
            }

            offset = new Vector3(0f, fallbackHeight / Mathf.Max(0.01f, transform.lossyScale.y), 0f);
            return transform;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
