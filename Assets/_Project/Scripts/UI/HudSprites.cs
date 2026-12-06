using System;
using UnityEngine;

namespace TheLastBeat.UI
{
    /// <summary>
    /// Sprites sencillos generados por código para el HUD, así no hace falta ningún asset de imagen para las formas: se crean
    /// una vez y se reutilizan. Los bordes van suavizados (antialiasing por distancia al borde o por supermuestreo).
    ///  · Square, Circle y Ring: los de siempre (tarea 34).
    ///  · Rounded: rectángulo redondeado 9-slice de radio 16; con Image.pixelsPerUnitMultiplier = 16 / radio se usa con
    ///    cualquier radio (HudKit.Rounded lo hace solo).
    ///  · Plate: placa del HUD nuevo (tarea 117): madera oscura translúcida con un filete dorado de 1 px y radio 12, 9-slice.
    ///  · IconMask: cuadrado redondeado simple (no 9-slice) con la misma curva que los íconos; sirve para la recarga radial.
    ///  · Glow y SoftCircle: halos suaves para "recién lista", "lanzando" y la canción sonando.
    ///  · ThinRing, Diamond, DiamondOutline y Note: el filete del minimapa, las zonas liberadas y la nota de "potenciado".
    /// </summary>
    public static class HudSprites
    {
        /// <summary>Radio en píxeles del sprite Rounded (con multiplicador 1 el radio en el Canvas es este).</summary>
        public const float RoundedRadius = 16f;

        private static Sprite square, circle, ring, rounded, plate, iconMask, glow, softCircle, thinRing, diamond, diamondOutline, note;

        public static Sprite Square => square != null ? square : square = Make(8, (x, y, r) => 1f);

        public static Sprite Circle => circle != null ? circle : circle = Make(128, (x, y, r) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01(r - d + 0.5f);
        });

