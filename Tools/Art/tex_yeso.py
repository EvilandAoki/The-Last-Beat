"""Texturas tileables del nivel: yeso cálido para las paredes y agua del río, con normal maps (1024 x 1024).
Uso: python tex_yeso.py [carpeta_salida]   (sin carpeta escribe en Art/Environment/Pueblo/Textures)

El yeso anterior traía unas grietas largas que se repetían a la vista cada 3 m en todas las fachadas. Ahora el tono
varía poco, lleva marcas de llana muy suaves y solo unas grietas finas y cortas y algunos desconchones.
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw

N = 1024
K = N / 512.0
if len(sys.argv) > 1: OUT = sys.argv[1]
else:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from common import ENV_TEX
    OUT = str(ENV_TEX)
os.makedirs(OUT, exist_ok=True)

def smooth(t): return t * t * t * (t * (t * 6 - 15) + 10)
def vnoise(px, seed, py=None):
    py = py or px
    g = np.random.default_rng(seed).random((py, px)).astype(np.float32)
    cx = np.arange(N) / N * px; cy = np.arange(N) / N * py
    x0 = np.floor(cx).astype(int) % px; x1 = (x0 + 1) % px; fx = smooth(cx - np.floor(cx)).astype(np.float32)[None, :]
    y0 = np.floor(cy).astype(int) % py; y1 = (y0 + 1) % py; fy = smooth(cy - np.floor(cy)).astype(np.float32)[:, None]
    return (g[y0][:, x0] * (1 - fx) + g[y0][:, x1] * fx) * (1 - fy) + (g[y1][:, x0] * (1 - fx) + g[y1][:, x1] * fx) * fy
def fbm(base, octaves, seed):
    out = np.zeros((N, N), np.float32); amp, tot, p = 1.0, 0.0, base
    for o in range(octaves):
        out += amp * vnoise(p, seed + o * 31); tot += amp; amp *= 0.5; p *= 2
    return out / tot
def hexc(h): h = h.lstrip("#"); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255
def normal(h, strength):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength * K
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength * K
    n = np.dstack([-gx, -gy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

# ---------------------------------------------------------------- yeso
big = fbm(2, 3, 5)                                   # manchas grandes, muy suaves
mid = fbm(9, 3, 7)
grain = fbm(48, 3, 9)                                # grano fino
llana = 0.6 * vnoise(5, 11, 26) + 0.4 * vnoise(22, 13, 6)   # pasadas de llana: bandas anchas en las dos direcciones
t = 0.5 + 0.30 * (big - 0.5) + 0.26 * (mid - 0.5) + 0.22 * (grain - 0.5) + 0.16 * (llana - 0.5)
lo, mi, hi = hexc("#CDB487"), hexc("#E6D3A8"), hexc("#F2E5C4")
k = np.clip((t - 0.31) / 0.5, 0, 1)[..., None]
img = np.where(k < 0.5, lo + (mi - lo) * (k * 2), mi + (hi - mi) * ((k - 0.5) * 2))

# Grietas finas y cortas (caminatas al azar) y desconchones, dibujados al doble y reducidos; los que cruzan un borde
# se repiten al otro lado para que no haya costura.
S = 2 * N
mask = Image.new("L", (S, S), 0)
d = ImageDraw.Draw(mask)
r = np.random.default_rng(21)
def wrapped(draw_at, x0, y0, x1, y1, pad):
    for ox in [0] + ([S] if x0 < pad else []) + ([-S] if x1 >= S - pad else []):
        for oy in [0] + ([S] if y0 < pad else []) + ([-S] if y1 >= S - pad else []):
            draw_at(ox, oy)
for _ in range(10):
    x, y = r.random(2) * S
    a = r.random() * 2 * np.pi
    pts = [(x, y)]
    for _s in range(int(8 + r.random() * 14)):
        a += (r.random() - 0.5) * 1.1
        x += np.cos(a) * 14 * K; y += np.sin(a) * 14 * K
        pts.append((x, y))
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    wrapped(lambda ox, oy: d.line([(px + ox, py + oy) for px, py in pts], fill=200, width=2), min(xs), min(ys), max(xs), max(ys), 4)
for _ in range(16):
    x, y = r.random(2) * S
    rad = (3 + r.random() * 6) * K
    blob = [(x + np.cos(q) * rad * (0.6 + 0.6 * r.random()), y + np.sin(q) * rad * (0.6 + 0.6 * r.random())) for q in np.linspace(0, 2 * np.pi, 9)[:-1]]
    wrapped(lambda ox, oy: d.polygon([(px + ox, py + oy) for px, py in blob], fill=255), x - 2 * rad, y - 2 * rad, x + 2 * rad, y + 2 * rad, 2)
crack = np.asarray(mask, dtype=np.float32).reshape(N, 2, N, 2).mean(axis=(1, 3)) / 255.0
img = img * (1 - 0.22 * crack[..., None])
h = 0.6 * grain + 0.25 * mid + 0.15 * llana - 0.5 * crack
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "yeso_pared.png"))
Image.fromarray(normal(h, 2.5)).save(os.path.join(OUT, "yeso_pared_normal.png"))
print("yeso_pared.png + normal ->", OUT)

# ---------------------------------------------------------------- agua del río
w1, w2 = fbm(4, 5, 51), fbm(12, 4, 57)
t = 0.55 * w1 + 0.45 * w2
deep, midc, light = hexc("#3F8FBF"), hexc("#5FB0D8"), hexc("#A9DDF0")
k = np.clip((t - 0.3) / 0.45, 0, 1)[..., None]
img = np.where(k < 0.6, deep + (midc - deep) * (k / 0.6), midc + (light - midc) * ((k - 0.6) / 0.4))
glint = np.clip((1 - np.abs(fbm(8, 3, 63) - 0.5) * 2 - 0.9) / 0.06, 0, 1)
img = img + hexc("#E8F7FF") * (0.55 * glint[..., None])
h = 0.6 * w2 + 0.4 * w1
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "agua_rio.png"))
Image.fromarray(normal(h, 2.0)).save(os.path.join(OUT, "agua_rio_normal.png"))
print("agua_rio.png + normal ->", OUT)
