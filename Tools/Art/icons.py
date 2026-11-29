"""Íconos de habilidades (v2): mini-ilustraciones con las armas reales del concept art y la acción concreta de cada habilidad.
Se dibujan a 1024 px y se reducen a 256 px (antialias). Salida: Art/UI/Icons/*.png y Art/UI/Icons/SinMarco/*.png"""
import os, sys, math, subprocess, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from fx import *
from PIL import Image, ImageDraw, ImageFilter

S = 1024
from common import UI_ICONS, UI_ICONS_BARE, CUTOUTS
CUT = os.environ.get("TLB_CUTOUTS", str(CUTOUTS))
OUT_FRAMED, OUT_BARE = str(UI_ICONS), str(UI_ICONS_BARE)
os.makedirs(OUT_FRAMED, exist_ok=True); os.makedirs(OUT_BARE, exist_ok=True)

SWORD = choke(Image.open(os.path.join(CUT, "Caballero_Espadon.png")).convert("RGBA"), 1)
LUTE = choke(Image.open(os.path.join(CUT, "Bardo_Laud.png")).convert("RGBA"), 1)
SW_LEN = SWORD.height  # la punta está abajo, el pomo arriba

M, R = 40, 150  # margen y radio del área de arte (a 1024 px)

def art_mask():
    m = Image.new("L", (S, S), 0); ImageDraw.Draw(m).rounded_rectangle((M, M, S - M, S - M), R, fill=255); return m

def vignette(c, strength=0.55):
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    t = np.clip(np.sqrt((xx - S / 2) ** 2 + (yy - S / 2) ** 2) / (S * 0.62), 0, 1) ** 2.2
    v = layer((S, S)); v.putalpha(Image.fromarray((t * 255 * strength).astype(np.uint8)))
    c.alpha_composite(v)

def sword_from_hilt(canvas, hilt, tip_dir, scale, alpha=1.0, img=None, outline=True):
    """Pone el espadón con el pomo en `hilt` y la punta hacia tip_dir (grados de pantalla).
    Con outline, dibuja antes un contorno oscuro para que el arma se separe del fondo a tamaño pequeño."""
    L = SW_LEN * scale
    cx = hilt[0] + math.cos(math.radians(tip_dir)) * L / 2
    cy = hilt[1] + math.sin(math.radians(tip_dir)) * L / 2
    src = img or SWORD
    if outline and img is None:
        dark = silhouette(src, "#070A18").filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(3))
        place(canvas, dark, (cx, cy), sword_angle(tip_dir), scale, alpha * 0.9)
    place(canvas, src, (cx, cy), sword_angle(tip_dir), scale, alpha)

def note(d, x, y, s, fill, double=False):
    """Corchea (o semicorchea doble) dibujada a mano."""
    d.ellipse((x - s * 0.55, y - s * 0.38, x + s * 0.45, y + s * 0.38), fill=fill)
    d.rectangle((x + s * 0.30, y - s * 1.7, x + s * 0.45, y), fill=fill)
    if double:
        x2 = x + s * 1.15
        d.ellipse((x2 - s * 0.55, y - s * 0.6, x2 + s * 0.45, y + s * 0.16), fill=fill)
        d.rectangle((x2 + s * 0.30, y - s * 1.95, x2 + s * 0.45, y - s * 0.22), fill=fill)
        d.polygon([(x + s * 0.30, y - s * 1.7), (x2 + s * 0.45, y - s * 1.95), (x2 + s * 0.45, y - s * 1.6), (x + s * 0.30, y - s * 1.35)], fill=fill)
    else:
        d.polygon([(x + s * 0.45, y - s * 1.7), (x + s * 1.05, y - s * 1.1), (x + s * 0.95, y - s * 0.95), (x + s * 0.45, y - s * 1.35)], fill=fill)

