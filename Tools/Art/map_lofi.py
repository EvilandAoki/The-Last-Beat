"""Mockup de baja fidelidad del nivel 1 v2 (más grande): zonas, recorrido, enemigos y aldeanos.
Coordenadas en metros de Unity (x = este, z = norte). Bloques planos, sin texturas."""
import subprocess, sys, os

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
S = 9                                   # px por metro
X0, X1, Z0, Z1 = -34, 34, -80, 78
MW, MH = (X1 - X0) * S, (Z1 - Z0) * S
OX, OY = 60, 110
LX = OX + MW + 50                       # columna de la leyenda
CW, CH = LX + 560, OY + MH + 50

px = lambda x: OX + (x - X0) * S
py = lambda z: OY + (Z1 - z) * S
def R(cx, cz, sx, sz, fill, stroke="none", sw=0, extra=""):
    return (f'<rect x="{px(cx - sx / 2):.0f}" y="{py(cz + sz / 2):.0f}" width="{sx * S:.0f}" height="{sz * S:.0f}" '
            f'fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>')
def RB(x0, x1, z0, z1, fill, **k): return R((x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0, fill, **k)
def T(x, z, t, size=14, w=700, fill="#2A2A2A", anchor="middle", font="Montserrat"):
    return f'<text x="{px(x):.0f}" y="{py(z):.0f}" text-anchor="{anchor}" font-family="{font}" font-weight="{w}" font-size="{size}" fill="{fill}">{t}</text>'

GROUND, FLOOR, PLAZA, WALL, HOUSE, HOUSE_D = "#DCE6C8", "#EFE6D2", "#E8DCC0", "#8A8A8A", "#B9B9B9", "#CFCFCF"
WATER, WOOD = "#A9D3EA", "#C9A97A"

s = [RB(X0, X1, Z0, Z1, GROUND)]
# --- suelos caminables
s.append(f'<polyline points="{" ".join(f"{px(x):.0f},{py(z):.0f}" for x, z in [(-1,-80),(-5,-70),(-2,-60),(2,-52),(0,-46)])}" '
         f'fill="none" stroke="{FLOOR}" stroke-width="{6 * S}" stroke-linecap="round" stroke-linejoin="round"/>')
s += [RB(-14, 14, -44, -22, PLAZA),                 # B mercado
      RB(-28, -14, -35, -31, FLOOR), RB(14, 28, -32, -28, FLOOR),   # callejones de spawn
      RB(-4, 4, -22, -6, FLOOR),                    # C calle principal
      RB(-18, -4, -13, -9, FLOOR),                  # desvío al refugio
      RB(-12, 12, -6, 16, PLAZA),                   # D patio del pozo
      RB(12, 26, 2, 10, FLOOR),                     # patio lateral de los brutos
      RB(-3, 3, 16, 29, FLOOR),                     # salida al puente
      f'<circle cx="{px(0)}" cy="{py(46)}" r="{17 * S}" fill="{PLAZA}"/>',      # F gran plaza
      RB(-28, -16, 42, 46, FLOOR), RB(16, 28, 42, 46, FLOOR)]                 # callejones de la plaza
# --- río y puente
s.append(RB(X0, X1, 20, 24, WATER))
s.append(RB(-3, 3, 18.5, 25.5, WOOD, stroke="#8A6A40", sw=2))
# --- muralla con puerta sur
for seg in [(-30, -3, -46.5, -45.5), (3, 30, -46.5, -45.5), (-30.5, -29.5, -46, 74), (29.5, 30.5, -46, 74), (-30, 30, 73.5, 74.5)]:
    s.append(RB(*seg, WALL))
# --- casas (gris = entera, gris claro con borde punteado = dañada)
# (cx, cz, ancho en x, fondo en z, modelo del kit). P pequeña 8×6 · M mediana 8×8 · L larga 10×8 (rotada: 8×10) · D dañada
houses = [(-19,-39,8,8,"M"),(-19,-26,8,6,"P"),(19,-38,8,10,"L"),(19,-25,8,6,"P"),
          (-8,-17.5,8,8,"D"),(8,-18,8,8,"D"),(8,-9.8,8,8,"D"),
          (-17,2,8,10,"L"),(17,-2,8,6,"Dp"),(17,13,8,6,"P"),
          (-21,34,8,8,"M"),(-23,54,8,10,"L"),(21,34,8,8,"M"),(23,54,8,10,"L")]
for cx, cz, sx, sz, kind in houses:
    dmg = kind.startswith("D")
    s.append(R(cx, cz, sx, sz, HOUSE_D if dmg else HOUSE, stroke="#7A7A7A", sw=2, extra='stroke-dasharray="6 4"' if dmg else ""))
    s.append(T(cx, cz - 1.2, {"Dp": "D·P"}.get(kind, kind), 16, 800, "#555", font="Montserrat"))
s.append(R(-23, -11, 10, 14, "#C8B59A", stroke="#7A6A50", sw=2))      # granero / refugio (G, 14×10 rotado)
s.append(R(0, 68, 20, 10, "#A8A8A8", stroke="#6A6A6A", sw=2))         # ayuntamiento
s.append(f'<path d="M {px(-13)} {py(47)} A {13 * S} {7 * S} 0 0 0 {px(13)} {py(47)} L {px(6)} {py(53)} L {px(-6)} {py(53)} Z" '
         f'fill="#F4E9C8" stroke="#B48E5A" stroke-width="2" stroke-dasharray="6 4"/>')                 # público frente a la tarima
s.append(R(0, 56.5, 12, 6, WOOD, stroke="#8A6A40", sw=3))             # tarima de la bardo (elevada)
s.append(R(0, 52.9, 4, 1.2, "#B48E5A", stroke="#8A6A40", sw=2))       # escalones
s.append(f'<circle cx="{px(0)}" cy="{py(36)}" r="{3 * S}" fill="{WATER}" stroke="#7A7A7A" stroke-width="2"/>')  # fuente
s.append(f'<circle cx="{px(0)}" cy="{py(5)}" r="{2 * S}" fill="#8FB8CC" stroke="#7A7A7A" stroke-width="2"/>')     # pozo

# --- etiquetas de lugares
for x, z, t in [(-23, -11, "Refugio (G)"), (0, 68, "Ayuntamiento (A)"), (0, 58.3, "Tarima de la bardo"), (0, 32.6, "Fuente"), (0, 2.5, "Pozo"),
                (0, 44.5, "Aldeanos")]:
    s.append(T(x, z, t, 12, 700, "#4A4A4A"))

# --- recorrido del jugador
route = [(-1,-78),(-4,-68),(-1,-58),(1,-50),(0,-40),(0,-24),(0,-11),(-17,-11),(-4,-11),(0,-2),(0,14),(0,22),(0,29),(6,33),(6,40)]
s.append(f'<polyline points="{" ".join(f"{px(x):.0f},{py(z):.0f}" for x, z in route)}" fill="none" stroke="#3B82F6" '
         f'stroke-width="4" stroke-dasharray="12 8" stroke-linejoin="round"/>')
ax, az = route[-1]
s.append(f'<path d="M {px(ax)-9} {py(az)+4} L {px(ax)} {py(az)-12} L {px(ax)+9} {py(az)+4} Z" fill="#3B82F6"/>')

# --- barricadas que cierran la arena durante la oleada
for x0, z0, x1, z1 in [(-4,-22,4,-22),(-3,16,3,16),(12,2,12,10),(-3,29,3,29)]:
    s.append(f'<line x1="{px(x0)}" y1="{py(z0)}" x2="{px(x1)}" y2="{py(z1)}" stroke="#D83A3A" stroke-width="5" stroke-dasharray="7 5"/>')

# --- marcadores
def soldier(x, z, n=""):
    return (f'<circle cx="{px(x)}" cy="{py(z)}" r="10" fill="#D83A3A" stroke="#5A0E0E" stroke-width="2"/>'
            + (f'<text x="{px(x)}" y="{py(z)+4}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="11" fill="#FFF">{n}</text>' if n else ""))
def archer(x, z):
    return f'<path d="M {px(x)} {py(z)-12} L {px(x)+11} {py(z)+8} L {px(x)-11} {py(z)+8} Z" fill="#F08A2E" stroke="#6A3A0E" stroke-width="2"/>'
def brute(x, z):
    return f'<rect x="{px(x)-10}" y="{py(z)-10}" width="20" height="20" fill="#7A1C1C" stroke="#2A0606" stroke-width="2"/>'
def boss(x, z):
    import math
    pts = " ".join(f"{px(x) + (16 if i % 2 == 0 else 7) * math.cos(math.radians(-90 + i * 36)):.0f},{py(z) + (16 if i % 2 == 0 else 7) * math.sin(math.radians(-90 + i * 36)):.0f}" for i in range(10))
    return f'<polygon points="{pts}" fill="#E7C14B" stroke="#6B4F15" stroke-width="2"/>'
def villager(x, z): return f'<circle cx="{px(x)}" cy="{py(z)}" r="6" fill="#4CAF50" stroke="#1E5A20" stroke-width="2"/>'
def tank(x, z): return f'<circle cx="{px(x)}" cy="{py(z)}" r="12" fill="#9A9A9A" stroke="#3A3A3A" stroke-width="3"/>'
def hero(x, z, c): return f'<circle cx="{px(x)}" cy="{py(z)}" r="9" fill="{c}" stroke="#FFFFFF" stroke-width="2"/>'

s += [hero(-1, -77, "#3B82F6"), hero(-3.5, -78.5, "#B266E6"), hero(1.5, -78.5, "#C0392B")]
s += [soldier(-25, -33), soldier(25, -30), soldier(0, -25)]                       # oleada 1 (mercado)
s += [soldier(0, 13), soldier(-10, 8), soldier(10, 13), brute(24, 6), brute(21, 8)]  # oleada 2 (patio)
s += [soldier(-26, 44), soldier(26, 44)]   # rescate del tanque y adds del teniente
s += [tank(8, 43), soldier(3, 40), soldier(13, 41), soldier(11, 47)]   # el tanque defiende solo la plaza, rodeado
s += [boss(-9, 41)]
s.append(f'<path d="M {px(-6)} {py(63)} Q {px(-12)} {py(55)} {px(-9.5)} {py(44)}" fill="none" stroke="#B8902A" stroke-width="3" stroke-dasharray="6 4"/>')  # sale del ayuntamiento
s.append(f'<circle cx="{px(0)}" cy="{py(57)}" r="11" fill="#B266E6" stroke="#FFFFFF" stroke-width="3"/>')      # bardo en la tarima
s.append(f'<text x="{px(0)}" y="{py(57) + 5}" text-anchor="middle" font-family="Anton" font-size="13" fill="#FFF">♪</text>')
for x, z in [(-26,-15),(-24,-13),(-21,-14),(-25,-9),(-22,-8),(-20,-11)]: s.append(villager(x, z))      # escondidos
for x, z in [(-9,49),(-6,47.5),(-3,46.8),(3,46.8),(6,47.5),(9,49),(-4.5,50.5),(4.5,50.5)]: s.append(villager(x, z))  # se reúnen frente a la tarima

# --- zonas
for x, z, t in [(9, -66, "A · CAMINO"), (0, -29.5, "B · MERCADO"), (21, -14, "C · BARRIO EN RUINAS"),
                (0, -4, "D · PATIO DEL POZO"), (12, 25.6, "E · PUENTE"), (12, 31, "F · GRAN PLAZA")]:
    s.append(T(x, z, t, 18, 400, "#2A2A2A", font="Anton"))
# --- pasos del nivel
def step(x, z, n):
    return (f'<circle cx="{px(x)}" cy="{py(z)}" r="15" fill="#2A2A2A"/>'
            f'<text x="{px(x)}" y="{py(z)+6}" text-anchor="middle" font-family="Anton" font-size="18" fill="#FFF">{n}</text>')
s += [step(7, -50, 1), step(-9, -40, 2), step(-14, -5.5, 3), step(-7, 12, 4), step(16, 36, 5), step(-14, 36, 6), step(10, 58, 7)]

# --- grilla cada 10 m con coordenadas
grid = []
for gx in range(-30, 31, 10):
    grid.append(f'<line x1="{px(gx)}" y1="{py(Z1)}" x2="{px(gx)}" y2="{py(Z0)}" stroke="#000" stroke-opacity="0.07"/>')
    grid.append(T(gx, Z0 - 2.4, str(gx), 11, 600, "#777"))
for gz in range(-80, 79, 10):
    grid.append(f'<line x1="{px(X0)}" y1="{py(gz)}" x2="{px(X1)}" y2="{py(gz)}" stroke="#000" stroke-opacity="0.07"/>')
    grid.append(f'<text x="{px(X0) - 6}" y="{py(gz) + 4}" text-anchor="end" font-family="Montserrat" font-size="11" font-weight="600" fill="#777">{gz}</text>')

# --- leyenda
L = []
def lt(y, t, size=15, w=600, fill="#2A2A2A", font="Montserrat", x=LX):
    L.append(f'<text x="{x}" y="{y}" font-family="{font}" font-weight="{w}" font-size="{size}" fill="{fill}">{t}</text>')
lt(OY + 10, "NIVEL 1 · PROPUESTA v2", 34, 400, font="Anton")
lt(OY + 36, "Mockup de baja fidelidad · ≈ 60 × 150 m (unas 4,6 veces el blockout actual)", 14, 600, "#666")
lt(OY + 56, "1 cuadro = 10 m · Norte = +Z · coordenadas de Unity", 14, 600, "#666")
y = OY + 100
lt(y, "PASOS DEL NIVEL", 20, 400, font="Anton"); y += 28
steps = [("1", "A", "Llegada en silencio por el camino del bosque"),
         ("2", "B", "Primera horda: la bardo empieza a cantar"),
         ("3", "C", "Descubrimiento: los escondidos también son demonios"),
         ("4", "D", "Segunda horda con brutos"),
         ("5", "F", "Se une el tanque: defiende solo la plaza, lo ayudan"),
         ("6", "F", "Teniente corrupto: sale del ayuntamiento, pelea en el centro"),
         ("7", "F", "Vuelve la música; el tanque declara su deuda")]
for n, z, t in steps:
    L.append(f'<circle cx="{LX + 13}" cy="{y - 5}" r="13" fill="#2A2A2A"/><text x="{LX + 13}" y="{y + 1}" text-anchor="middle" font-family="Anton" font-size="15" fill="#FFF">{n}</text>')
    lt(y, f"Zona {z} · {t}", 14, 600, x=LX + 36); y += 32
y += 10; lt(y, "MARCADORES", 20, 400, font="Anton"); y += 30
icons = [(lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="10" fill="#D83A3A" stroke="#5A0E0E" stroke-width="2"/>', "Soldado del ejército del rey (horda, rescate y adds)"),
         (lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="12" fill="#9A9A9A" stroke="#3A3A3A" stroke-width="3"/>', "Demonio tanque del pueblo (se une al grupo)"),
         (lambda yy: f'<rect x="{LX+2}" y="{yy-15}" width="20" height="20" fill="#7A1C1C" stroke="#2A0606" stroke-width="2"/>', "Bruto (entra por el patio lateral)"),
         (lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="13" fill="#E7C14B" stroke="#6B4F15" stroke-width="2"/>', "Teniente corrupto (miniboss)"),
         (lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="7" fill="#4CAF50" stroke="#1E5A20" stroke-width="2"/>', "Aldeanos demonio del pueblo (refugio y final)"),
         (lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="9" fill="#3B82F6" stroke="#FFF" stroke-width="2"/>', "Inicio: caballero (azul), bardo (morado), bruja (rojo)"),
         (lambda yy: f'<circle cx="{LX+12}" cy="{yy-5}" r="11" fill="#B266E6" stroke="#FFF" stroke-width="3"/>', "La bardo en la tarima para el final"),
         (lambda yy: f'<rect x="{LX+1}" y="{yy-15}" width="24" height="18" fill="#F4E9C8" stroke="#B48E5A" stroke-width="2" stroke-dasharray="5 3"/>', "Público: aquí se reúnen los aldeanos"),
         (lambda yy: f'<line x1="{LX}" y1="{yy-5}" x2="{LX+26}" y2="{yy-5}" stroke="#3B82F6" stroke-width="4" stroke-dasharray="8 5"/>', "Recorrido del jugador"),
         (lambda yy: f'<line x1="{LX}" y1="{yy-5}" x2="{LX+26}" y2="{yy-5}" stroke="#D83A3A" stroke-width="5" stroke-dasharray="7 5"/>', "Barricada: cierra la arena durante la oleada"),
         (lambda yy: f'<rect x="{LX+2}" y="{yy-15}" width="22" height="18" fill="#CFCFCF" stroke="#7A7A7A" stroke-width="2" stroke-dasharray="5 3"/>', "Casa dañada (gris claro) / entera (gris)"),
         (lambda yy: f'<text x="{LX+13}" y="{yy}" text-anchor="middle" font-family="Montserrat" font-weight="800" font-size="16" fill="#555">M</text>', "Modelo del kit: P pequeña · M mediana · L larga · D dañada")]
for icon, t in icons:
    L.append(icon(y)); lt(y, t, 14, 600, x=LX + 36); y += 32
y += 10; lt(y, "IDEAS PARA UNITY", 20, 400, font="Anton"); y += 28
for t in ["Casas en grilla de 4 m: pocos prefabs que se repiten.",
          "Calles de 4 a 8 m de ancho: la horda pasa sin atascarse.",
          "Arenas de 22 a 34 m: caben en la cámara cenital.",
          "Spawns fuera de cámara, en callejones y puertas.",
          "El río separa zonas; el puente es el paso a la plaza.",
          "Tarima de 12 × 6 m, elevada 0,6 m con escalones: NavMesh aparte.",
          "Marcar en la tarima un punto (Transform) para la bardo",
          "    y otro para la cámara del final."]:
    lt(y, ("    " + t.strip()) if t.startswith(" ") else "•  " + t, 14, 600); y += 26

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{CW}" height="{CH}" viewBox="0 0 {CW} {CH}">
<rect width="{CW}" height="{CH}" fill="#FAFAF7"/>
<text x="{OX}" y="{OY - 50}" font-family="Anton" font-size="40" fill="#2A2A2A">THE LAST BEAT · NIVEL 1</text>
<text x="{OX}" y="{OY - 22}" font-family="Montserrat" font-weight="700" font-size="16" fill="#666">Boceto de layout para iterar</text>
<svg x="{OX}" y="{OY}" width="{MW}" height="{MH}" viewBox="{OX} {OY} {MW} {MH}">{"".join(s)}{"".join(grid)}</svg>
<rect x="{OX}" y="{OY}" width="{MW}" height="{MH}" fill="none" stroke="#2A2A2A" stroke-width="3"/>
{"".join(L)}
</svg>'''
os.makedirs(OUT, exist_ok=True)
svg_path, png_path = os.path.join(OUT, "nivel1_v2_lofi.svg"), os.path.join(OUT, "nivel1_v2_lofi.png")
open(svg_path, "w").write(svg)
subprocess.run(["rsvg-convert", "-o", png_path, svg_path], check=True)
print(png_path, CW, CH)
