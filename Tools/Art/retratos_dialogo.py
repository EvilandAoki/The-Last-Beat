"""Retratos de los cuadros de diálogo, sin el halo blanco (tareas 122 y 69).

Los PNG de Art/UI/Personajes guardan blanco en los píxeles transparentes y un borde blanco del recorte: al achicarse en el
cuadro de diálogo, Unity mezcla ese blanco con el borde del dibujo y sale un halo. El arte de Varkas y de la aldeana
(Art/ConceptArt) ni siquiera tiene transparencia: es fondo blanco, y Varkas lleva la alabarda al lado.

Este script deja en Art/UI/Retratos una copia limpia de cada uno, con el nombre que usa la columna «Retrato» de
docs/DIALOGOS.md (Teniente = Varkas, Habitante = la aldeana):
  1. fondo blanco → transparente (el conectado con el borde de la imagen) y también los huecos de fondo encerrados: manchas
     de blanco puro de 60 px o más y al menos 5 × 5 (debajo del pelo de Lira, entre los brazos y el cuerpo de Brasa); los
     brillos finos (1 px de ancho) se quedan;
  2. borde blanquecino pegado a lo transparente → fuera (3 px como mucho);
  3. el borde que queda se suaviza estimando cuánto blanco tenía mezclado;
  4. el color se extiende a los píxeles transparentes, así el filtrado y los mipmaps no traen blanco.
Los originales de Kevin no se tocan. Uso: python3 Tools/Art/retratos_dialogo.py [--hoja salida.jpg]
"""
import os
import sys
from collections import deque

import numpy as np
from PIL import Image

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = "Assets/_Project/Art/UI/Retratos"
# nombre de salida, origen, solo la pieza más grande (quita objetos sueltos, como la alabarda de Varkas)
SOURCES = [
    ("Caballero", "Assets/_Project/Art/UI/Personajes/Caballero.png", False),
    ("Bardo", "Assets/_Project/Art/UI/Personajes/Bardo.png", False),
    ("Bruja", "Assets/_Project/Art/UI/Personajes/Bruja.png", False),
    ("DemonioTanque", "Assets/_Project/Art/UI/Personajes/DemonioTanque.png", False),
    # La alabarda va al lado, sin tocarlo: cortar con una línea le cortaba la hombrera, así que se queda la pieza más grande.
    ("Teniente", "Assets/_Project/Art/ConceptArt/Enemies/Varkas/Varkas.png", True),
    ("Habitante", "Assets/_Project/Art/ConceptArt/Neutral/Aldeana/Aldeana.png", False),
]


def neighbors_any(mask):
    """True donde algún vecino (8) es True."""
    p = np.pad(mask, 1)
    out = np.zeros_like(mask)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dy or dx:
                out |= p[1 + dy:p.shape[0] - 1 + dy, 1 + dx:p.shape[1] - 1 + dx]
    return out


def white_background(rgb):
    """Máscara del fondo blanco conectado con el borde de la imagen."""
    h, w, _ = rgb.shape
    white = (rgb.min(axis=2) >= 232) & ((rgb.max(axis=2) - rgb.min(axis=2)) <= 22)
    bg = np.zeros((h, w), bool)
    q = deque((y, x) for y in range(h) for x in (0, w - 1) if white[y, x])
    q.extend((y, x) for x in range(w) for y in (0, h - 1) if white[y, x])
    for y, x in q:
        bg[y, x] = True
    while q:
        y, x = q.popleft()
        for ny, nx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
            if 0 <= ny < h and 0 <= nx < w and white[ny, nx] and not bg[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))
    return bg


def enclosed_white(rgb, a, min_area=60, min_side=5):
    """Huecos de fondo que el recorte dejó blancos y opacos dentro del dibujo (no tocan el borde de la imagen)."""
    h, w = a.shape
    white = (a > 200) & (rgb.min(axis=2) >= 240) & ((rgb.max(axis=2) - rgb.min(axis=2)) <= 14)
    seen = np.zeros_like(white)
    holes = np.zeros_like(white)
    for y, x in zip(*np.where(white)):
        if seen[y, x]:
            continue
        q, pts = deque([(y, x)]), []
        seen[y, x] = True
        while q:
            cy, cx = q.popleft()
            pts.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and white[ny, nx] and not seen[ny, nx]:
                    seen[ny, nx] = True
                    q.append((ny, nx))
        ys, xs = zip(*pts)
        if len(pts) >= min_area and max(ys) - min(ys) + 1 >= min_side and max(xs) - min(xs) + 1 >= min_side:
            holes[tuple(zip(*pts))] = True
    return holes


