"""Level 1 (Pueblo) top-down map at true scale from the real blockout in Pueblo.unity.
World: x right (+X = este), z up (+Z = norte). Units = meters."""
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import os, base64, random, math
random.seed(5)

TEX = str(ENV_TEX)

def datauri(name):
    with open(os.path.join(TEX, name + ".png"), "rb") as f:
        return "data:image/png;base64," + base64.b64encode(f.read()).decode()

# ---------------- real blockout data (from Pueblo.unity) ----------------
SUELO_ENTRADA = (-4.5, 4.5, -45.0, -25.0)
SUELO_PUEBLO  = (-13.0, 13.0, -25.0, 30.5)
MUROS = {  # (cx, cz, sx, sz)
    "Muro_Inicio": (0, -44.75, 9, 0.5), "Muro_Entrada_E": (4.25, -34.75, 0.5, 20.5),
    "Muro_Entrada_O": (-4.25, -34.75, 0.5, 20.5), "Muro_Pueblo_SE": (8.5, -24.75, 9, 0.5),
    "Muro_Pueblo_SO": (-8.5, -24.75, 9, 0.5), "Muro_Pueblo_E": (12.75, 2.75, 0.5, 55.5),
    "Muro_Pueblo_O": (-12.75, 2.75, 0.5, 55.5), "Muro_Pueblo_N": (0, 30.25, 26, 0.5)}
CASAS = {"Casa_E_1": (8, -18, 6, 7), "Casa_E_2": (8, -8, 6, 6), "Casa_E_3": (8, 1, 6, 5),
         "Casa_O_1": (-8, -20, 6, 6), "Casa_O_2": (-8, -10, 6, 7), "Casa_O_3": (-8, 0, 6, 6)}
TARIMA = (0, 24, 6, 6)
ESCOMBROS = {"Escombro_1": (-6, 12, 1.5, 1.5, True), "Escombro_2": (7, 17, 2, 1, True), "Escombro_3": (-5, 17, 1, 2, False)}
SPAWNS = {"01": (-10, 27), "02": (10, 27), "03": (-10.5, 9), "04": (10.5, 9), "05": (0, 28.5)}
TRIGGER = (0, 2, 10, 2)
KNIGHT_START = (0, -41); BARD_START = (-1.5, -42.5); CAMERA = (0, -49)

