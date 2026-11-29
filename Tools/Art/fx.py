"""Pequeña librería de efectos 2D (PIL + numpy) para íconos y portada: glow, arcos de corte, estallidos,
líneas de velocidad, armas rotadas con estela y siluetas de enemigos."""
import math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

def rgba(hexc, a=255):
    h = hexc.lstrip("#"); return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)

def layer(size): return Image.new("RGBA", size, (0, 0, 0, 0))

def radial_bg(size, inner, outer, center=None, radius=None):
    w, h = size
    cx, cy = center or (w / 2, h / 2)
    r = radius or max(w, h) * 0.75
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = np.clip(np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / r, 0, 1)[..., None]
    a, b = np.array(rgba(inner), np.float32), np.array(rgba(outer), np.float32)
    return Image.fromarray((a * (1 - t) + b * t).astype(np.uint8), "RGBA")

def glow(img, radius, color=None, strength=1.0):
    """Halo difuso detrás de la capa (con color opcional)."""
    a = img.getchannel("A")
    if color is not None:
        g = Image.new("RGBA", img.size, rgba(color)); g.putalpha(a)
    else:
        g = img.copy()
    g = g.filter(ImageFilter.GaussianBlur(radius))
    if strength != 1.0:
        al = g.getchannel("A").point(lambda v: min(255, int(v * strength))); g.putalpha(al)
    out = layer(img.size); out.alpha_composite(g); out.alpha_composite(img)
    return out

def add_glow(canvas, img, radius, color=None, strength=1.0):
    canvas.alpha_composite(glow(img, radius, color, strength))

def choke(img, px=1):
    """Encoge el alfa px píxeles: quita el filo claro del recorte."""
    out = img.copy(); out.putalpha(img.getchannel("A").filter(ImageFilter.MinFilter(px * 2 + 1))); return out

def opacity(img, k):
    out = img.copy(); out.putalpha(img.getchannel("A").point(lambda v: int(v * k))); return out

def tint(img, hexc, amount=1.0):
    """Mezcla el color de la capa hacia hexc (conserva alfa)."""
    c = Image.new("RGBA", img.size, rgba(hexc))
    mixed = Image.blend(img.convert("RGBA"), c, amount); mixed.putalpha(img.getchannel("A")); return mixed

def silhouette(img, hexc):
    s = Image.new("RGBA", img.size, rgba(hexc)); s.putalpha(img.getchannel("A")); return s

def place(canvas, img, center, angle=0.0, scale=1.0, alpha=1.0, flip=False):
    """Pega img centrada en center, rotada angle grados (antihorario, como PIL) y escalada."""
    im = img.transpose(Image.FLIP_LEFT_RIGHT) if flip else img
    if scale != 1.0:
        im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
    if angle: im = im.rotate(angle, resample=Image.BICUBIC, expand=True)
    if alpha < 1.0: im = opacity(im, alpha)
    canvas.alpha_composite(im, (int(center[0] - im.width / 2), int(center[1] - im.height / 2)))
    return im

def sword_angle(tip_dir_deg):
    """El espadón del concept art apunta hacia abajo (90° en pantalla). Devuelve el ángulo PIL para que la punta
    mire hacia tip_dir_deg (0 = derecha, 90 = abajo, 180 = izquierda, 270 = arriba)."""
    return 90 - tip_dir_deg

def trail(canvas, img, start, end, angle, scale, steps=7, max_alpha=0.5, color=None):
    """Estela de movimiento: copias desvanecidas entre start y end (end = posición final, más opaca)."""
    for i in range(steps):
        t = i / steps
        x = start[0] + (end[0] - start[0]) * t; y = start[1] + (end[1] - start[1]) * t
        im = silhouette(img, color) if color else img
        place(canvas, im, (x, y), angle, scale, alpha=max_alpha * (t ** 1.6))

