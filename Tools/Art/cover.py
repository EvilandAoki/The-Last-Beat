"""Portadas estilo JRPG: los 4 héroes del concept art, la horda de soldados demonio y la silueta del Rey Demonio
sobre un cielo de atardecer cálido. La misma escena se compone en dos formatos:
  - menú 1920x1080: fondo_menu.png (lado izquierdo libre para logo y botones) y portada_16x9.png (con logo)
  - caja 1200x1800: portada_caja.png (vertical tipo caja de juego, con logo abajo)
Necesita los recortes del concept art (cutout.py) en TLB_CUTOUTS."""
import os, sys, math, random, subprocess, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from fx import *
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageChops

from common import UI_MENU, DOCS_ART, CUTOUTS
CUT = os.environ.get("TLB_CUTOUTS", str(CUTOUTS))
OUT_MENU, OUT_DOCS = str(UI_MENU), str(DOCS_ART)
for d_ in (OUT_MENU, OUT_DOCS): os.makedirs(d_, exist_ok=True)

def load(n): return choke(Image.open(os.path.join(CUT, n + ".png")).convert("RGBA"), 1)
KNIGHT, SWORD = load("Caballero"), load("Caballero_Espadon")
BARD, LUTE = load("Bardo"), load("Bardo_Laud")
WITCH, STAFF = load("Bruja"), load("Bruja_Baculo")
TANK, SOLDIER = load("DemonioTanque"), load("DemonioSoldado")

def svg_to_img(svg, w, h):
    t = tempfile.mkdtemp(); p, o = os.path.join(t, "a.svg"), os.path.join(t, "a.png")
    open(p, "w").write(svg); subprocess.run(["rsvg-convert", "-w", str(w), "-h", str(h), "-o", o, p], check=True)
    return Image.open(o).convert("RGBA")

# ------------------------------------------------------------------ cielo (SVG, en fracciones del lienzo)
def cloud(cx, cy, s, lit="#FFD9A0", body="#E9937A", shade="#B5617A"):
    parts = [(-1.2, 0.15, 0.75), (-0.55, -0.25, 1.0), (0.25, -0.45, 1.15), (1.0, -0.1, 0.9), (1.6, 0.2, 0.6), (0.2, 0.2, 1.1)]
    g = "".join(f'<circle cx="{cx + dx * 100 * s:.0f}" cy="{cy + dy * 100 * s:.0f}" r="{r * 90 * s:.0f}" fill="{body}"/>' for dx, dy, r in parts)
    g += "".join(f'<circle cx="{cx + dx * 100 * s:.0f}" cy="{cy + (dy + 0.18) * 100 * s:.0f}" r="{r * 70 * s:.0f}" fill="{lit}" opacity="0.9"/>' for dx, dy, r in parts[:5])
    g += f'<ellipse cx="{cx + 20 * s:.0f}" cy="{cy - 40 * s:.0f}" rx="{230 * s:.0f}" ry="{70 * s:.0f}" fill="{shade}" opacity="0.55"/>'
    return f"<g>{g}</g>"

def sky_svg(W, H, sun, clouds, horizon, castle):
    far = [(0, 0.06), (0.073, 0), (0.135, 0.04), (0.22, -0.035), (0.29, 0.028), (0.365, -0.02), (0.45, 0.04), (0.54, -0.03),
           (0.625, 0.025), (0.72, -0.045), (0.81, 0.02), (0.895, -0.02), (1, 0.03)]
    k = 1.0 if W > H else 0.6  # en vertical, montañas menos altas
    pts = " ".join(f"L {x * W:.0f} {(horizon + dy * k) * H:.0f}" for x, dy in far)
    cl = "".join(cloud(x * W, y * H, s * (W / 1920 if W > H else 1.0), *pal) for x, y, s, pal in clouds)
    cx, cy, cs = castle[0] * W, castle[1] * H, castle[2]
    castle_g = f'''<g fill="#6E3A52" opacity="0.9" transform="translate({cx:.0f} {cy:.0f}) scale({cs})">
      <rect x="0" y="30" width="26" height="80"/><rect x="36" y="0" width="34" height="110"/><rect x="80" y="40" width="24" height="70"/>
      <path d="M -4 30 L 13 0 L 30 30 Z"/><path d="M 32 0 L 53 -42 L 74 0 Z"/><path d="M 76 40 L 92 12 L 108 40 Z"/>
      <rect x="-10" y="100" width="130" height="20"/></g>'''
    st = lambda f: f"{min(f * horizon / 0.70, 0.99):.3f}"
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
<defs>
  <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0" stop-color="#2E3470"/><stop offset="{st(0.30)}" stop-color="#7A4A86"/>
    <stop offset="{st(0.55)}" stop-color="#E07A5A"/><stop offset="{st(0.72)}" stop-color="#F7B860"/><stop offset="1" stop-color="#FFE2A0"/>
  </linearGradient>
  <radialGradient id="sun" cx="{sun[0] / W * 100:.1f}%" cy="{sun[1] / H * 100:.1f}%" r="55%">
    <stop offset="0%" stop-color="#FFF6D6"/><stop offset="12%" stop-color="#FFE7A0" stop-opacity="0.85"/>
    <stop offset="40%" stop-color="#FFB45A" stop-opacity="0.35"/><stop offset="100%" stop-color="#FF9A4A" stop-opacity="0"/>
  </radialGradient>
