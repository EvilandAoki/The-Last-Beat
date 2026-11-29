"""Hoja del kit de casas del nivel 1: 6 modelos con render isométrico (texturas reales), medidas, uso en el mapa,
validación de texturas, piezas modulares y notas para Unity. Uso: python house_kit.py <carpeta_salida>"""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iso_house import *
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
ANTON = "/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf"
FIRA = "/usr/share/fonts/truetype/google-fonts/ofl/firasans/FiraSans-SemiBold.ttf"
FIRAB = "/usr/share/fonts/truetype/google-fonts/ofl/firasans/FiraSans-Bold.ttf"
F = lambda p, s: ImageFont.truetype(p, s)
K = 30  # px por metro en los renders

def new(w=1100, h=900, origin=(330, 300)): return Iso((w, h), K, origin)

# ---------------------------------------------------------------- modelos
def casa_pequena():
    iso = new()
    house(iso, 8, 6, 3.0, 2.2, front_items=[(door, 2.6), (window, 5.8, 1.2)], side_items=[(window, 3.0, 1.2)])
    return crop(iso)

def casa_mediana():
    iso = new()
    house(iso, 8, 8, 3.2, 2.8, chimney=(5.6, 0.9), front_items=[(door, 4.0), (window, 1.9, 1.3), (window, 6.1, 1.3)],
          side_items=[(window, 4.0, 1.3)])
    return crop(iso)

def casa_larga():
    iso = new()
    house(iso, 10, 8, 3.5, 2.8, chimney=(2.2, 0.9),
          front_items=[(door, 5.0), (window, 1.8, 1.4), (window, 3.4, 1.4), (window, 6.6, 1.4), (window, 8.2, 1.4)],
          side_items=[(window, 2.4, 1.4), (window, 5.6, 1.4)])
    return crop(iso)

def casa_danada():
    iso = new()
    W, D, H, Hr, o = 8, 8, 3.2, 2.8, 0.5
    Fc, Sd = house(iso, W, D, H, Hr, chimney=None, wall_tint=(150, 140, 125),
                   front_items=[(door, 4.0), (window, 1.9, 1.3)],
                   side_items=[(lambda i, f, u, v: window(i, f, u, v, boarded=True), 4.0, 1.3)])
    # boquete en el muro frontal
    o_, au, av = Fc
    iso.poly_on(o_, au, av, [(5.3, 0.8), (6.0, 2.3), (6.9, 2.0), (7.4, 1.1), (7.0, 0.8)], (30, 20, 14, 255), (42, 26, 12, 255))
    # agujero en el techo con vigas rotas y hollín
    s = math.hypot(Hr, D / 2 + o); ro, rau, rav = (-o, H, D + o), (1, 0, 0), (0, Hr / s, -(D / 2 + o) / s)
    soot = Image.new("RGBA", iso.img.size, (0, 0, 0, 0)); sd = ImageDraw.Draw(soot)
    sd.polygon([iso.fp(ro, rau, rav, u, v) for u, v in [(3.2, 0.6), (4.0, 3.9), (7.4, 3.7), (7.9, 0.9)]], fill=(20, 14, 10, 150))
    iso.img.alpha_composite(soot.filter(ImageFilter.GaussianBlur(10)))
    iso.poly_on(ro, rau, rav, [(3.9, 1.1), (4.4, 3.2), (6.0, 3.5), (7.2, 2.6), (6.8, 1.0), (5.2, 1.5)], (28, 18, 12, 255), (60, 30, 14, 255))
    for u0, v0, u1, v1 in [(3.6, 1.6, 7.0, 2.1), (4.2, 2.8, 6.4, 3.0), (5.0, 0.9, 5.5, 3.6)]:
        iso.line_on(ro, rau, rav, u0, v0, u1, v1, (110, 70, 36, 255), 6)
    # escombros frente a la casa
    rnd = random.Random(4); d = ImageDraw.Draw(iso.img)
    for _ in range(26):
        x, z, r = rnd.uniform(4.6, 8.4), rnd.uniform(D + 0.2, D + 1.8), rnd.uniform(0.15, 0.4)
        cx, cy = iso.p(x, 0.1, z); rr = r * K
        col = rnd.choice([(150, 132, 104), (120, 104, 84), (178, 86, 50), (100, 66, 36)])
        d.polygon([(cx + rr * math.cos(a) * rnd.uniform(0.6, 1), cy + rr * 0.6 * math.sin(a) * rnd.uniform(0.6, 1)) for a in [j * 1.1 for j in range(6)]],
                  fill=col + (255,), outline=(42, 26, 12, 255))
    for (x0, z0, x1, z1) in [(5.0, D + 1.2, 7.6, D + 0.4), (4.8, D + 0.5, 6.4, D + 1.9)]:
        d.line([iso.p(x0, 0.15, z0), iso.p(x1, 0.15, z1)], fill=(90, 56, 28, 255), width=7)
    return crop(iso)