def build(S, X0, X1, Z0, Z1, OX, OY, annotate=True):
    px = lambda x: OX + (x - X0) * S
    py = lambda z: OY + (Z1 - z) * S
    def rect_c(cx, cz, sx, sz, **kw):
        a = " ".join(f'{k.replace("_","-")}="{v}"' for k, v in kw.items())
        return f'<rect x="{px(cx-sx/2):.1f}" y="{py(cz+sz/2):.1f}" width="{sx*S:.1f}" height="{sz*S:.1f}" {a}/>'
    def rect_b(x0, x1, z0, z1, **kw):
        return rect_c((x0+x1)/2, (z0+z1)/2, x1-x0, z1-z0, **kw)

    def pat(pid, name, meters):
        t = meters * S
        return (f'<pattern id="{pid}" patternUnits="userSpaceOnUse" width="{t:.1f}" height="{t:.1f}">'
                f'<image href="{datauri(name)}" width="{t:.1f}" height="{t:.1f}" preserveAspectRatio="none"/></pattern>')
    defs = (pat("pPasto", "pasto", 6) + pat("pTierra", "tierra_camino", 5) + pat("pPlaza", "plaza_empedrado", 4)
            + pat("pMadera", "madera_tablones", 3) + pat("pMuro", "muro_piedra", 2) + pat("pTejas", "techo_tejas", 2.5)
            + '<filter id="sh" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="-6" dy="7" stdDeviation="3" flood-color="#2A1606" flood-opacity="0.45"/></filter>'
            + '<filter id="tsh" x="-30%" y="-30%" width="160%" height="160%"><feDropShadow dx="-4" dy="5" stdDeviation="2.5" flood-color="#1F2E10" flood-opacity="0.5"/></filter>')

    s = [rect_b(X0, X1, Z0, Z1, fill="url(#pPasto)")]

    # trees outside the walls
    trees = []
    tries = 0
    while len(trees) < 90 and tries < 6000:
        tries += 1
        x = random.uniform(X0 + 0.8, X1 - 0.8); z = random.uniform(Z0 + 0.8, Z1 - 0.8)
        if -13.6 < x < 13.6 and -25.6 < z < 31.1: continue
        if -5.0 < x < 5.0 and -45.6 < z < -25: continue
        if abs(x - CAMERA[0]) < 3 and abs(z - CAMERA[1]) < 2.5: continue
        r = random.uniform(0.9, 1.7)
        if any((x-a)**2 + (z-b)**2 < (r+c-0.3)**2 for a, b, c in trees): continue
        trees.append((x, z, r))
    for x, z, r in sorted(trees, key=lambda t: -t[1]):
        s.append(f'<g filter="url(#tsh)"><circle cx="{px(x):.1f}" cy="{py(z):.1f}" r="{r*S:.1f}" fill="{GRASS_D}"/>'
                 f'<circle cx="{px(x+r*0.22):.1f}" cy="{py(z+r*0.22):.1f}" r="{r*S*0.72:.1f}" fill="{GRASS}"/>'
                 f'<circle cx="{px(x+r*0.38):.1f}" cy="{py(z+r*0.4):.1f}" r="{r*S*0.3:.1f}" fill="{GRASS_L}"/></g>')

    # floors
    s.append(rect_b(*SUELO_ENTRADA, fill="url(#pTierra)"))
    s.append(rect_b(*SUELO_PUEBLO, fill="url(#pPasto)"))
    s.append(rect_b(-5, 5, -25, 3, fill="url(#pTierra)"))                       # calle
    s.append(f'<rect x="{px(-12.5):.1f}" y="{py(30):.1f}" width="{25*S:.1f}" height="{28*S:.1f}" rx="{2.5*S:.1f}" fill="url(#pPlaza)"/>')  # plaza z 2..30
    s.append(f'<rect x="{px(-12.5):.1f}" y="{py(30):.1f}" width="{25*S:.1f}" height="{28*S:.1f}" rx="{2.5*S:.1f}" fill="none" stroke="{STONEW_D}" stroke-width="3"/>')

    # proposals (drawn under props) -------------------------------------------
    prop = []
    if annotate:
        dash = f'stroke="{GOLD}" stroke-width="3" stroke-dasharray="8 6" fill="none"'
        # P1 fountain
        prop.append(f'<circle cx="{px(0):.1f}" cy="{py(14):.1f}" r="{2.3*S:.1f}" fill="#9A866A" opacity="0.85"/>'
                    f'<circle cx="{px(0):.1f}" cy="{py(14):.1f}" r="{1.8*S:.1f}" fill="#5FB0D8" opacity="0.9"/>'
                    f'<circle cx="{px(0):.1f}" cy="{py(14):.1f}" r="{0.4*S:.1f}" fill="#C7B48F"/>'
                    f'<circle cx="{px(0):.1f}" cy="{py(14):.1f}" r="{2.6*S:.1f}" {dash}/>')
        # P2 market stalls
        for sx in (-11.3, 11.3):
            prop.append(rect_c(sx, 18.5, 2, 3, fill="#C0392B", opacity="0.85") +
                        rect_c(sx, 18.5, 2, 1, fill="#ECD6A6", opacity="0.9") +
                        rect_c(sx, 18.5, 2.5, 3.5, **{"stroke": GOLD, "stroke_width": 3, "stroke_dasharray": "8 6", "fill": "none"}))
        # P3 bunting across the street
        cols = [KNIGHT, BARD, "#C0392B", SUNGOLD]
        for zb in (-17, -7.5):
            prop.append(f'<line x1="{px(-5):.1f}" y1="{py(zb):.1f}" x2="{px(5):.1f}" y2="{py(zb):.1f}" stroke="#5E3B1E" stroke-width="2.5"/>')
            for k in range(9):
                bx = -4.5 + k * 1.125
                prop.append(f'<path d="M {px(bx-0.35):.1f} {py(zb):.1f} L {px(bx+0.35):.1f} {py(zb):.1f} L {px(bx):.1f} {py(zb-0.7):.1f} Z" fill="{cols[k%4]}"/>')
        # P4 torches at the village gate
        for tx in (-4.6, 4.6):
            prop.append(f'<circle cx="{px(tx):.1f}" cy="{py(-25.9):.1f}" r="{0.9*S:.1f}" fill="#FFB347" opacity="0.35"/>'
                        f'<circle cx="{px(tx):.1f}" cy="{py(-25.9):.1f}" r="{0.3*S:.1f}" fill="#FF8C2A"/>')
        # P5 trees/hedges inside the village (behind houses)
        for tx, tz in [(-11.6, -14.5), (11.6, -2.5), (-11.6, -5.0), (11.6, -12.5)]:
            prop.append(f'<circle cx="{px(tx):.1f}" cy="{py(tz):.1f}" r="{1.0*S:.1f}" fill="{GRASS_D}"/>'
                        f'<circle cx="{px(tx+0.2):.1f}" cy="{py(tz+0.2):.1f}" r="{0.7*S:.1f}" fill="{GRASS}"/>')
    s += prop

    # walls
    for n, (cx, cz, sx, sz) in MUROS.items():
        s.append(rect_c(cx, cz, sx, sz, fill="url(#pMuro)", stroke="#5E4B33", stroke_width="1.5"))

    # houses: roof tiles + ridge along the long side + chimney + shadow
    for n, (cx, cz, sx, sz) in CASAS.items():
        s.append(f'<g filter="url(#sh)">' + rect_c(cx, cz, sx, sz, fill="url(#pTejas)", stroke=ROOF_D, stroke_width="3") + '</g>')
        # left half darker (sun from NE)
        s.append(rect_c(cx - sx/4, cz, sx/2, sz, fill="#000", opacity="0.16"))
        s.append(f'<line x1="{px(cx):.1f}" y1="{py(cz+sz/2):.1f}" x2="{px(cx):.1f}" y2="{py(cz-sz/2):.1f}" stroke="#E08654" stroke-width="4"/>')
        s.append(rect_c(cx + sx*0.25, cz + sz*0.3, 0.8, 0.8, fill="#9A866A", stroke="#5E4B33", stroke_width="1.5"))
        if annotate:
            s.append(f'<text x="{px(cx):.1f}" y="{py(cz)+5:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="700" font-size="13" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="3" paint-order="stroke">{n}</text>')

    # tarima (wood stage)
    s.append(f'<g filter="url(#sh)">' + rect_c(*TARIMA, fill="url(#pMadera)", stroke=WOOD_D, stroke_width="4") + '</g>')
    # escombros (crates/rubble)
    for n, (cx, cz, sx, sz, vis) in ESCOMBROS.items():
        if vis:
            s.append(rect_c(cx, cz, sx, sz, fill="#7A5230", stroke="#3A2412", stroke_width="2.5"))
            s.append(f'<line x1="{px(cx-sx/2):.1f}" y1="{py(cz+sz/2):.1f}" x2="{px(cx+sx/2):.1f}" y2="{py(cz-sz/2):.1f}" stroke="#3A2412" stroke-width="2"/>')
        elif annotate:
            s.append(rect_c(cx, cz, sx, sz, fill="none", stroke="#7A5230", stroke_width="2", stroke_dasharray="4 4"))

    if not annotate:
        return defs, "".join(s)

    # ---------------- annotations ----------------
    a = []
    # grid every 5 m
    for gx in range(int(math.ceil(X0/5))*5, int(X1)+1, 5):
        a.append(f'<line x1="{px(gx):.1f}" y1="{py(Z1):.1f}" x2="{px(gx):.1f}" y2="{py(Z0):.1f}" stroke="#FFFFFF" stroke-opacity="{0.35 if gx==0 else 0.16}" stroke-width="1"/>')
        a.append(f'<text x="{px(gx):.1f}" y="{py(Z0)+22:.1f}" text-anchor="middle" font-family="Montserrat" font-size="14" font-weight="600" fill="#5E3B1E">{gx}</text>')
    for gz in range(int(math.ceil(Z0/5))*5, int(Z1)+1, 5):
        a.append(f'<line x1="{px(X0):.1f}" y1="{py(gz):.1f}" x2="{px(X1):.1f}" y2="{py(gz):.1f}" stroke="#FFFFFF" stroke-opacity="{0.35 if gz==0 else 0.16}" stroke-width="1"/>')
        a.append(f'<text x="{px(X0)-10:.1f}" y="{py(gz)+5:.1f}" text-anchor="end" font-family="Montserrat" font-size="14" font-weight="600" fill="#5E3B1E">{gz}</text>')
    a.append(f'<text x="{px(X1)+4:.1f}" y="{py(Z0)+22:.1f}" font-family="Montserrat" font-size="14" font-weight="800" fill="#5E3B1E">X</text>')
    a.append(f'<text x="{px(X0)-10:.1f}" y="{py(Z1)-10:.1f}" text-anchor="end" font-family="Montserrat" font-size="14" font-weight="800" fill="#5E3B1E">Z</text>')

    # trigger
    a.append(rect_c(*TRIGGER, fill=SUNGOLD, fill_opacity="0.25", stroke=SUNGOLD, stroke_width="3", stroke_dasharray="10 6"))
    a.append(f'<text x="{px(0):.1f}" y="{py(2)+5:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="3" paint-order="stroke">Trigger_Plaza</text>')

    # flow arrow
    a.append(f'<path d="M {px(0):.1f} {py(-39.5):.1f} L {px(0):.1f} {py(-4):.1f}" stroke="#FFFFFF" stroke-width="5" stroke-dasharray="14 10" opacity="0.85" fill="none"/>')
    a.append(f'<path d="M {px(-0.9):.1f} {py(-5.5):.1f} L {px(0):.1f} {py(-3.6):.1f} L {px(0.9):.1f} {py(-5.5):.1f}" stroke="#FFFFFF" stroke-width="5" fill="none" opacity="0.85"/>')

    # spawns
    for k, (x, z) in SPAWNS.items():
        a.append(f'<circle cx="{px(x):.1f}" cy="{py(z):.1f}" r="15" fill="{ENEMY_RED}" stroke="#2A0A0A" stroke-width="3"/>'
                 f'<path d="M {px(x)-8:.1f} {py(z)+4:.1f} L {px(x)-9:.1f} {py(z)-5:.1f} L {px(x)-4:.1f} {py(z)-1:.1f} L {px(x):.1f} {py(z)-8:.1f} L {px(x)+4:.1f} {py(z)-1:.1f} L {px(x)+9:.1f} {py(z)-5:.1f} L {px(x)+8:.1f} {py(z)+4:.1f} Z" fill="{GOLD}"/>'
                 f'<text x="{px(x):.1f}" y="{py(z)+33:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="3" paint-order="stroke">Spawn_{k}</text>')

    # heroes + camera
    a.append(f'<circle cx="{px(KNIGHT_START[0]):.1f}" cy="{py(KNIGHT_START[1]):.1f}" r="13" fill="{KNIGHT}" stroke="#0B1D44" stroke-width="3"/>')
    a.append(f'<text x="{px(1.1):.1f}" y="{py(-41)+5:.1f}" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#0B1D44" stroke-width="3" paint-order="stroke">Caballero</text>')
    a.append(f'<circle cx="{px(BARD_START[0]):.1f}" cy="{py(BARD_START[1]):.1f}" r="11" fill="{BARD}" stroke="#2E0F4A" stroke-width="3"/>')
    a.append(f'<text x="{px(-2.4):.1f}" y="{py(-42.5)+5:.1f}" text-anchor="end" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#2E0F4A" stroke-width="3" paint-order="stroke">Bardo</text>')
    cx, cy = px(CAMERA[0]), py(CAMERA[1])
    a.append(f'<g><rect x="{cx-16:.1f}" y="{cy-11:.1f}" width="26" height="22" rx="4" fill="#2A1C10"/>'
             f'<path d="M {cx+10:.1f} {cy-6:.1f} L {cx+20:.1f} {cy-12:.1f} L {cx+20:.1f} {cy+12:.1f} L {cx+10:.1f} {cy+6:.1f} Z" fill="#2A1C10"/>'
             f'<text x="{cx+28:.1f}" y="{cy+5:.1f}" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#2A1C10" stroke-width="3" paint-order="stroke">Cámara (0, 12, −49)</text></g>')

    # zone labels
    def zone(x, z, title, sub):
        return (f'<text x="{px(x):.1f}" y="{py(z):.1f}" text-anchor="middle" font-family="Anton" font-size="34" letter-spacing="3" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="6" paint-order="stroke">{title}</text>'
                f'<text x="{px(x):.1f}" y="{py(z)+24:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="700" font-size="14" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="4" paint-order="stroke">{sub}</text>')
    a.append(zone(0, -31, "1 · ENTRADA", "Llegada en silencio"))
    a.append(zone(0, -13, "2 · CALLE", "El pueblo apagado"))
    a.append(zone(0, 7.0, "3 · PLAZA", "La bardo canta · 3 hordas"))
    a.append(f'<text x="{px(0):.1f}" y="{py(24)+6:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="14" fill="#FFF4D8" stroke="#3A1A0C" stroke-width="3" paint-order="stroke">Tarima</text>')

    # proposal tags
    def tag(x, z, t):
        return (f'<circle cx="{px(x):.1f}" cy="{py(z):.1f}" r="14" fill="{GOLD}" stroke="#3A2510" stroke-width="3"/>'
                f'<text x="{px(x):.1f}" y="{py(z)+5:.1f}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="13" fill="#3A2510">{t}</text>')
    a += [tag(2.9, 16.2, "P1"), tag(-11.3, 21.2, "P2"), tag(11.3, 21.2, "P2"), tag(-5.6, -16.2, "P3"), tag(-5.6, -6.7, "P3"),
          tag(-6.3, -26.6, "P4"), tag(-11.6, -12.6, "P5")]
    return defs, "".join(s) + "".join(a)