</defs>
<rect width="{W}" height="{H}" fill="url(#sky)"/><rect width="{W}" height="{H}" fill="url(#sun)"/>
{cl}
<path d="M 0 {(horizon + 0.06 * k) * H:.0f} {pts} L {W} {(horizon + 0.2) * H:.0f} L 0 {(horizon + 0.2) * H:.0f} Z" fill="#B46A72" opacity="0.75"/>
<path d="M 0 {(horizon + 0.10 * k) * H:.0f} Q {W * 0.21:.0f} {(horizon + 0.055 * k) * H:.0f} {W * 0.43:.0f} {(horizon + 0.09 * k) * H:.0f} T {W} {(horizon + 0.08 * k) * H:.0f} L {W} {(horizon + 0.25) * H:.0f} L 0 {(horizon + 0.25) * H:.0f} Z" fill="#8E4E5E" opacity="0.85"/>
{castle_g}
</svg>'''

# ------------------------------------------------------------------ Rey Demonio (silueta, 1150x960)
KING_W, KING_H = 1150, 960
cx = KING_W / 2
KING_HEAD = (cx, 235)
king_svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{KING_W}" height="{KING_H}" viewBox="0 0 {KING_W} {KING_H}">
<defs>
  <linearGradient id="kb" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0%" stop-color="#25102E"/><stop offset="70%" stop-color="#3A1530"/><stop offset="100%" stop-color="#4A1C2E" stop-opacity="0"/>
  </linearGradient>
  <filter id="eg" x="-200%" y="-200%" width="500%" height="500%"><feGaussianBlur stdDeviation="9" result="b"/>
    <feMerge><feMergeNode in="b"/><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
</defs>
<g fill="url(#kb)">
  <path d="M {cx-150} 380 C {cx-380} 440 {cx-470} 700 {cx-560} 960 L {cx+560} 960 C {cx+470} 700 {cx+380} 440 {cx+150} 380 Z"/>
  <path d="M {cx-170} 380 L {cx+170} 380 L {cx+200} 960 L {cx-200} 960 Z"/>
  <path d="M {cx-120} 360 C {cx-230} 340 {cx-330} 360 {cx-360} 440 L {cx-300} 470 L {cx-170} 450 Z"/>
  <path d="M {cx-330} 380 L {cx-370} 290 L {cx-290} 365 Z"/><path d="M {cx-250} 360 L {cx-270} 270 L {cx-210} 350 Z"/>
  <path d="M {cx+120} 360 C {cx+230} 340 {cx+330} 360 {cx+360} 440 L {cx+300} 470 L {cx+170} 450 Z"/>
  <path d="M {cx+330} 380 L {cx+370} 290 L {cx+290} 365 Z"/><path d="M {cx+250} 360 L {cx+270} 270 L {cx+210} 350 Z"/>
  <path d="M {cx+300} 430 L {cx+400} 520 L {cx+470} 380 L {cx+440} 250 L {cx+395} 260 L {cx+415} 375 L {cx+360} 440 Z"/>
  <ellipse cx="{cx+418}" cy="240" rx="34" ry="30"/>
  <path d="M {cx+405} 232 L {cx+330} 40 L {cx+342} 36 L {cx+425} 226 Z" fill="#25102E"/>
  <path d="M {cx-300} 430 L {cx-360} 640 L {cx-310} 660 L {cx-250} 470 Z"/>
  <path d="M {cx-70} 300 L {cx+70} 300 L {cx+110} 390 L {cx-110} 390 Z"/>
  <path d="M {cx} 140 C {cx+95} 140 {cx+100} 230 {cx+85} 290 C {cx+60} 330 {cx-60} 330 {cx-85} 290 C {cx-100} 230 {cx-95} 140 {cx} 140 Z"/>
  <path d="M {cx-90} 170 L {cx-80} 95 L {cx-45} 140 L {cx-20} 70 L {cx} 128 L {cx+20} 70 L {cx+45} 140 L {cx+80} 95 L {cx+90} 170 Z"/>
  <path d="M {cx-80} 190 C {cx-170} 170 {cx-230} 90 {cx-215} 10 C {cx-190} 80 {cx-150} 130 {cx-75} 150 Z"/>
  <path d="M {cx+80} 190 C {cx+170} 170 {cx+230} 90 {cx+215} 10 C {cx+190} 80 {cx+150} 130 {cx+75} 150 Z"/>
</g>
<g filter="url(#eg)">
  <path d="M {cx-62} 232 L {cx-14} 240 L {cx-20} 252 L {cx-60} 244 Z" fill="#FFD25A"/>
  <path d="M {cx+62} 232 L {cx+14} 240 L {cx+20} 252 L {cx+60} 244 Z" fill="#FFD25A"/>
</g>
</svg>'''

