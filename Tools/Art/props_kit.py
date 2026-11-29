"""Hoja del kit de props del nivel 1 (todo lo que no es casa), con el mismo estilo isométrico y las texturas reales.
Uso: python props_kit.py <carpeta_salida>"""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iso_house import *
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
ANTON = "/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf"
FIRA = "/usr/share/fonts/truetype/google-fonts/ofl/firasans/FiraSans-SemiBold.ttf"
FIRAB = "/usr/share/fonts/truetype/google-fonts/ofl/firasans/FiraSans-Bold.ttf"
F = lambda p, s: ImageFont.truetype(p, s)
K = 34
WOODC, WOODD, STONE, STONED = (150, 104, 60, 255), (90, 56, 28, 255), (178, 160, 128, 255), (120, 104, 84, 255)
RED, BLACK, GOLDC = (168, 30, 34, 255), (24, 16, 16, 255), (231, 193, 75, 255)
HEROES = [(59, 130, 246, 255), (178, 102, 230, 255), (192, 57, 43, 255), (246, 198, 79, 255)]

def new(w=900, h=760, origin=(300, 300)): return Iso((w, h), K, origin)

# ------------------------------------------------------------------ primitivas extra
def fill_tex(iso, poly, texname, tile_m, shade=1.0):
    base = tex(texname); T = base.width; ppm = T / tile_m * K / K
    scale = K * tile_m / T
    t = base.resize((max(8, int(T * scale)), max(8, int(T * scale))), Image.LANCZOS)
    tiled = Image.new("RGB", iso.img.size)
    for x in range(0, iso.W, t.width):
        for y in range(0, iso.H, t.height): tiled.paste(t, (x, y))
    if shade != 1.0: tiled = ImageEnhance.Brightness(tiled).enhance(shade)
    m = Image.new("L", iso.img.size, 0); ImageDraw.Draw(m).polygon(poly, fill=255)
    L = tiled.convert("RGBA"); L.putalpha(m); iso.img.alpha_composite(L)
    ImageDraw.Draw(iso.img).line(poly + [poly[0]], fill=(42, 26, 12, 200), width=2)

def ell(iso, cx, cz, r, y, a0=0, a1=360, n=48):
    return [iso.p(cx + r * math.cos(math.radians(a)), y, cz + r * math.sin(math.radians(a))) for a in [a0 + (a1 - a0) * i / n for i in range(n + 1)]]

def cyl(iso, cx, cz, r, y0, y1, texname=None, tile=2.0, side=STONE, top=None, shade=0.85):
    """Cilindro: lado visible (de -45° a 135°) y tapa."""
    side_poly = ell(iso, cx, cz, r, y1, -45, 135) + list(reversed(ell(iso, cx, cz, r, y0, -45, 135)))
    if texname: fill_tex(iso, side_poly, texname, tile, shade)
    else: ImageDraw.Draw(iso.img).polygon(side_poly, fill=side, outline=(42, 26, 12, 255))
    top_poly = ell(iso, cx, cz, r, y1)
    if top is not None: ImageDraw.Draw(iso.img).polygon(top_poly, fill=top, outline=(42, 26, 12, 255))
    return top_poly

def stick(iso, x0, y0, z0, x1, y1, z1, col=WOODD, w=6):
    ImageDraw.Draw(iso.img).line([iso.p(x0, y0, z0), iso.p(x1, y1, z1)], fill=col, width=w)

