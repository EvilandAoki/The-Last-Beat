using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Muestra los tres efectos de estado sin enemigos ni IA: al dar Play levanta tres postes (de izquierda a derecha:
    /// aturdido, ralentizado y silenciada) y les enciende y apaga el efecto por turnos, para ver también cómo se va.
    /// Lo pone en Test_47_Personajes el menú The Last Beat > Arte > Estados. No va en el juego.
    /// </summary>
    public class StatusVfxPreview : MonoBehaviour
    {
        private static readonly VfxKind[] Kinds = { VfxKind.StunStars, VfxKind.SlowFrost, VfxKind.Silenced };

        [SerializeField, Min(0.5f)] private float onSeconds = 5f;
        [SerializeField, Min(0.2f)] private float offSeconds = 1.5f;
        [Tooltip("Metros entre poste y poste.")]
        [SerializeField, Min(0.5f)] private float spacing = 1.8f;
        [Tooltip("Altura del poste: la de un enemigo.")]
        [SerializeField, Min(0.5f)] private float postHeight = 1.9f;
        [Tooltip("Lo que el anclaje queda por encima del poste.")]
        [SerializeField, Min(0f)] private float anchorAbove = 0.3f;
        [SerializeField, Min(0.1f)] private float scale = 1f;

        private readonly Transform[] anchors = new Transform[3];
        private readonly PooledEffect[] active = new PooledEffect[3];
        private float nextSwitch;
        private bool on;

        private void Start()
        {
            for (int i = 0; i < Kinds.Length; i++)
            {
                float x = (i - 1) * spacing;

                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                post.name = "Poste_" + Kinds[i];
                Collider body = post.GetComponent<Collider>();
                if (body != null) Destroy(body);
                post.transform.SetParent(transform, false);
                post.transform.localPosition = new Vector3(x, postHeight * 0.5f, 0f);
                post.transform.localScale = new Vector3(0.6f, postHeight * 0.5f, 0.6f);

                // El anclaje cuelga de este objeto y no del poste, que está escalado.
                Transform anchor = new GameObject(StatusEffectVfx.AnchorName).transform;
                anchor.SetParent(transform, false);
                anchor.localPosition = new Vector3(x, postHeight + anchorAbove, 0f);
                anchors[i] = anchor;
            }
        }

        private void Update()
        {
            if (Time.time < nextSwitch) return;

            on = !on;
            nextSwitch = Time.time + (on ? onSeconds : offSeconds);
            for (int i = 0; i < Kinds.Length; i++)
            {
                if (anchors[i] == null) continue;
                if (on) active[i] = Vfx.Follow(Kinds[i], anchors[i], Vector3.zero, scale);
                else Vfx.Stop(ref active[i]);
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < active.Length; i++) Vfx.Stop(ref active[i]);
            on = false;
            nextSwitch = 0f;
        }
    }
}
