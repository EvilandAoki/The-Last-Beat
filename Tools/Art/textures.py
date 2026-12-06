"""Seamless (tileable) warm medieval textures + normal maps for URP.

1024 x 1024 (antes 512): a la distancia de la cámara del juego el pasto y la tierra quedaban por debajo de la
resolución de pantalla. Las medidas en píxeles van multiplicadas por K = N / 512, así el dibujo es el mismo que a 512.
El pasto no trae normal map: los suelos del nivel son cajas sin tangentes y el relieve va pintado en el color.
"""
import numpy as np, os
from PIL import Image, ImageDraw

import sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import ENV_TEX
OUTD = str(ENV_TEX)
os.makedirs(OUTD, exist_ok=True)
N = 1024
K = N / 512.0
rng = np.random.default_rng(42)

def hexc(h):
    h = h.lstrip("#"); return np.array([int(h[i:i+2], 16) for i in (0, 2, 4)], dtype=np.float32) / 255.0

def smooth(t): return t*t*t*(t*(t*6-15)+10)

def vnoise(period, seed, n=None):
    n = n or N
    g = np.random.default_rng(seed).random((period, period)).astype(np.float32)
    c = np.arange(n) / n * period
    i0 = np.floor(c).astype(int) % period; i1 = (i0 + 1) % period
    f = smooth(c - np.floor(c)).astype(np.float32)
    # rows then cols (periodic -> seamless)
    a = g[i0][:, i0]; b = g[i0][:, i1]; cc = g[i1][:, i0]; d = g[i1][:, i1]
    fx = f[None, :]; fy = f[:, None]
    top = a*(1-fx) + b*fx; bot = cc*(1-fx) + d*fx
    return top*(1-fy) + bot*fy

def vnoise_xy(px, py, seed):
    """Como vnoise, pero con distinto periodo en x y en y (manchas estiradas que siguen sin costuras)."""
    g = np.random.default_rng(seed).random((py, px)).astype(np.float32)
    cx = np.arange(N) / N * px; cy = np.arange(N) / N * py
    x0 = np.floor(cx).astype(int) % px; x1 = (x0 + 1) % px; fx = smooth(cx - np.floor(cx)).astype(np.float32)[None, :]
    y0 = np.floor(cy).astype(int) % py; y1 = (y0 + 1) % py; fy = smooth(cy - np.floor(cy)).astype(np.float32)[:, None]
    top = g[y0][:, x0] * (1 - fx) + g[y0][:, x1] * fx; bot = g[y1][:, x0] * (1 - fx) + g[y1][:, x1] * fx
    return top * (1 - fy) + bot * fy

def fbm(base=4, octaves=5, seed=0, gain=0.5, n=None):
    n = n or N
    out = np.zeros((n, n), np.float32); amp = 1.0; tot = 0.0; p = base
    for o in range(octaves):
        out += amp * vnoise(p, seed + o*31, n); tot += amp; amp *= gain; p *= 2
    return out / tot

def colorize(t, stops):
    """t in [0,1] -> gradient through list of (pos, hex)."""
    t = np.clip(t, 0, 1); img = np.zeros(t.shape + (3,), np.float32)
    for (p0, c0), (p1, c1) in zip(stops[:-1], stops[1:]):
        m = (t >= p0) & (t <= p1)
        k = ((t - p0) / max(p1 - p0, 1e-6))[..., None]
        img = np.where(m[..., None], hexc(c0)*(1-k) + hexc(c1)*k, img)
    return img

def voronoi(npts, seed, jitter=1.0):
    r = np.random.default_rng(seed)
    side = int(np.sqrt(npts))
    pts = []
    for gy in range(side):
        for gx in range(side):
            pts.append(((gx + 0.5 + (r.random()-0.5)*jitter) / side * N,
                        (gy + 0.5 + (r.random()-0.5)*jitter) / side * N))
    pts = np.array(pts, np.float32)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    d1 = np.full((N, N), 1e9, np.float32); d2 = np.full((N, N), 1e9, np.float32)
    idx = np.zeros((N, N), np.int32)
    for k, (px, py) in enumerate(pts):
        dx = np.abs(xx - px); dx = np.minimum(dx, N - dx)
        dy = np.abs(yy - py); dy = np.minimum(dy, N - dy)
        d = np.sqrt(dx*dx + dy*dy)
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d))
        idx = np.where(closer, k, idx)
        d1 = np.where(closer, d, d1)
    return d1, d2, idx, len(pts)

