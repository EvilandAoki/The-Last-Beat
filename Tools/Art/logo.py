import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import os
MENU = str(UI_MENU)
W, H = 1600, 660

heights = [60, 110, 150, 90, 170, 0, 170, 120, 190, 100, 150, 70]  # index 5 = silenced
bw, gap = 46, 28
total = len(heights)*bw + (len(heights)-1)*gap
x0 = (W-total)/2; baseY = 585
bars = ""
for i, h in enumerate(heights):
    x = x0 + i*(bw+gap)
    if h == 0:
        bars += f'<rect x="{x:.0f}" y="{baseY-8}" width="{bw}" height="8" rx="4" fill="#8E7B59" opacity="0.9"/>'
        bars += f'<line x1="{x:.0f}" y1="{baseY-70}" x2="{x+bw:.0f}" y2="{baseY-70}" stroke="#8E7B59" stroke-width="4" stroke-dasharray="6 7" opacity="0.8"/>'
    else:
        bars += f'<rect x="{x:.0f}" y="{baseY-h}" width="{bw}" height="{h}" rx="{bw/2:.0f}" fill="url(#eq)" opacity="0.95"/>'

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
  <defs>
    <linearGradient id="tg" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#FCEBB4"/><stop offset="46%" stop-color="#F1B64A"/>
      <stop offset="100%" stop-color="#9A5F22"/>
    </linearGradient>
    <linearGradient id="eq" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#F6C64F"/><stop offset="100%" stop-color="#8A5A2B"/>
    </linearGradient>
    <filter id="glow" x="-20%" y="-30%" width="140%" height="160%">
      <feGaussianBlur stdDeviation="9" result="b"/>
      <feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge>
    </filter>
  </defs>
  <line x1="120" y1="300" x2="1480" y2="300" stroke="#C9A96E" stroke-width="3" stroke-opacity="0.3"/>
  <g filter="url(#glow)">
    <text x="{W/2}" y="300" text-anchor="middle" font-family="Anton" font-size="248"
          letter-spacing="6" fill="url(#tg)" stroke="#3A2510" stroke-width="13" paint-order="stroke"
          style="dominant-baseline:middle">THE LAST BEAT</text>
  </g>
  <text x="{W/2}" y="430" text-anchor="middle" font-family="Montserrat" font-weight="700"
        font-size="66" letter-spacing="26" fill="#FFE7A6" stroke="#3A2510" stroke-width="11"
        paint-order="stroke">EL ÚLTIMO COMPÁS</text>
  {bars}
</svg>'''
render(svg, os.path.join(MENU, "logo_titulo.png"), W, H)
print("DONE logo (warm)")
