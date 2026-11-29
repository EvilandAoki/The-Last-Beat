"""Texturas tileables nuevas del nivel: yeso cálido para las paredes (manchas y grietas finas) y agua del río, con normal maps.
Uso: python tex_yeso.py <carpeta_salida>"""
import os, sys
import numpy as np
from PIL import Image

N = 512
OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)

def smooth(t): return t * t * t * (t * (t * 6 - 15) + 10)
def vnoise(period, seed):
    g = np.random.default_rng(seed).random((period, period)).astype(np.float32)
    c = np.arange(N) / N * period
    i0 = np.floor(c).astype(int) % period; i1 = (i0 + 1) % period
    f = smooth(c - np.floor(c)).astype(np.float32)
    a, b, cc, d = g[i0][:, i0], g[i0][:, i1], g[i1][:, i0], g[i1][:, i1]
    fx, fy = f[None, :], f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (cc * (1 - fx) + d * fx) * fy
def fbm(base, octaves, seed):
    out = np.zeros((N, N), np.float32); amp, tot, p = 1.0, 0.0, base
    for o in range(octaves):
        out += amp * vnoise(p, seed + o * 31); tot += amp; amp *= 0.5; p *= 2
    return out / tot
def hexc(h): h = h.lstrip("#"); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255

big = fbm(3, 4, 5)            # manchas grandes
grain = fbm(32, 3, 9)         # grano fino
t = 0.6 * big + 0.4 * grain
lo, mid, hi = hexc("#CDB487"), hexc("#E6D3A8"), hexc("#F2E5C4")
k = np.clip((t - 0.25) / 0.5, 0, 1)[..., None]
img = np.where(k < 0.5, lo + (mid - lo) * (k * 2), mid + (hi - mid) * ((k - 0.5) * 2))
# grietas finas: crestas de un ruido de frecuencia media
ridge = 1 - np.abs(fbm(6, 4, 21) - 0.5) * 2
crack = np.clip((ridge - 0.93) / 0.05, 0, 1) * (fbm(4, 2, 33) > 0.55)
img = img * (1 - 0.35 * crack[..., None])
# leve suciedad hacia abajo no sirve en tileable; se deja uniforme
h = 0.7 * grain + 0.3 * big - 0.6 * crack
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 2.5
gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 2.5
n = np.dstack([-gx, -gy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "yeso_pared.png"))
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(OUT, "yeso_pared_normal.png"))
print("yeso_pared.png + normal ->", OUT)

# ---------------------------------------------------------------- agua del río
w1, w2 = fbm(4, 4, 51), fbm(12, 3, 57)
t = 0.55 * w1 + 0.45 * w2
deep, midc, light = hexc("#3F8FBF"), hexc("#5FB0D8"), hexc("#A9DDF0")
k = np.clip((t - 0.3) / 0.45, 0, 1)[..., None]
img = np.where(k < 0.6, deep + (midc - deep) * (k / 0.6), midc + (light - midc) * ((k - 0.6) / 0.4))
glint = np.clip((1 - np.abs(fbm(8, 3, 63) - 0.5) * 2 - 0.9) / 0.06, 0, 1)
img = img * (1 - 0.0 * glint[..., None]) + hexc("#E8F7FF") * (0.55 * glint[..., None])
h = 0.6 * w2 + 0.4 * w1
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 2.0; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 2.0
n = np.dstack([-gx, -gy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "agua_rio.png"))
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(OUT, "agua_rio_normal.png"))
print("agua_rio.png + normal ->", OUT)
