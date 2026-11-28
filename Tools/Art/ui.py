import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import os
MENU = str(UI_MENU)

# ---- Button 9-slice (normal + hover). 128x128, r=24, 9-slice border ~32 ----
def button(top, bot, border, bevel, glow, out):
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
    <defs>
      <linearGradient id="g" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="{top}"/><stop offset="100%" stop-color="{bot}"/>
      </linearGradient>
      <linearGradient id="bd" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="{BRONZE_L}"/><stop offset="100%" stop-color="#3A2510"/>
      </linearGradient>
      <filter id="s" x="-30%" y="-30%" width="160%" height="160%">
        <feDropShadow dx="0" dy="3" stdDeviation="4" flood-color="#2A1606" flood-opacity="0.55"/>
      </filter>
    </defs>
    <rect x="7" y="7" width="114" height="114" rx="24" fill="url(#g)" stroke="url(#bd)" stroke-width="7" filter="url(#s)"/>
    <rect x="13" y="12" width="102" height="36" rx="16" fill="{bevel}" opacity="0.30"/>
    <rect x="12" y="12" width="104" height="104" rx="19" fill="none" stroke="{glow}" stroke-width="2" stroke-opacity="0.55"/>
    </svg>'''
    render(svg, os.path.join(MENU, out), 128, 128)

button("#7C5E34", "#4C3A1E", BRONZE, "#F3DCA0", GOLD, "boton_normal.png")
button("#E6B24E", "#B47E2E", GOLD, "#FFF2C8", "#FFE9A8", "boton_hover.png")
print("buttons (warm)")

# ---- Panel 9-slice. 160x160, r=28, border ~40. Dark wood + gold so white text reads ----
panel = f'''<svg xmlns="http://www.w3.org/2000/svg" width="160" height="160" viewBox="0 0 160 160">
  <defs>
    <linearGradient id="p" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#3A2614" stop-opacity="0.97"/>
      <stop offset="100%" stop-color="#20140A" stop-opacity="0.97"/>
    </linearGradient>
    <linearGradient id="pb" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="{BRONZE_L}"/><stop offset="100%" stop-color="#3A2510"/>
    </linearGradient>
  </defs>
  <rect x="7" y="7" width="146" height="146" rx="28" fill="url(#p)" stroke="url(#pb)" stroke-width="6"/>
  <rect x="14" y="14" width="132" height="132" rx="22" fill="none" stroke="{GOLD}" stroke-width="2" stroke-opacity="0.5"/>
  <g fill="{GOLD}" opacity="0.9">
    <circle cx="30" cy="30" r="5"/><circle cx="130" cy="30" r="5"/>
    <circle cx="30" cy="130" r="5"/><circle cx="130" cy="130" r="5"/>
  </g>
</svg>'''
render(panel, os.path.join(MENU, "panel.png"), 160, 160)
print("panel (warm)")

# ---- Music note motif (transparent): gold->purple (music = magic) ----
nota = f'''<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
  <defs>
    <linearGradient id="n" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%" stop-color="{SUNGOLD}"/><stop offset="100%" stop-color="{BARD}"/>
    </linearGradient>
    <filter id="ng" x="-40%" y="-40%" width="180%" height="180%">
      <feGaussianBlur stdDeviation="6" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge>
    </filter>
  </defs>
  <g fill="url(#n)" filter="url(#ng)">
    <ellipse cx="88" cy="186" rx="34" ry="25" transform="rotate(-18 88 186)"/>
    <ellipse cx="176" cy="166" rx="30" ry="22" transform="rotate(-18 176 166)"/>
    <rect x="110" y="56" width="16" height="138" rx="8"/>
    <rect x="186" y="42" width="16" height="130" rx="8"/>
    <path d="M 110 56 L 202 40 L 202 84 L 110 100 Z"/>
  </g>
</svg>'''
render(nota, os.path.join(MENU, "nota_beat.png"), 256, 256)
print("nota (warm)")

# ---- King crown emblem (gold) ----
corona = f'''<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
  <defs>
    <linearGradient id="c" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#F5DE8C"/><stop offset="55%" stop-color="{GOLD}"/><stop offset="100%" stop-color="{GOLD_D}"/>
    </linearGradient>
  </defs>
  <g stroke="#6B4F15" stroke-width="5" stroke-linejoin="round">
    <path d="M 48 180 L 40 86 L 86 126 L 128 60 L 170 126 L 216 86 L 208 180 Z" fill="url(#c)"/>
    <rect x="48" y="180" width="160" height="26" rx="8" fill="url(#c)"/>
  </g>
  <g fill="#C0392B" stroke="#6B4F15" stroke-width="3">
    <circle cx="128" cy="150" r="11"/><circle cx="78" cy="160" r="8"/><circle cx="178" cy="160" r="8"/>
  </g>
  <g fill="#FFF7DD"><circle cx="40" cy="86" r="9"/><circle cx="128" cy="56" r="9"/><circle cx="216" cy="86" r="9"/></g>
</svg>'''
render(corona, os.path.join(MENU, "corona_rey.png"), 256, 256)
print("corona")
print("DONE ui pieces (warm)")