# ------------------------------------------------------------------------------------------------ íconos
def atk_debil():
    c = radial_bg((S, S), "#3D7BD8", "#0A1532", center=(620, 420), radius=760)
    # tres cortes concéntricos = combo de 3 golpes
    for r, w, col in [(470, 70, "#9AD8FF"), (590, 60, "#7CC6FF"), (710, 50, "#5DAEF5")]:
        c.alpha_composite(crescent((S, S), (150, 930), r, 262, 352, w, col))
    sword_from_hilt(c, (175, 935), 312, 0.98)
    d = ImageDraw.Draw(c)
    for i in range(3):  # 3 rombos de combo
        x, y = 700 + i * 92, 905
        d.polygon([(x, y - 34), (x + 30, y), (x, y + 34), (x - 30, y)], fill=rgba("#F6C64F"), outline=rgba("#5E3B1E"))
    return c

def atk_fuerte():
    c = radial_bg((S, S), "#F08A2E", "#2E0E04", center=(512, 820), radius=820)
    # estelas hacia abajo + copias del espadón
    lines = [((x, 60), (x, 600)) for x in (380, 440, 584, 644)]
    c.alpha_composite(speed_lines((S, S), lines, "#FFE3A6", 14))
    for k, off in enumerate((-200, -100)):
        sword_from_hilt(c, (512, 70 + off + 30), 90, 0.86, alpha=0.18 + 0.14 * k, img=silhouette(SWORD, "#FFD27A"))
    # suelo
    d = ImageDraw.Draw(c)
    d.rectangle((0, 830, S, S), fill=rgba("#3A1A08"))
    d.ellipse((150, 780, 874, 890), outline=rgba("#FFB347"), width=14)
    for ang, ln in [(200, 330), (225, 260), (250, 200), (290, 200), (315, 260), (340, 330), (180, 280), (0, 280)]:
        a = math.radians(ang); d.line((512, 835, 512 + ln * math.cos(a), 835 + ln * 0.25 * abs(math.sin(a)) + 20), fill=rgba("#FFCF6A"), width=12)
    c.alpha_composite(rocks((S, S), (512, 820), 9, 18, 40, 300, "#7A5230", seed=4))
    c.alpha_composite(burst((S, S), (512, 815), 70, 270, 12, "#FFB347", seed=8))
    sword_from_hilt(c, (512, 90), 90, 0.86)
    return c

def hab_embestida():
    c = radial_bg((S, S), "#2F8FE0", "#08142E", center=(700, 512), radius=780)
    lines = [((60, y), (520, y)) for y in (300, 380, 640, 720)] + [((140, y), (480, y)) for y in (440, 580)]
    c.alpha_composite(speed_lines((S, S), lines, "#BDE6FF", 12))
    ghost = silhouette(SWORD, "#9ED9FF")
    for k in range(6):
        sword_from_hilt(c, (-20 + k * 42, 512), 0, 0.74, alpha=0.08 + 0.07 * k, img=ghost)
    # polvo detrás
    d = ImageDraw.Draw(c)
    for x, y, r in [(120, 760, 70), (200, 790, 55), (70, 700, 45)]:
        d.ellipse((x - r, y - r, x + r, y + r), fill=rgba("#C9B08A", 110))
    sword_from_hilt(c, (230, 512), 0, 0.74)
    # enemigos golpeados en la línea
    for (x, y, a) in [(830, 320, -25), (840, 705, 25)]:
        c.alpha_composite(burst((S, S), (x - 40, y + (45 if y < 512 else -45)), 22, 90, 8, "#FFE08A", seed=x))
        c.alpha_composite(demon_head((S, S), (x, y), 70, a))
    c.alpha_composite(burst((S, S), (880, 512), 26, 110, 9, "#FFFFFF", core="#FFFFFF", seed=2))
    return c

