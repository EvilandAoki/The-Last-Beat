using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.Enemies.Boss
{
    /// <summary>
    /// Avisos de ataque en el suelo, provisionales (tarea 57), con la forma de la API que se acordó con la línea B para A1
    /// (docs/INTEGRACION.md, sección 7): círculo, línea, media luna (cono) y anillo que crece. Son formas rojas planas que se llenan
    /// durante el tiempo de aviso. Se reutilizan (pool), sin colliders. Cuando A1 entregue su componente definitivo, se cambia este
    /// archivo por el suyo y Varkas no se toca: solo llama a estas cuatro funciones.
    /// </summary>
    public static class PlaceholderTelegraph
    {
        private static readonly Stack<TelegraphShape> pool = new Stack<TelegraphShape>();
        private static readonly Dictionary<int, Mesh> sectors = new Dictionary<int, Mesh>();
        private static Mesh disc, ring, strip;
        private static Material dark, bright;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            sectors.Clear();
            disc = ring = strip = null;
            dark = bright = null;
        }

        /// <summary>Círculo de radius metros centrado en position, que se llena en seconds.</summary>
        public static TelegraphShape Circle(Vector3 position, float radius, float seconds) =>
            Spawn(Disc(), position, Quaternion.identity, new Vector3(radius, 1f, radius), TelegraphShape.FillMode.Radial, seconds, true);

        /// <summary>Línea desde origin hacia direction, de length por width, que se llena a lo largo.</summary>
        public static TelegraphShape Line(Vector3 origin, Vector3 direction, float length, float width, float seconds)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            return Spawn(Strip(), origin, Quaternion.LookRotation(direction.normalized), new Vector3(width, 1f, length),
                         TelegraphShape.FillMode.Length, seconds, true);
        }

        /// <summary>Media luna (sector) de radius metros y angle grados, abierta hacia direction.</summary>
        public static TelegraphShape Cone(Vector3 origin, Vector3 direction, float radius, float angle, float seconds)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            return Spawn(Sector(angle), origin, Quaternion.LookRotation(direction.normalized), new Vector3(radius, 1f, radius),
                         TelegraphShape.FillMode.Radial, seconds, true);
        }

        /// <summary>Anillo que crece desde el centro hasta finalRadius en seconds.</summary>
        public static TelegraphShape Ring(Vector3 center, float finalRadius, float seconds) =>
            Spawn(Ring(), center, Quaternion.identity, new Vector3(finalRadius, 1f, finalRadius), TelegraphShape.FillMode.RingGrow, seconds, true);

        // ---------------------------------------------------------------- Pool y mallas

        /// <summary>Crea de antemano hasta count avisos (apagados) y las mallas y materiales compartidos.</summary>
        public static void Prewarm(int count)
        {
            Disc(); Strip(); Ring(); Sector(180f); Dark(); Bright();
            for (int i = Core.PoolUtil.LiveCount(pool); i < count; i++)
            {
                TelegraphShape shape = TelegraphShape.Create();
                shape.gameObject.SetActive(false);
                pool.Push(shape);
            }
        }

        private static TelegraphShape Spawn(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, TelegraphShape.FillMode mode,
                                            float seconds, bool withBase)
        {
            TelegraphShape shape = Core.PoolUtil.PopLive(pool) ?? TelegraphShape.Create();
            shape.Show(mesh, new Vector3(position.x, position.y + 0.03f, position.z), rotation, scale, mode, Mathf.Max(0.05f, seconds),
                       Dark(), Bright(), withBase, Release);
            return shape;
        }

        private static void Release(TelegraphShape shape) => pool.Push(shape);

        private static Material Dark() => dark != null ? dark : dark = MakeMaterial(new Color(0.35f, 0.02f, 0.02f));
        private static Material Bright() => bright != null ? bright : bright = MakeMaterial(new Color(0.95f, 0.1f, 0.08f));

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            return m;
        }

        private static Mesh Disc() => disc != null ? disc : disc = BuildFan(1f, 360f, 40);
        private static Mesh Sector(float angle)
        {
            int key = Mathf.RoundToInt(angle);
            if (!sectors.TryGetValue(key, out Mesh mesh) || mesh == null) sectors[key] = mesh = BuildFan(1f, angle, 24);
            return mesh;
        }

        private static Mesh BuildFan(float radius, float angle, int segments)
        {
            var vertices = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            float start = -angle * 0.5f * Mathf.Deg2Rad;
            float step = angle * Mathf.Deg2Rad / segments;
            for (int i = 0; i <= segments; i++)
            {
                float a = start + step * i;
                vertices.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius);
                if (i > 0) { triangles.Add(0); triangles.Add(i + 1); triangles.Add(i); }
            }

            var mesh = new Mesh { name = "AvisoSector", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Ring()
        {
            if (ring != null) return ring;
            const int segments = 48;
            const float inner = 0.9f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                vertices.Add(dir);
                vertices.Add(dir * inner);
                if (i == 0) continue;
                int o = i * 2;
                triangles.AddRange(new[] { o - 2, o, o - 1, o - 1, o, o + 1 });
            }

            ring = new Mesh { name = "AvisoAnillo", hideFlags = HideFlags.HideAndDontSave };
            ring.SetVertices(vertices);
            ring.SetTriangles(triangles, 0);
            ring.RecalculateNormals();
            ring.RecalculateBounds();
            return ring;
        }

        private static Mesh Strip()
        {
            if (strip != null) return strip;
            strip = new Mesh { name = "AvisoLinea", hideFlags = HideFlags.HideAndDontSave };
            // Ancho 1 centrado en X, largo 1 hacia +Z desde el origen.
            strip.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f) });
            strip.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            strip.RecalculateNormals();
            strip.RecalculateBounds();
            return strip;
        }
    }

    /// <summary>Un aviso encendido (lo crea PlaceholderTelegraph). Cancel() lo apaga antes de tiempo (por ejemplo, si el ataque se interrumpe).</summary>
    public class TelegraphShape : MonoBehaviour
    {
        public enum FillMode { Radial, Length, RingGrow }

        private MeshFilter baseFilter, fillFilter;
        private MeshRenderer baseRenderer, fillRenderer;
        private Transform fill;
        private FillMode mode;
        private Vector3 fullScale;
        private float duration, timer;
        private System.Action<TelegraphShape> release;
        private bool active;

        /// <summary>Cuánto del aviso se llenó, de 0 a 1.</summary>
        public float Progress => duration > 0f ? Mathf.Clamp01(timer / duration) : 1f;
        public bool IsActive => active;

        internal static TelegraphShape Create()
        {
            var go = new GameObject("AvisoDeAtaque");
            var shape = go.AddComponent<TelegraphShape>();
            var b = new GameObject("Base");
            b.transform.SetParent(go.transform, false);
            shape.baseFilter = b.AddComponent<MeshFilter>();
            shape.baseRenderer = b.AddComponent<MeshRenderer>();
            var f = new GameObject("Relleno");
            f.transform.SetParent(go.transform, false);
            f.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            shape.fill = f.transform;
            shape.fillFilter = f.AddComponent<MeshFilter>();
            shape.fillRenderer = f.AddComponent<MeshRenderer>();
            foreach (var r in new[] { shape.baseRenderer, shape.fillRenderer })
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return shape;
        }

        internal void Show(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, FillMode fillMode, float seconds,
                           Material darkMaterial, Material brightMaterial, bool withBase, System.Action<TelegraphShape> onRelease)
        {
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = scale;
            baseFilter.sharedMesh = mesh;
            fillFilter.sharedMesh = mesh;
            baseRenderer.sharedMaterial = darkMaterial;
            fillRenderer.sharedMaterial = brightMaterial;
            baseRenderer.enabled = withBase;
            mode = fillMode;
            fullScale = Vector3.one;
            duration = seconds;
            timer = 0f;
            release = onRelease;
            active = true;
            ApplyFill(0f);
            gameObject.SetActive(true);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            ApplyFill(Progress);
            if (timer >= duration) Cancel();
        }

        private void ApplyFill(float p)
        {
            switch (mode)
            {
                case FillMode.Length:
                    fill.localScale = new Vector3(1f, 1f, Mathf.Max(0.001f, p));
                    break;
                default:
                    fill.localScale = new Vector3(Mathf.Max(0.001f, p), 1f, Mathf.Max(0.001f, p));
                    break;
            }
        }

        /// <summary>Apaga el aviso y lo devuelve al pool.</summary>
        public void Cancel()
        {
            if (!active) return;
            active = false;
            gameObject.SetActive(false);
            release?.Invoke(this);
        }
    }
}