def ground(iso, x0, x1, z0, z1, texname="pasto", tile=6):
    iso.face((x0, 0, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, texname, tile, 1.0)

def banner(iso, x, z, h=4.0):
    stick(iso, x, 0, z, x, h, z, WOODD, 6)
    pts = [iso.p(x + 0.1, h - 0.2, z), iso.p(x + 1.1, h - 0.2, z), iso.p(x + 1.1, h - 2.0, z), iso.p(x + 0.6, h - 2.4, z), iso.p(x + 0.1, h - 2.0, z)]
    d = ImageDraw.Draw(iso.img); d.polygon(pts, fill=RED, outline=(40, 8, 8, 255))
    d.polygon([iso.p(x + 0.1, h - 0.2, z), iso.p(x + 1.1, h - 0.2, z), iso.p(x + 1.1, h - 0.5, z), iso.p(x + 0.1, h - 0.5, z)], fill=BLACK)
    cx = x + 0.6; cy = h - 1.2
    d.polygon([iso.p(cx - 0.3, cy - 0.2, z), iso.p(cx - 0.35, cy + 0.3, z), iso.p(cx - 0.15, cy + 0.1, z), iso.p(cx, cy + 0.4, z),
               iso.p(cx + 0.15, cy + 0.1, z), iso.p(cx + 0.35, cy + 0.3, z), iso.p(cx + 0.3, cy - 0.2, z)], fill=GOLDC)

def crenels(iso, x0, z0, w, dz, y, texname="muro_piedra", step=1.0, size=0.5, h=0.6):
    n = int(w / step)
    for i in range(n):
        box(iso, x0 + i * step + (step - size) / 2, z0 + dz - size, size, size, y, y + h, texname, 2.0, top_color=(170, 150, 118, 255))

def tree(iso, x, z, r=1.8, h=3.0, seed=1):
    rnd = random.Random(seed)
    cyl(iso, x, z, 0.25, 0, h * 0.55, side=(107, 74, 42, 255), top=None)
    cx, cy = iso.p(x, h, z); R = r * K
    d = ImageDraw.Draw(iso.img)
    for (dx, dy, rr, col) in [(0, 0.15, 1.0, (79, 122, 40)), (-0.35, -0.1, 0.7, (92, 140, 48)), (0.35, -0.05, 0.72, (92, 140, 48)),
                              (0, -0.35, 0.65, (116, 163, 60)), (0.15, -0.45, 0.32, (149, 191, 85))]:
        d.ellipse((cx + dx * R - rr * R, cy + dy * R - rr * R * 0.9, cx + dx * R + rr * R, cy + dy * R + rr * R * 0.9), fill=col + (255,), outline=(46, 72, 22, 255))

def rubble(iso, x0, x1, z0, z1, n=30, seed=3):
    rnd = random.Random(seed); d = ImageDraw.Draw(iso.img)
    pts = sorted([(rnd.uniform(x0, x1), rnd.uniform(z0, z1)) for _ in range(n)], key=lambda p: p[0] + p[1])
    for x, z in pts:
        r = rnd.uniform(0.18, 0.5); cx, cy = iso.p(x, 0.12, z); rr = r * K
        col = rnd.choice([STONE, STONED, (178, 86, 50, 255), (140, 124, 100, 255)])
        d.polygon([(cx + rr * math.cos(a) * rnd.uniform(0.6, 1), cy + rr * 0.6 * math.sin(a) * rnd.uniform(0.6, 1)) for a in [j * 1.05 for j in range(6)]], fill=col, outline=(42, 26, 12, 255))

# ------------------------------------------------------------------ props
def p_muralla():
    iso = new(1100, 820, (300, 380)); ground(iso, -1, 15, -1, 4.5, "tierra_camino", 5)
    box(iso, 0, 0, 3, 3, 0, 6, "muro_piedra", 2.0); crenels(iso, 0, 0, 3, 3, 6, step=1.0)
    box(iso, 9, 0, 3, 3, 0, 6, "muro_piedra", 2.0); crenels(iso, 9, 0, 3, 3, 6, step=1.0)
    box(iso, 3, 0.8, 6, 1.4, 4.2, 6.0, "muro_piedra", 2.0)                 # dintel sobre la puerta
    box(iso, 12, 1.0, 3, 1.0, 0, 4, "muro_piedra", 2.0); crenels(iso, 12, 1.0, 3, 1.0, 4)  # tramo de muralla
    # puertas de madera abiertas hacia dentro
    for hx, sgn in ((3.1, 1), (8.9, -1)):
        iso.face((hx, 0, 2.2), (sgn * 0.0 + 0, 0, -1), (0, 1, 0), 2.2, 4.0, "madera_tablones", 3.0, 0.9 if sgn > 0 else 0.75)
    banner(iso, 1.5, 3.05, 5.6); banner(iso, 10.5, 3.05, 5.6)
    return crop(iso)

def p_puente():
    iso = new(1000, 820, (300, 280)); ground(iso, -3, 9, -1, 10, "pasto", 6)
    iso.face((-3, 0.02, 6.2), (1, 0, 0), (0, 0, -1), 12, 4.0, "agua_rio", 3.0, 1.0)        # río (de z 2.2 a 6.2)
    box(iso, 0, -0.5, 6, 8, 0.25, 0.55, "madera_tablones", 3.0, top_color=(160, 112, 66, 255))
    iso.face((0, 0.55, 7.5), (1, 0, 0), (0, 0, -1), 6, 8, "madera_tablones", 3.0, 1.05)
    for x in (0.15, 5.85):
        for z in (-0.3, 1.6, 3.5, 5.4, 7.3): stick(iso, x, 0.55, z, x, 1.6, z, WOODD, 7)
        stick(iso, x, 1.5, -0.3, x, 1.5, 7.3, WOODC, 6)
    return crop(iso)

def p_tarima():
    iso = new(1200, 900, (330, 360)); ground(iso, -2, 14, -2, 9, "plaza_empedrado", 4)
    box(iso, 0, 0, 12, 6, 0, 0.6, "madera_tablones", 3.0, top_color=(160, 112, 66, 255))
    iso.face((0, 0.6, 6), (1, 0, 0), (0, 0, -1), 12, 6, "madera_tablones", 3.0, 1.05)
    box(iso, 4, 6, 4, 0.6, 0, 0.4, "madera_tablones", 3.0, top_color=(150, 104, 60, 255))       # escalón 1
    box(iso, 4.4, 6.6, 3.2, 0.6, 0, 0.2, "madera_tablones", 3.0, top_color=(150, 104, 60, 255))  # escalón 2
    # marco del fondo con banderines de los héroes y faroles
    for x in (0.3, 11.7): stick(iso, x, 0.6, 0.3, x, 4.4, 0.3, WOODD, 9)
    stick(iso, 0.3, 4.3, 0.3, 11.7, 4.3, 0.3, WOODD, 9)
    d = ImageDraw.Draw(iso.img)
    for i in range(12):
        x = 0.8 + i * 0.9; y = 4.15 - 0.35 * math.sin(math.pi * i / 11)
        d.polygon([iso.p(x - 0.35, y, 0.3), iso.p(x + 0.35, y, 0.3), iso.p(x, y - 0.7, 0.3)], fill=HEROES[i % 4], outline=(42, 26, 12, 255))
    for x in (0.3, 11.7):
        cx, cy = iso.p(x, 4.65, 0.3)
        glow = Image.new("RGBA", iso.img.size, (0, 0, 0, 0)); ImageDraw.Draw(glow).ellipse((cx - 30, cy - 30, cx + 30, cy + 30), fill=(255, 190, 90, 120))
        iso.img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(10)))
        d.rectangle((cx - 8, cy - 12, cx + 8, cy + 10), fill=(255, 214, 120, 255), outline=(42, 26, 12, 255))
    # marca de la bardo
    cx, cy = iso.p(6, 0.6, 3)
    d.ellipse((cx - 34, cy - 18, cx + 34, cy + 18), outline=(178, 102, 230, 255), width=5)
    d.text((cx - 7, cy - 14), "♪", fill=(178, 102, 230, 255), font=F(FIRAB, 24))
    return crop(iso)

