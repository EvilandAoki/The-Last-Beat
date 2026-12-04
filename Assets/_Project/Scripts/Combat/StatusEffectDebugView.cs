using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Indicador provisional de los efectos de estado (tarea 50): una esfera de color sobre la cabeza por cada estado.
    /// Aturdido amarillo, ralentizado azul, quemado naranja, provocado rojo. Lo reemplazan los efectos de la tarea 63:
    /// quienes los hagan solo tienen que escuchar StatusEffects.Started y Ended, y quitar o apagar este componente.
    /// Las esferas se crean la primera vez que hacen falta, no para todos los soldados desde el inicio.
    /// </summary>
    [RequireComponent(typeof(StatusEffects))]
    public class StatusEffectDebugView : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float height = 2.6f;
        [SerializeField, Min(0.05f)] private float size = 0.3f;

        private static readonly Color[] Colors =
        {
            new Color(1f, 0.9f, 0.2f),   // Stun
            new Color(0.3f, 0.6f, 1f),   // Slow
            new Color(1f, 0.5f, 0.1f),   // Burn
            new Color(1f, 0.2f, 0.2f),   // Taunt
        };

        private static Material shared;

        private StatusEffects status;
        private readonly GameObject[] marks = new GameObject[4];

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
            for (int i = 0; i < marks.Length; i++)
                if (marks[i] != null) marks[i].SetActive(false);
        }

        private void OnStarted(StatusKind kind)
        {
            // Con el efecto definitivo en la biblioteca (StatusEffectVfx) la esfera provisional sobra.
            if (VFX.StatusEffectVfx.HasEffect(kind)) return;
            Show((int)kind, true);
        }

        private void OnEnded(StatusKind kind) => Show((int)kind, false);

        private void Show(int index, bool on)
        {
            if (marks[index] == null)
            {
                if (!on) return;
                marks[index] = CreateMark(index);
            }
            marks[index].SetActive(on);
        }

        private GameObject CreateMark(int index)
        {
            GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mark.name = "Estado_" + (StatusKind)index;
            Destroy(mark.GetComponent<Collider>());
            Transform t = mark.transform;
            t.SetParent(transform, false);
            // Compensa la escala del padre (el bruto es más grande) para que se vea del mismo tamaño.
            Vector3 s = transform.lossyScale;
            t.localScale = new Vector3(size / Mathf.Max(0.01f, s.x), size / Mathf.Max(0.01f, s.y), size / Mathf.Max(0.01f, s.z));
            t.localPosition = new Vector3((index - 1.5f) * size * 1.3f / Mathf.Max(0.01f, s.x), height / Mathf.Max(0.01f, s.y), 0f);

            var renderer = mark.GetComponent<Renderer>();
            renderer.sharedMaterial = SharedMaterial();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Colors[index]);
            block.SetColor("_Color", Colors[index]);
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mark;
        }

        private static Material SharedMaterial()
        {
            if (shared != null) return shared;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            shared = new Material(shader) { name = "EstadoDebug", hideFlags = HideFlags.HideAndDontSave };
            return shared;
        }
    }
}