def note_shape(d, x, y, s, col):
    d.ellipse((x - s * 0.55, y - s * 0.38, x + s * 0.45, y + s * 0.38), fill=col)
    d.rectangle((x + s * 0.3, y - s * 1.7, x + s * 0.45, y), fill=col)
    d.polygon([(x + s * 0.45, y - s * 1.7), (x + s * 1.05, y - s * 1.1), (x + s * 0.95, y - s * 0.95), (x + s * 0.45, y - s * 1.35)], fill=col)

# ------------------------------------------------------------------ composición
def build(L, with_logo):
    W, H = L["size"]; rnd = random.Random(21); SUN = L["sun"]
    canvas = svg_to_img(sky_svg(W, H, SUN, L["clouds"], L["horizon"], L["castle"]), W, H)

    rays = layer((W, H)); d = ImageDraw.Draw(rays)
    for k in range(14):
        a = math.radians(-170 + k * 12 + rnd.uniform(-3, 3)); sp = math.radians(rnd.uniform(1.2, 2.6))
        d.polygon([SUN, (SUN[0] + 3000 * math.cos(a - sp), SUN[1] + 3000 * math.sin(a - sp)),
                   (SUN[0] + 3000 * math.cos(a + sp), SUN[1] + 3000 * math.sin(a + sp))], fill=(255, 236, 180, 38))
    canvas.alpha_composite(rays.filter(ImageFilter.GaussianBlur(10)))

    # Rey Demonio con contraluz naranja
    king = svg_to_img(king_svg, KING_W, KING_H).filter(ImageFilter.GaussianBlur(1.2))
    rim = silhouette(king, "#FF9A5A").filter(ImageFilter.GaussianBlur(14))
    k2 = layer((KING_W + 80, KING_H + 80)); k2.alpha_composite(opacity(rim, 0.65), (40, 40)); k2.alpha_composite(king, (40, 40))
    ks = L["king_scale"]; k2 = k2.resize((int(k2.width * ks), int(k2.height * ks)), Image.LANCZOS)
    hx, hy = (KING_HEAD[0] + 40) * ks, (KING_HEAD[1] + 40) * ks
    canvas.alpha_composite(opacity(k2, 0.93), (int(L["king_head"][0] - hx), int(L["king_head"][1] - hy)))

    # neblina
    hz = layer((W, H)); hd = ImageDraw.Draw(hz); y0, y1 = L["haze"]
    mid, half = (y0 + y1) / 2, (y1 - y0) / 2
    for y in range(int(y0), int(y1), 4):
        hd.line((0, y, W, y), fill=(255, 196, 140, int(110 * (1 - abs(y - mid) / half))))
    canvas.alpha_composite(hz.filter(ImageFilter.GaussianBlur(20)))

    # horda
    horde = layer((W, H)); spots = []
    (hx0, hx1), (hy0, hy1), (s0, s1) = L["horde_x"], L["horde_y"], L["horde_scale"]
    for _ in range(L["horde_n"]):
        y = rnd.uniform(hy0, hy1); spots.append((y, rnd.uniform(hx0, hx1), s0 + (y - hy0) / (hy1 - hy0) * (s1 - s0), rnd.random() < 0.5))
    for y, x, s, flip in sorted(spots):
        place(horde, tint(SOLDIER, "#3A0E12", 0.72), (x, y), 0, s, 1.0, flip)
    canvas.alpha_composite(opacity(silhouette(horde, "#FFB070").filter(ImageFilter.GaussianBlur(3)), 0.7)); canvas.alpha_composite(horde)
    eyes = layer((W, H)); ed = ImageDraw.Draw(eyes)
    for y, x, s, flip in spots:
        k = s / 0.15; hy_ = y - SOLDIER.height * s * 0.40; r = max(2, int(5 * k))
        ed.ellipse((x - 9 * k, hy_ - r / 2, x - 3 * k, hy_ + r / 2), fill=(255, 220, 80, 230))
        ed.ellipse((x + 3 * k, hy_ - r / 2, x + 9 * k, hy_ + r / 2), fill=(255, 220, 80, 230))
    canvas.alpha_composite(glow(eyes, 4, "#FFD25A", 1.5))

    g = layer((W, H)); ImageDraw.Draw(g).polygon(L["hill"], fill=(58, 30, 26, 255)); canvas.alpha_composite(g)

    # héroes (de atrás hacia delante)
    heroes = layer((W, H))
    def hero(img, feet, height, darken=0.0):
        s = height / img.height
        im = img if darken == 0 else ImageEnhance.Brightness(img).enhance(1 - darken)
        place(heroes, im, (feet[0], feet[1] - height / 2), 0, s)
        return s
    tf, th = L["tank"]; hero(TANK, tf, th, darken=0.12)
    wf, wh = L["witch"]; sw = hero(WITCH, wf, wh)
    place(heroes, STAFF, (wf[0] - WITCH.width * sw * 0.40, wf[1] - wh * 0.50), -4, 0.98 * wh / 900)
    bf, bh = L["bard"]; hero(BARD, bf, bh)
    place(heroes, LUTE, (bf[0] + 18 * bh / 905, bf[1] - bh * 0.50), -38, 1.15 * bh / 905)
    kf, kh = L["knight"]; sk = hero(KNIGHT, kf, kh)
    # espadón agarrado: el puño (10 % bajo el pomo) en la mano, punta hacia abajo y un poco hacia fuera
    hand = (kf[0] - KNIGHT.width * sk * 0.425, kf[1] - kh * 0.455)
    tip_dir, ss = 104, 0.96 * kh / 1045
    Ls = SWORD.height * ss; grip = 0.10 * Ls
    place(heroes, glow(SWORD, 14, "#7CC6FF", 0.9),
          (hand[0] + math.cos(math.radians(tip_dir)) * (Ls / 2 - grip), hand[1] + math.sin(math.radians(tip_dir)) * (Ls / 2 - grip)),
          90 - tip_dir, ss)

    a = heroes.getchannel("A")
    edge = ImageChops.subtract(a, a.filter(ImageFilter.MinFilter(9)))
    rimL = Image.new("RGBA", (W, H), (255, 205, 130, 0)); rimL.putalpha(edge.filter(ImageFilter.GaussianBlur(1.5)).point(lambda v: int(v * 0.55)))
    yy = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
    shade = np.clip((yy - L["shade_from"]) / (1 - L["shade_from"]), 0, 1) * 0.55
    sh = Image.new("RGBA", (W, H), (40, 16, 10, 0)); sh.putalpha(Image.fromarray((shade * np.asarray(a)).astype(np.uint8)))
    graded = Image.blend(heroes, Image.new("RGBA", (W, H), (255, 170, 110, 0)), 0.06); graded.putalpha(a)
    canvas.alpha_composite(opacity(silhouette(heroes, "#FFB070").filter(ImageFilter.GaussianBlur(34)), 0.35))
    canvas.alpha_composite(graded); canvas.alpha_composite(sh); canvas.alpha_composite(rimL)

    # notas y chispas
    P = layer((W, H)); pd = ImageDraw.Draw(P); (px0, px1), (py0, py1) = L["particles"]
    for _ in range(int(70 * W * H / (1920 * 1080))):
        x, y, r = rnd.uniform(px0, px1), rnd.uniform(py0, py1), rnd.uniform(2, 6)
        pd.ellipse((x - r, y - r, x + r, y + r), fill=(255, 224, 150, int(rnd.uniform(120, 230))))
    for x, y, s in L["notes"]:
        note_shape(pd, x, y, s, (246, 198, 79, 235))
    canvas.alpha_composite(glow(P, 6, "#FFE29A", 1.2))

    # oscurecido para el texto + viñeta
    if L.get("left_dark"):
        xx = np.linspace(0, 1, W)[None, :] * np.ones((H, 1))
        m = np.clip(1 - xx / 0.5, 0, 1) ** 1.6 * 0.62
        D = Image.new("RGBA", (W, H), (34, 16, 20, 0)); D.putalpha(Image.fromarray((m * 255).astype(np.uint8))); canvas.alpha_composite(D)
    if L.get("bottom_dark"):
        yy = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
        m = np.clip((yy - L["bottom_dark"]) / (1 - L["bottom_dark"]), 0, 1) ** 1.3 * 0.85
        D = Image.new("RGBA", (W, H), (30, 12, 8, 0)); D.putalpha(Image.fromarray((m * 255).astype(np.uint8))); canvas.alpha_composite(D)
    yy2, xx2 = np.mgrid[0:H, 0:W].astype(np.float32)
    v = np.clip(np.sqrt(((xx2 - W * L["vig_cx"]) / (W * 0.75)) ** 2 + ((yy2 - H * 0.48) / (H * 0.75)) ** 2), 0, 1) ** 2.4 * 0.6
    V = Image.new("RGBA", (W, H), (20, 8, 6, 0)); V.putalpha(Image.fromarray((v * 255).astype(np.uint8))); canvas.alpha_composite(V)

    if with_logo:
        logo = Image.open(os.path.join(OUT_MENU, "logo_titulo.png")).convert("RGBA")
        (lx, ly), lw = L["logo"]
        lg = logo.resize((lw, int(lw * logo.height / logo.width)), Image.LANCZOS)
        canvas.alpha_composite(glow(lg, 18, "#2A1206", 0.7), (int(lx - lw / 2), int(ly - lg.height / 2)))
    return canvas.convert("RGB")