def granero():
    iso = new(1200, 1000, (360, 330))
    W, D, H, Hr = 14, 10, 4.0, 3.5
    Fc, Sd = house(iso, W, D, H, Hr, wall="madera", base_h=0.5, timbered=False, roof_tint=(122, 82, 48),
                   front_items=[(window, 3.5, 2.2), (window, 10.5, 2.2), (door, 7.0)],
                   side_items=[(lambda i, f, u: door(i, f, u, w=3.4, h=3.2, double=True, brace=True, color=(132, 84, 46, 255)), 5.0)])
    # puerta del pajar en el gablete
    o_, au, av = Sd
    iso.rect_on(o_, au, av, 4.1, 4.4, 5.9, 5.9, (40, 26, 16, 255))
    iso.line_on(o_, au, av, 4.1, 4.4, 5.9, 5.9, FRAME, 3); iso.line_on(o_, au, av, 4.1, 5.9, 5.9, 4.4, FRAME, 3)
    return crop(iso)

def ayuntamiento():
    iso = new(1500, 1150, (420, 460))
    W, D, H, Hr = 20, 10, 7.0, 3.0
    Fc, Sd = house(iso, W, D, H, Hr, wall="piedra", base_h=0, timbered=False,
                   front_items=[(lambda i, f, u: door(i, f, u, w=3.0, h=3.6, double=True), 10.0)] +
                               [(window, u, 1.4, 1.1, 1.6) for u in (3, 6, 14, 17)] + [(window, u, 4.4, 1.1, 1.6) for u in (3, 6, 14, 17)],
                   side_items=[(window, u, v, 1.1, 1.6) for u in (3, 7) for v in (1.4, 4.4)])
    # balcón sobre el portón (por donde aparece el teniente)
    box(iso, 8, D, 4, 1.4, 3.9, 4.2, "madera_tablones", 3.0, top_color=(150, 104, 60, 255))
    d = ImageDraw.Draw(iso.img)
    for x in [8 + 0.5 * i for i in range(9)]:
        d.line([iso.p(x, 4.2, D + 1.4), iso.p(x, 5.0, D + 1.4)], fill=FRAME, width=3)
    d.line([iso.p(8, 5.0, D + 1.4), iso.p(12, 5.0, D + 1.4)], fill=FRAME, width=5)
    # estandartes del rey (rojo y negro con corona dorada)
    o_, au, av = Fc
    for u in (7.0, 13.0):
        iso.poly_on(o_, au, av, [(u - 0.6, 6.6), (u + 0.6, 6.6), (u + 0.6, 3.9), (u, 3.4), (u - 0.6, 3.9)], (168, 30, 34, 255), (40, 8, 8, 255))
        iso.rect_on(o_, au, av, u - 0.6, 6.2, u + 0.6, 6.6, (24, 16, 16, 255), width=1)
        iso.poly_on(o_, au, av, [(u - 0.35, 4.9), (u - 0.4, 5.5), (u - 0.17, 5.25), (u, 5.65), (u + 0.17, 5.25), (u + 0.4, 5.5), (u + 0.35, 4.9)], (231, 193, 75, 255))
    # torre del campanario sobre la cumbrera
    yb, yt = H + Hr - 1.0, H + Hr + 3.5
    box(iso, 8.5, 3.5, 3, 3, yb, yt, "muro_piedra", 2.0)
    for face in [((8.5, yb, 6.5), (1, 0, 0), (0, 1, 0)), ((11.5, yb, 6.5), (0, 0, -1), (0, 1, 0))]:
        iso.poly_on(face[0], face[1], face[2], [(0.8, 2.2), (0.8, 3.6), (1.5, 4.0), (2.2, 3.6), (2.2, 2.2)], (26, 18, 14, 255), (42, 26, 12, 255))
    for o_t, au_t, apex_dir in [((8.5, yt, 6.5), (1, 0, 0), (0, 2.4, -1.5)), ((11.5, yt, 6.5), (0, 0, -1), (-1.5, 2.4, 0))]:
        n = math.sqrt(sum(c * c for c in apex_dir)); av_t = tuple(c / n for c in apex_dir)
        iso.face(o_t, au_t, av_t, 3.0, n, "techo_tejas", 1.5, 1.0 if au_t[0] else 0.82, tri="apex")
    return crop(iso)

