"""Seamless (tileable) warm medieval textures + normal maps for URP."""
import numpy as np, os
from PIL import Image

import sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import ENV_TEX
OUTD = str(ENV_TEX)
os.makedirs(OUTD, exist_ok=True)
N = 512
rng = np.random.default_rng(42)

def hexc(h):
    h = h.lstrip("#"); return np.array([int(h[i:i+2], 16) for i in (0, 2, 4)], dtype=np.float32) / 255.0

def smooth(t): return t*t*t*(t*(t*6-15)+10)

def vnoise(period, seed):
    g = np.random.default_rng(seed).random((period, period)).astype(np.float32)
    c = np.arange(N) / N * period
    i0 = np.floor(c).astype(int) % period; i1 = (i0 + 1) % period
    f = smooth(c - np.floor(c)).astype(np.float32)
    # rows then cols (periodic -> seamless)
    a = g[i0][:, i0]; b = g[i0][:, i1]; cc = g[i1][:, i0]; d = g[i1][:, i1]
    fx = f[None, :]; fy = f[:, None]
    top = a*(1-fx) + b*fx; bot = cc*(1-fx) + d*fx
    return top*(1-fy) + bot*fy

def fbm(base=4, octaves=5, seed=0, gain=0.5):
    out = np.zeros((N, N), np.float32); amp = 1.0; tot = 0.0; p = base
    for o in range(octaves):
        out += amp * vnoise(p, seed + o*31); tot += amp; amp *= gain; p *= 2
    return out / tot

def colorize(t, stops):
    """t in [0,1] -> gradient through list of (pos, hex)."""
    t = np.clip(t, 0, 1); img = np.zeros((N, N, 3), np.float32)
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
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-gx, -gy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def save(img, name, height=None, strength=4.0):
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGB").save(os.path.join(OUTD, name + ".png"))
    if height is not None:
        Image.fromarray(normal_from_height(height, strength), "RGB").save(os.path.join(OUTD, name + "_normal.png"))
    print("tex", name)

# 1) Pasto (warm grass) ----------------------------------------------------------
n = fbm(6, 6, 1); fine = vnoise(128, 7)
t = 0.65*n + 0.35*fine
img = colorize(t, [(0, "#4C7626"), (0.45, "#6F9E37"), (0.75, "#8DB84E"), (1, "#B6CF6A")])
# tiny sun-dried specks + small flowers
spk = rng.random((N, N))
img = np.where((spk > 0.9965)[..., None], hexc("#E9D27A"), img)
img = np.where((spk < 0.0012)[..., None], hexc("#F2EFE4"), img)
save(img, "pasto")

# 2) Tierra / camino (warm dirt) -------------------------------------------------
n = fbm(5, 6, 11); ruts = vnoise(4, 19)
t = 0.7*n + 0.3*ruts
img = colorize(t, [(0, "#5E4024"), (0.4, "#86603A"), (0.7, "#A47A4A"), (1, "#C49B66")])
d1, d2, idx, k = voronoi(144, 23, 0.9)
pebble = (d1 < 4.5) & (np.random.default_rng(3).random(k)[idx] > 0.55)
img = np.where(pebble[..., None], img*0.6 + hexc("#B5A07C")*0.4, img)
h = t*0.6 + pebble*0.4
save(img, "tierra_camino", h, 3.0)

# 3) Plaza empedrada (warm cobblestone) ------------------------------------------
d1, d2, idx, k = voronoi(64, 5, 0.85)
edge = np.clip((d2 - d1) / 7.0, 0, 1)                     # 0 at mortar lines
cellv = np.random.default_rng(9).random(k)[idx].astype(np.float32)
grain = fbm(16, 4, 77)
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
seam_y = (yy % plank_h) < 3
# end-joints (vertical seams) offset per row
joint = (((xx + offs) % (N/2)) < 3)
seam = seam_y | joint
img = np.where(seam[..., None], hexc("#3A2412"), img)
nails = ((((xx + offs) % (N/2)) - 14)**2 + (((yy % plank_h)) - plank_h/2)**2) < 9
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
mortar_w = 5
inner = (lx > mortar_w) & (lx < bw - mortar_w) & (ly > mortar_w) & (ly < bh - mortar_w)
g2 = fbm(12, 5, 88)
t = 0.5*bt + 0.5*g2
img = colorize(t, [(0, "#8E7B59"), (0.5, "#B7A27C"), (1, "#D6C49C")])
# bevel: distance to block edge
de = np.minimum(np.minimum(lx, bw - lx), np.minimum(ly, bh - ly))
bev = np.clip((de - mortar_w) / 10.0, 0, 1)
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
g3 = fbm(16, 4, 99)
t = 0.55*shade + 0.25*tv + 0.2*g3
img = colorize(t, [(0, "#7A2F18"), (0.45, "#A84A2A"), (0.8, "#C9643A"), (1, "#E08654")])
img = np.where(tile_mask[..., None], img, hexc("#4A1E10"))
h = np.where(tile_mask, 0.3 + shade*0.7, 0.0)
save(img, "techo_tejas", h, 5.0)

print("DONE textures")