# ================= 1) annotated design map =================
S = 19
X0, X1, Z0, Z1 = -16, 16, -50.5, 34
OX, OY = 96, 150
MW, MH = (X1-X0)*S, (Z1-Z0)*S
CW, CH = 1520, int(OY + MH + 80)
defs, body = build(S, X0, X1, Z0, Z1, OX, OY, True)

LX = OX + MW + 60
def sw(y, pid, title, file):
    return (f'<rect x="{LX}" y="{y}" width="56" height="40" rx="6" fill="url(#{pid}L)" stroke="#5E3B1E" stroke-width="2"/>'
            f'<text x="{LX+72}" y="{y+18}" font-family="Montserrat" font-weight="800" font-size="17" fill="#3A2510">{title}</text>'
            f'<text x="{LX+72}" y="{y+37}" font-family="Montserrat" font-size="14" fill="#6E4E2A">{file}</text>')
def lpat(pid, name):
    return (f'<pattern id="{pid}L" patternUnits="userSpaceOnUse" width="80" height="80">'
            f'<image href="{datauri(name)}" width="80" height="80"/></pattern>')
ldefs = lpat("pPasto", "pasto") + lpat("pTierra", "tierra_camino") + lpat("pPlaza", "plaza_empedrado") + lpat("pMuro", "muro_piedra") + lpat("pTejas", "techo_tejas") + lpat("pMadera", "madera_tablones")

