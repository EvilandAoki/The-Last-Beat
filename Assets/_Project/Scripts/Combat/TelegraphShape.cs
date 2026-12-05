using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Un aviso de ataque encendido (lo crea y lo reutiliza Telegraph, tarea 121). Progress va de 0 a 1 durante el aviso;
    /// Cancel() lo apaga antes de tiempo, por ejemplo si aturden al atacante. Tres capas: área, relleno que crece y borde.
    /// </summary>
    public class TelegraphShape : MonoBehaviour
    {
        public enum Kind { Circle, Line, Cone, Ring }

        private const int MaxEdgeVertices = 160;
        private const int MaxEdgeIndices = 360;

        private Transform areaTransform, fillTransform;
        private MeshFilter areaFilter, fillFilter, edgeFilter;
        private MeshRenderer areaRenderer, fillRenderer, edgeRenderer;
        private Mesh edgeMesh;
        private readonly Vector3[] edgeVertices = new Vector3[MaxEdgeVertices];
        private readonly int[] edgeIndices = new int[MaxEdgeIndices];

        private Material fillMaterial, flashMaterial;
        private Vector3 size;
        private float duration, timer;
        private bool active, flashing;

        public Kind Shape { get; private set; }

        /// <summary>Cuánto del aviso se llenó, de 0 a 1.</summary>
        public float Progress => duration > 0f ? Mathf.Clamp01(timer / duration) : 1f;

        /// <summary>Segundos que faltan para que caiga el golpe.</summary>
        public float Remaining => Mathf.Max(0f, duration - timer);

        public bool IsActive => active;

        /// <summary>Tamaño del área: radio en X y Z (círculo, media luna, anillo) o ancho en X y largo en Z (línea).</summary>
        public Vector3 Size => size;

        internal static TelegraphShape Create()
        {
            var go = new GameObject("AvisoDeAtaque");
            var shape = go.AddComponent<TelegraphShape>();
            shape.areaTransform = Layer(go.transform, "Area", 0f, out shape.areaFilter, out shape.areaRenderer);
            shape.fillTransform = Layer(go.transform, "Relleno", 0.004f, out shape.fillFilter, out shape.fillRenderer);
            Layer(go.transform, "Borde", 0.008f, out shape.edgeFilter, out shape.edgeRenderer);
            shape.edgeMesh = new Mesh { name = "AvisoBorde", hideFlags = HideFlags.DontSave };
            shape.edgeMesh.MarkDynamic();
            shape.edgeFilter.sharedMesh = shape.edgeMesh;
            return shape;
        }

        private static Transform Layer(Transform parent, string name, float height, out MeshFilter filter, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            filter = go.AddComponent<MeshFilter>();
            renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        internal void Show(Kind kind, Mesh areaMesh, Mesh fillMesh, Vector3 position, Quaternion rotation, Vector3 areaSize, float angle,
                           float seconds, Material area, Material fill, Material edge, Material flash)
        {
            Shape = kind;
            size = areaSize;
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one;

            areaFilter.sharedMesh = areaMesh;
            areaRenderer.sharedMaterial = area;
            areaRenderer.enabled = areaMesh != null;
            areaTransform.localScale = areaSize;
            fillFilter.sharedMesh = fillMesh;
            fillMaterial = fill;
            flashMaterial = flash;
            flashing = false;
            fillRenderer.sharedMaterial = fill;
            edgeRenderer.sharedMaterial = edge;
            BuildEdge(kind, areaSize, angle);

            duration = seconds;
            timer = 0f;
            active = true;
            ApplyFill();
            gameObject.SetActive(true);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            ApplyFill();
            if (timer >= duration) Cancel();
        }

        /// <summary>Deja el aviso quieto en un punto de su llenado (para las fotos del editor). En juego avanza solo.</summary>
        public void Preview(float progress)
        {
            timer = Mathf.Clamp01(progress) * duration;
            ApplyFill();
        }

        private void ApplyFill()
        {
            float p = Mathf.Max(0.001f, Progress);
            fillTransform.localScale = Shape == Kind.Line
                ? new Vector3(size.x, 1f, size.z * p)
                : new Vector3(size.x * p, 1f, size.z * p);

            bool flash = flashMaterial != null && duration - timer <= Telegraph.FlashSeconds;
            if (flash == flashing) return;
            flashing = flash;
            fillRenderer.sharedMaterial = flash ? flashMaterial : fillMaterial;
        }

        /// <summary>Apaga el aviso y lo devuelve al pool.</summary>
        public void Cancel()
        {
            if (!active) return;
            active = false;
            gameObject.SetActive(false);
            Telegraph.Release(this);
        }

        private void OnDestroy()
        {
            if (edgeMesh == null) return;
            if (Application.isPlaying) Destroy(edgeMesh);
            else DestroyImmediate(edgeMesh);
        }

        // ---------------------------------------------------------------- Borde (ancho fijo en metros)

        private void BuildEdge(Kind kind, Vector3 areaSize, float angle)
        {
            int v = 0, t = 0;
            switch (kind)
            {
                case Kind.Line:
                {
                    float half = areaSize.x * 0.5f, length = areaSize.z;
                    float e = Mathf.Min(Telegraph.EdgeWidth, half * 0.5f, length * 0.25f);
                    Quad(ref v, ref t, -half, 0f, -half + e, length);
                    Quad(ref v, ref t, half - e, 0f, half, length);
                    Quad(ref v, ref t, -half + e, 0f, half - e, e);
                    Quad(ref v, ref t, -half + e, length - e, half - e, length);
                    break;
                }
                case Kind.Cone when angle < 359.5f:
                {
                    float r = areaSize.x, e = Mathf.Min(Telegraph.EdgeWidth, r * 0.25f);
                    Arc(ref v, ref t, r, e, angle, 24);
                    Spoke(ref v, ref t, -angle * 0.5f, r - e, e);
                    Spoke(ref v, ref t, angle * 0.5f, r - e, e);
                    break;
                }
                default:
                {
                    float r = areaSize.x;
                    Arc(ref v, ref t, r, Mathf.Min(Telegraph.EdgeWidth, r * 0.25f), 360f, 48);
                    break;
                }
            }

            edgeMesh.Clear();
            edgeMesh.SetVertices(edgeVertices, 0, v);
            edgeMesh.SetTriangles(edgeIndices, 0, t, 0);
        }

        // Rectángulo plano entre (x0, z0) y (x1, z1), con la cara hacia arriba.
        private void Quad(ref int v, ref int t, float x0, float z0, float x1, float z1)
        {
            edgeVertices[v] = new Vector3(x0, 0f, z0);
            edgeVertices[v + 1] = new Vector3(x1, 0f, z0);
            edgeVertices[v + 2] = new Vector3(x0, 0f, z1);
            edgeVertices[v + 3] = new Vector3(x1, 0f, z1);
            Indices(ref t, v, v + 2, v + 1, v + 1, v + 2, v + 3);
            v += 4;
        }

        // Franja curva de ancho width por dentro del radio, de angle grados centrada en +Z.
        private void Arc(ref int v, ref int t, float radius, float width, float angle, int segments)
        {
            float start = -angle * 0.5f * Mathf.Deg2Rad;
            float step = angle * Mathf.Deg2Rad / segments;
            int first = v;
            for (int i = 0; i <= segments; i++)
            {
                float a = start + step * i;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                edgeVertices[v++] = dir * radius;
                edgeVertices[v++] = dir * (radius - width);
                if (i == 0) continue;
                int o = first + i * 2;
                Indices(ref t, o - 2, o, o - 1, o - 1, o, o + 1);
            }
        }

        // Franja recta desde el centro hasta length, en la dirección de angle grados (los lados de la media luna).
        private void Spoke(ref int v, ref int t, float angle, float length, float width)
        {
            float a = angle * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            var side = new Vector3(dir.z, 0f, -dir.x) * (width * 0.5f);
            edgeVertices[v] = -side;
            edgeVertices[v + 1] = side;
            edgeVertices[v + 2] = dir * length - side;
            edgeVertices[v + 3] = dir * length + side;
            Indices(ref t, v, v + 2, v + 1, v + 1, v + 2, v + 3);
            v += 4;
        }

        private void Indices(ref int t, int a, int b, int c, int d, int e, int f)
        {
            edgeIndices[t] = a; edgeIndices[t + 1] = b; edgeIndices[t + 2] = c;
            edgeIndices[t + 3] = d; edgeIndices[t + 4] = e; edgeIndices[t + 5] = f;
            t += 6;
        }
    }
}
