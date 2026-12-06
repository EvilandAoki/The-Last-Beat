"""Adornos del menú principal: la estrella que separa los controles, la línea dorada del pie y el
resplandor que aparece detrás del botón resaltado.

Solo necesita Pillow (no usa rsvg-convert). Escribe en Assets/_Project/Art/UI/Menu:
  estrella_menu.png  96 x 96
  linea_pie.png      360 x 28   (el rombo queda a la derecha; para el otro lado se voltea en Unity)
  brillo_boton.png   640 x 200

Uso, desde la raíz del repo:  python Tools/Art/menu_ornaments.py
Para escribir en otra copia:  TLB_REPO=/ruta/a/otra/copia python Tools/Art/menu_ornaments.py
"""
import math
import os
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

REPO = Path(os.environ.get("TLB_REPO", Path(__file__).resolve().parents[2]))
OUT = REPO / "Assets/_Project/Art/UI/Menu"
SS = 4  # se dibuja 4 veces más grande y se reduce: bordes suaves sin dientes

GOLD_LIGHT = (255, 244, 200)
GOLD = (250, 200, 80)
AMBER = (224, 140, 34)
DARK = (120, 62, 14)


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def radial(size, center, radius, inner, outer):
    """Degradado circular: inner en el centro, outer a partir de radius."""
    w, h = size
    img = Image.new("RGB", size, outer)
    px = img.load()
    for y in range(h):
        for x in range(w):
            t = min(1.0, math.hypot(x - center[0], y - center[1]) / radius)
            px[x, y] = lerp(inner, outer, t * t)
    return img


def star_points(cx, cy, outer, inner):
    """Estrella de cuatro puntas: una punta en cada eje y una entrada en cada diagonal."""
    pts = []
    for i in range(8):
        r = outer if i % 2 == 0 else inner
        a = math.radians(i * 45 - 90)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def finish(big, size, name):
    out = big.resize(size, Image.LANCZOS)
    path = OUT / name
    out.save(path)
    print(f"{name}: {size[0]} x {size[1]}")


def star():
    size = 96
    s = size * SS
    c = s / 2
    shape = Image.new("L", (s, s), 0)
    ImageDraw.Draw(shape).polygon(star_points(c, c, s * 0.40, s * 0.085), fill=255)
    edge = Image.new("L", (s, s), 0)
    ImageDraw.Draw(edge).polygon(star_points(c, c, s * 0.43, s * 0.105), fill=255)

    big = Image.new("RGBA", (s, s), AMBER + (0,))  # transparente pero ámbar: el filtrado no deja un filo oscuro
    # Resplandor ámbar alrededor.
    glow = edge.filter(ImageFilter.GaussianBlur(s * 0.045)).point(lambda v: int(v * 0.75))
    big.paste(Image.new("RGB", (s, s), AMBER), (0, 0), glow)
    # Filete oscuro y, encima, el oro con el centro más claro.
    big.paste(Image.new("RGB", (s, s), DARK), (0, 0), edge)
    big.paste(radial((s, s), (c, c), s * 0.34, GOLD_LIGHT, GOLD), (0, 0), shape)
    # Brillo: una estrella más pequeña y casi blanca en el centro.
    core = Image.new("L", (s, s), 0)
    ImageDraw.Draw(core).polygon(star_points(c, c, s * 0.20, s * 0.04), fill=255)
    core = core.filter(ImageFilter.GaussianBlur(s * 0.01))
    big.paste(Image.new("RGB", (s, s), (255, 252, 235)), (0, 0), core)
    finish(big, (size, size), "estrella_menu.png")


def line():
    w, h = 360, 28
    W, H = w * SS, h * SS
    cy = H / 2
    tip = W - 6 * SS            # punta derecha del rombo
    rhombus_w, rhombus_h = 30 * SS, 16 * SS
    start = tip - rhombus_w     # donde la línea toca el rombo

    shape = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(shape)
    # La línea se afina hacia la izquierda.
    d.polygon([(4 * SS, cy - 0.5 * SS), (start + 4 * SS, cy - 1.7 * SS), (start + 4 * SS, cy + 1.7 * SS), (4 * SS, cy + 0.5 * SS)], fill=255)
    # Rombo en el extremo y una cuenta a media línea.
    d.polygon([(start, cy), (start + rhombus_w / 2, cy - rhombus_h / 2), (tip, cy), (start + rhombus_w / 2, cy + rhombus_h / 2)], fill=255)
    bead = W * 0.52
    d.polygon([(bead - 7 * SS, cy), (bead, cy - 4 * SS), (bead + 7 * SS, cy), (bead, cy + 4 * SS)], fill=255)

    # Se desvanece hacia la izquierda.
    fade = Image.new("L", (W, H), 0)
    fpx = fade.load()
    for x in range(W):
        t = min(1.0, max(0.0, (x - 4 * SS) / (W * 0.45)))
        v = int(255 * t)
        for y in range(H):
            fpx[x, y] = v
    alpha = ImageChops.multiply(shape, fade)

    # Oro: más claro arriba y ámbar abajo.
    color = Image.new("RGB", (W, H), GOLD)
    cpx = color.load()
    for y in range(H):
        t = min(1.0, max(0.0, (y - (cy - rhombus_h / 2)) / rhombus_h))
        row = lerp(GOLD_LIGHT, AMBER, t)
        for x in range(W):
            cpx[x, y] = row

    big = Image.new("RGBA", (W, H), AMBER + (0,))
    glow = alpha.filter(ImageFilter.GaussianBlur(3 * SS)).point(lambda v: int(v * 0.6))
    big.paste(Image.new("RGB", (W, H), AMBER), (0, 0), glow)
    big.paste(color, (0, 0), alpha)
    finish(big, (w, h), "linea_pie.png")


def glow():
    w, h = 640, 200
    half = Image.new("L", (w // 2, h // 2), 0)  # el resplandor es difuso: basta dibujarlo a media resolución
    d = ImageDraw.Draw(half)
    d.rounded_rectangle([44, 30, w // 2 - 44, h // 2 - 30], radius=20, fill=255)
    half = half.filter(ImageFilter.GaussianBlur(14)).point(lambda v: int(v * 0.95))
    alpha = half.resize((w, h), Image.BICUBIC)
    out = Image.new("RGB", (w, h), (255, 224, 130)).convert("RGBA")
    out.putalpha(alpha)
    out.save(OUT / "brillo_boton.png")
    print(f"brillo_boton.png: {w} x {h}")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    star()
    line()
    glow()