def p_fuente():
    iso = new(); ground(iso, -4.5, 4.5, -4.5, 4.5, "plaza_empedrado", 4)
    cyl(iso, 0, 0, 3.0, 0, 0.8, "muro_piedra", 2.0, top=(185, 168, 136, 255))
    top = ell(iso, 0, 0, 2.6, 0.8); ImageDraw.Draw(iso.img).polygon(top, fill=(95, 176, 216, 255), outline=(60, 110, 140, 255))
    cyl(iso, 0, 0, 0.45, 0.8, 2.2, "muro_piedra", 2.0, top=(185, 168, 136, 255))
    cyl(iso, 0, 0, 1.0, 2.2, 2.4, "muro_piedra", 2.0, top=(95, 176, 216, 255))
    d = ImageDraw.Draw(iso.img)
    for a in range(0, 360, 45):
        x1, z1 = 1.9 * math.cos(math.radians(a)), 1.9 * math.sin(math.radians(a))
        pts = [iso.p(0.9 * math.cos(math.radians(a)) * t / 1.9 + (x1 - 0.9 * math.cos(math.radians(a))) * (t / 1.9), 2.4 + 0.5 * math.sin(math.pi * t / 1.9) - 1.6 * (t / 1.9) ** 2,
                     0.9 * math.sin(math.radians(a)) * t / 1.9 + (z1 - 0.9 * math.sin(math.radians(a))) * (t / 1.9)) for t in [i * 0.1 for i in range(20)]]
        d.line(pts, fill=(205, 238, 250, 230), width=4)
    return crop(iso)