def h2(y, t): return f'<text x="{LX}" y="{y}" font-family="Anton" font-size="26" letter-spacing="2" fill="#5E3B1E">{t}</text><line x1="{LX}" y1="{y+10}" x2="{LX+600}" y2="{y+10}" stroke="#C9A96E" stroke-width="2"/>'
def p(y, t, size=15, w=500, color="#3A2510"):
    return f'<text x="{LX}" y="{y}" font-family="Montserrat" font-weight="{w}" font-size="{size}" fill="{color}">{t}</text>'

y = 196
leg = [f'<text x="{LX}" y="{y}" font-family="Anton" font-size="54" letter-spacing="3" fill="#3A2510">NIVEL 1 · EL PUEBLO</text>',
       p(y+34, "Top-down a escala real del blockout de Pueblo.unity · 1 cuadro = 5 m · Norte = +Z", 16, 600, "#6E4E2A")]
y += 90; leg.append(h2(y, "ZONAS Y TEXTURAS")); y += 34
for pid, t, f in [("pTierra", "Entrada y calle — camino de tierra", "tierra_camino.png · tile 5 m"),
                  ("pPlaza", "Plaza — empedrado", "plaza_empedrado.png · tile 4 m"),
                  ("pPasto", "Exterior y patios — pasto", "pasto.png · tile 6 m"),
                  ("pMuro", "Muros perimetrales (1.2 m alto)", "muro_piedra.png · tile 2 m"),
                  ("pTejas", "Techos de las 6 casas", "techo_tejas.png · tile 2.5 m"),
                  ("pMadera", "Tarima de la plaza (6 × 6 m)", "madera_tablones.png · tile 3 m")]:
    leg.append(sw(y, pid, t, f)); y += 56
