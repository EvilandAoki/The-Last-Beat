using TheLastBeat.Companions;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>
    /// Pone el efecto de "silenciada" (VfxKind.Silenced) sobre Lira mientras dura un silencio largo, como la Orden de
    /// silencio de Varkas (SongBuff.IsSilenced). Va junto al SongBuff o en un hijo suyo. No toca la canción: solo mira.
    /// El efecto se coloca en un hijo llamado Anclaje_Cabeza si existe; si no, sobre el objeto, a Fallback Height.
    /// Mientras la biblioteca no tenga el prefab de Silenced no dibuja nada.
    /// </summary>
    [DisallowMultipleComponent]
    public class SongSilenceVfx : MonoBehaviour
    {
        [SerializeField] private SongBuff song;
        [Tooltip("Altura sobre el suelo si el modelo no trae un Anclaje_Cabeza.")]
        [SerializeField, Min(0f)] private float fallbackHeight = 2.2f;
        [Tooltip("Tamaño del efecto en el mundo.")]
        [SerializeField, Min(0.1f)] private float scale = 1f;

        private PooledEffect active;
        private bool wasSilenced;

        private void Awake()
        {
            if (song == null) song = GetComponent<SongBuff>();
            if (song == null) song = GetComponentInParent<SongBuff>();
        }

        private void OnDisable()
        {
            wasSilenced = false;
            Vfx.Stop(ref active);
        }

        private void Update()
        {
            bool silenced = song != null && song.isActiveAndEnabled && song.IsSilenced;
            if (silenced == wasSilenced) return;
            wasSilenced = silenced;

            if (!silenced)
            {
                Vfx.Stop(ref active);
                return;
            }

            Transform anchor = FindAnchor(out Vector3 offset);
            active = Vfx.Follow(VfxKind.Silenced, anchor, offset, scale);
        }

        private Transform FindAnchor(out Vector3 offset)
        {
            Transform root = song != null ? song.transform : transform;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name != StatusEffectVfx.AnchorName) continue;
                offset = Vector3.zero;
                return child;
            }

            offset = new Vector3(0f, fallbackHeight / Mathf.Max(0.01f, root.lossyScale.y), 0f);
            return root;
        }
    }
}