def p_pozo():
    iso = new(); ground(iso, -3, 3, -3, 3, "plaza_empedrado", 4)
    cyl(iso, 0, 0, 1.0, 0, 0.9, "muro_piedra", 2.0, top=(140, 124, 100, 255))
    ImageDraw.Draw(iso.img).polygon(ell(iso, 0, 0, 0.75, 0.9), fill=(30, 40, 48, 255))
    for x in (-1.0, 1.0): stick(iso, x, 0.9, 0, x, 2.6, 0, WOODD, 8)
    stick(iso, -1.1, 2.3, 0, 1.1, 2.3, 0, WOODC, 6)
    # techito a dos aguas
    for sz in (-1, 1):
        poly = [iso.p(-1.3, 2.6, 0), iso.p(1.3, 2.6, 0), iso.p(1.3, 2.1, sz * 0.9), iso.p(-1.3, 2.1, sz * 0.9)]
        fill_tex(iso, poly, "techo_tejas", 1.2, 1.0 if sz > 0 else 0.8)
    stick(iso, 0.2, 2.3, 0, 0.2, 1.4, 0, (60, 40, 20, 255), 2)
    cx, cy = iso.p(0.2, 1.3, 0); ImageDraw.Draw(iso.img).rectangle((cx - 9, cy - 4, cx + 9, cy + 12), fill=WOODC, outline=(42, 26, 12, 255))
    return crop(iso)

