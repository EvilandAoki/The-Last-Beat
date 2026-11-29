"""Render isométrico simple de casas con las texturas reales del pack, a escala en metros.
Coordenadas de mundo: x = largo (W), z = fondo (D), y = altura. Se ven la cara frontal (z = D) y la lateral (x = W)."""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

TEX_DIR = os.environ.get("TLB_TEX", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project", "Art", "Environment", "Pueblo", "Textures"))
C30, S30 = math.cos(math.radians(30)), 0.5
_tex_cache = {}

def tex(name, tint=None):
    key = (name, tint)
    if key not in _tex_cache:
        im = Image.open(os.path.join(TEX_DIR, name + ".png")).convert("RGB").resize((160, 160), Image.LANCZOS)
        if tint:
            t = Image.new("RGB", im.size, tint); im = Image.blend(im, t, 0.35)
        _tex_cache[key] = im
    return _tex_cache[key]

class Iso:
    def __init__(self, size, k, origin):
        self.W, self.H = size; self.k = k; self.ox, self.oy = origin
        self.img = Image.new("RGBA", size, (0, 0, 0, 0))
    def p(self, x, y, z):
        return (self.ox + (x - z) * C30 * self.k, self.oy + (x + z) * S30 * self.k - y * self.k)

    def face(self, o, au, av, lu, lv, texname, tile_m, shade=1.0, tri=None, tint=None, rot90=False):
        """Cara plana: origen o, ejes au/av (unitarios en mundo), largo lu × alto lv (m). tri: 'apex' para triángulo
        (gablete) con el vértice en (lu/2, lv)."""
        O = np.array(self.p(*o)); A = np.array(self.p(*(np.add(o, au)))) - O; B = np.array(self.p(*(np.add(o, av)))) - O
        M = np.linalg.inv(np.array([[A[0], B[0]], [A[1], B[1]]]))
        base = tex(texname, tint)
        if rot90: base = base.rotate(90)
        T = base.width; ppm = T / tile_m
        nu, nv = int(math.ceil(lu / tile_m)) + 1, int(math.ceil(lv / tile_m)) + 1
        tiled = Image.new("RGB", (nu * T, nv * T))
        for i in range(nu):
            for j in range(nv): tiled.paste(base, (i * T, j * T))
        m00, m01, m10, m11 = M[0, 0], M[0, 1], M[1, 0], M[1, 1]
        Aa, Bb = ppm * m00, ppm * m01; Cc = -ppm * (m00 * O[0] + m01 * O[1])
        Dd, Ee = -ppm * m10, -ppm * m11; Ff = ppm * lv + ppm * (m10 * O[0] + m11 * O[1])
        warped = tiled.transform(self.img.size, Image.AFFINE, (Aa, Bb, Cc, Dd, Ee, Ff), resample=Image.BILINEAR)
        if shade != 1.0: warped = ImageEnhance.Brightness(warped).enhance(shade)
        if tri == "apex":
            poly = [self.fp(o, au, av, 0, 0), self.fp(o, au, av, lu, 0), self.fp(o, au, av, lu / 2, lv)]
        else:
            poly = [self.fp(o, au, av, 0, 0), self.fp(o, au, av, lu, 0), self.fp(o, au, av, lu, lv), self.fp(o, au, av, 0, lv)]
        mask = Image.new("L", self.img.size, 0); ImageDraw.Draw(mask).polygon(poly, fill=255)
        layer = warped.convert("RGBA"); layer.putalpha(mask)
        self.img.alpha_composite(layer)
        ImageDraw.Draw(self.img).line(poly + [poly[0]], fill=(42, 26, 12, 200), width=2)
        return poly

    def fp(self, o, au, av, u, v):
        return self.p(o[0] + au[0] * u + av[0] * v, o[1] + au[1] * u + av[1] * v, o[2] + au[2] * u + av[2] * v)

    def rect_on(self, o, au, av, u0, v0, u1, v1, fill, outline=(42, 26, 12, 255), width=2):
        poly = [self.fp(o, au, av, u0, v0), self.fp(o, au, av, u1, v0), self.fp(o, au, av, u1, v1), self.fp(o, au, av, u0, v1)]
        ImageDraw.Draw(self.img).polygon(poly, fill=fill, outline=outline)
        if width > 1: ImageDraw.Draw(self.img).line(poly + [poly[0]], fill=outline, width=width)
        return poly

    def poly_on(self, o, au, av, pts, fill, outline=None, width=2):
        poly = [self.fp(o, au, av, u, v) for u, v in pts]
        ImageDraw.Draw(self.img).polygon(poly, fill=fill)
        if outline: ImageDraw.Draw(self.img).line(poly + [poly[0]], fill=outline, width=width)
        return poly

    def line_on(self, o, au, av, u0, v0, u1, v1, fill, width):
        ImageDraw.Draw(self.img).line([self.fp(o, au, av, u0, v0), self.fp(o, au, av, u1, v1)], fill=fill, width=width)

    def shadow(self, W, D, spread=1.2):
        sh = Image.new("RGBA", self.img.size, (0, 0, 0, 0))
        poly = [self.p(-spread * 0.3, 0, -spread * 0.3), self.p(W + spread, 0, -spread * 0.3), self.p(W + spread, 0, D + spread), self.p(-spread * 0.3, 0, D + spread)]
        ImageDraw.Draw(sh).polygon(poly, fill=(40, 24, 10, 90))
        self.img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(self.k * 0.5)))

    def ground(self, W, D, pad=2.5, texname="pasto"):
        o = (-pad, 0, D + pad)
        self.face(o, (1, 0, 0), (0, 0, -1), W + 2 * pad, D + 2 * pad, texname, 6, 1.0)

