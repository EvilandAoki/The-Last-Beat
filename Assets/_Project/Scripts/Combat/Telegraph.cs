using System.Collections.Generic;
using TheLastBeat.Core;
using UnityEngine;

namespace TheLastBeat.Combat
{
    /// <summary>
    /// Avisos de ataque en el suelo (tarea 121, A1 de la línea B): dibujan la zona de un ataque y la llenan durante el tiempo de aviso,
    /// para que el jugador sepa dónde no estar. Cuatro formas, una llamada por forma (docs/INTEGRACION.md, sección 7):
    ///
    ///   Telegraph.Circle(posición, radio, segundos)                     Lluvia de flechas, Mazazo, Salto
    ///   Telegraph.Line(origen, dirección, largo, ancho, segundos)       Flecha apuntada, Arremetida, Lanzada
    ///   Telegraph.Cone(origen, dirección, radio, ángulo, segundos)      Barrido (media luna)
    ///   Telegraph.Ring(centro, radioFinal, segundos)                    Orden de silencio (anillo que crece)
    ///
    /// Cada una devuelve el aviso encendido, que se apaga solo al llenarse; Cancel() lo apaga antes (si el ataque se interrumpe).
    /// El aviso tiene tres capas: el área en rojo oscuro, el relleno rojo que crece hasta el borde y destella justo antes del golpe, y
    /// un borde fino que marca el límite exacto desde el primer instante. Se apoya en el suelo que haya debajo (empedrado, pasto,
    /// tierra, el puente), sale de un pool y no reserva memoria en combate: las mallas y los materiales son compartidos y el borde
    /// de cada aviso reescribe su propia malla.
    ///
    /// Materiales: Resources/Avisos (Aviso_Area, Aviso_Relleno, Aviso_Borde y Aviso_Destello). La línea C (#116) los puede editar
    /// o reemplazar por otros con el mismo nombre sin tocar código; si falta alguno se usa un rojo plano.
    /// </summary>
    public static class Telegraph
    {
        public const string ResourcesFolder = "Avisos";
        public const string AreaMaterialName = "Aviso_Area";
        public const string FillMaterialName = "Aviso_Relleno";
        public const string EdgeMaterialName = "Aviso_Borde";
        public const string FlashMaterialName = "Aviso_Destello";

        public static readonly Color AreaColor = new Color(0.30f, 0.03f, 0.02f);
        public static readonly Color FillColor = new Color(1f, 0.16f, 0.08f);
        public static readonly Color EdgeColor = new Color(1f, 0.5f, 0.32f);
        public static readonly Color FlashColor = new Color(1f, 0.9f, 0.7f);

        /// <summary>Ancho del borde en metros: el mismo en todas las formas y tamaños.</summary>
        public const float EdgeWidth = 0.12f;

        /// <summary>Segundos finales en los que el relleno destella: el golpe va a caer.</summary>
        public const float FlashSeconds = 0.12f;

        // Altura sobre el suelo: los suelos del nivel quedan 1 a 2 cm sobre el terreno y el aviso va encima sin parpadear.
        private const float Lift = 0.03f;

        private static readonly Stack<TelegraphShape> pool = new Stack<TelegraphShape>();
        private static readonly List<TelegraphShape> active = new List<TelegraphShape>(16);
        private static readonly Dictionary<int, Mesh> sectors = new Dictionary<int, Mesh>();
        private static Mesh disc, band, strip;
        private static Material area, fill, edge, flash;
        private static int groundMask = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            active.Clear();
            sectors.Clear();
            disc = band = strip = null;
            area = fill = edge = flash = null;
            groundMask = -1;
        }

        /// <summary>Avisos encendidos ahora (para pruebas y depuración).</summary>
        public static int ActiveCount
        {
            get
            {
                for (int i = active.Count - 1; i >= 0; i--)
                    if (active[i] == null) active.RemoveAt(i); // destruido al recargar la escena
                return active.Count;
            }
        }

        /// <summary>Círculo de radius metros centrado en position, que se llena desde el centro en seconds.</summary>
        public static TelegraphShape Circle(Vector3 position, float radius, float seconds)
        {
            radius = Mathf.Max(0.1f, radius);
            return Spawn(TelegraphShape.Kind.Circle, Disc(), Disc(), position, Quaternion.identity, new Vector3(radius, 1f, radius), 360f, seconds);
        }

        /// <summary>Línea desde origin hacia direction, de length por width, que se llena a lo largo.</summary>
        public static TelegraphShape Line(Vector3 origin, Vector3 direction, float length, float width, float seconds)
        {
            var size = new Vector3(Mathf.Max(0.1f, width), 1f, Mathf.Max(0.1f, length));
            return Spawn(TelegraphShape.Kind.Line, Strip(), Strip(), origin, Facing(direction), size, 0f, seconds);
        }

        /// <summary>Media luna (sector) de radius metros y angle grados, abierta hacia direction, que se llena desde el centro.</summary>
        public static TelegraphShape Cone(Vector3 origin, Vector3 direction, float radius, float angle, float seconds)
        {
            radius = Mathf.Max(0.1f, radius);
            angle = Mathf.Clamp(angle, 10f, 360f);
            Mesh mesh = angle >= 359.5f ? Disc() : Sector(angle);
            return Spawn(TelegraphShape.Kind.Cone, mesh, mesh, origin, Facing(direction), new Vector3(radius, 1f, radius), angle, seconds);
        }