def stall(iso, x0, z0, fallen=False):
    if not fallen:
        box(iso, x0, z0, 3, 1.4, 0, 0.9, "madera_tablones", 3.0, top_color=(160, 112, 66, 255))
        for x, z in ((x0, z0), (x0 + 3, z0), (x0, z0 + 1.4), (x0 + 3, z0 + 1.4)): stick(iso, x, 0.9, z, x, 2.4, z, WOODD, 6)
        d = ImageDraw.Draw(iso.img)
        for i in range(6):
            col = (192, 57, 43, 255) if i % 2 == 0 else (236, 214, 166, 255)
            d.polygon([iso.p(x0 + i * 0.5, 2.6, z0 - 0.2), iso.p(x0 + (i + 1) * 0.5, 2.6, z0 - 0.2),
                       iso.p(x0 + (i + 1) * 0.5, 2.1, z0 + 1.8), iso.p(x0 + i * 0.5, 2.1, z0 + 1.8)], fill=col, outline=(90, 34, 16, 255))
        for i, col in enumerate([(231, 120, 50), (120, 170, 60), (200, 60, 60)]):
            cx, cy = iso.p(x0 + 0.6 + i * 0.9, 1.05, z0 + 0.7); d.ellipse((cx - 14, cy - 9, cx + 14, cy + 9), fill=col + (255,), outline=(42, 26, 12, 255))
    else:
        box(iso, x0, z0 + 0.3, 3, 0.9, 0, 1.4, "madera_tablones", 3.0, top_color=(122, 82, 44, 255))  # mesa de lado
        for x in (x0 + 0.2, x0 + 2.8): stick(iso, x, 0.9, z0 + 1.2, x, 0.9, z0 + 2.6, WOODD, 7)         # patas al aire
        d = ImageDraw.Draw(iso.img)
        d.polygon([iso.p(x0 - 0.3, 0.05, z0 + 2.8), iso.p(x0 + 3.2, 0.05, z0 + 2.8), iso.p(x0 + 3.0, 0.05, z0 + 4.4), iso.p(x0 - 0.5, 0.05, z0 + 4.2)],
                  fill=(192, 57, 43, 255), outline=(90, 34, 16, 255))
        stick(iso, x0 + 0.2, 0.1, z0 + 1.5, x0 + 1.8, 0.1, z0 - 0.3, WOODD, 6)
        for i, col in enumerate([(231, 120, 50), (120, 170, 60), (200, 60, 60), (231, 120, 50)]):
            cx, cy = iso.p(x0 + 0.4 + i * 0.8, 0.1, z0 + 3.2 + (i % 2) * 0.6); d.ellipse((cx - 12, cy - 8, cx + 12, cy + 8), fill=col + (255,), outline=(42, 26, 12, 255))

def p_puestos():
    iso = new(1000, 800, (260, 300)); ground(iso, -1, 9, -1, 6, "plaza_empedrado", 4)
    stall(iso, 0, 0, False); stall(iso, 4.8, 0.5, True)
    return crop(iso)

def p_barricada():
    iso = new(1000, 760, (250, 330)); ground(iso, -1, 7, -1, 4, "tierra_camino", 5)
    d = ImageDraw.Draw(iso.img)
    stick(iso, -0.2, 0.9, 1.5, 6.2, 0.9, 1.5, (110, 70, 36, 255), 14)              # tronco largo
    for i in range(7):
        x = i
        for (xa, xb) in ((x - 0.7, x + 0.7), (x + 0.7, x - 0.7)):
            stick(iso, xa, 0, 1.5, xb, 2.0, 1.5, WOODD, 10)
            tx, ty = iso.p(xb, 2.0, 1.5); d.polygon([(tx - 5, ty + 6), (tx + 5, ty + 6), (tx + (4 if xb > xa else -4), ty - 10)], fill=(214, 200, 170, 255))
    stick(iso, -0.2, 0.9, 1.5, 6.2, 0.9, 1.5, WOODC, 8)
    for x in (0.5, 3.2, 5.6): stick(iso, x, 0.75, 1.5, x, 1.05, 1.5, (60, 40, 20, 255), 4)  # amarres
    return crop(iso)

def p_escombros():
    iso = new(900, 640, (240, 230)); ground(iso, -1, 6, -1, 4, "tierra_camino", 5)
    rubble(iso, 0, 5, 0, 3, 40, 5)
    for (a, b, c, e) in [(0.5, 2.6, 3.8, 0.8), (1.2, 0.4, 3.0, 2.8), (3.0, 2.8, 4.6, 0.6)]:
        stick(iso, a, 0.25, b, c, 0.6, e, WOODD, 9)
    cyl(iso, 4.2, 2.6, 0.45, 0, 0.9, side=(132, 84, 46, 255), top=(150, 104, 60, 255))   # barril
    return crop(iso)

def p_vegetacion():
    iso = new(1000, 760, (280, 280)); ground(iso, -2, 9, -2, 5, "pasto", 6)
    tree(iso, 1, 1, 1.9, 3.4, 1); tree(iso, 7, 0.5, 1.5, 2.8, 2)
    # seto
    box(iso, 2.5, 3, 4, 1.0, 0, 1.1, "pasto", 1.5, top_color=(92, 140, 48, 255))
    return crop(iso)

