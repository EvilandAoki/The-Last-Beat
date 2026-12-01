using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastBeat.EditorTools.Kit
{
    /// <summary>
    /// Arma una malla con una submalla por material. Las UVs van en metros (proyección por cara según la normal),
    /// así las texturas del pack, que tienen tiling = 1 / tile_m, salen a escala en todas las piezas. Las caras
    /// inclinadas (faldones del tejado) pueden pasar sus propias UVs para no estirarse en la pendiente.
    /// Se usa una Mesh normal en lugar de ProBuilder: estas piezas son cajas, cuñas, cilindros y polígonos, y así el
    /// generador corre igual en batchmode, sin depender del estado de ProBuilder en el editor.
    /// </summary>
    public class KitGeo
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<List<int>> tris = new List<List<int>>();

        public bool IsEmpty => verts.Count == 0;
        public IReadOnlyList<Material> Materials => materials;

        private List<int> Sub(Material m)
        {
            int i = materials.IndexOf(m);
            if (i >= 0) return tris[i];
            materials.Add(m);
            tris.Add(new List<int>());
            return tris[tris.Count - 1];
        }

        private static Vector2 Project(Vector3 p, Vector3 n)
        {
            Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z);
            if (a.x >= a.z) return new Vector2(p.z, p.y);
            return new Vector2(p.x, p.y);
        }

        /// <summary>Cuadrilátero a-b-c-d; la cara visible es hacia Cross(b - a, d - a) (en Unity, horario visto desde delante).</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2[] uv = null)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            if (n == Vector3.zero) n = Vector3.Cross(c - b, a - b).normalized;
            int i = verts.Count;
            verts.AddRange(new[] { a, b, c, d });
            for (int k = 0; k < 4; k++) normals.Add(n);
            if (uv != null) uvs.AddRange(uv);
            else
            {
                uvs.Add(Project(a, n)); uvs.Add(Project(b, n)); uvs.Add(Project(c, n)); uvs.Add(Project(d, n));
            }
            List<int> t = Sub(m);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>Triángulo a-b-c; la cara visible es hacia Cross(b - a, c - a).</summary>
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.AddRange(new[] { a, b, c });
            for (int k = 0; k < 3; k++) { normals.Add(n); }
            uvs.Add(Project(a, n)); uvs.Add(Project(b, n)); uvs.Add(Project(c, n));
            Sub(m).AddRange(new[] { i, i + 1, i + 2 });
        }

        /// <summary>Polígono plano (estrellado desde su centro), visible hacia 'normal'.</summary>
        public void Poly(Material m, IList<Vector3> pts, Vector3 normal)
        {
            Vector3 c = Vector3.zero;
            foreach (Vector3 p in pts) c += p;
            c /= pts.Count;
            for (int k = 0; k < pts.Count; k++)
            {
                Vector3 a = pts[k], b = pts[(k + 1) % pts.Count];
                if (Vector3.Dot(Vector3.Cross(a - c, b - c), normal) >= 0f) Tri(m, c, a, b);
                else Tri(m, c, b, a);
            }
        }

        /// <summary>Caja de tamaño 'size' centrada en el origen del espacio 'trs'.</summary>
        public void Box(Material m, Matrix4x4 trs, Vector3 size)
        {
            Vector3 h = size / 2f;
            Vector3 P(float x, float y, float z) => trs.MultiplyPoint3x4(new Vector3(x * h.x, y * h.y, z * h.z));
            Vector3 p000 = P(-1, -1, -1), p100 = P(1, -1, -1), p010 = P(-1, 1, -1), p110 = P(1, 1, -1);
            Vector3 p001 = P(-1, -1, 1), p101 = P(1, -1, 1), p011 = P(-1, 1, 1), p111 = P(1, 1, 1);
            Quad(m, p001, p101, p111, p011); // +Z
            Quad(m, p100, p000, p010, p110); // -Z
            Quad(m, p101, p100, p110, p111); // +X
            Quad(m, p000, p001, p011, p010); // -X
            Quad(m, p011, p111, p110, p010); // +Y
            Quad(m, p000, p100, p101, p001); // -Y
        }

        public void Box(Material m, Vector3 center, Vector3 size) => Box(m, Matrix4x4.Translate(center), size);

        /// <summary>Caja entre dos esquinas alineadas a los ejes.</summary>
        public void BoxMinMax(Material m, Vector3 min, Vector3 max) => Box(m, (min + max) / 2f, max - min);

        /// <summary>Viga de sección 'grosor' entre dos puntos.</summary>
        public void Beam(Material m, Vector3 a, Vector3 b, float thickX, float thickY, Vector3? up = null)
        {
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            Vector3 u = up ?? Vector3.up;
            if (Mathf.Abs(Vector3.Dot(dir.normalized, u.normalized)) > 0.99f) u = Mathf.Abs(dir.normalized.z) < 0.9f ? Vector3.forward : Vector3.right;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, u);
            Box(m, Matrix4x4.TRS((a + b) / 2f, rot, Vector3.one), new Vector3(thickX, thickY, dir.magnitude));
        }

        /// <summary>Cilindro (o cono si r1 = 0) desde la base 'trs' hacia +Y local.</summary>
        public void Cylinder(Material m, Matrix4x4 trs, float r0, float r1, float height, int sides, bool caps = true)
        {
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = 2f * Mathf.PI * k / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bottom[k] = trs.MultiplyPoint3x4(dir * r0);
                top[k] = trs.MultiplyPoint3x4(dir * r1 + Vector3.up * height);
            }

            float perim = 2f * Mathf.PI * Mathf.Max(r0, r1);
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                float u0 = perim * k / sides, u1 = perim * (k + 1) / sides;
                Quad(m, bottom[j], bottom[k], top[k], top[j],
                    new[] { new Vector2(u1, 0f), new Vector2(u0, 0f), new Vector2(u0, height), new Vector2(u1, height) });
            }

            if (!caps) return;
            Vector3 cb = trs.MultiplyPoint3x4(Vector3.zero), ct = trs.MultiplyPoint3x4(Vector3.up * height);
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                Tri(m, cb, bottom[k], bottom[j]);
                if (r1 > 0.001f) Tri(m, ct, top[j], top[k]);
            }
        }

        public void Cylinder(Material m, Vector3 baseCenter, float radius, float height, int sides, bool caps = true) =>
            Cylinder(m, Matrix4x4.Translate(baseCenter), radius, radius, height, sides, caps);

        /// <summary>Tubo (pileta, brocal): pared exterior, pared interior mirando hacia dentro y borde de arriba.</summary>
        public void Tube(Material m, Vector3 baseCenter, float rOuter, float rInner, float height, int sides)
        {
            Cylinder(m, Matrix4x4.Translate(baseCenter), rOuter, rOuter, height, sides, false);
            float perim = 2f * Mathf.PI * rInner;
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                float a0 = 2f * Mathf.PI * k / sides, a1 = 2f * Mathf.PI * j / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 ib0 = baseCenter + d0 * rInner, ib1 = baseCenter + d1 * rInner;
                Vector3 it0 = ib0 + Vector3.up * height, it1 = ib1 + Vector3.up * height;
                float u0 = perim * k / sides, u1 = perim * (k + 1) / sides;
                Quad(m, ib0, ib1, it1, it0, new[] { new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, height), new Vector2(u0, height) });
                Vector3 ot0 = baseCenter + d0 * rOuter + Vector3.up * height, ot1 = baseCenter + d1 * rOuter + Vector3.up * height;
                Quad(m, it0, it1, ot1, ot0);
            }
        }

        /// <summary>Cilindro tumbado entre dos puntos (troncos, estacas).</summary>
        public void Log(Material m, Vector3 a, Vector3 b, float radius, int sides)
        {
            Vector3 dir = b - a;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            Cylinder(m, Matrix4x4.TRS(a, rot, Vector3.one), radius, radius, dir.magnitude, sides);
        }

        public void Sphere(Material m, Vector3 center, Vector3 radii, int seg = 8, int rings = 6)
        {
            for (int r = 0; r < rings; r++)
            {
                float t0 = Mathf.PI * r / rings, t1 = Mathf.PI * (r + 1) / rings;
                for (int s = 0; s < seg; s++)
                {
                    float p0 = 2f * Mathf.PI * s / seg, p1 = 2f * Mathf.PI * (s + 1) / seg;
                    Vector3 P(float t, float p) => center + Vector3.Scale(radii,
                        new Vector3(Mathf.Sin(t) * Mathf.Cos(p), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(p)));
                    Vector3 a = P(t0, p0), b = P(t0, p1), c = P(t1, p1), d = P(t1, p0);
                    if (r == 0) Tri(m, a, c, d);
                    else if (r == rings - 1) Tri(m, a, b, d);
                    else Quad(m, a, b, c, d);
                }
            }
        }

        /// <summary>Pirámide de base cuadrada (tejado del campanario).</summary>
        public void Pyramid(Material m, Vector3 baseCenter, float side, float height)
        {
            float h = side / 2f;
            Vector3 apex = baseCenter + Vector3.up * height;
            Vector3 a = baseCenter + new Vector3(-h, 0, h), b = baseCenter + new Vector3(h, 0, h);
            Vector3 c = baseCenter + new Vector3(h, 0, -h), d = baseCenter + new Vector3(-h, 0, -h);
            Tri(m, a, b, apex); Tri(m, b, c, apex); Tri(m, c, d, apex); Tri(m, d, a, apex);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