y += 30; leg.append(h2(y, "MARCADORES (DATOS DE LA ESCENA)")); y += 40
marks = [(lambda y: f'<circle cx="{LX+14}" cy="{y-5}" r="11" fill="{KNIGHT}" stroke="#0B1D44" stroke-width="3"/>', "Inicio del caballero (0, 0, −41)"),
         (lambda y: f'<circle cx="{LX+14}" cy="{y-5}" r="10" fill="{BARD}" stroke="#2E0F4A" stroke-width="3"/>', "Inicio de la bardo (−1.5, 0, −42.5)"),
         (lambda y: f'<rect x="{LX}" y="{y-16}" width="28" height="20" fill="{SUNGOLD}" fill-opacity="0.3" stroke="{SUNGOLD}" stroke-width="3" stroke-dasharray="6 4"/>', "Trigger_Plaza (0, 1.5, 2) · 10 × 2 m → canta + hordas"),
         (lambda y: f'<circle cx="{LX+14}" cy="{y-5}" r="12" fill="{ENEMY_RED}" stroke="#2A0A0A" stroke-width="3"/>', "Spawns 01–05 (hijos de «Spawns»)"),
         (lambda y: f'<rect x="{LX+2}" y="{y-16}" width="24" height="20" fill="#7A5230" stroke="#3A2412" stroke-width="2"/>', "Escombros 1 y 2 · el 3 está en y = −5 (oculto)")]
