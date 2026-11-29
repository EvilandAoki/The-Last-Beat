import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import os, random
random.seed(11)
MENU = str(UI_MENU)
W, H = 1920, 1080

WALLS = ["#EBD3A2", "#E2C690", "#DDBD86", "#E8CD99"]
ROOFS = [(ROOF, ROOF_D), ("#C25F34", "#933F22"), ("#A84A2A", "#7E351C")]

def house(x, w, h, gy, scale=1.0, chimney=False):
    y = gy - h
    wall = random.choice(WALLS)
    roof, roofd = random.choice(ROOFS)
    rh = int(w*0.5)
    s = ""
    if chimney:
        s += f'<rect x="{x+w*0.68:.0f}" y="{y-rh*0.7:.0f}" width="{w*0.12:.0f}" height="{rh*0.7:.0f}" fill="#9A866A"/>'
    s += f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{wall}"/>'
    # shading on the shadow side (sun from upper-right -> left side darker)
    s += f'<rect x="{x}" y="{y}" width="{w*0.18:.0f}" height="{h}" fill="#000" opacity="0.10"/>'
    # half-timber beams
    bw = max(4, int(5*scale))
    s += f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="none" stroke="{WOOD_D}" stroke-width="{bw}"/>'
    s += f'<line x1="{x}" y1="{y+h*0.42:.0f}" x2="{x+w}" y2="{y+h*0.42:.0f}" stroke="{WOOD_D}" stroke-width="{bw}"/>'
    s += f'<line x1="{x}" y1="{y}" x2="{x+w*0.32:.0f}" y2="{y+h*0.42:.0f}" stroke="{WOOD_D}" stroke-width="{bw-1}"/>'
    s += f'<line x1="{x+w}" y1="{y}" x2="{x+w*0.68:.0f}" y2="{y+h*0.42:.0f}" stroke="{WOOD_D}" stroke-width="{bw-1}"/>'
    # roof (overhang) + lighter ridge face toward the sun
    s += f'<path d="M {x-14*scale:.0f} {y} L {x+w/2:.0f} {y-rh} L {x+w+14*scale:.0f} {y} Z" fill="{roofd}"/>'
    s += f'<path d="M {x+w/2:.0f} {y-rh} L {x+w+14*scale:.0f} {y} L {x+w*0.5:.0f} {y} Z" fill="{roof}"/>'
    # windows (upper) + door (lower)
    ww = max(10, int(w*0.15))
    for wx in (x+w*0.2, x+w*0.65):
        s += f'<rect x="{wx:.0f}" y="{y+h*0.12:.0f}" width="{ww}" height="{int(ww*1.25)}" fill="#33536E" stroke="{WOOD_D}" stroke-width="3"/>'
        s += f'<rect x="{wx+2:.0f}" y="{y+h*0.12+2:.0f}" width="{ww*0.4:.0f}" height="{int(ww*0.5)}" fill="#9FD0EA" opacity="0.6"/>'
    dw = max(14, int(w*0.2))
    s += f'<rect x="{x+w/2-dw/2:.0f}" y="{y+h*0.58:.0f}" width="{dw}" height="{h*0.42:.0f}" rx="{dw/2:.0f}" fill="#6E4527" stroke="{WOOD_D}" stroke-width="3"/>'
    return s

def tree(cx, gy, r):
    return (f'<rect x="{cx-r*0.12:.0f}" y="{gy-r*0.6:.0f}" width="{r*0.24:.0f}" height="{r*0.6:.0f}" fill="#6B4A2A"/>'
            f'<circle cx="{cx}" cy="{gy-r*0.9:.0f}" r="{r}" fill="{GRASS_D}"/>'
            f'<circle cx="{cx+r*0.3:.0f}" cy="{gy-r*1.1:.0f}" r="{r*0.7:.0f}" fill="{GRASS}"/>'
            f'<circle cx="{cx+r*0.45:.0f}" cy="{gy-r*1.25:.0f}" r="{r*0.3:.0f}" fill="{GRASS_L}" opacity="0.8"/>')