        /// <summary>Anillo que crece desde el centro hasta finalRadius en seconds; el borde marca hasta dónde llega.</summary>
        public static TelegraphShape Ring(Vector3 center, float finalRadius, float seconds)
        {
            finalRadius = Mathf.Max(0.1f, finalRadius);
            return Spawn(TelegraphShape.Kind.Ring, null, Band(), center, Quaternion.identity, new Vector3(finalRadius, 1f, finalRadius), 360f, seconds);
        }

        /// <summary>Crea de antemano hasta count avisos (apagados), las mallas y los materiales, para no hacerlo en combate.</summary>
        public static void Prewarm(int count)
        {
            Disc();
            Strip();
            Band();
            Sector(180f);
            LoadMaterials();
            for (int i = PoolUtil.LiveCount(pool); i < count; i++)
            {
                TelegraphShape shape = TelegraphShape.Create();
                shape.gameObject.SetActive(false);
                pool.Push(shape);
            }
        }

        /// <summary>Apaga todos los avisos encendidos (al reiniciar el nivel, por ejemplo).</summary>
        public static void CancelAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (i >= active.Count) continue;
                TelegraphShape shape = active[i];
                if (shape != null) shape.Cancel();
                else active.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- Pool

        private static TelegraphShape Spawn(TelegraphShape.Kind kind, Mesh areaMesh, Mesh fillMesh, Vector3 position, Quaternion rotation,
                                            Vector3 size, float angle, float seconds)
        {
            LoadMaterials();
            TelegraphShape shape = PoolUtil.PopLive(pool) ?? TelegraphShape.Create();
            position.y = GroundHeight(position) + Lift;
            shape.Show(kind, areaMesh, fillMesh, position, rotation, size, angle, Mathf.Max(0.05f, seconds), area, fill, edge, flash);
            active.Add(shape);
            return shape;
        }

        internal static void Release(TelegraphShape shape)
        {
            active.Remove(shape);
            pool.Push(shape);
        }

        /// <summary>Altura del suelo bajo un punto: el aviso se apoya en lo que haya (calle, pasto, puente) y no en el pie del atacante.</summary>
        private static float GroundHeight(Vector3 point)
        {
            if (groundMask < 0) groundMask = GameLayers.ObstacleMask;
            // Desde poco más arriba del pie: así no cae sobre un muro o un tejado que tenga encima.
            var from = new Vector3(point.x, point.y + 0.6f, point.z);
            return Physics.Raycast(from, Vector3.down, out RaycastHit hit, 2f, groundMask, QueryTriggerInteraction.Ignore) ? hit.point.y : point.y;
        }

        private static Quaternion Facing(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 0.0001f ? Quaternion.identity : Quaternion.LookRotation(direction.normalized);
        }

        // ---------------------------------------------------------------- Materiales

        private static void LoadMaterials()
        {
            if (area == null) area = LoadMaterial(AreaMaterialName, AreaColor);
            if (fill == null) fill = LoadMaterial(FillMaterialName, FillColor);
            if (edge == null) edge = LoadMaterial(EdgeMaterialName, EdgeColor);
            if (flash == null) flash = LoadMaterial(FlashMaterialName, FlashColor);
        }

        private static Material LoadMaterial(string name, Color fallback)
        {
            var material = Resources.Load<Material>(ResourcesFolder + "/" + name);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            material = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave, color = fallback };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", fallback);
            return material;
        }

        // ---------------------------------------------------------------- Mallas unitarias compartidas

        private static Mesh Disc() => disc != null ? disc : disc = BuildFan(360f, 48, "AvisoCirculo");

        private static Mesh Sector(float angle)
        {
            int key = Mathf.RoundToInt(angle);
            if (!sectors.TryGetValue(key, out Mesh mesh) || mesh == null) sectors[key] = mesh = BuildFan(key, 24, "AvisoMediaLuna");
            return mesh;
        }

        // Abanico de radio 1 abierto hacia +Z.
        private static Mesh BuildFan(float angle, int segments, string name)
        {
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            float start = -angle * 0.5f * Mathf.Deg2Rad;
            float step = angle * Mathf.Deg2Rad / segments;
            for (int i = 0; i <= segments; i++)
            {
                float a = start + step * i;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (i == 0) continue;
                int t = (i - 1) * 3;
                triangles[t] = 0;       // en sentido horario visto desde arriba: si no, la cámara cenital no lo ve
                triangles[t + 1] = i;
                triangles[t + 2] = i + 1;
            }

            return MakeMesh(name, vertices, triangles);
        }

        // Anillo de radio 1 y grosor 0,14 (el relleno de la Orden de silencio).
        private static Mesh Band()
        {
            if (band != null) return band;
            const int segments = 48;
            const float inner = 0.86f;
            var vertices = new Vector3[(segments + 1) * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                vertices[i * 2] = dir;
                vertices[i * 2 + 1] = dir * inner;
                if (i == 0) continue;
                int o = i * 2, t = (i - 1) * 6;
                triangles[t] = o - 2; triangles[t + 1] = o; triangles[t + 2] = o - 1;
                triangles[t + 3] = o - 1; triangles[t + 4] = o; triangles[t + 5] = o + 1;
            }

            return band = MakeMesh("AvisoAnillo", vertices, triangles);
        }

        // Rectángulo de ancho 1 centrado en X y largo 1 hacia +Z desde el origen.
        private static Mesh Strip()
        {
            if (strip != null) return strip;
            var vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f) };
            return strip = MakeMesh("AvisoLinea", vertices, new[] { 0, 2, 1, 1, 2, 3 });
        }

        private static Mesh MakeMesh(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
