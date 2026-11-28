"""Quita el fondo blanco del concept art: alfa suave en el borde, sin halo, recortado al contenido.
Por defecto lee Art/ConceptArt/*.png y escribe Art/UI/Personajes/*.png (sprites para portadas, retratos y diálogos).
Uso opcional: python cutout.py <carpeta_entrada> <carpeta_salida>"""
import sys, os, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
from scipy import ndimage

if len(sys.argv) >= 3:
    src, dst = sys.argv[1], sys.argv[2]
else:
    from common import CONCEPT, CUTOUTS
    src, dst = str(CONCEPT), str(CUTOUTS)
os.makedirs(dst, exist_ok=True)

def cut(path):
    im = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255.0
    h, w, _ = im.shape
    dist = 1.0 - im.min(axis=2)                     # 0 = blanco puro
    near = dist < 0.07
    lab, n = ndimage.label(near)
    border = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    bg = np.isin(lab, list(border))
    # huecos blancos encerrados (entre brazo y torso): grandes, casi blancos puros y uniformes
    sizes = ndimage.sum(near, lab, range(1, n + 1))
    for k in range(1, n + 1):
        if k in border or sizes[k - 1] < 600: continue
        reg = lab == k
        if dist[reg].mean() < 0.025: bg |= reg
    bg = ndimage.binary_opening(bg, iterations=1)
    # banda de borde: alfa según la distancia al blanco
    band = ndimage.binary_dilation(bg, iterations=3) & ~bg
    alpha = np.ones((h, w), np.float32)
    alpha[bg] = 0.0
    alpha[band] = np.clip((dist[band] - 0.02) / 0.16, 0.0, 1.0)
    alpha = ndimage.gaussian_filter(alpha, 0.6) * (~bg) + 0.0
    alpha = np.clip(alpha, 0, 1)
    # quitar el halo blanco: des-premultiplicar contra blanco
    a3 = np.maximum(alpha, 1e-3)[..., None]
    rgb = np.clip((im - (1.0 - a3)) / a3, 0, 1)
    rgb = np.where(alpha[..., None] > 0.995, im, rgb)
    out = np.dstack([rgb, alpha])
    ys, xs = np.where(alpha > 0.02)
    y0, y1, x0, x1 = max(ys.min() - 2, 0), min(ys.max() + 3, h), max(xs.min() - 2, 0), min(xs.max() + 3, w)
    out = out[y0:y1, x0:x1]
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")

files = sorted(glob.glob(os.path.join(src, "*.png")))
if not files:
    sys.exit(f"No hay PNG en {src}. ¿Hiciste git lfs pull?")
for p in files:
    with open(p, "rb") as fh:
        if fh.read(40).startswith(b"version https://git-lfs"):
            sys.exit(f"{p} es un puntero de Git LFS. Corre 'git lfs pull' y vuelve a intentar.")
    name = os.path.splitext(os.path.basename(p))[0]
    c = cut(p)
    c.save(os.path.join(dst, name + ".png"))
    print(name, c.size)