# ------------------------------------------------------------------------------ casa con techo a dos aguas
FRONT = lambda D: ((0, 0, D), (1, 0, 0), (0, 1, 0))         # cara z = D, u hacia +x
SIDE = lambda W, D: ((W, 0, D), (0, 0, -1), (0, 1, 0))      # cara x = W, u hacia -z
GLASS, FRAME, DOOR, BEAM = (70, 110, 140, 255), (58, 36, 18, 255), (110, 70, 40, 255), (74, 46, 24, 255)

def window(iso, face, u, v, w=1.0, h=1.2, boarded=False):
    o, au, av = face
    iso.rect_on(o, au, av, u - w / 2 - 0.12, v - 0.12, u + w / 2 + 0.12, v + h + 0.12, FRAME)
    if boarded:
        iso.rect_on(o, au, av, u - w / 2, v, u + w / 2, v + h, (30, 22, 16, 255), width=1)
        for dv in (0.25, 0.7):
            iso.poly_on(o, au, av, [(u - w / 2 - 0.2, v + dv * h - 0.1), (u + w / 2 + 0.2, v + dv * h + 0.15), (u + w / 2 + 0.2, v + dv * h + 0.35), (u - w / 2 - 0.2, v + dv * h + 0.1)], (150, 104, 60, 255), FRAME)
    else:
        iso.rect_on(o, au, av, u - w / 2, v, u + w / 2, v + h, GLASS, width=1)
        iso.line_on(o, au, av, u, v, u, v + h, FRAME, 2); iso.line_on(o, au, av, u - w / 2, v + h / 2, u + w / 2, v + h / 2, FRAME, 2)
        iso.rect_on(o, au, av, u - w / 2 + 0.05, v + h * 0.55, u - 0.05, v + h - 0.05, (160, 205, 225, 255), outline=(160, 205, 225, 255), width=1)

def door(iso, face, u, w=1.2, h=2.1, double=False, brace=False, color=DOOR):
    o, au, av = face
    iso.rect_on(o, au, av, u - w / 2 - 0.15, 0, u + w / 2 + 0.15, h + 0.15, FRAME)
    iso.rect_on(o, au, av, u - w / 2, 0, u + w / 2, h, color, width=1)
    if double: iso.line_on(o, au, av, u, 0, u, h, FRAME, 3)
    if brace:
        for a, b in ((u - w / 2, u), (u, u + w / 2)):
            iso.line_on(o, au, av, a, 0.1, b, h - 0.1, FRAME, 3); iso.line_on(o, au, av, a, h - 0.1, b, 0.1, FRAME, 3)
    iso.rect_on(o, au, av, u + w / 2 - 0.35 if not double else u + 0.15, h * 0.48, u + w / 2 - 0.22 if not double else u + 0.28, h * 0.52, (231, 193, 75, 255), width=1)

def timber(iso, face, lu, H, base_h):
    """Entramado de vigas: marco, una viga horizontal a media altura y diagonales en los extremos."""
    o, au, av = face
    bw = 0.22
    for u in (0, lu):
        iso.rect_on(o, au, av, u - bw / 2 if u else 0, base_h, u if u else bw, H, BEAM, outline=BEAM, width=1)
    iso.rect_on(o, au, av, 0, H - bw, lu, H, BEAM, outline=BEAM, width=1)
    iso.rect_on(o, au, av, 0, base_h + (H - base_h) * 0.48, lu, base_h + (H - base_h) * 0.48 + bw, BEAM, outline=BEAM, width=1)
    mid = base_h + (H - base_h) * 0.48
    iso.line_on(o, au, av, 0.1, mid, 1.3, H - 0.1, BEAM, 5); iso.line_on(o, au, av, lu - 0.1, mid, lu - 1.3, H - 0.1, BEAM, 5)