PAL_TOP = ("#FFC98E", "#C7738A", "#6E4A86")
MENU = dict(
    size=(1920, 1080), sun=(1235, 655), horizon=0.70, castle=(0.155, 0.61, 1.0),
    clouds=[(0.135, 0.195, 1.3, PAL_TOP), (0.395, 0.11, 0.9, PAL_TOP), (0.156, 0.48, 0.9, ()), (0.927, 0.52, 0.8, ()), (0.333, 0.565, 0.6, ())],
    king_head=(1330, 178), king_scale=1.15, haze=(640, 960),
    horde_x=(430, 1060), horde_y=(770, 865), horde_scale=(0.12, 0.20), horde_n=30,
    hill=[(0, 960), (600, 900), (1100, 880), (1500, 890), (1920, 870), (1920, 1080), (0, 1080)],
    tank=((1745, 1150), 1040), witch=((985, 1130), 900), bard=((1530, 1135), 905), knight=((1260, 1235), 1045),
    shade_from=0.62, particles=((700, 1900), (80, 1000)),
    notes=[(880, 300, 36), (1640, 210, 30), (1080, 120, 26), (1860, 420, 24), (720, 520, 22)],
    left_dark=True, vig_cx=0.55, logo=((480, 250), 880))
CAJA = dict(
    size=(1200, 1800), sun=(600, 800), horizon=0.43, castle=(0.035, 0.385, 0.8),
    clouds=[(0.14, 0.09, 0.95, PAL_TOP), (0.86, 0.16, 0.8, PAL_TOP), (0.12, 0.47, 0.6, ()), (0.90, 0.50, 0.55, ())],
    king_head=(600, 290), king_scale=1.40, haze=(700, 940),
    horde_x=(10, 1190), horde_y=(770, 850), horde_scale=(0.075, 0.115), horde_n=48,
    hill=[(0, 880), (400, 860), (800, 855), (1200, 870), (1200, 1800), (0, 1800)],
    tank=((1010, 1880), 1180), witch=((290, 1860), 1030), bard=((880, 1865), 1035), knight=((610, 1960), 1220),
    shade_from=0.70, particles=((40, 1160), (120, 1500)),
    notes=[(140, 760, 40), (1080, 700, 34), (230, 1000, 26), (1000, 960, 28), (980, 560, 22)],
    bottom_dark=0.66, vig_cx=0.5, logo=((600, 1610), 1040))

if __name__ == "__main__":
    build(MENU, False).save(os.path.join(OUT_MENU, "fondo_menu.png")); print("fondo_menu.png")
    if os.path.exists(os.path.join(OUT_MENU, "logo_titulo.png")):
        build(MENU, True).save(os.path.join(OUT_DOCS, "portada_16x9.jpg"), quality=94); print("portada_16x9.jpg")
        build(CAJA, True).save(os.path.join(OUT_DOCS, "portada_caja.jpg"), quality=94); print("portada_caja.jpg")