        /// <summary>Anillo grueso: sirve de aura alrededor del icono de la canción.</summary>
        public static Sprite Ring => ring != null ? ring : ring = Make(128, (x, y, r) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float outer = Mathf.Clamp01(r - d + 0.5f);
            float inner = Mathf.Clamp01(r * 0.86f - d + 0.5f);
            return outer * (1f - inner);
        });

        /// <summary>Anillo fino (3 px sobre 256): el filete dorado del minimapa.</summary>
        public static Sprite ThinRing => thinRing != null ? thinRing : thinRing = Make(256, (x, y, r) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float outer = Mathf.Clamp01(r - d + 0.5f);
            float inner = Mathf.Clamp01(r - 3f - d + 0.5f);
            return outer * (1f - inner);
        });

        /// <summary>Rectángulo redondeado blanco, 9-slice, radio 16.</summary>
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeColored(48, 16f, (px, py, size) =>
        {
            float d = RoundedDistance(px, py, size, RoundedRadius);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
        });

        /// <summary>Placa del HUD: relleno #1E1208 al 80 % y filete #E7C14B al 50 % de 1 px, radio 12, 9-slice.</summary>
        public static Sprite Plate => plate != null ? plate : plate = MakeColored(48, 13f, (px, py, size) =>
        {
            const float radius = 12f;
            float d = RoundedDistance(px, py, size, radius);
            float coverage = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(d + 1.5f); // 1 en el último píxel del borde, 0 hacia dentro
            var fill = new Color(30f / 255f, 18f / 255f, 8f / 255f, 0.8f);
            var gold = new Color(231f / 255f, 193f / 255f, 75f / 255f, 0.5f);
            Color c = Color.Lerp(fill, gold, rim);
            c.a *= coverage;
            return c;
        });

        /// <summary>Cuadrado redondeado (radio 14,5 % del lado) para la recarga radial sobre los íconos.</summary>
        public static Sprite IconMask => iconMask != null ? iconMask : iconMask = MakeColored(128, 0f, (px, py, size) =>
        {
            float d = RoundedDistance(px, py, size, size * 0.145f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
        });

        /// <summary>Halo suave alrededor de un cuadrado redondeado, 9-slice (se pone detrás de la ranura, 12 px más grande por lado).</summary>
        public static Sprite Glow => glow != null ? glow : glow = MakeColored(64, 24f, (px, py, size) =>
        {
            // Distancia al rectángulo interior (12 px hacia dentro del borde del sprite).
            float d = RoundedDistance(px - 12f, py - 12f, size - 24f, 6f);
            float a = d <= 0f ? 1f : Mathf.Clamp01(1f - d / 12f);
            return new Color(1f, 1f, 1f, a * a);
        });

        /// <summary>Círculo de borde muy suave: aura de los retratos y de la insignia de la canción.</summary>
        public static Sprite SoftCircle => softCircle != null ? softCircle : softCircle = Make(128, (x, y, r) =>
        {
            float d = Mathf.Sqrt(x * x + y * y) / r;
            float a = Mathf.Clamp01((1f - d) / 0.45f);
            return a * a;
        });

        /// <summary>Rombo relleno (zona liberada).</summary>
        public static Sprite Diamond => diamond != null ? diamond : diamond = Make(32, (x, y, r) =>
        {
            float d = (Mathf.Abs(x) + Mathf.Abs(y) - r) * 0.7071f;
            return Mathf.Clamp01(0.5f - d);
        });

        /// <summary>Rombo hueco con borde de 3 px sobre 32 (zona pendiente).</summary>
        public static Sprite DiamondOutline => diamondOutline != null ? diamondOutline : diamondOutline = Make(32, (x, y, r) =>
        {
            float d = (Mathf.Abs(x) + Mathf.Abs(y) - r) * 0.7071f;
            float outer = Mathf.Clamp01(0.5f - d);
            float inner = Mathf.Clamp01(0.5f - (d + 3f));
            return outer * (1f - inner);
        });

        /// <summary>Corchea doble (♫) para el aviso de "potenciado" por la canción.</summary>
        public static Sprite Note => note != null ? note : note = MakeShape(48, (u, v) =>
        {
            // Coordenadas de -1 a 1, y hacia arriba.
            bool headA = Ellipse(u + 0.48f, v + 0.62f, 0.3f, 0.22f);
            bool headB = Ellipse(u - 0.52f, v + 0.42f, 0.3f, 0.22f);
            bool stemA = u > -0.3f && u < -0.18f && v > -0.6f && v < 0.72f;
            bool stemB = u > 0.7f && u < 0.82f && v > -0.4f && v < 0.92f;
            float beamY = 0.72f + (u + 0.3f) * (0.2f / 1.12f);
            bool beam = u > -0.3f && u < 0.82f && v > beamY - 0.2f && v < beamY;
            return headA || headB || stemA || stemB || beam;
        });

        private static bool Ellipse(float x, float y, float rx, float ry) => (x * x) / (rx * rx) + (y * y) / (ry * ry) <= 1f;

        /// <summary>Distancia con signo al borde de un cuadrado redondeado de lado size (negativa dentro), en píxeles.</summary>
        private static float RoundedDistance(float px, float py, float size, float radius)
        {
            float half = size * 0.5f;
            float qx = Mathf.Abs(px - half) - (half - radius);
            float qy = Mathf.Abs(py - half) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        private static Sprite Make(int size, Func<float, float, float, float> alpha)
        {
            var texture = NewTexture(size);
            float radius = size * 0.5f - 1f;
            float center = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    byte a = (byte)(Mathf.Clamp01(alpha(x - center, y - center, radius)) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Sprite con color por píxel (se evalúa en el centro de cada píxel). border > 0 = 9-slice con ese borde.</summary>
        private static Sprite MakeColored(int size, float border, Func<float, float, float, Color> pixel)
        {
            var texture = NewTexture(size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = pixel(x + 0.5f, y + 0.5f, size);

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        /// <summary>Figura blanca con supermuestreo 4x4; la función recibe coordenadas de -1 a 1 (y hacia arriba).</summary>
        private static Sprite MakeShape(int size, Func<float, float, bool> inside)
        {
            const int ss = 4;
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f;
                            float v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                            if (inside(u, v)) hits++;
                        }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D NewTexture(int size) => new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
    }
}