def cloud(cx, cy, s):
    return (f'<g opacity="0.95">'
            f'<ellipse cx="{cx}" cy="{cy}" rx="{110*s:.0f}" ry="{44*s:.0f}" fill="#FFFFFF"/>'
            f'<circle cx="{cx-50*s:.0f}" cy="{cy-18*s:.0f}" r="{46*s:.0f}" fill="#FFFFFF"/>'
            f'<circle cx="{cx+30*s:.0f}" cy="{cy-34*s:.0f}" r="{58*s:.0f}" fill="#FFFFFF"/>'
            f'<ellipse cx="{cx}" cy="{cy+18*s:.0f}" rx="{104*s:.0f}" ry="{18*s:.0f}" fill="#F3DDB3" opacity="0.6"/></g>')

sky = f'<rect width="{W}" height="{H}" fill="url(#sky)"/>'
sun = (f'<circle cx="1560" cy="190" r="230" fill="url(#sunhalo)"/>'
       f'<circle cx="1560" cy="190" r="78" fill="{SUN}"/><circle cx="1560" cy="190" r="62" fill="#FFF6D6"/>')
clouds = cloud(360, 200, 1.0) + cloud(820, 140, 0.8) + cloud(1200, 260, 0.9) + cloud(200, 360, 0.6) + cloud(1750, 380, 0.55)

mountains = '<path d="M 0 610 L 180 520 L 330 590 L 520 480 L 700 580 L 880 500 L 1080 590 L 1260 470 L 1460 575 L 1640 505 L 1920 590 L 1920 760 L 0 760 Z" fill="#8DB2C4" opacity="0.75"/>'
hills = (f'<path d="M 0 680 Q 460 610 960 670 T 1920 650 L 1920 900 L 0 900 Z" fill="#9CC266"/>'
         f'<path d="M 0 740 Q 560 680 1100 735 T 1920 720 L 1920 900 L 0 900 Z" fill="#7FAE45"/>')

trees = ""
for cx in [90, 250, 430, 610, 1300, 1480, 1660, 1840]:
    trees += tree(cx, 790, random.randint(38, 56))

back = ""
x = 150
while x < 1800:
    w = random.randint(80, 120); h = random.randint(80, 120)
    if not (800 < x < 1120):
        back += house(x, w, h, 800, 0.8, chimney=random.random() < 0.4)
    x += w + random.randint(14, 34)

tower = f'''
  <rect x="890" y="520" width="140" height="290" fill="#C7B48F"/>
  <rect x="890" y="520" width="26" height="290" fill="#000" opacity="0.10"/>
  <g stroke="{MORTAR}" stroke-width="2" opacity="0.45">
    <line x1="890" y1="580" x2="1030" y2="580"/><line x1="890" y1="640" x2="1030" y2="640"/>
    <line x1="890" y1="700" x2="1030" y2="700"/><line x1="890" y1="760" x2="1030" y2="760"/>
  </g>
  <path d="M 872 520 L 960 410 L 1048 520 Z" fill="{ROOF_D}"/>
  <path d="M 960 410 L 1048 520 L 960 520 Z" fill="{ROOF}"/>
  <rect x="936" y="560" width="48" height="66" rx="24" fill="#3A2A1A"/>
  <circle cx="960" cy="596" r="12" fill="{GOLD}"/>
  <rect x="946" y="730" width="28" height="80" rx="14" fill="#6E4527"/>
  <rect x="957" y="360" width="6" height="56" fill="#5E3B1E"/>
  <path d="M 963 364 L 1012 378 L 963 394 Z" fill="{BARD}"/>'''

front = ""
x = 40
while x < 1900:
    w = random.randint(130, 190); h = random.randint(120, 170)
    if not (700 < x < 1200):
        front += house(x, w, h, 880, 1.0, chimney=random.random() < 0.5)
    x += w + random.randint(16, 40)

