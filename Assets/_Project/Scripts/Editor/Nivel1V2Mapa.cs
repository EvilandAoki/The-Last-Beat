using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Arreglos del mapa del Nivel1_v2 (tarea 118): quita los parpadeos por caras superpuestas y mejora el suelo. Es parte
    /// de Nivel1V2Builder y solo toca lo que se ve: ni colliders, ni capas, ni el NavMesh (no hace falta volver a hornear).
    ///
    /// Qué parpadeaba (dos caras en el mismo plano, con distinto material o con la textura desfasada):
    ///  · El camino de entrada: sus tramos rectos se montaban unos sobre otros a la misma altura, y el empalme con el
    ///    camino de adorno del sur se notaba. Ahora es una sola cinta con las curvas redondeadas (Camino_Cinta); a los
    ///    tramos viejos se les apaga el renderer y conservan su collider (el suelo de gameplay no cambia).
    ///  · Los puestos del mercado: los postes quedaban a ras del mostrador. Se regenera el prefab con los postes 12 mm
    ///    hacia dentro (KitBuilder.RebuildStall).
    ///  · Las esquinas de la muralla: las laterales suben 4 mm para que sus tapas no coincidan con las del norte y el sur.
    ///  · Dos casas en ruinas vecinas con los cantos del alero en el mismo plano: una se corre 1 cm (tabla Casas).
    ///
    /// Qué mejora:
    ///  · Bordes de pasto (Bordes_Pasto): una franja irregular de pasto sobre la orilla de caminos, calles y plazas, para
    ///    que no terminen en una línea recta. Usa Mat_Pasto con las mismas UV del terreno, así que no se nota la unión.
    ///  · Antialiasing SMAA en la cámara de la escena (los bordes de los modelos ya no titilan al moverse la cámara).
    ///  · Veta de madera en vigas, marcos y puertas del kit (madera_vetas.png sobre su color de siempre).
    ///
    /// Menú: The Last Beat > Nivel v2 > Arreglos del mapa (sin regenerar). Es repetible. "1. Construir escena" y
    /// "Ambiente: luz, cielo y detalles" también lo aplican (BuildMapFixes va al final de BuildAmbiente).
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        private const string MapaName = "Camino_y_Bordes";
        private const string RoadName = "Camino_Cinta";
        private const string FringeName = "Bordes_Pasto";
        private const string MapMeshFolder = "Assets/_Project/Art/Environment/Pueblo/Meshes/Mapa";
        private const string TexFolder = "Assets/_Project/Art/Environment/Pueblo/Textures";

        // Camino continuo: la polilínea de la tabla Camino, alargada al sur (hasta donde llegaba Camino_Sur) y al norte
        // (bajo la puerta, hasta el mercado), con las esquinas redondeadas.
        private const float RoadSouthZ = -150f;
        private const float RoadRadius = 8f;       // radio de las curvas en el eje del camino
        private const float RoadArcStep = 6f;      // grados por tramo de curva
        private const float RoadTop = 0.015f;      // la altura que ya tenían los tramos

        // Bordes de pasto.
        private const float FringeLift = 0.006f;   // sobre el suelo que pisa: bastante para no pelearse con él y menos que los avisos (3 cm)
        private const float FringeStep = 0.25f;    // metros entre muestras del borde
        private const float FringeOver = 0.06f;    // lo que se mete en el pasto de verdad (ahí tiene su misma textura)
        private const float FringeSouthZ = -96f;   // la cámara del juego no ve más al sur
        private const float FringeGateZ = -47.6f;  // cara sur de las torres de la puerta
        private const string RoadKey = "Camino";
        private const string PlazaKey = "F_GranPlaza";
        private const float PlazaTop = 0.02f;      // cara superior de F_GranPlaza (BuildFloors)

        /// <summary>Lo que suben las murallas laterales (también lo usa KitBuilder.TileWall al vestir el nivel).</summary>
        internal const float SideWallLift = 0.004f;

        // Casas que la tabla Casas corre 1 cm para que sus aleros no coincidan con los de la vecina.
        private static readonly string[] NudgedHouses = { "Casa_D_3" };

        // Materiales del kit de color liso que reciben la veta, y cuántos metros cubre una repetición.
        private static readonly string[] WoodGrainMats = { "Mat_Kit_Viga", "Mat_Kit_Marco", "Mat_Kit_Puerta" };
        private const float WoodGrainMeters = 2f;

        [MenuItem("The Last Beat/Nivel v2/Arreglos del mapa: parpadeos, camino y bordes (sin regenerar)")]
        public static void ApplyMapFixes()
        {
            if (!SetupUtils.NotPlaying(Tag) || !OpenScene()) return;
            GameObject root = SetupUtils.FindRoot(RootName);
            Transform gen = root != null ? root.transform.Find("Generado") : null;
            if (gen == null)
            {
                Debug.LogError($"[{Tag}] La escena no tiene {RootName}/Generado. Corre antes 1. Construir escena.");
                return;
            }

            // El prefab del puesto del mercado, con los postes metidos (las tres copias de la escena lo heredan).
            try
            {
                global::TheLastBeat.EditorTools.Kit.KitBuilder.RebuildStall();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[{Tag}] No pude regenerar el puesto del mercado ({e.Message}). Lo demás sí se aplica.");
            }

            BuildMapFixes(gen);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Arreglos del mapa aplicados y escena guardada. No hace falta hornear el NavMesh otra vez.");
        }

        /// <summary>
        /// Rehace Ambiente/Camino_y_Bordes (la cinta del camino y los bordes de pasto), apaga los tramos viejos del camino y
        /// aplica los retoques de murallas, casas, cámara y madera. Se puede llamar las veces que haga falta.
        /// </summary>
        private static void BuildMapFixes(Transform gen)
        {
            Transform ambiente = gen.Find(AmbienteName);
            if (ambiente == null) ambiente = Group(gen, AmbienteName);
            Transform old = ambiente.Find(MapaName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform g = Group(ambiente, MapaName);

            List<(Vector2 p, Vector2 t)> line = RoadCenterline();
            Mesh road = SaveMapMesh(RoadMesh(line));
            Piece(g, RoadName, road, Mat("Mat_Tierra"), Vector3.zero, Quaternion.identity, 0, Col.None, true, false);
            int hidden = HideOldRoad(gen);

            Mesh fringe = SaveMapMesh(FringeMeshOf(line));
            Piece(g, FringeName, fringe, Mat("Mat_Pasto"), Vector3.zero, Quaternion.identity, 0, Col.None, true, false);

            int walls = LiftSideWalls(gen);
            int houses = NudgeHouses(gen);
            int cameras = ApplyAntialiasing();
            int wood = ApplyWoodGrain();
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] Mapa: camino continuo ({road.triangles.Length / 3} triángulos; {hidden} piezas viejas sin renderer), " +
                      $"bordes de pasto ({fringe.triangles.Length / 3} triángulos), {walls} módulos de muralla lateral subidos " +
                      $"{SideWallLift * 1000f:0} mm, {houses} casa(s) corrida(s), SMAA en {cameras} cámara(s) y veta de madera en {wood} material(es).");
        }

        // ---------------------------------------------------------------- Camino continuo

        private static Vector2 Left(Vector2 t) => new Vector2(-t.y, t.x);   // a la izquierda del sentido de avance (x, z)

        /// <summary>
        /// Eje del camino como muestras (punto, tangente): los tramos rectos de la tabla unidos por arcos de radio
        /// RoadRadius (menor si el tramo es corto). Las coordenadas son (x, z).
        /// </summary>
        private static List<(Vector2 p, Vector2 t)> RoadCenterline()
        {
            float gateZ = RoadSouthZ;
            foreach (var f in Floors)
                if (f.name == "A_Puerta") gateZ = f.z1;   // el camino entra por la puerta hasta el borde del mercado
            var pts = new List<Vector2> { new Vector2(Camino[0].x, RoadSouthZ) };
            pts.AddRange(Camino);
            pts.Add(new Vector2(Camino[Camino.Length - 1].x, gateZ));

            int n = pts.Count;
            var dirs = new Vector2[n - 1];
            var lens = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 d = pts[i + 1] - pts[i];
                lens[i] = d.magnitude;
                dirs[i] = d / lens[i];
            }

            // Recorte en cada vértice interior: R · tan(giro / 2), limitado para que quepa en los dos tramos vecinos.
            var cut = new float[n];
            var ang = new float[n];
            for (int i = 1; i < n - 1; i++)
            {
                Vector2 d0 = dirs[i - 1], d1 = dirs[i];
                ang[i] = Mathf.Atan2(d0.x * d1.y - d0.y * d1.x, d0.x * d1.x + d0.y * d1.y);
                cut[i] = RoadRadius * Mathf.Tan(Mathf.Abs(ang[i]) / 2f);
            }

            for (int i = 0; i < n - 1; i++)
            {
                float total = cut[i] + cut[i + 1];
                if (total <= lens[i] * 0.96f) continue;
                float k = lens[i] * 0.96f / total;
                cut[i] *= k;
                cut[i + 1] *= k;
            }

            var line = new List<(Vector2 p, Vector2 t)> { (pts[0], dirs[0]) };
            for (int i = 1; i < n - 1; i++)
            {
                Vector2 d0 = dirs[i - 1];
                float a = Mathf.Abs(ang[i]);
                if (a < 1e-4f || cut[i] < 1e-4f)
                {
                    line.Add((pts[i], d0));
                    continue;
                }

                float radius = cut[i] / Mathf.Tan(a / 2f);
                float side = ang[i] > 0f ? 1f : -1f;                       // hacia qué lado gira
                Vector2 start = pts[i] - d0 * cut[i];
                Vector2 center = start + Left(d0) * (side * radius);
                int steps = Mathf.Max(2, Mathf.CeilToInt(a * Mathf.Rad2Deg / RoadArcStep));
                for (int s = 0; s <= steps; s++)
                {
                    float phi = ang[i] * s / steps;
                    float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                    var t = new Vector2(d0.x * c - d0.y * sn, d0.x * sn + d0.y * c);   // la tangente gira phi
                    line.Add((center - Left(t) * (side * radius), t));
                }
            }

            line.Add((pts[n - 1], dirs[n - 2]));
            return line;
        }

        /// <summary>
        /// La cinta: dos vértices por muestra del eje, cara hacia arriba. UV en metros (a lo ancho, a lo largo), como el
        /// resto de suelos; sin tangentes, igual que las cajas de Nivel1Meshes.
        /// </summary>
        private static Mesh RoadMesh(List<(Vector2 p, Vector2 t)> line)
        {
            float half = CaminoAncho / 2f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float dist = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                if (i > 0) dist += Vector2.Distance(line[i].p, line[i - 1].p);
                Vector2 side = Left(line[i].t) * half;
                Vector2 l = line[i].p + side, r = line[i].p - side;
                vertices.Add(new Vector3(l.x, RoadTop, l.y));
                vertices.Add(new Vector3(r.x, RoadTop, r.y));
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(0f, dist));
                uvs.Add(new Vector2(CaminoAncho, dist));
            }

            for (int i = 0; i < line.Count - 1; i++)
            {
                int a = 2 * i;
                triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }

            var mesh = new Mesh { name = "N1_" + RoadName };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Apaga el renderer de los tramos y uniones viejos del camino y del camino de adorno del sur (conservan su collider).</summary>
        private static int HideOldRoad(Transform gen)
        {
            var names = new List<string>();
            for (int i = 1; i < Camino.Length; i++) names.Add($"Suelos/A_Camino_{i}");
            for (int i = 1; i < Camino.Length - 1; i++) names.Add($"Suelos/A_Camino_Union_{i}");
            names.Add($"{AmbienteName}/Entorno/Camino_Sur");
            int hidden = 0;
            foreach (string name in names)
            {
                Transform t = gen.Find(name);
                if (t == null || !t.TryGetComponent(out MeshRenderer renderer)) continue;
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                    EditorUtility.SetDirty(renderer);
                }

                hidden++;
            }

            return hidden;
        }

        // ---------------------------------------------------------------- Bordes de pasto

        /// <summary>Azar propio: da lo mismo en cualquier máquina y versión de Unity (los bordes no cambian entre corridas).</summary>
        private sealed class MapRng
        {
            private uint state;

            public MapRng(int seed) => state = (uint)seed;

            public float Next()
            {
                state = unchecked(state * 1664525u + 1013904223u);
                return (state >> 8) / 16777216f;
            }
        }

        /// <summary>Ruido suave en una dimensión: una tabla de números al azar interpolada.</summary>
        private sealed class MapNoise
        {
            private readonly float[] values = new float[64];

            public MapNoise(MapRng rng)
            {
                for (int i = 0; i < values.Length; i++) values[i] = rng.Next();
            }

            public float At(float s)
            {
                int i = Mathf.FloorToInt(s);
                float f = s - i;
                f = f * f * (3f - 2f * f);
                float a = values[i % values.Length], b = values[(i + 1) % values.Length];
                return a + (b - a) * f;
            }
        }

        /// <summary>
        /// Malla de los bordes: triángulos horizontales con la cara hacia arriba y las UV del pasto que tienen debajo.
        /// El pasto del pueblo (Terreno) y el del entorno (Ambiente/Entorno) no continúan la textura entre sí, así que un
        /// triángulo que cruza esa costura se parte en ella y cada trozo usa las UV de su lado.
        /// </summary>
        private sealed class FringeBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            private readonly Dictionary<(int, int, int, int), int> welded = new Dictionary<(int, int, int, int), int>();
            private readonly float seamZ;

            public FringeBuilder(float seamZ) => this.seamZ = seamZ;

            public void Add(Vector2 a, Vector2 b, Vector2 c, float y)
            {
                const float eps = 1e-6f;
                Vector2[] p = { a, b, c };
                float[] s = { a.y - seamZ, b.y - seamZ, c.y - seamZ };
                if ((s[0] >= -eps && s[1] >= -eps && s[2] >= -eps) || (s[0] <= eps && s[1] <= eps && s[2] <= eps))
                {
                    AddWhole(a, b, c, y);
                    return;
                }

                var lo = new List<Vector2>(4);
                var hi = new List<Vector2>(4);
                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3;
                    if (s[i] <= 0f) lo.Add(p[i]);
                    if (s[i] >= 0f) hi.Add(p[i]);
                    if ((s[i] < 0f && s[j] > 0f) || (s[i] > 0f && s[j] < 0f))
                    {
                        float k = s[i] / (s[i] - s[j]);
                        var m = new Vector2(p[i].x + (p[j].x - p[i].x) * k, seamZ);
                        lo.Add(m);
                        hi.Add(m);
                    }
                }

                for (int i = 1; i < lo.Count - 1; i++) AddWhole(lo[0], lo[i], lo[i + 1], y);
                for (int i = 1; i < hi.Count - 1; i++) AddWhole(hi[0], hi[i], hi[i + 1], y);
            }

            private void AddWhole(Vector2 a, Vector2 b, Vector2 c, float y)
            {
                float crossY = (b.y - a.y) * (c.x - a.x) - (b.x - a.x) * (c.y - a.y);
                if (Mathf.Abs(crossY) < 1e-7f) return;
                if (crossY < 0f) (b, c) = (c, b);   // siempre con la cara hacia arriba
                Vector2 offset = GrassOffset((a.x + b.x + c.x) / 3f, (a.y + b.y + c.y) / 3f);
                triangles.Add(Vertex(a, y, offset));
                triangles.Add(Vertex(b, y, offset));
                triangles.Add(Vertex(c, y, offset));
            }

            private int Vertex(Vector2 p, float y, Vector2 offset)
            {
                var key = (Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(y * 2000f), Mathf.RoundToInt(offset.y));
                if (welded.TryGetValue(key, out int index)) return index;
                index = vertices.Count;
                vertices.Add(new Vector3(p.x, y, p.y));
                uvs.Add(new Vector2(p.x - offset.x, p.y - offset.y));
                welded[key] = index;
                return index;
            }

            public Mesh ToMesh(string name)
            {
                var normals = new List<Vector3>(vertices.Count);
                for (int i = 0; i < vertices.Count; i++) normals.Add(Vector3.up);
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>
        /// Centro de la pieza de pasto que hay en ese punto. Las cajas del suelo llevan como UV su posición local en metros,
        /// así que la UV del pasto en (x, z) es (x, z) menos este centro.
        /// </summary>
        private static Vector2 GrassOffset(float x, float z)
        {
            foreach (var t in TerrainParts)
                if (x >= t.x0 && x <= t.x1 && z >= t.z0 && z <= t.z1) return new Vector2((t.x0 + t.x1) / 2f, (t.z0 + t.z1) / 2f);
            if (z < TerrainParts[0].z0) return new Vector2(0f, (-EntornoFar + TerrainParts[0].z0) / 2f);   // Entorno/Suelo_S
            return new Vector2(0f, (TerrainParts[TerrainParts.Length - 1].z1 + EntornoFar) / 2f);            // Entorno/Suelo_N
        }

        private static float DistanceToRoad(Vector2 p, List<(Vector2 p, Vector2 t)> line)
        {
            float best = float.MaxValue;
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i].p, ab = line[i + 1].p - a;
                float l2 = ab.sqrMagnitude;
                float t = l2 < 1e-9f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }

            return best;
        }

        /// <summary>¿Hay camino, calle o plaza en ese punto? "skip" es la pieza que se está bordeando (no cuenta).</summary>
        private static bool Paved(Vector2 q, string skip, List<(Vector2 p, Vector2 t)> line)
        {
            foreach (var f in Floors)
                if (f.name != skip && q.x >= f.x0 && q.x <= f.x1 && q.y >= f.z0 && q.y <= f.z1) return true;
            if (skip != PlazaKey && Vector2.Distance(q, PlazaCenter) <= PlazaRadius) return true;
            return skip != RoadKey && DistanceToRoad(q, line) <= CaminoAncho / 2f;
        }

        private static bool InRect(Vector2 q, float cx, float cz, float sx, float sz, float margin) =>
            Mathf.Abs(q.x - cx) <= sx / 2f + margin && Mathf.Abs(q.y - cz) <= sz / 2f + margin;

        /// <summary>Casas, muralla, torres, tarima, río y puente: ahí no asoma pasto.</summary>
        private static bool Blocked(Vector2 q)
        {
            foreach (var c in Casas)
            {
                var m = Modelos[c.letter];
                bool turned = Mathf.Abs(Mathf.Abs(c.rotY) - 90f) < 1f;
                if (InRect(q, c.x, c.z, turned ? m.d : m.w, turned ? m.w : m.d, 0.35f)) return true;
            }

            foreach (var w in Murallas)
                if (InRect(q, w.cx, w.cz, w.sx, w.sz, 0.3f)) return true;
            foreach (Vector2 tower in Torres)
                if (InRect(q, tower.x, tower.y, 3f, 3f, 0.3f)) return true;
            if (InRect(q, TarimaPos.x, TarimaPos.y, 12f, 6f, 0.3f)) return true;
            if (q.y >= RioZ0 - 0.5f && q.y <= RioZ1 + 0.5f) return true;
            return Mathf.Abs(q.x) <= 3.2f && q.y >= PuenteZ0 - 0.2f && q.y <= PuenteZ1 + 0.2f;
        }

        /// <summary>
        /// Un tramo seguido de borde. Cada muestra es un punto de la orilla y la normal hacia dentro del suelo. Arma una
        /// banda ondulada que se mete de 8 a 45 cm en el suelo (se afina hasta cero en las puntas) y le pone hojitas en punta.
        /// </summary>
        private static void FringeRun(List<(Vector2 p, Vector2 n)> pts, float top, MapRng rng, FringeBuilder mesh)
        {
            int n = pts.Count;
            if (n < 3) return;
            float y = top + FringeLift;
            var noise = new MapNoise(rng);
            float phase = rng.Next() * 50f;
            float length = (n - 1) * FringeStep;
            var inner = new float[n];
            for (int i = 0; i < n; i++)
            {
                float s = i * FringeStep;
                float d = 0.08f + 0.26f * noise.At(phase + s / 0.8f) + 0.11f * noise.At(phase * 1.7f + s / 0.31f);
                inner[i] = d * Mathf.Clamp01(Mathf.Min(s, length - s) / 0.6f);
            }

            for (int i = 0; i < n - 1; i++)
            {
                (Vector2 p0, Vector2 n0) = pts[i];
                (Vector2 p1, Vector2 n1) = pts[i + 1];
                Vector2 a = p0 - n0 * FringeOver, b = p1 - n1 * FringeOver;
                Vector2 c = p1 + n1 * inner[i + 1], d = p0 + n0 * inner[i];
                mesh.Add(a, d, c, y);
                mesh.Add(a, c, b, y);
            }

            for (int i = 1; i < n - 1; i++)
            {
                if (inner[i] < 0.06f || rng.Next() > 0.78f) continue;
                (Vector2 p, Vector2 nin) = pts[i];
                var along = new Vector2(-nin.y, nin.x);
                float w = 0.07f + 0.11f * rng.Next();
                float tip = inner[i] + 0.07f + 0.24f * rng.Next() * rng.Next() * 2f;
                float lean = (rng.Next() - 0.5f) * 0.24f;
                float shift = (rng.Next() - 0.5f) * FringeStep * 0.8f;
                Vector2 origin = p + along * shift;
                Vector2 a = origin + along * -w + nin * (inner[i] - 0.05f);
                Vector2 b = origin + along * w + nin * (inner[i] - 0.05f);
                Vector2 c = origin + along * lean + nin * tip;
                mesh.Add(a, b, c, y);
            }
        }

        /// <summary>Recorre un borde muestreado y arma un fleco en cada tramo donde afuera hay pasto libre.</summary>
        private static void FringeWalk(List<(Vector2 p, Vector2 n)> samples, float top, string skip, MapRng rng, FringeBuilder mesh,
            List<(Vector2 p, Vector2 t)> line)
        {
            var run = new List<(Vector2 p, Vector2 n)>();
            foreach ((Vector2 p, Vector2 nin) in samples)
            {
                Vector2 q = p - nin * 0.30f;   // 30 cm hacia fuera
                if (!Paved(q, skip, line) && !Blocked(q) && !Blocked(p))
                {
                    run.Add((p, nin));
                    continue;
                }

                FringeRun(run, top, rng, mesh);
                run.Clear();
            }

            FringeRun(run, top, rng, mesh);
        }

        private static List<(Vector2 p, Vector2 n)> EdgeSamples(Vector2 a, Vector2 b, Vector2 inward)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / FringeStep));
            var list = new List<(Vector2 p, Vector2 n)>(n + 1);
            for (int i = 0; i <= n; i++)
                list.Add((new Vector2(a.x + (b.x - a.x) * i / n, a.y + (b.y - a.y) * i / n), inward));
            return list;
        }

        /// <summary>Bordes de todos los suelos de la tabla Floors, de la gran plaza y de los dos lados del camino.</summary>
        private static Mesh FringeMeshOf(List<(Vector2 p, Vector2 t)> line)
        {
            var rng = new MapRng(Seed + 7);
            var mesh = new FringeBuilder(TerrainParts[0].z0);
            foreach (var f in Floors)
            {
                if (f.name == "A_Puerta") continue;   // queda bajo el camino, entre las torres
                Vector2 sw = new Vector2(f.x0, f.z0), se = new Vector2(f.x1, f.z0), ne = new Vector2(f.x1, f.z1), nw = new Vector2(f.x0, f.z1);
                FringeWalk(EdgeSamples(sw, se, new Vector2(0f, 1f)), f.top, f.name, rng, mesh, line);    // orilla sur: el suelo queda hacia +z
                FringeWalk(EdgeSamples(se, ne, new Vector2(-1f, 0f)), f.top, f.name, rng, mesh, line);   // este
                FringeWalk(EdgeSamples(ne, nw, new Vector2(0f, -1f)), f.top, f.name, rng, mesh, line);   // norte
                FringeWalk(EdgeSamples(nw, sw, new Vector2(1f, 0f)), f.top, f.name, rng, mesh, line);    // oeste
            }

            int count = Mathf.RoundToInt(2f * Mathf.PI * PlazaRadius / FringeStep);
            var circle = new List<(Vector2 p, Vector2 n)>(count + 1);
            for (int i = 0; i <= count; i++)
            {
                float a = 2f * Mathf.PI * i / count;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                circle.Add((PlazaCenter + d * PlazaRadius, -d));
            }

            FringeWalk(circle, PlazaTop, PlazaKey, rng, mesh, line);

            // Los dos lados del camino, remuestreados cada FringeStep, solo donde la cámara los puede ver.
            float half = CaminoAncho / 2f;
            foreach (float side in new[] { 1f, -1f })
            {
                var samples = new List<(Vector2 p, Vector2 n)>();
                float carry = 0f;
                for (int i = 0; i < line.Count - 1; i++)
                {
                    (Vector2 p0, Vector2 t0) = line[i];
                    (Vector2 p1, Vector2 t1) = line[i + 1];
                    Vector2 e0 = p0 + Left(t0) * (side * half), e1 = p1 + Left(t1) * (side * half);
                    float seg = Vector2.Distance(e0, e1);
                    if (seg < 1e-5f) continue;
                    float s = carry;
                    while (s < seg)
                    {
                        float k = s / seg;
                        Vector2 t = (t0 + (t1 - t0) * k).normalized;
                        Vector2 e = e0 + (e1 - e0) * k;
                        if (e.y >= FringeSouthZ && e.y <= FringeGateZ) samples.Add((e, Left(t) * -side));
                        s += FringeStep;
                    }

                    carry = s - seg;
                }

                FringeWalk(samples, RoadTop, RoadKey, rng, mesh, line);
            }

            return mesh.ToMesh("N1_" + FringeName);
        }

        // ---------------------------------------------------------------- Mallas, murallas, casas, cámara y madera

        /// <summary>Guarda la malla como asset reutilizando el que ya exista (mismo GUID: la escena no pierde la referencia).</summary>
        private static Mesh SaveMapMesh(Mesh mesh)
        {
            SetupUtils.EnsureFolder(MapMeshFolder);
            string path = $"{MapMeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>
        /// Sube SideWallLift los módulos del kit de las murallas laterales (las largas en z): en las esquinas se cruzan con
        /// las del norte y el sur, y con las tapas a la misma altura la esquina parpadeaba.
        /// </summary>
        private static int LiftSideWalls(Transform gen)
        {
            int moved = 0;
            foreach (var w in Murallas)
            {
                if (w.sz <= w.sx) continue;
                Transform visual = gen.Find($"Muralla/{w.name}/Visual");
                if (visual == null) continue;   // todavía sin vestir: KitBuilder.TileWall los pone ya subidos
                foreach (Transform module in visual)
                {
                    Vector3 p = module.localPosition;
                    if (Mathf.Abs(p.y - SideWallLift) < 1e-5f) continue;
                    p.y = SideWallLift;
                    module.localPosition = p;
                    moved++;
                }
            }

            return moved;
        }

        /// <summary>Pone las casas de NudgedHouses en la posición de la tabla Casas (por si la escena es anterior al retoque).</summary>
        private static int NudgeHouses(Transform gen)
        {
            var counters = new Dictionary<string, int>();
            int moved = 0;
            foreach (var c in Casas)
            {
                counters[c.letter] = counters.TryGetValue(c.letter, out int n) ? n + 1 : 1;
                string name = $"Casa_{c.letter}_{counters[c.letter]}";
                if (System.Array.IndexOf(NudgedHouses, name) < 0) continue;
                Transform house = gen.Find($"Casas/{name}");
                if (house == null) continue;
                Vector3 p = house.position;
                if (Mathf.Abs(p.x - c.x) < 1e-4f && Mathf.Abs(p.z - c.z) < 1e-4f) continue;
                p.x = c.x;
                p.z = c.z;
                house.position = p;
                moved++;
            }

            return moved;
        }

        /// <summary>
        /// SMAA de calidad alta en las cámaras base de la escena. Es un ajuste de la cámara (se guarda con la escena), no del
        /// asset de URP. Necesita el posprocesado de la cámara encendido, que es como está la del juego.
        /// </summary>
        private static int ApplyAntialiasing()
        {
            int count = 0;
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam.targetTexture != null) continue;   // cámaras que pintan a una textura (no la del juego)
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data == null || data.renderType != CameraRenderType.Base) continue;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                EditorUtility.SetDirty(data);
                if (!data.renderPostProcessing)
                    Debug.LogWarning($"[{Tag}] La cámara '{cam.name}' tiene el posprocesado apagado: el SMAA no se verá hasta encenderlo.", cam);
                count++;
            }

            return count;
        }

        /// <summary>Veta de madera (casi blanca, multiplica el color del material) en las vigas, marcos y puertas del kit.</summary>
        private static int ApplyWoodGrain()
        {
            var grain = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/madera_vetas.png");
            if (grain == null)
            {
                Debug.LogWarning($"[{Tag}] Falta {TexFolder}/madera_vetas.png: la madera del kit se queda de color liso.");
                return 0;
            }

            int count = 0;
            Vector2 tiling = Vector2.one / WoodGrainMeters;
            foreach (string name in WoodGrainMats)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{KitMatFolder}/{name}.mat");
                if (m == null) continue;   // el kit todavía no creó sus materiales (Kit > 1)
                foreach (string property in new[] { "_BaseMap", "_MainTex" })
                {
                    if (!m.HasProperty(property)) continue;
                    m.SetTexture(property, grain);
                    m.SetTextureScale(property, tiling);
                }

                EditorUtility.SetDirty(m);
                count++;
            }

            return count;
        }
    }
}