MODELS = [
    ("CASA PEQUEÑA", "casa_pequena", casa_pequena,
     ["Planta 8 × 6 m · muro 3 m · cumbrera 5,2 m", "En el mapa: 3 enteras + 1 dañada", "Mercado, patio y bordes de la plaza",
      "Texturas: yeso_pared · muro_piedra · techo_tejas"]),
    ("CASA MEDIANA", "casa_mediana", casa_mediana,
     ["Planta 8 × 8 m · muro 3,2 m · cumbrera 6 m · chimenea", "En el mapa: 3 enteras", "Mercado y plaza (esquinas sur)",
      "Texturas: yeso_pared · muro_piedra · techo_tejas"]),
    ("CASA LARGA", "casa_larga", casa_larga,
     ["Planta 10 × 8 m · muro 3,5 m · cumbrera 6,3 m", "En el mapa: 4 enteras", "Patio del pozo y lados norte de la plaza",
      "Texturas: yeso_pared · muro_piedra · techo_tejas"]),
    ("CASA DAÑADA", "casa_danada", casa_danada,
     ["Variante de la mediana: techo roto, boquete,", "ventana tapiada, hollín y escombros", "En el mapa: 4 · barrio en ruinas y patio",
      "Muros con tinte gris: el ataque los ensució"]),
    ("GRANERO · REFUGIO", "granero", granero,
     ["Planta 14 × 10 m · muro 4 m · cumbrera 7,5 m", "Portón doble 3,4 × 3,2 m y puerta de pajar", "En el mapa: 1 · aldeanos escondidos (paso 3)",
      "Texturas: madera_tablones · techo_tejas (tinte madera)"]),
    ("AYUNTAMIENTO", "ayuntamiento", ayuntamiento,
     ["Planta 20 × 10 m · muro 7 m · cumbrera 10 m · torre 13,5 m", "Balcón y portón: por ahí sale el teniente (paso 5)",
      "Estandartes del rey: el ejército tomó el edificio", "Texturas: muro_piedra · techo_tejas · madera"]),
]

# ---------------------------------------------------------------- hoja
CW, CARD_W, CARD_H, COLS = 2010, 640, 700, 3
renders = []
for title, slug, fn, lines in MODELS:
    im = fn(); im.save(os.path.join(OUT, f"{slug}.png")); renders.append((title, im, lines)); print("render", slug, im.size)

TOP = 150
rows = math.ceil(len(renders) / COLS)
BOTTOM_Y = TOP + rows * (CARD_H + 24) + 10
CH = BOTTOM_Y + 585
sheet = Image.new("RGB", (CW, CH), (243, 233, 210)); d = ImageDraw.Draw(sheet)
d.text((40, 30), "THE LAST BEAT · KIT DE CASAS DEL NIVEL 1", font=F(ANTON, 52), fill=(58, 37, 16))
d.text((42, 100), "6 modelos para las 16 casas del boceto v2 · renders con las texturas reales del pack, a escala (30 px = 1 m)",
       font=F(FIRA, 22), fill=(110, 78, 42))