def hab_giro():
    c = radial_bg((S, S), "#4FA0F0", "#081633", radius=700)
    C = (512, 512)
    ghost = silhouette(SWORD, "#A8DCFF")
    for k, a in enumerate(range(170, 300, 32)):
        sword_from_hilt(c, C, a, 0.56, alpha=0.12 + 0.08 * k, img=ghost)
    # anillo de corte con punta de flecha (sentido del giro)
    c.alpha_composite(crescent((S, S), C, 400, 120, 400, 64, "#8FD3FF", taper="end"))
    d = ImageDraw.Draw(c)
    a = math.radians(400); tip = (C[0] + 400 * math.cos(a), C[1] + 400 * math.sin(a))
    tang = a + math.pi / 2
    d.polygon([(tip[0] + 80 * math.cos(tang), tip[1] + 80 * math.sin(tang)),
               (tip[0] + 55 * math.cos(a), tip[1] + 55 * math.sin(a)),
               (tip[0] - 55 * math.cos(a), tip[1] - 55 * math.sin(a))], fill=rgba("#FFFFFF"))
    # explosión final
    c.alpha_composite(burst((S, S), C, 95, 250, 11, "#FF9A3C", core="#FFF1C9", seed=5))
    sword_from_hilt(c, C, 320, 0.56)
    return c

def hab_golpe_suelo():
    c = radial_bg((S, S), "#E8B46A", "#3A2210", center=(512, 380), radius=820)
    d = ImageDraw.Draw(c)
    # suelo en perspectiva
    d.polygon([(0, 600), (S, 560), (S, S), (0, S)], fill=rgba("#7A5230"))
    d.polygon([(0, 600), (S, 560), (S, 600), (0, 640)], fill=rgba("#9C7345"))
    # onda en cono hacia delante (derecha)
    I = (300, 720)
    for k, (rx, ry, w) in enumerate([(230, 70, 18), (390, 120, 16), (560, 170, 14)]):
        L = layer((S, S)); dl = ImageDraw.Draw(L)
        dl.arc((I[0] - rx, I[1] - ry, I[0] + rx, I[1] + ry), -60, 60, fill=rgba("#FFE2A0", 230 - k * 40), width=w)
        add_glow(c, L, 10, "#FFC35A", 1.2)
    for ang in (-25, -8, 10, 28):
        a = math.radians(ang); d.line((I[0], I[1], I[0] + 520 * math.cos(a), I[1] + 150 * math.sin(a) + 20), fill=rgba("#2A1608"), width=10)
    c.alpha_composite(rocks((S, S), (I[0] + 80, I[1] - 20), 10, 16, 34, 330, "#B48E5A", seed=9))
    c.alpha_composite(burst((S, S), I, 50, 170, 10, "#FFC35A", seed=3))
    sword_from_hilt(c, (I[0] - 20, I[1] - 610), 92, 0.76)
    # enemigos empujados + flechas de empuje
    for (x, y, a) in [(820, 470, 28), (900, 690, 18)]:
        c.alpha_composite(demon_head((S, S), (x, y), 72, a))
    for y in (380, 600):
        for k in range(2):
            x = 620 + k * 70
            d.polygon([(x, y - 34), (x + 42, y), (x, y + 34), (x + 14, y)], fill=rgba("#FFF1C9"))
    return c

def hab_onda_giratoria():
    c = radial_bg((S, S), "#2CB8B0", "#062624", radius=700)
    C = (512, 512)
    for r, w, a in [(170, 14, 120), (270, 18, 170), (380, 30, 255)]:
        L = layer((S, S)); ImageDraw.Draw(L).ellipse((C[0] - r, C[1] - r, C[0] + r, C[1] + r), outline=rgba("#B9FFF6", a), width=w)
        add_glow(c, L, 16, "#5CF0E0", 1.3)
    # flechas de giro sobre el anillo exterior
    d = ImageDraw.Draw(c)
    for base in (30, 150, 270):
        a = math.radians(base); tip = (C[0] + 380 * math.cos(a), C[1] + 380 * math.sin(a)); t = a + math.pi / 2
        d.polygon([(tip[0] + 60 * math.cos(t), tip[1] + 60 * math.sin(t)), (tip[0] + 40 * math.cos(a), tip[1] + 40 * math.sin(a)),
                   (tip[0] - 40 * math.cos(a), tip[1] - 40 * math.sin(a))], fill=rgba("#FFFFFF"))
    # enemigos alrededor, todos alcanzados
    for k in range(6):
        a = math.radians(-90 + k * 60 + 30)
        x, y = C[0] + 380 * math.cos(a), C[1] + 380 * math.sin(a)
        c.alpha_composite(burst((S, S), (x, y), 18, 70, 8, "#FFFFFF", seed=k))
        c.alpha_composite(demon_head((S, S), (x, y), 52, math.degrees(a) + 90))
    # héroe en el centro (vista cenital): disco azul con el espadón
    d.ellipse((C[0] - 88, C[1] - 88, C[0] + 88, C[1] + 88), fill=rgba("#1E4FB0"), outline=rgba("#C9D4E3"), width=10)
    sword_from_hilt(c, (C[0] - 60, C[1] + 60), 315, 0.2)
    return c