def crescent(size, center, radius, a0, a1, width, color, core="#FFFFFF", taper="both", blur=0):
    """Arco de corte afinado en los extremos. Ángulos en grados de pantalla (0 = derecha, 90 = abajo)."""
    L = layer(size); d = ImageDraw.Draw(L)
    C = layer(size); dc = ImageDraw.Draw(C)
    n = max(24, int(abs(a1 - a0) * 1.6))
    for i in range(n + 1):
        t = i / n
        a = math.radians(a0 + (a1 - a0) * t)
        if taper == "both": k = math.sin(math.pi * t)
        elif taper == "end": k = t ** 0.8
        else: k = 1 - t
        w = width * max(k, 0.04)
        x = center[0] + radius * math.cos(a); y = center[1] + radius * math.sin(a)
        d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=rgba(color))
        wc = w * 0.38
        dc.ellipse((x - wc / 2, y - wc / 2, x + wc / 2, y + wc / 2), fill=rgba(core))
    if blur: L = L.filter(ImageFilter.GaussianBlur(blur))
    out = glow(L, width * 0.55, color, 1.3)
    out.alpha_composite(C.filter(ImageFilter.GaussianBlur(max(1, width * 0.06))))
    return out

def burst(size, center, r_in, r_out, spikes, color, core="#FFFFFF", seed=1, rot=0):
    r = random.Random(seed)
    L = layer(size); d = ImageDraw.Draw(L)
    pts = []
    for i in range(spikes * 2):
        a = math.radians(rot + i * 180 / spikes)
        rr = (r_out * r.uniform(0.7, 1.0)) if i % 2 == 0 else r_in
        pts.append((center[0] + rr * math.cos(a), center[1] + rr * math.sin(a)))
    d.polygon(pts, fill=rgba(color))
    out = glow(L, r_out * 0.35, color, 1.4)
    C = layer(size); dc = ImageDraw.Draw(C)
    dc.ellipse((center[0] - r_in * 0.9, center[1] - r_in * 0.9, center[0] + r_in * 0.9, center[1] + r_in * 0.9), fill=rgba(core))
    out.alpha_composite(C.filter(ImageFilter.GaussianBlur(r_in * 0.25)))
    return out

def speed_lines(size, lines, color, width):
    """lines: lista de ((x0,y0),(x1,y1)); se desvanecen del inicio (transparente) al final."""
    L = layer(size); d = ImageDraw.Draw(L)
    for (x0, y0), (x1, y1) in lines:
        n = 30
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            a = int(255 * (t1 ** 1.4))
            d.line((x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0, x0 + (x1 - x0) * t1, y0 + (y1 - y0) * t1),
                   fill=rgba(color, a), width=width)
    return L.filter(ImageFilter.GaussianBlur(width * 0.25))

def demon_head(size, center, r, angle=0, color="#B8282B", eye="#FFD84A", outline="#2A0606"):
    """Cabeza de demonio vista de frente o cenital: círculo, dos cuernos y ojos. Lee como 'enemigo' a tamaño mínimo."""
    L = layer(size); d = ImageDraw.Draw(L)
    cx, cy = center
    def rot(px, py):
        a = math.radians(angle); dx, dy = px - cx, py - cy
        return (cx + dx * math.cos(a) - dy * math.sin(a), cy + dx * math.sin(a) + dy * math.cos(a))
    for s in (-1, 1):
        horn = [rot(cx + s * r * 0.45, cy - r * 0.55), rot(cx + s * r * 1.05, cy - r * 1.45), rot(cx + s * r * 0.85, cy - r * 0.35)]
        d.polygon(horn, fill=rgba("#2B1A12"), outline=rgba(outline))
    d.ellipse((cx - r - 4, cy - r - 4, cx + r + 4, cy + r + 4), fill=rgba(outline))
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=rgba(color))
    for s in (-1, 1):
        ex, ey = rot(cx + s * r * 0.38, cy - r * 0.05)
        d.polygon([(ex - r * 0.28, ey - r * 0.1), (ex + r * 0.28, ey - r * 0.1), (ex + s * r * 0.05, ey + r * 0.18)], fill=rgba(eye))
    return L

def rocks(size, center, n, rmin, rmax, spread, color, seed=3, upward=True):
    r = random.Random(seed); L = layer(size); d = ImageDraw.Draw(L)
    for _ in range(n):
        ang = r.uniform(-160, -20) if upward else r.uniform(0, 360)
        dist = r.uniform(spread * 0.3, spread)
        x = center[0] + dist * math.cos(math.radians(ang)); y = center[1] + dist * math.sin(math.radians(ang)) * 0.8
        rr = r.uniform(rmin, rmax); k = r.randint(5, 7)
        pts = [(x + rr * r.uniform(0.6, 1) * math.cos(2 * math.pi * j / k), y + rr * r.uniform(0.6, 1) * math.sin(2 * math.pi * j / k)) for j in range(k)]
        d.polygon(pts, fill=rgba(color), outline=rgba("#2A1A0C"))
    return L