def p_valla_estandarte():
    iso = new(1000, 760, (260, 300)); ground(iso, -1, 9, -1, 4, "pasto", 6)
    for x in [0, 1, 2, 3, 4]:
        stick(iso, x, 0, 2.5, x, 1.2, 2.5, WOODD, 8)
    stick(iso, 0, 0.5, 2.5, 4, 0.5, 2.5, WOODC, 6); stick(iso, 0, 1.0, 2.5, 4, 1.0, 2.5, WOODC, 6)
    banner(iso, 6.0, 1.5, 4.0)
    # antorcha
    stick(iso, 8, 0, 2.5, 8, 2.2, 2.5, WOODD, 8)
    cx, cy = iso.p(8, 2.45, 2.5)
    glow = Image.new("RGBA", iso.img.size, (0, 0, 0, 0)); ImageDraw.Draw(glow).ellipse((cx - 40, cy - 40, cx + 40, cy + 40), fill=(255, 160, 60, 140))
    iso.img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(12)))
    ImageDraw.Draw(iso.img).polygon([(cx - 9, cy + 8), (cx + 9, cy + 8), (cx, cy - 22)], fill=(255, 196, 80, 255))
    return crop(iso)

PROPS = [
    ("MURALLA Y PUERTA", "muralla_puerta", p_muralla, ["Torres 3 × 3 × 6 m · paso de 6 m", "Módulo de muralla 3 m · alto 4 m · grosor 1 m", "En el mapa: perímetro ≈ 330 m + 1 puerta"]),
    ("PUENTE Y RÍO", "puente", p_puente, ["Puente 6 × 8 m · baranda 1 m", "Río de 4 m: no caminable (NavMesh)", "En el mapa: 1 · paso a la gran plaza"]),
    ("TARIMA DE LA BARDO", "tarima", p_tarima, ["12 × 6 m · alto 0,6 m · 2 escalones", "Marco con banderines de los héroes", "Marca de la bardo para el final (paso 6)"]),
    ("FUENTE", "fuente", p_fuente, ["Pileta Ø 6 m · alto 0,8 m", "Columna y taza central 2,4 m", "En el mapa: 1 · entrada de la plaza"]),
    ("POZO", "pozo", p_pozo, ["Brocal Ø 2 m · techito de tejas", "Alto total 2,6 m", "En el mapa: 1 · patio del pozo"]),
    ("PUESTOS DEL MERCADO", "puestos", p_puestos, ["Puesto 3 × 1,4 m · toldo a 2,4 m", "Variante volcada (sirve de cobertura)", "En el mapa: 4 a 6 · mercado"]),
    ("BARRICADA", "barricada", p_barricada, ["Tramo de 6 m · alto 2 m · estacas", "Cierra la arena en cada oleada", "En el mapa: 4 · se activa por script"]),
    ("ESCOMBROS", "escombros", p_escombros, ["Montón de 5 × 3 m · piedra, vigas, barril", "Decorativo: NavMesh Obstacle", "En el mapa: 6 a 8 · barrio y patio"]),
    ("ÁRBOLES Y SETOS", "vegetacion", p_vegetacion, ["Árbol Ø 3–4 m · alto 3–3,5 m", "Seto 4 × 1 × 1,1 m", "Fuera de la muralla y en los patios"]),
    ("VALLA, ESTANDARTE, ANTORCHA", "valla_estandarte", p_valla_estandarte, ["Valla de 4 m · estandarte del rey 4 m", "Antorcha 2,4 m con luz cálida (baked)", "Estandartes en la puerta y el ayuntamiento"]),
]

CW, CARD_W, CARD_H, COLS = 2030, 480, 560, 4
renders = []
for title, slug, fn, lines in PROPS:
    im = fn(); im.save(os.path.join(OUT, f"{slug}.png")); renders.append((title, im, lines)); print("render", slug, im.size)