def cancion_bardo():
    c = radial_bg((S, S), "#B26BEA", "#1C0730", radius=720)
    C = (512, 540)
    for r, a in [(250, 90), (340, 70), (430, 50)]:
        L = layer((S, S)); ImageDraw.Draw(L).ellipse((C[0] - r, C[1] - r, C[0] + r, C[1] + r), outline=rgba("#F3D9FF", a), width=10)
        c.alpha_composite(L)
    place(c, glow(LUTE, 30, "#E9B8FF", 1.2), C, -22, 1.45)
    L = layer((S, S)); d = ImageDraw.Draw(L)
    for (x, y, s, dbl, col) in [(210, 330, 70, False, "#F6C64F"), (760, 250, 80, True, "#FFFFFF"), (820, 610, 62, False, "#F6C64F"),
                                (180, 690, 58, True, "#FFFFFF")]:
        note(d, x, y, s, rgba(col), dbl)
    add_glow(c, L, 14, "#FFE9A8", 1.3)
    # flechas de potenciación
    d = ImageDraw.Draw(c)
    for x in (110, 914):
        for k in range(2):
            y = 520 - k * 70
            d.polygon([(x - 38, y), (x, y - 44), (x + 38, y), (x + 38, y + 18), (x, y - 24), (x - 38, y + 18)], fill=rgba("#F6C64F"), outline=rgba("#5E3B1E"))
    return c

ICONS = [("atk_debil", atk_debil), ("atk_fuerte", atk_fuerte), ("hab_embestida", hab_embestida), ("hab_giro", hab_giro),
         ("hab_golpe_suelo", hab_golpe_suelo), ("hab_onda_giratoria", hab_onda_giratoria), ("cancion_bardo", cancion_bardo)]

def frame_overlay():
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{S}" height="{S}" viewBox="0 0 {S} {S}">
    <defs><linearGradient id="b" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#F3D58A"/><stop offset="30%" stop-color="#C98A3E"/>
      <stop offset="70%" stop-color="#8A5A2B"/><stop offset="100%" stop-color="#3A2510"/></linearGradient></defs>
    <rect x="{M-6}" y="{M-6}" width="{S-2*M+12}" height="{S-2*M+12}" rx="{R+6}" fill="none" stroke="#1A0F06" stroke-width="22"/>
    <rect x="{M}" y="{M}" width="{S-2*M}" height="{S-2*M}" rx="{R}" fill="none" stroke="url(#b)" stroke-width="30"/>
    <rect x="{M+22}" y="{M+22}" width="{S-2*M-44}" height="{S-2*M-44}" rx="{R-22}" fill="none" stroke="#FFF1C9" stroke-opacity="0.45" stroke-width="5"/>
    </svg>'''
    tmp = tempfile.mkdtemp(); p = os.path.join(tmp, "f.svg"); o = os.path.join(tmp, "f.png")
    open(p, "w").write(svg); subprocess.run(["rsvg-convert", "-w", str(S), "-h", str(S), "-o", o, p], check=True)
    return Image.open(o).convert("RGBA")

FRAME = frame_overlay()
MASK = art_mask()
for name, fn in ICONS:
    art = fn(); vignette(art)
    clipped = layer((S, S)); clipped.paste(art, (0, 0), MASK)
    framed = clipped.copy(); framed.alpha_composite(FRAME)
    framed.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT_FRAMED, name + ".png"))
    clipped.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT_BARE, name + ".png"))
    print("icon v2", name)
