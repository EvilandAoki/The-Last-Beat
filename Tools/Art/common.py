"""Paleta, rutas y render SVG->PNG compartidos por los generadores de arte de The Last Beat.

Las rutas salen de la raíz del repo (dos carpetas arriba de este archivo) o de la variable TLB_REPO.
Requisitos: Python 3.10+, Pillow, numpy, rsvg-convert (librsvg) y las fuentes Anton y Montserrat instaladas.
"""
import subprocess, os, tempfile
from pathlib import Path

REPO = Path(os.environ.get("TLB_REPO", Path(__file__).resolve().parents[2]))
UI_MENU = REPO / "Assets/_Project/Art/UI/Menu"
UI_ICONS = REPO / "Assets/_Project/Art/UI/Icons"
UI_ICONS_BARE = UI_ICONS / "SinMarco"
UI_MAP = REPO / "Assets/_Project/Art/UI/Mapa"
CONCEPT = REPO / "Assets/_Project/Art/ConceptArt"
CUTOUTS = REPO / "Assets/_Project/Art/UI/Personajes"
ENV_TEX = REPO / "Assets/_Project/Art/Environment/Pueblo/Textures"
DOCS_ART = REPO / "docs/arte"
SVG = str(Path(tempfile.gettempdir()) / "tlb_svg")
for _d in (UI_MENU, UI_ICONS, UI_ICONS_BARE, UI_MAP, CUTOUTS, ENV_TEX, DOCS_ART, Path(SVG)):
    _d.mkdir(parents=True, exist_ok=True)
OUT = str(REPO)

# Palette (matches UiKit.cs / game art direction)
MENU_BG   = "#120A1F"   # (0.07,0.04,0.12)
PANEL     = "#1A1026"
BTN       = "#291F38"   # (0.16,0.12,0.22)
BTN_HI    = "#8C4DBF"   # (0.55,0.30,0.75)
BTN_PRESS = "#593380"
TITLE     = "#D999FF"   # (0.85,0.6,1.0)

KNIGHT    = "#3B82F6"   # cobalt blue
KNIGHT_D  = "#1E4FB0"
KNIGHT_L  = "#8FC0FF"
SILVER    = "#C9D4E3"
BARD      = "#B266E6"   # purple
BARD_D    = "#6E2EA6"
EARTH     = "#A9814F"   # tank / ground
EARTH_D   = "#6B4F2E"
STONE     = "#8A8077"
TEAL      = "#36C6C0"
GOLD      = "#E7C14B"
GOLD_D    = "#B8902A"
ENEMY_RED = "#D83A3A"
INK       = "#0C0714"
WHITE     = "#FFFFFF"

# --- Warm medieval daytime palette (Warcraft 3 vibe) ---
SKY_T   = "#6FB6E0"; SKY_M = "#A9DBEC"; SKY_B = "#E6EBC9"
SUN     = "#FFE9A8"; SUNGOLD = "#F6C64F"
GRASS   = "#74A33C"; GRASS_D = "#4F7A28"; GRASS_L = "#95BF55"
DIRT    = "#9C7345"; DIRT_D  = "#6E4E2A"; DIRT_L = "#B48E5A"
STONEW  = "#C7B48F"; STONEW_D= "#9A866A"; MORTAR = "#6E5C44"
WOOD    = "#8C5A32"; WOOD_D  = "#5E3B1E"; WOOD_L = "#AC7440"
ROOF    = "#B4532E"; ROOF_D  = "#8A3B1E"; ROOF_L = "#CE6A3C"
PARCH   = "#ECD6A6"; PARCH_D = "#C9A96E"
BRONZE  = "#8A5A2B"; BRONZE_L= "#C98A3E"
WALLSTN = "#BBA783"; WALLSTN_D = "#8E7B59"

def render(svg_str, out_path, w, h):
    svg_path = os.path.join(SVG, os.path.splitext(os.path.basename(out_path))[0] + ".svg")
    with open(svg_path, "w") as f:
        f.write(svg_str)
    subprocess.run(["rsvg-convert", "-w", str(w), "-h", str(h),
                    "-o", out_path, svg_path], check=True)
    return out_path

def frame(size, accent, inner_dark=None, glow=True, radius=46):
    """Warm medieval icon frame: dark-wood plate, bronze/gold border, thin accent ring.
    The glyph keeps its hero accent color (passed via glyph), so the ability bar reads as
    one wood/bronze HUD while each slot still glows its element color."""
    gid = accent.strip("#")
    defs = f'''
    <radialGradient id="bg{gid}" cx="50%" cy="36%" r="78%">
      <stop offset="0%" stop-color="#2A1C10"/>
      <stop offset="100%" stop-color="#140D07"/>
    </radialGradient>
    <linearGradient id="br{gid}" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="{BRONZE_L}"/>
      <stop offset="52%" stop-color="{BRONZE}"/>
      <stop offset="100%" stop-color="#3A2510"/>
    </linearGradient>
    <filter id="gl{gid}" x="-40%" y="-40%" width="180%" height="180%">
      <feGaussianBlur stdDeviation="7" result="b"/>
      <feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge>
    </filter>'''
    m = 8
    body = f'''
    <rect x="{m}" y="{m}" width="{size-2*m}" height="{size-2*m}" rx="{radius}"
          fill="url(#bg{gid})" stroke="url(#br{gid})" stroke-width="7"/>
    <rect x="{m+6}" y="{m+6}" width="{size-2*m-12}" height="{size-2*m-12}" rx="{radius-6}"
          fill="none" stroke="{GOLD}" stroke-opacity="0.35" stroke-width="2"/>
    <rect x="{m+10}" y="{m+10}" width="{size-2*m-20}" height="{size-2*m-20}" rx="{radius-10}"
          fill="none" stroke="{accent}" stroke-opacity="0.30" stroke-width="2"/>'''
    return defs, body, (f"gl{gid}" if glow else None)

def icon_svg(size, accent, glyph, inner="#140C20"):
    defs, body, glowid = frame(size, accent, inner)
    g = f'<g filter="url(#{glowid})">{glyph}</g>' if glowid else glyph
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">
    <defs>{defs}</defs>{body}{g}</svg>'''