TOP = 150; rows = math.ceil(len(renders) / COLS)
BOTTOM_Y = TOP + rows * (CARD_H + 22) + 6
CH = BOTTOM_Y + 360
sheet = Image.new("RGB", (CW, CH), (243, 233, 210)); d = ImageDraw.Draw(sheet)
d.text((40, 30), "THE LAST BEAT · KIT DE PROPS DEL NIVEL 1", font=F(ANTON, 52), fill=(58, 37, 16))
d.text((42, 100), "Todo lo que no es casa · renders con las texturas del pack, a escala (34 px = 1 m)", font=F(FIRA, 22), fill=(110, 78, 42))
for i, (title, im, lines) in enumerate(renders):
    cx, cy = 30 + (i % COLS) * (CARD_W + 20), TOP + (i // COLS) * (CARD_H + 22)
    d.rounded_rectangle((cx, cy, cx + CARD_W, cy + CARD_H), 16, fill=(252, 246, 232), outline=(140, 98, 52), width=3)
    d.text((cx + 18, cy + 12), f"{i + 1}. {title}", font=F(ANTON, 27), fill=(58, 37, 16))
    bw, bh = CARD_W - 32, CARD_H - 170
    s = min(bw / im.width, bh / im.height, 1.0); r = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    sheet.paste(r, (int(cx + (CARD_W - r.width) / 2), int(cy + 56 + (bh - r.height) / 2)), r)
    for j, ln in enumerate(lines):
        d.text((cx + 18, cy + CARD_H - 108 + j * 32), ln, font=F(FIRAB if j == 0 else FIRA, 19), fill=(58, 37, 16) if j == 0 else (90, 62, 34))
# texturas y notas
y0 = BOTTOM_Y + 10
d.text((40, y0), "TEXTURAS", font=F(ANTON, 32), fill=(58, 37, 16))
for i, (name, desc, new_) in enumerate([("agua_rio", "NUEVA · río (o base de un shader de agua) · tile 3 m", True),
                                         ("madera_tablones", "Puente, tarima, puestos, barricadas, valla", False),
                                         ("muro_piedra", "Muralla, torres, fuente, pozo", False), ("techo_tejas", "Techito del pozo", False)]):
    tx, ty = 40, y0 + 52 + i * 70
    t = Image.open(os.path.join(TEX_DIR, name + ".png")).convert("RGB").resize((56, 56), Image.LANCZOS)
    sheet.paste(t, (tx, ty)); d.rectangle((tx, ty, tx + 56, ty + 56), outline=(94, 59, 30), width=2)
    d.text((tx + 72, ty + 2), name + ".png", font=F(FIRAB, 19), fill=(58, 37, 16)); d.text((tx + 72, ty + 28), desc, font=F(FIRA, 17), fill=(90, 62, 34))
    tag = "NUEVA" if new_ else "OK"; tw = d.textlength(tag, font=F(FIRAB, 15))
    d.rounded_rectangle((tx + 520, ty + 14, tx + 540 + tw, ty + 40), 8, fill=(201, 138, 62) if new_ else (116, 163, 60)); d.text((tx + 530, ty + 16), tag, font=F(FIRAB, 15), fill=(255, 255, 255))
x2 = 760
d.text((x2, y0), "PARA UNITY", font=F(ANTON, 32), fill=(58, 37, 16))
notes = ["Props con BoxCollider simple; escombros y fuente como NavMesh Obstacle (carve).",
         "Barricadas: prefab con collider + NavMesh Obstacle, activado por el script de la oleada.",
         "Tarima: NavMesh aparte (sube 0,6 m) y dos Transforms: PuntoBardo y CamaraFinal.",
         "Río: plano con agua_rio y un shader de desplazamiento de UV; NavMesh lo excluye.",
         "Árboles y setos fuera de la muralla: sin collider (no se puede llegar), Static.",
         "Antorchas: luz baked + partículas en pool; nada de luces en tiempo real extra."]
for i, t in enumerate(notes):
    d.text((x2, y0 + 52 + i * 40), "•  " + t, font=F(FIRA, 19), fill=(58, 37, 16))
out = os.path.join(OUT, "kit_props_nivel1.png"); sheet.save(out); print(out, sheet.size)