for icon, t in marks:
    leg.append(icon(y) + p(y, t, 16, 600).replace(f'x="{LX}"', f'x="{LX+44}"'))
    y += 34
y += 14; leg.append(h2(y, "PROPUESTAS DE AMBIENTACIÓN (OPCIONAL)")); y += 38
props = [("P1", "Fuente central en (0, 14), radio 2.3 m. Re-hornear el NavMesh."),
         ("P2", "Puestos de mercado en (±11.3, 18.5), 2 × 3 m. Lejos de los spawns."),
         ("P3", "Banderines con los colores de los héroes cruzando la calle (z −17 y −7.5)."),
         ("P4", "Antorchas en la puerta del pueblo (±4.6, −25.9). Luz cálida puntual."),
         ("P5", "Árboles y setos detrás de las casas, en los patios de pasto.")]
for k, t in props:
    leg.append(f'<circle cx="{LX+14}" cy="{y-5}" r="14" fill="{GOLD}" stroke="#3A2510" stroke-width="3"/>'
               f'<text x="{LX+14}" y="{y}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="13" fill="#3A2510">{k}</text>')
    leg.append(p(y, t, 15, 600).replace(f'x="{LX}"', f'x="{LX+44}"')); y += 36
y += 14; leg.append(h2(y, "PARA LA ENTREGA FINAL")); y += 38
for t in ["Casas de la calle → habitantes demonio escondidos (paso 3).",
          "Plaza → el demonio tanque defiende solo y se une (paso 5).",
          "Tarima → arena del teniente corrupto (paso 6).",
          "Al caer el teniente: el pueblo recupera color y música (paso 7)."]:
    leg.append(p(y, "•  " + t, 15, 600)); y += 30
y += 14; leg.append(h2(y, "MEDIDAS DEL BLOCKOUT")); y += 38
for t in ["Suelo_Entrada 9 × 20 m · Suelo_Pueblo 26 × 55.5 m",
          "Calle entre casas: 10 m de ancho (x de −5 a 5)",
          "Casas 6 × 5 a 7 m, a x = ±8 · altura 3 a 5 m",
          "Plaza ≈ 25 × 28 m (z de 2 a 30)"]:
    leg.append(p(y, "•  " + t, 15, 600)); y += 30