def fill_colors(rgb, known, steps=24):
    """Extiende el color de los píxeles conocidos a los demás (promedio de vecinos conocidos, por anillos)."""
    rgb = rgb.astype(np.float32)
    known = known.copy()
    for _ in range(steps):
        if known.all():
            break
        p = np.pad(rgb * known[..., None], ((1, 1), (1, 1), (0, 0)))
        k = np.pad(known.astype(np.float32), 1)
        acc = np.zeros_like(rgb)
        cnt = np.zeros(known.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dy or dx:
                    acc += p[1 + dy:p.shape[0] - 1 + dy, 1 + dx:p.shape[1] - 1 + dx]
                    cnt += k[1 + dy:k.shape[0] - 1 + dy, 1 + dx:k.shape[1] - 1 + dx]
        grow = ~known & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        known |= grow
    if not known.all():
        rgb[~known] = rgb[known].mean(axis=0)
    return rgb


def largest_piece(a):
    """Máscara de la pieza visible más grande (8 vecinos)."""
    solid = a > 0
    h, w = solid.shape
    label = np.zeros((h, w), np.int32)
    best, best_size, current = 0, 0, 0
    for y, x in zip(*np.where(solid)):
        if label[y, x]:
            continue
        current += 1
        q, size = deque([(y, x)]), 0
        label[y, x] = current
        while q:
            cy, cx = q.popleft()
            size += 1
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < h and 0 <= nx < w and solid[ny, nx] and not label[ny, nx]:
                        label[ny, nx] = current
                        q.append((ny, nx))
        if size > best_size:
            best, best_size = current, size
    return label == best


def clean(img, keep_largest=False):
    rgba = np.array(img.convert("RGBA")).astype(np.float32)
    rgb, a = rgba[..., :3], rgba[..., 3]
    if img.mode != "RGBA" or a.min() == 255:  # sin transparencia: fondo blanco
        a[white_background(rgb.astype(np.uint8))] = 0
    a[enclosed_white(rgb, a)] = 0

    # Borde blanquecino pegado a lo transparente: fuera, hasta 3 px.
    whitish = (rgb.min(axis=2) > 222) & ((rgb.max(axis=2) - rgb.min(axis=2)) < 28)
    for _ in range(3):
        rim = neighbors_any(a < 32) & (a >= 32) & whitish
        if not rim.any():
            break
        a[rim] = 0

    # Borde que queda (1 px): su color sale del interior y su opacidad de cuánto blanco tenía mezclado.
    solid = a >= 250
    edge = solid & neighbors_any(a < 250)
    interior = solid & ~edge
    fixed = fill_colors(rgb, interior)
    mix = (255.0 - rgb[edge]) / np.maximum(255.0 - fixed[edge], 1.0)
    a[edge] = np.clip(mix.mean(axis=1), 0.0, 1.0) * 255.0 * (a[edge] / 255.0)
    rgb = fixed  # todo píxel no interior toma el color del interior más cercano (sin blanco al filtrar)

    if keep_largest:
        a[~largest_piece(a)] = 0
    out = np.dstack([rgb, a]).clip(0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def head_crop(img):
    """Mismo recorte que DialogueImporter.HeadCrop (para la hoja de muestra)."""
    a = np.array(img)[..., 3] > 25
    ys = np.where(a.any(axis=1))[0]
    top, bottom = ys.min(), ys.max()
    band = max(8, int(round((bottom - top) * 0.32)))
    xs = np.where(a[top:top + band].any(axis=0))[0]
    side = max(band, xs.max() - xs.min()) * 1.08
    cx = (xs.min() + xs.max()) / 2.0
    x0, y0 = int(cx - side / 2), int(top - side * 0.04)
    return img.crop((x0, y0, x0 + int(side), y0 + int(side)))


def main():
    os.makedirs(os.path.join(ROOT, OUT), exist_ok=True)
    tiles = []
    for name, src, keep_largest in SOURCES:
        img = Image.open(os.path.join(ROOT, src))
        out = clean(img, keep_largest)
        # Aire transparente alrededor (15 % del alto): el recorte de la cabeza (DialogueImporter.HeadCrop) se centra en la franja
        # de arriba y, con hombros anchos, se salía de la imagen; como Unity repite la textura, asomaban los pies arriba.
        x0, y0, x1, y1 = out.getbbox()
        pad = int(round((y1 - y0) * 0.15))
        padded = Image.new("RGBA", (x1 - x0 + 2 * pad, y1 - y0 + 2 * pad), (0, 0, 0, 0))
        padded.paste(out.crop((x0, y0, x1, y1)), (pad, pad))
        edge = np.array(padded)
        edge[..., :3] = fill_colors(edge[..., :3], edge[..., 3] >= 250).clip(0, 255).astype(np.uint8)  # sin blanco al filtrar
        out = Image.fromarray(edge, "RGBA")
        out.save(os.path.join(ROOT, OUT, name + ".png"), optimize=True)
        print(f"{name}: {src} -> {OUT}/{name}.png {out.size}")
        tiles.append(head_crop(out))

    if "--hoja" in sys.argv:  # muestra: cada recorte sobre el fondo del cuadro, a 160 px y a 320 px
        path = sys.argv[sys.argv.index("--hoja") + 1]
        sheet = Image.new("RGB", (len(tiles) * 170, 500), (35, 28, 18))
        for i, t in enumerate(tiles):
            for size, y in ((160, 5), (320, 175)):
                s = t.resize((size, size), Image.LANCZOS)
                if size == 320:
                    s = s.crop((80, 0, 240, 320))  # mitad central ampliada para ver el borde del pelo
                sheet.paste(s, (i * 170 + 5, y), s)
        sheet.save(path, quality=88)
        print("hoja:", path)


if __name__ == "__main__":
    main()