def house(iso, W, D, H, Hr, o=0.5, wall="yeso", roof="techo_tejas", base_h=0.8, chimney=None,
          front_items=(), side_items=(), timbered=True, roof_tint=None, wall_tint=None, damaged=False):
    """Casa rectangular con techo a dos aguas (cumbrera a lo largo de x)."""
    iso.ground(W, D)
    iso.shadow(W, D)
    wall_tex = {"yeso": ("yeso_pared", 2.5), "madera": ("madera_tablones", 3.0), "piedra": ("muro_piedra", 2.0)}[wall]
    # techo trasero (asoma por encima de la cumbrera)
    ridge_y = H + Hr; slope_back = math.hypot(Hr, D / 2 + o)
    iso.face((-o, H, -o), (1, 0, 0), (0, Hr / slope_back, (D / 2 + o) / slope_back), W + 2 * o, slope_back, roof, 2.5, 0.82, tint=roof_tint)
    F, Sd = FRONT(D), SIDE(W, D)
    # muros
    iso.face(F[0], F[1], F[2], W, H, wall_tex[0], wall_tex[1], 1.0, tint=wall_tint)
    iso.face(Sd[0], Sd[1], Sd[2], D, H, wall_tex[0], wall_tex[1], 0.80, tint=wall_tint)
    iso.face((W, H, D), (0, 0, -1), (0, 1, 0), D, Hr, wall_tex[0], wall_tex[1], 0.80, tri="apex", tint=wall_tint)   # gablete
    if base_h:
        iso.face(F[0], F[1], F[2], W, base_h, "muro_piedra", 2.0, 0.95)
        iso.face(Sd[0], Sd[1], Sd[2], D, base_h, "muro_piedra", 2.0, 0.76)
    if timbered and wall == "yeso":
        timber(iso, F, W, H, base_h); timber(iso, Sd, D, H, base_h)
    for kind, *args in front_items: kind(iso, F, *args)
    for kind, *args in side_items: kind(iso, Sd, *args)
    # techo delantero
    slope = math.hypot(Hr, D / 2 + o)
    rp = iso.face((-o, H, D + o), (1, 0, 0), (0, Hr / slope, -(D / 2 + o) / slope), W + 2 * o, slope, roof, 2.5, 1.0, tint=roof_tint)
    # canto del techo en el gablete y cumbrera
    d = ImageDraw.Draw(iso.img)
    d.line([iso.p(W + o, H, D + o), iso.p(W + o, ridge_y, D / 2), iso.p(W + o, H, -o)], fill=(90, 34, 16, 255), width=5)
    d.line([iso.p(-o, ridge_y, D / 2), iso.p(W + o, ridge_y, D / 2)], fill=(206, 106, 60, 255), width=5)
    d.line([iso.p(-o, H, D + o), iso.p(W + o, H, D + o)], fill=(90, 34, 16, 255), width=3)
    if chimney:
        cx, cw = chimney
        box(iso, cx, D / 2 - 0.5, cw, 1.0, ridge_y - 0.6, ridge_y + 1.1, "muro_piedra", 2.0)
    return F, Sd

def box(iso, x0, z0, w, dz, y0, y1, texname, tile, top_color=(120, 100, 80, 255)):
    """Caja con caras visibles (frontal z = z0+dz, lateral x = x0+w) y tapa."""
    h = y1 - y0
    iso.face((x0, y0, z0 + dz), (1, 0, 0), (0, 1, 0), w, h, texname, tile, 1.0)
    iso.face((x0 + w, y0, z0 + dz), (0, 0, -1), (0, 1, 0), dz, h, texname, tile, 0.8)
    top = [iso.p(x0, y1, z0), iso.p(x0 + w, y1, z0), iso.p(x0 + w, y1, z0 + dz), iso.p(x0, y1, z0 + dz)]
    ImageDraw.Draw(iso.img).polygon(top, fill=top_color, outline=(42, 26, 12, 255))

def crop(iso, pad=12):
    bb = iso.img.getbbox()
    return iso.img.crop((max(bb[0] - pad, 0), max(bb[1] - pad, 0), min(bb[2] + pad, iso.W), min(bb[3] + pad, iso.H)))