y += 14; leg.append(h2(y, "PALETA CÁLIDA (MATERIALES E ILUMINACIÓN)")); y += 30
pal = [("#6FB6E0","Cielo"),("#F6C64F","Sol"),("#74A33C","Pasto"),("#9C7345","Tierra"),
       ("#C7B48F","Piedra"),("#8C5A32","Madera"),("#B4532E","Teja"),("#E7C14B","Oro")]
for i,(c,n) in enumerate(pal):
    xx = LX + (i % 4) * 150; yy = y + (i // 4) * 62
    leg.append(f'<rect x="{xx}" y="{yy}" width="40" height="40" rx="6" fill="{c}" stroke="#5E3B1E" stroke-width="2"/>'
               f'<text x="{xx+50}" y="{yy+17}" font-family="Montserrat" font-weight="800" font-size="14" fill="#3A2510">{n}</text>'
               f'<text x="{xx+50}" y="{yy+35}" font-family="Montserrat" font-size="13" fill="#6E4E2A">{c}</text>')

# north arrow + scale bar on the map
na_x, na_y = OX + MW - 50, OY + 60
extra = (f'<g><circle cx="{na_x}" cy="{na_y}" r="34" fill="#FFF4D8" stroke="#5E3B1E" stroke-width="3" opacity="0.95"/>'
         f'<path d="M {na_x} {na_y-26} L {na_x+12} {na_y+8} L {na_x} {na_y} L {na_x-12} {na_y+8} Z" fill="{ROOF}"/>'
         f'<text x="{na_x}" y="{na_y+26}" text-anchor="middle" font-family="Anton" font-size="16" fill="#3A2510">N</text></g>'
         f'<g><rect x="{OX+20}" y="{OY+MH-46}" width="{5*S}" height="10" fill="#3A2510"/>'
         f'<rect x="{OX+20+5*S}" y="{OY+MH-46}" width="{5*S}" height="10" fill="#FFF4D8" stroke="#3A2510" stroke-width="2"/>'
         f'<text x="{OX+20}" y="{OY+MH-54}" font-family="Montserrat" font-weight="800" font-size="13" fill="#FFF4D8" stroke="#3A2510" stroke-width="3" paint-order="stroke">0      5      10 m</text></g>')

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{CW}" height="{CH}" viewBox="0 0 {CW} {CH}">
<defs>{defs}{ldefs}
  <linearGradient id="parch" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#F3E3BC"/><stop offset="100%" stop-color="#E2C894"/></linearGradient>
</defs>
<rect width="{CW}" height="{CH}" fill="url(#parch)"/>
<text x="{OX}" y="92" font-family="Anton" font-size="62" letter-spacing="4" fill="#3A2510">THE LAST BEAT</text>
<text x="{OX+430}" y="92" font-family="Montserrat" font-weight="700" font-size="22" letter-spacing="6" fill="#8A5A2B">MAPA DEL NIVEL 1 · RESCATE DEL PUEBLO DEMONIO</text>
<rect x="{OX-6}" y="{OY-6}" width="{MW+12}" height="{MH+12}" rx="8" fill="none" stroke="#5E3B1E" stroke-width="6"/>
<svg x="{OX}" y="{OY}" width="{MW}" height="{MH}" viewBox="{OX} {OY} {MW} {MH}" overflow="hidden">{body}</svg>
{extra}
{"".join(leg)}
</svg>'''
render(svg, str(DOCS_ART / "mapa_nivel1_anotado.png"), CW, CH)
print("map annotated", CW, CH)

# ================= 2) clean minimap / ground paint (no labels) =================
S2 = 16
X0b, X1b, Z0b, Z1b = -14, 14, -46, 31.5
MW2, MH2 = (X1b-X0b)*S2, (Z1b-Z0b)*S2
d2, b2 = build(S2, X0b, X1b, Z0b, Z1b, 0, 0, False)
svg2 = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{MW2}" height="{MH2}" viewBox="0 0 {MW2} {MH2}"><defs>{d2}</defs>{b2}</svg>'''
render(svg2, str(UI_MAP / "mapa_nivel1_minimapa.png"), int(MW2), int(MH2))
print("minimap", MW2, MH2)