for i, (title, im, lines) in enumerate(renders):
    cx, cy = 30 + (i % COLS) * (CARD_W + 25), TOP + (i // COLS) * (CARD_H + 24)
    d.rounded_rectangle((cx, cy, cx + CARD_W, cy + CARD_H), 18, fill=(252, 246, 232), outline=(140, 98, 52), width=3)
    d.text((cx + 22, cy + 14), f"{i + 1}. {title}", font=F(ANTON, 32), fill=(58, 37, 16))
    box_w, box_h = CARD_W - 40, CARD_H - 230
    s = min(box_w / im.width, box_h / im.height, 1.0)
    r = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    sheet.paste(r, (int(cx + (CARD_W - r.width) / 2), int(cy + 64 + (box_h - r.height) / 2)), r)
    ty = cy + CARD_H - 156
    for j, ln in enumerate(lines):
        d.text((cx + 22, ty + j * 34), ln, font=F(FIRAB if j == 0 else FIRA, 21), fill=(58, 37, 16) if j == 0 else (90, 62, 34))

# --- texturas
y0 = BOTTOM_Y
d.text((40, y0), "TEXTURAS · VALIDACIÓN", font=F(ANTON, 34), fill=(58, 37, 16))
texs = [("yeso_pared", "NUEVA · paredes de las casas · tile 2,5 m", True), ("techo_tejas", "Techos · tile 2,5 m · filas paralelas al alero", False),
        ("muro_piedra", "Zócalo, ayuntamiento, chimeneas, muralla · 2 m", False), ("madera_tablones", "Granero, puertas, balcón, tarima · 3 m", False),
        ("plaza_empedrado", "Mercado, patio y plaza · 4 m", False), ("tierra_camino", "Camino y calles · 5 m", False), ("pasto", "Patios y exterior · 6 m", False)]
for i, (name, desc, new_) in enumerate(texs):
    tx, ty = 40, y0 + 56 + i * 72
    t = Image.open(os.path.join(TEX_DIR, name + ".png")).convert("RGB").resize((60, 60), Image.LANCZOS)
    sheet.paste(t, (tx, ty)); d.rectangle((tx, ty, tx + 60, ty + 60), outline=(94, 59, 30), width=2)
    d.text((tx + 76, ty + 2), name + ".png", font=F(FIRAB, 20), fill=(58, 37, 16))
    d.text((tx + 76, ty + 30), desc, font=F(FIRA, 18), fill=(90, 62, 34))
    tag = "NUEVA" if new_ else "OK"
    tw = d.textlength(tag, font=F(FIRAB, 16))
    d.rounded_rectangle((tx + 560, ty + 14, tx + 580 + tw, ty + 42), 8, fill=(201, 138, 62) if new_ else (116, 163, 60))
    d.text((tx + 570, ty + 17), tag, font=F(FIRAB, 16), fill=(255, 255, 255))

# --- piezas modulares
x1 = 700
d.text((x1, y0), "PIEZAS MODULARES (PROBUILDER)", font=F(ANTON, 34), fill=(58, 37, 16))
pieces = ["Muro de 2 m: liso, con ventana y con puerta (3 variantes)", "Esquina con viga · zócalo de piedra 0,8 m",
          "Gablete a medida por planta (6, 8, 10 y 14 m)", "Techo a dos aguas por planta, con alero de 0,5 m",
          "Chimenea 0,9 × 1 m · cumbrera · canto del techo", "Daños: boquete, agujero de techo, vigas rotas, escombros",
          "Extras: portón doble, puerta de pajar, balcón,", "    estandarte del rey, torre del campanario"]
for i, t in enumerate(pieces):
    d.text((x1, y0 + 58 + i * 38), ("   " + t.strip()) if t.startswith(" ") else "•  " + t, font=F(FIRA, 20), fill=(58, 37, 16))

# --- notas unity
x2 = 1360
d.text((x2, y0), "PARA UNITY", font=F(ANTON, 34), fill=(58, 37, 16))
notes = ["Pivote en el centro de la planta, a nivel del suelo.", "BoxCollider del tamaño de la planta; sin interiores.",
         "Marcar como Static: static batching y lightmaps.", "4 materiales compartidos (yeso, piedra, tejas,",
         "    madera) → el SRP Batcher agrupa todo.", "Altura máxima 6–7 m cerca del recorrido para", "    no tapar al jugador con la cámara cenital.",
         "El ayuntamiento va al borde norte: la cámara", "    nunca queda detrás.", "Ajustar el boceto: las casas del barrio usan", "    estas plantas (8 × 6, 8 × 8, 10 × 8)."]
for i, t in enumerate(notes):
    d.text((x2, y0 + 58 + i * 38), t, font=F(FIRA, 20), fill=(58, 37, 16))

out = os.path.join(OUT, "kit_casas_nivel1.png"); sheet.save(out); print(out, sheet.size)