# bunting from tower to both sides (hero colors)
bunting = ""
cols = [KNIGHT, BARD, "#C0392B", SUNGOLD]
for side in (-1, 1):
    x1, y1 = 960, 540
    x2, y2 = 960 + side*520, 660
    bunting += f'<path d="M {x1} {y1} Q {(x1+x2)/2} {y2+30} {x2} {y2}" fill="none" stroke="#5E3B1E" stroke-width="3"/>'
    n = 9
    for k in range(1, n):
        t = k/n
        bx = (1-t)**2*x1 + 2*(1-t)*t*(x1+x2)/2 + t*t*x2
        by = (1-t)**2*y1 + 2*(1-t)*t*(y2+30) + t*t*y2
        c = cols[k % 4]
        bunting += f'<path d="M {bx-12:.0f} {by:.0f} L {bx+12:.0f} {by:.0f} L {bx:.0f} {by+26:.0f} Z" fill="{c}"/>'

grass = f'<rect x="0" y="870" width="{W}" height="{H-870}" fill="{GRASS}"/>'
path = f'<path d="M 0 1080 Q 380 960 700 960 L 960 940 L 1220 960 Q 1540 960 1920 1080 Z" fill="{DIRT}"/>'
plaza = f'''
  <ellipse cx="960" cy="1000" rx="560" ry="120" fill="#C7B48F"/>
  <ellipse cx="960" cy="1000" rx="560" ry="120" fill="none" stroke="{STONEW_D}" stroke-width="6"/>'''
stones = ""
for _ in range(70):
    sx = random.randint(440, 1480); sy = random.randint(905, 1095)
    if ((sx-960)/560)**2 + ((sy-1000)/120)**2 < 0.95:
        stones += f'<ellipse cx="{sx}" cy="{sy}" rx="{random.randint(14,26)}" ry="{random.randint(6,10)}" fill="none" stroke="{STONEW_D}" stroke-width="2" opacity="0.5"/>'
fountain = f'''
  <ellipse cx="960" cy="985" rx="210" ry="52" fill="#9A866A"/>
  <ellipse cx="960" cy="975" rx="190" ry="44" fill="#C7B48F"/>
  <ellipse cx="960" cy="975" rx="160" ry="34" fill="#5FB0D8"/>
  <ellipse cx="930" cy="968" rx="60" ry="9" fill="#BFE6F5" opacity="0.7"/>
  <rect x="946" y="880" width="28" height="96" rx="6" fill="#B5A07C"/>
  <ellipse cx="960" cy="884" rx="64" ry="16" fill="#C7B48F"/>
  <ellipse cx="960" cy="882" rx="54" ry="11" fill="#5FB0D8"/>
  <path d="M 960 870 Q 930 820 900 880 M 960 870 Q 990 820 1020 880 M 960 870 L 960 830"
        fill="none" stroke="#CDEEFA" stroke-width="6" stroke-linecap="round" opacity="0.85"/>'''

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
  <defs>
    <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#4F9FD6"/><stop offset="45%" stop-color="{SKY_T}"/>
      <stop offset="78%" stop-color="{SKY_M}"/><stop offset="100%" stop-color="{SKY_B}"/>
    </linearGradient>
    <radialGradient id="sunhalo" cx="50%" cy="50%" r="50%">
      <stop offset="0%" stop-color="#FFF1BE" stop-opacity="0.9"/>
      <stop offset="45%" stop-color="#FFE29A" stop-opacity="0.35"/>
      <stop offset="100%" stop-color="#FFE29A" stop-opacity="0"/>
    </radialGradient>
    <radialGradient id="vig" cx="50%" cy="45%" r="78%">
      <stop offset="60%" stop-color="#3A2108" stop-opacity="0"/>
      <stop offset="100%" stop-color="#3A2108" stop-opacity="0.45"/>
    </radialGradient>
    <linearGradient id="warm" x1="1" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#FFD88A" stop-opacity="0.22"/>
      <stop offset="100%" stop-color="#FFD88A" stop-opacity="0"/>
    </linearGradient>
  </defs>
  {sky}{sun}{clouds}{mountains}{hills}{trees}{back}{tower}{bunting}{front}
  {grass}{path}{plaza}{stones}{fountain}
  <rect width="{W}" height="{H}" fill="url(#warm)"/>
  <rect width="{W}" height="{H}" fill="url(#vig)"/>
</svg>'''
render(svg, os.path.join(MENU, "fondo_pueblo.png"), W, H)
print("fondo_pueblo.png (pueblo de día, para cargas o pantallas de fin)")
