using TheLastBeat.Feedback;
using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Ícono provisional de cada estado sobre la cabeza (aturdido, ralentizado, quemado, provocado), mientras no llegan los efectos
    /// definitivos de la biblioteca (StatusEffectVfx manda: si su VfxKind tiene prefab, este ícono no se dibuja).
    ///
    /// Es un cartel que mira a la cámara, con un símbolo distinto por estado para que no se confundan:
    ///  · aturdido: tres estrellas amarillas que giran;  · ralentizado: copo azul;  · quemado: llama naranja;  · provocado: «!» rojo.
    /// Los dibuja el propio código (una textura de 64 px por estado, creada una vez). Si existe
    /// Resources/Estados/estado_aturdido|ralentizado|quemado|provocado.png, se usa ese PNG: así los íconos de la línea C se enchufan
    /// soltando el archivo, sin tocar código. Parpadea cuando al estado le queda menos de un segundo.
    /// El provocado no se dibuja si el provocador es Gromm con su marca ocre (GrommTauntMarkVfx): ya lo representa.
    /// </summary>
    [RequireComponent(typeof(StatusEffects))]
    public class StatusEffectDebugView : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float height = 2.6f;
        [Tooltip("Mitad del lado del cartel en metros (el cartel mide el doble).")]
        [SerializeField, Min(0.05f)] private float size = 0.3f;

        private static readonly string[] FileNames = { "estado_aturdido", "estado_ralentizado", "estado_quemado", "estado_provocado" };
        private const int TextureSize = 64;

        private static readonly Texture2D[] textures = new Texture2D[4];
        private static readonly Material[] materials = new Material[4];
        private static Mesh quad;

        private StatusEffects status;
        private readonly GameObject[] marks = new GameObject[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            for (int i = 0; i < textures.Length; i++) { textures[i] = null; materials[i] = null; }
            quad = null;
        }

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
            // Con el efecto definitivo en la biblioteca (StatusEffectVfx) el ícono provisional sobra.
            if (VFX.StatusEffectVfx.HasEffect(kind)) return;
            // La marca ocre de Gromm ya dice «provocado»: otro ícono encima solo confunde.
            if (kind == StatusKind.Taunt && FindFirstObjectByType<GrommTauntMarkVfx>(FindObjectsInactive.Include) != null) return;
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
            var mark = new GameObject("Estado_" + (StatusKind)index);
            Transform t = mark.transform;
            t.SetParent(transform, false);
            // Compensa la escala del padre (el bruto es más grande) para que se vea del mismo tamaño.
            Vector3 s = transform.lossyScale;
            float side = size * 2f;
            t.localScale = new Vector3(side / Mathf.Max(0.01f, s.x), side / Mathf.Max(0.01f, s.y), side / Mathf.Max(0.01f, s.z));
            Vector3 basePosition = new Vector3((index - 1.5f) * side * 0.9f / Mathf.Max(0.01f, s.x), height / Mathf.Max(0.01f, s.y), 0f);
            t.localPosition = basePosition;

            mark.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var renderer = mark.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(index);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var icon = mark.AddComponent<StatusIcon>();
            icon.Setup(status, (StatusKind)index, renderer, basePosition, spin: index == (int)StatusKind.Stun);
            return mark;
        }

        // ---------------------------------------------------------------- Cartel

        /// <summary>Hace que el cartel mire a la cámara, se mueva un poco y parpadee al acabarse el estado.</summary>
        private sealed class StatusIcon : MonoBehaviour
        {
            private StatusEffects status;
            private StatusKind kind;
            private Renderer iconRenderer;
            private Vector3 basePosition;
            private bool spin;
            private float phase;

            public void Setup(StatusEffects owner, StatusKind statusKind, Renderer renderer, Vector3 localPosition, bool spin)
            {
                status = owner;
                kind = statusKind;
                iconRenderer = renderer;
                basePosition = localPosition;
                this.spin = spin;
                phase = Random.value * 6.28f;
            }

            private void LateUpdate()
            {
                Camera cam = Camera.main;
                if (cam == null) return;
                Quaternion face = cam.transform.rotation;
                transform.rotation = spin ? face * Quaternion.Euler(0f, 0f, -Time.time * 120f) : face;
                Vector3 up = basePosition;
                up.y += Mathf.Sin(Time.time * 3f + phase) * 0.05f / Mathf.Max(0.01f, transform.parent.lossyScale.y);
                transform.localPosition = up;

                // Le queda menos de un segundo: parpadea para avisar de que se acaba.
                bool ending = status != null && status.Remaining(kind) < 1f;
                iconRenderer.enabled = !ending || ((int)(Time.time * 8f) & 1) == 0;
            }
        }

        private static Mesh QuadMesh()
        {
            if (quad != null) return quad;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return quad;
        }

        private static Material MaterialFor(int index)
        {
            if (materials[index] != null) return materials[index];
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = "Estado_" + FileNames[index], hideFlags = HideFlags.HideAndDontSave };
            material.mainTexture = TextureFor(index);
            materials[index] = material;
            return material;
        }

        private static Texture TextureFor(int index)
        {
            if (textures[index] != null) return textures[index];
            // Un PNG entregado por la línea C manda sobre el dibujo del código.
            var delivered = Resources.Load<Texture2D>("Estados/" + FileNames[index]);
            textures[index] = delivered != null ? delivered : Draw(index);
            return textures[index];
        }

        // ---------------------------------------------------------------- Dibujo por código

        private static Texture2D Draw(int index)
        {
            var fill = new bool[TextureSize * TextureSize];
            var core = new bool[TextureSize * TextureSize]; // el interior más claro (la llama)
            Color main;
            switch ((StatusKind)index)
            {
                case StatusKind.Stun:
                    main = new Color(1f, 0.85f, 0.1f);
                    for (int k = 0; k < 3; k++)
                    {
                        float angle = k * 2.0944f + 1.5708f;
                        Fill(fill, Star(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.52f, 0.34f, 0.15f));
                    }
                    break;
                case StatusKind.Slow:
                    main = new Color(0.45f, 0.78f, 1f);
                    for (int k = 0; k < 3; k++) Fill(fill, Bar(k * 60f, 0.82f, 0.13f));
                    Fill(fill, Star(Vector2.zero, 0.2f, 0.12f));
                    break;
                case StatusKind.Burn:
                    main = new Color(1f, 0.45f, 0.08f);
                    Fill(fill, Flame(0.9f));
                    Fill(core, Flame(0.5f, new Vector2(0f, -0.18f)));
                    break;
                default:
                    main = new Color(0.95f, 0.15f, 0.15f);
                    Fill(fill, new[] { new Vector2(-0.17f, 0.82f), new Vector2(0.17f, 0.82f), new Vector2(0.11f, 0.1f), new Vector2(-0.11f, 0.1f) });
                    Fill(fill, Circle(new Vector2(0f, -0.52f), 0.17f));
                    break;
            }

            var pixels = new Color32[TextureSize * TextureSize];
            Color32 dark = new Color32(30, 18, 10, 255);
            Color32 body = main;
            Color32 inner = new Color32(255, 235, 120, 255);
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    int i = y * TextureSize + x;
                    if (fill[i]) pixels[i] = core[i] ? inner : body;
                    else pixels[i] = NearFill(fill, x, y, 2) ? dark : new Color32(0, 0, 0, 0);
                }
            }

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "Estado_" + FileNames[index],
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static bool NearFill(bool[] fill, int x, int y, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= TextureSize || ny >= TextureSize) continue;
                    if (fill[ny * TextureSize + nx]) return true;
                }
            }

            return false;
        }

        // Coordenadas de forma: de -1 a 1 en cada eje (y hacia arriba).
        private static void Fill(bool[] mask, Vector2[] polygon)
        {
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    var p = new Vector2((x + 0.5f) / TextureSize * 2f - 1f, (y + 0.5f) / TextureSize * 2f - 1f);
                    if (Inside(polygon, p)) mask[y * TextureSize + x] = true;
                }
            }
        }

        private static bool Inside(Vector2[] polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }

            return inside;
        }

        private static Vector2[] Star(Vector2 center, float outer, float inner)
        {
            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = 1.5708f + i * 0.62832f;
                float r = (i & 1) == 0 ? outer : inner;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }

            return points;
        }

        private static Vector2[] Circle(Vector2 center, float radius)
        {
            var points = new Vector2[16];
            for (int i = 0; i < 16; i++)
            {
                float angle = i * 0.3927f;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }

            return points;
        }

        private static Vector2[] Bar(float degrees, float halfLength, float halfWidth)
        {
            float rad = degrees * Mathf.Deg2Rad;
            Vector2 along = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 across = new Vector2(-along.y, along.x);
            return new[]
            {
                along * halfLength + across * halfWidth, along * halfLength - across * halfWidth,
                -along * halfLength - across * halfWidth, -along * halfLength + across * halfWidth
            };
        }

        private static Vector2[] Flame(float scale, Vector2 offset = default)
        {
            Vector2[] shape =
            {
                new Vector2(0f, 0.95f), new Vector2(0.25f, 0.55f), new Vector2(0.55f, 0.2f), new Vector2(0.62f, -0.2f),
                new Vector2(0.45f, -0.62f), new Vector2(0.15f, -0.85f), new Vector2(-0.15f, -0.85f), new Vector2(-0.45f, -0.62f),
                new Vector2(-0.62f, -0.2f), new Vector2(-0.5f, 0.2f), new Vector2(-0.3f, 0.35f), new Vector2(-0.22f, 0.7f)
            };
            for (int i = 0; i < shape.Length; i++) shape[i] = shape[i] * scale + offset;
            return shape;
        }
    }
}