def normal_from_height(h, strength=4.0):
    # La pendiente se mide en píxeles: con el doble de resolución hace falta el doble de fuerza para el mismo relieve.
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength * K
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength * K
    n = np.dstack([-gx, -gy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def save(img, name, height=None, strength=4.0):
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGB").save(os.path.join(OUTD, name + ".png"))
    if height is not None:
        Image.fromarray(normal_from_height(height, strength), "RGB").save(os.path.join(OUTD, name + "_normal.png"))
    print("tex", name)

def strokes(canvas, items):
    """Dibuja trazos (x0, y0, x1, y1, color, ancho) sobre un lienzo cuadrado, repitiendo los que cruzan un borde para
    que la textura siga sin costuras."""
    S = canvas.size[0]
    d = ImageDraw.Draw(canvas)
    for x0, y0, x1, y1, color, width in items:
        xs = [0] + ([S] if min(x0, x1) < width else []) + ([-S] if max(x0, x1) >= S - width else [])
        ys = [0] + ([S] if min(y0, y1) < width else []) + ([-S] if max(y0, y1) >= S - width else [])
        for ox in xs:
            for oy in ys:
                d.line((x0 + ox, y0 + oy, x1 + ox, y1 + oy), fill=color, width=width)

# 1) Pasto (warm grass) ----------------------------------------------------------
# Antes: manchas grandes y contrastadas que se repetían a la vista cada 6 m. Ahora: tono de fondo casi parejo, y el
# detalle lo dan hojas y matas dibujadas una a una (a doble tamaño y luego reducidas, para que queden suaves).
S2 = 2 * N
big = fbm(3, 3, 1, n=S2); mid = fbm(20, 3, 5, n=S2)
t = 0.5 + 0.34 * (big - 0.5) + 0.34 * (mid - 0.5)
base = colorize(t, [(0, "#5C8A2E"), (0.5, "#74A33C"), (1, "#8DB84E")])
canvas = Image.fromarray((base * 255).astype(np.uint8), "RGB")
r = np.random.default_rng(7)

def blade_color(x, y, f):
    c = base[int(y) % S2, int(x) % S2] * f
    if f > 1: c = c + np.array([0.035, 0.02, -0.02], np.float32) * (f - 1) * 4   # las claras tiran a amarillo
    else: c = c + np.array([-0.01, 0.0, 0.015], np.float32) * (1 - f) * 4         # las oscuras, a verde frío
    return tuple(int(v) for v in np.clip(c, 0, 1) * 255)

items = []
for _ in range(int(52000 * K * K)):                      # hojas sueltas
    x, y = r.random(2) * S2
    a = r.random() * 2 * np.pi
    L = (3 + r.random() * 5) * K * 2                      # 3 a 8 px a 512 (el lienzo va al doble)
    f = 1.03 + r.random() * 0.15 if r.random() < 0.58 else 0.81 + r.random() * 0.15
    items.append((x, y, x + np.cos(a) * L, y + np.sin(a) * L, blade_color(x, y, f), 2 if r.random() < 0.7 else 3))
strokes(canvas, items)

items = []
for _ in range(int(1500 * K * K)):                       # matas: hojas que salen de un mismo punto
    x, y = r.random(2) * S2
    tone = 0.92 + r.random() * 0.18
    for _b in range(int(5 + r.random() * 5)):
        a = r.random() * 2 * np.pi
        L = (5 + r.random() * 6) * K * 2
        xm, ym = x + np.cos(a) * L * 0.45, y + np.sin(a) * L * 0.45
        xe, ye = x + np.cos(a + 0.25 * (r.random() - 0.5)) * L, y + np.sin(a + 0.25 * (r.random() - 0.5)) * L
        items.append((x, y, xm, ym, blade_color(x, y, 0.85 * tone), 3))        # base en sombra
        items.append((xm, ym, xe, ye, blade_color(x, y, 1.12 * tone), 2))      # punta al sol
strokes(canvas, items)

img = np.asarray(canvas, dtype=np.float32).reshape(N, 2, N, 2, 3).mean(axis=(1, 3)) / 255.0
# pajitas secas y florecitas, muy pocas
spk = rng.random((N, N))
img = np.where((spk > 0.9990)[..., None], img * 0.5 + hexc("#E9D27A") * 0.5, img)
img = np.where((spk < 0.00022)[..., None], hexc("#F2EFE4"), img)
save(img, "pasto")

# 2) Tierra / camino (warm dirt) -------------------------------------------------
n = fbm(5, 7, 11); ruts = vnoise(4, 19)
t = 0.7*n + 0.3*ruts
img = colorize(t, [(0, "#5E4024"), (0.4, "#86603A"), (0.7, "#A47A4A"), (1, "#C49B66")])
d1, d2, idx, k = voronoi(144, 23, 0.9)
pebble = (d1 < 4.5 * K) & (np.random.default_rng(3).random(k)[idx] > 0.55)
img = np.where(pebble[..., None], img*0.6 + hexc("#B5A07C")*0.4, img)
h = t*0.6 + pebble*0.4
save(img, "tierra_camino", h, 3.0)

# 3) Plaza empedrada (warm cobblestone) ------------------------------------------
d1, d2, idx, k = voronoi(64, 5, 0.85)
edge = np.clip((d2 - d1) / (7.0 * K), 0, 1)               # 0 at mortar lines
cellv = np.random.default_rng(9).random(k)[idx].astype(np.float32)
grain = fbm(16, 5, 77)
t = 0.55*cellv + 0.45*grain
img = colorize(t, [(0, "#9A866A"), (0.5, "#C2AE88"), (1, "#DDCBA3")])
dome = np.clip(1 - d1 / (np.max(d1) * 0.9), 0, 1)
img = img * (0.78 + 0.22*dome[..., None])                 # rounded-stone shading
mort = hexc("#6E5C44")
img = img*edge[..., None] + mort*(1-edge[..., None])
h = edge * (0.6 + 0.4*dome) + grain*0.1
save(img, "plaza_empedrado", h, 6.0)

# 4) Madera tablones (warm planks) -----------------------------------------------
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
plank_h = N / 8
row = np.floor(yy / plank_h).astype(int)
offs = np.random.default_rng(13).random(8)[row % 8] * N
grain_line = np.sin((yy % plank_h) / plank_h * np.pi * 7 + vnoise(8, 41)*6) * 0.5 + 0.5
streak = vnoise(64, 43)
tone = np.random.default_rng(14).random(8)[row % 8]
t = 0.45*grain_line + 0.25*streak + 0.30*tone
img = colorize(t, [(0, "#5A3720"), (0.5, "#8C5A32"), (1, "#B07A45")])
seam_y = (yy % plank_h) < 3 * K
# end-joints (vertical seams) offset per row
joint = (((xx + offs) % (N/2)) < 3 * K)
seam = seam_y | joint
img = np.where(seam[..., None], hexc("#3A2412"), img)
nails = ((((xx + offs) % (N/2)) - 14 * K)**2 + (((yy % plank_h)) - plank_h/2)**2) < 9 * K * K
img = np.where(nails[..., None], hexc("#2A2A2A"), img)
h = 1.0 - seam*1.0 + grain_line*0.15
save(img, "madera_tablones", h, 4.0)

# 5) Muro de piedra (warm stone blocks) ------------------------------------------
bh = N / 8; bw = N / 4
r_ = np.floor(yy / bh).astype(int)
shift = (r_ % 2) * (bw / 2)
cx = np.floor((xx + shift) / bw).astype(int)
bid = (r_ * 7 + cx * 13) % 97
bt = np.random.default_rng(21).random(97)[bid].astype(np.float32)
lx = ((xx + shift) % bw); ly = (yy % bh)
mortar_w = 5 * K
inner = (lx > mortar_w) & (lx < bw - mortar_w) & (ly > mortar_w) & (ly < bh - mortar_w)
g2 = fbm(12, 6, 88)
t = 0.5*bt + 0.5*g2
img = colorize(t, [(0, "#8E7B59"), (0.5, "#B7A27C"), (1, "#D6C49C")])
# bevel: distance to block edge
de = np.minimum(np.minimum(lx, bw - lx), np.minimum(ly, bh - ly))
bev = np.clip((de - mortar_w) / (10.0 * K), 0, 1)
img = img * (0.8 + 0.2*bev[..., None])
img = np.where(inner[..., None], img, hexc("#6E5C44"))
h = np.where(inner, 0.5 + 0.5*bev, 0.0) + g2*0.08
save(img, "muro_piedra", h, 5.0)

# 6) Techo de tejas (terracotta roof tiles) --------------------------------------
th = N / 8; tw = N / 8
rr = np.floor(yy / th).astype(int)
sft = (rr % 2) * (tw / 2)
lx = ((xx + sft) % tw) - tw/2; ly = (yy % th)
# fish-scale tiles: rounded (circular) bottom edge; top of each row shadowed by the row above
u = np.clip(np.abs(lx) / (tw/2), 0, 1)
arc = (1 - np.sqrt(1 - u**2)) * th * 0.55
tile_mask = ly < (th - arc)
shade = np.clip(ly / th, 0, 1)            # 0 = top (in shadow), 1 = bottom edge (lit)
tv = np.random.default_rng(31).random(64)[(rr*5 + np.floor((xx+sft)/tw).astype(int)*3) % 64]
g3 = fbm(16, 5, 99)
t = 0.55*shade + 0.25*tv + 0.2*g3
img = colorize(t, [(0, "#7A2F18"), (0.45, "#A84A2A"), (0.8, "#C9643A"), (1, "#E08654")])
img = np.where(tile_mask[..., None], img, hexc("#4A1E10"))
h = np.where(tile_mask, 0.3 + shade*0.7, 0.0)
save(img, "techo_tejas", h, 5.0)

# 7) Veta de madera para vigas, marcos y puertas del kit --------------------------
# Casi blanca: el color lo pone cada material (Mat_Kit_Viga, Mat_Kit_Marco, Mat_Kit_Puerta) y la textura solo lo
# hace variar (media ~0,93). Una repetición cubre 2 m; la veta corre a lo largo de V (vertical en las fachadas).
x_ = np.arange(N) / N
warp = fbm(3, 3, 61)                                        # ondula la veta
lines = np.sin((x_[None, :] * 46 + warp * 5.0) * 2 * np.pi) * 0.5 + 0.5
fine = np.sin((x_[None, :] * 150 + fbm(6, 3, 63) * 6.0) * 2 * np.pi) * 0.5 + 0.5
bands = vnoise(10, 65)[N // 2][None, :].repeat(N, 0)       # tablas: franjas anchas de tono, iguales de arriba abajo
long_ = 0.6 * vnoise_xy(18, 3, 67) + 0.4 * vnoise_xy(40, 6, 68)   # manchas estiradas a lo largo de la veta
t = 0.34 * lines + 0.16 * fine + 0.28 * bands + 0.22 * long_
t = (t - t.min()) / (t.max() - t.min())
img = (0.80 + 0.20 * smooth(t))[..., None] * np.array([1.0, 0.985, 0.96], np.float32)
kx, ky = np.random.default_rng(69).random((2, 7)) * N       # nudos
for cx_, cy_ in zip(kx, ky):
    dx = np.minimum(np.abs(xx - cx_), N - np.abs(xx - cx_)); dy = np.minimum(np.abs(yy - cy_), N - np.abs(yy - cy_))
    d_ = np.sqrt((dx / (9 * K))**2 + (dy / (16 * K))**2)
    img = img * (1 - 0.22 * np.clip(1 - d_, 0, 1))[..., None]
img = np.clip(img / img.mean() * 0.95, 0, 1)                # media 0,95: el color del material casi no cambia
save(img, "madera_vetas")

print("DONE textures")
