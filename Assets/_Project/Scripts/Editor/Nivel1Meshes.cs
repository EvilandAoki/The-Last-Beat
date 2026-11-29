using System.Collections.Generic;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Mallas simples del blockout del Nivel 1 v2 (cajas, cilindros, conos y tejados a dos aguas) con UVs en metros de
    /// mundo, como esperan los materiales del pack (tiling = 1 / metros por repetición). Las mallas iguales se comparten.
    /// </summary>
    internal static class Nivel1Meshes
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static void ClearCache() => Cache.Clear();

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();

            /// <summary>Cuadrilátero plano. "outward" decide hacia dónde mira la cara (el orden se corrige solo).</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector3 uAxis, Vector3 vAxis)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    normal = -normal;
                    (b, d) = (d, b);
                }

                int i = vertices.Count;
                Add(a, normal, uAxis, vAxis);
                Add(b, normal, uAxis, vAxis);
                Add(c, normal, uAxis, vAxis);
                Add(d, normal, uAxis, vAxis);
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector3 uAxis, Vector3 vAxis)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    normal = -normal;
                    (b, c) = (c, b);
                }

                int i = vertices.Count;
                Add(a, normal, uAxis, vAxis);
                Add(b, normal, uAxis, vAxis);
                Add(c, normal, uAxis, vAxis);
                triangles.AddRange(new[] { i, i + 1, i + 2 });
            }

            private void Add(Vector3 p, Vector3 n, Vector3 uAxis, Vector3 vAxis)
            {
                vertices.Add(p);
                normals.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(p, uAxis), Vector3.Dot(p, vAxis)));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>Caja. Con pivotBottom el pivote queda en el centro de la base; si no, en el centro de la caja.</summary>
        public static Mesh Box(Vector3 size, bool pivotBottom = false)
        {
            string key = $"box:{size.x:0.###}:{size.y:0.###}:{size.z:0.###}:{pivotBottom}";
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float y0 = pivotBottom ? 0f : -size.y / 2f, y1 = y0 + size.y;
            float x0 = -size.x / 2f, x1 = size.x / 2f, z0 = -size.z / 2f, z1 = size.z / 2f;
            var b = new Builder();
            Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

            b.Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Y, X, Z);
            b.Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), -Y, X, Z);
            b.Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Z, X, Y);
            b.Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), -Z, X, Y);
            b.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), X, Z, Y);
            b.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), -X, Z, Y);

            Mesh mesh = b.ToMesh("N1_Caja_" + size.x.ToString("0.##") + "x" + size.y.ToString("0.##") + "x" + size.z.ToString("0.##"));
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>Tejado a dos aguas: cumbrera paralela a X, base de w (X) por d (Z), alto h. Pivote en el centro de la base.</summary>
        public static Mesh Gable(float w, float d, float h)
        {
            string key = $"gable:{w:0.###}:{d:0.###}:{h:0.###}";
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float hx = w / 2f, hz = d / 2f;
            Vector3 a0 = new Vector3(-hx, 0f, -hz), a1 = new Vector3(hx, 0f, -hz);
            Vector3 b0 = new Vector3(-hx, 0f, hz), b1 = new Vector3(hx, 0f, hz);
            Vector3 r0 = new Vector3(-hx, h, 0f), r1 = new Vector3(hx, h, 0f);
            var b = new Builder();
            Vector3 slopeFront = (r0 - b0).normalized;
            Vector3 slopeBack = (r0 - a0).normalized;

            b.Quad(b0, b1, r1, r0, new Vector3(0f, hz, h), Vector3.right, slopeFront);
            b.Quad(a0, a1, r1, r0, new Vector3(0f, hz, -h), Vector3.right, slopeBack);
            b.Tri(a1, b1, r1, Vector3.right, Vector3.forward, Vector3.up);
            b.Tri(a0, b0, r0, Vector3.left, Vector3.forward, Vector3.up);
            b.Quad(a0, a1, b1, b0, Vector3.down, Vector3.right, Vector3.forward);

            Mesh mesh = b.ToMesh($"N1_Tejado_{w:0.##}x{d:0.##}x{h:0.##}");
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>Cilindro con la base en y = 0 (pivote en el centro de la base). Sin tapa inferior.</summary>
        public static Mesh Cylinder(float radius, float height, int sides)
        {
            string key = $"cyl:{radius:0.###}:{height:0.###}:{sides}";
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var b = new Builder();
            Vector3 top = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 mid = (p0 + p1) / 2f;
                Vector3 tangent = (p1 - p0).normalized;
                b.Quad(p0, p1, p1 + Vector3.up * height, p0 + Vector3.up * height, mid, tangent, Vector3.up);
                b.Tri(top, p0 + Vector3.up * height, p1 + Vector3.up * height, Vector3.up, Vector3.right, Vector3.forward);
            }

            Mesh mesh = b.ToMesh($"N1_Cilindro_{radius:0.##}x{height:0.##}");
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>Cono con la base en y = 0 y la punta en y = height.</summary>
        public static Mesh Cone(float radius, float height, int sides)
        {
            string key = $"cone:{radius:0.###}:{height:0.###}:{sides}";
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var b = new Builder();
            Vector3 apex = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.Tri(p0, p1, apex, (p0 + p1) / 2f + Vector3.up * 0.2f, (p1 - p0).normalized, Vector3.up);
            }

            Mesh mesh = b.ToMesh($"N1_Cono_{radius:0.##}x{height:0.##}");
            Cache[key] = mesh;
            return mesh;
        }
    }
}
