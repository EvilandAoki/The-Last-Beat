using TheLastBeat.VFX;
using UnityEngine;

namespace TheLastBeat.Feedback
{
    /// <summary>
    /// Marca de provocación de Gromm: un signo ocre que salta sobre la cabeza del enemigo provocado, se queda lo que
    /// dura la provocación y se apaga. La IA llama a Mark(enemigo) por cada enemigo que el Golpe de compás alcance;
    /// la marca lo sigue y se quita sola (o con Clear si el enemigo muere antes).
    ///
    /// Con Play With Animation, y solo para verla sin IA, cada Golpe de compás la dibuja sobre tres puntos alrededor
    /// del golpe, como si hubiera enemigos. En el juego se apaga.
    /// </summary>
    public class GrommTauntMarkVfx : MonoBehaviour
    {
        private struct Slot
        {
            public Transform Target;
            public Vector3 Point;
            public float Start;
            public float Seconds;
            public float Height;
            public bool Follows;
            public bool Active;
        }

        [SerializeField] private GrommAttackVisual gromm;
        [Tooltip("Quads de las marcas: tantos como enemigos puedan estar provocados a la vez.")]
        [SerializeField] private Renderer[] marks;

        [Header("Marca (tabla de #42: provoca 3 s)")]
        [SerializeField, Min(0.1f)] private float seconds = 3f;
        [Tooltip("Altura sobre los pies del enemigo.")]
        [SerializeField] private float height = 2.3f;
        [SerializeField, Min(0.1f)] private float size = 0.85f;
        [SerializeField] private Color color = new Color(1f, 0.74f, 0.26f, 1f);

        [Header("Vista previa sin IA")]
        [Tooltip("Dibuja la marca sobre tres puntos alrededor de cada Golpe de compás. Apágalo en el juego.")]
        [SerializeField] private bool playWithAnimation = true;
        [SerializeField, Min(0.5f)] private float previewRadius = 1.9f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Slot[] slots;
        private bool previewAsked;
        private bool previewLeft;

        private void Awake()
        {
            Prepare();
        }

        private void OnEnable()
        {
            if (gromm != null) gromm.BeatStruck += OnBeatStruck;
        }

        private void OnDisable()
        {
            if (gromm != null) gromm.BeatStruck -= OnBeatStruck;
            previewAsked = false;
            ClearAll();
        }

        /// <summary>Marca a un enemigo. duration y aboveFeet en negativo usan los valores del componente.</summary>
        public void Mark(Transform enemy, float duration = -1f, float aboveFeet = -1f)
        {
            if (enemy == null) return;
            Prepare();

            // Si ya estaba marcado, la marca vuelve a empezar.
            int index = -1;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Active && slots[i].Target == enemy) index = i;
            if (index < 0) index = FreeSlot();
            if (index < 0) return;

            slots[index] = NewSlot(enemy, enemy.position, duration, aboveFeet);
        }

        /// <summary>Marca un punto del suelo (sin enemigo que seguir).</summary>
        public void MarkPoint(Vector3 groundPoint, float duration = -1f, float aboveFeet = -1f)
        {
            Prepare();
            int index = FreeSlot();
            if (index >= 0) slots[index] = NewSlot(null, groundPoint, duration, aboveFeet);
        }

        /// <summary>Quita la marca de un enemigo (murió o dejó de estar provocado).</summary>
        public void Clear(Transform enemy)
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Active && slots[i].Target == enemy) Release(i);
        }

        public void ClearAll()
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Length; i++) Release(i);
        }

        private void OnBeatStruck(bool withLeft)
        {
            previewAsked = true;
            previewLeft = withLeft;
        }

        private void LateUpdate()
        {
            if (previewAsked)
            {
                previewAsked = false;
                if (playWithAnimation && gromm != null) Preview();
            }

            if (slots == null) return;
            Camera view = Camera.main;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Active) continue;

                Slot slot = slots[i];
                float elapsed = Time.time - slot.Start;
                bool lost = slot.Follows && (slot.Target == null || !slot.Target.gameObject.activeInHierarchy);
                if (elapsed >= slot.Seconds || lost)
                {
                    Release(i);
                    continue;
                }

                Renderer quad = marks[i];
                if (quad == null) continue;
                if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);

                // Salta al aparecer, flota un poco mientras dura y se apaga al final.
                float pop = Mathf.Clamp01(elapsed / 0.14f);
                float scale = size * (pop < 1f ? Mathf.Lerp(0.2f, 1.25f, pop) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((elapsed - 0.14f) / 0.1f)));
                float alpha = Mathf.Clamp01((slot.Seconds - elapsed) / 0.35f);
                Vector3 feet = slot.Target != null ? slot.Target.position : slot.Point;

                Transform target = quad.transform;
                target.position = feet + Vector3.up * (slot.Height + Mathf.Sin(elapsed * 5f) * 0.05f);
                if (view != null) target.rotation = view.transform.rotation;
                target.localScale = new Vector3(scale, scale, 1f);

                Color tint = color;
                tint.a *= alpha;
                quad.GetPropertyBlock(block);
                block.SetColor(BaseColorId, tint);
                quad.SetPropertyBlock(block);
            }
        }

        private void Preview()
        {
            Transform owner = gromm.transform;
            Transform fist = previewLeft ? gromm.LeftFist : gromm.RightFist;
            Vector3 centre = GroundQuad.OnGround(fist != null ? fist.position : owner.position, owner);
            Vector3 forward = GroundQuad.Flat(owner.forward);
            for (int i = 0; i < 3; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, -70f + 70f * i, 0f) * forward;
                MarkPoint(centre + direction * previewRadius);
            }
        }

        private Slot NewSlot(Transform enemy, Vector3 point, float duration, float aboveFeet)
        {
            return new Slot
            {
                Target = enemy,
                Point = point,
                Start = Time.time,
                Seconds = duration > 0f ? duration : seconds,
                Height = aboveFeet > 0f ? aboveFeet : height,
                Follows = enemy != null,
                Active = true,
            };
        }

        /// <summary>Un hueco libre o, si no queda ninguno, el de la marca más vieja.</summary>
        private int FreeSlot()
        {
            if (slots == null || slots.Length == 0) return -1;
            int oldest = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Active) return i;
                if (slots[i].Start < slots[oldest].Start) oldest = i;
            }

            return oldest;
        }

        private void Release(int index)
        {
            slots[index].Active = false;
            slots[index].Target = null;
            Renderer quad = marks[index];
            if (quad != null && quad.gameObject.activeSelf) quad.gameObject.SetActive(false);
        }

        private void Prepare()
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (slots != null) return;
            slots = new Slot[marks != null ? marks.Length : 0];
            for (int i = 0; i < slots.Length; i++)
                if (marks[i] != null && marks[i].gameObject.activeSelf) marks[i].gameObject.SetActive(false);
        }
    }
}
