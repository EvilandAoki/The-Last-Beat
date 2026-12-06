"""Hojas de vista previa en docs/arte: menú armado, íconos, texturas en mosaico 2x2."""
import os, sys, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import UI_MENU, UI_ICONS, ENV_TEX, DOCS_ART
from PIL import Image, ImageDraw, ImageFont

def font(size):
    for f in ("/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf", "Anton-Regular.ttf"):
        try: return ImageFont.truetype(f, size)
        except OSError: pass
    return ImageFont.load_default()

def nine(src, w, h, b):
    """Escala un sprite 9-slice como lo haría Image.Type.Sliced en Unity."""
    s = src.width; out = Image.new("RGBA", (w, h))
    for sx, sy, dx, dy in [(0, 0, 0, 0), (s-b, 0, w-b, 0), (0, s-b, 0, h-b), (s-b, s-b, w-b, h-b)]:
        out.alpha_composite(src.crop((sx, sy, sx+b, sy+b)), (dx, dy))
    out.alpha_composite(src.crop((b, 0, s-b, b)).resize((w-2*b, b)), (b, 0))
    out.alpha_composite(src.crop((b, s-b, s-b, s)).resize((w-2*b, b)), (b, h-b))
    out.alpha_composite(src.crop((0, b, b, s-b)).resize((b, h-2*b)), (0, b))
    out.alpha_composite(src.crop((s-b, b, s, s-b)).resize((b, h-2*b)), (w-b, b))
    out.alpha_composite(src.crop((b, b, s-b, s-b)).resize((w-2*b, h-2*b)), (b, b))
    return out

# 1) Menú armado con las mismas posiciones que MainMenuUI con logoOnLeft (referencia 1920x1080)
bg = Image.open(UI_MENU / "fondo_menu.png").convert("RGBA")
logo = Image.open(UI_MENU / "logo_titulo.png").convert("RGBA")
m = bg.copy()
COL = 960 - 480
lg = logo.resize((880, int(880 * logo.height / logo.width)), Image.LANCZOS)
m.alpha_composite(lg, (COL - lg.width // 2, 540 - 290 - lg.height // 2))
band = Image.new("RGBA", (1920, 170), (31, 18, 8, 153)); m.alpha_composite(band, (0, 910))
d = ImageDraw.Draw(m); f = font(44)
btn = Image.open(UI_MENU / "boton_normal.png").convert("RGBA")
hov = Image.open(UI_MENU / "boton_hover.png").convert("RGBA")
for i, (src, label) in enumerate([(hov, "JUGAR"), (btn, "SALIR")]):
    cy = 540 + 20 + i * 115
    b = nine(src, 420, 90, 32); x = COL - 210; y = cy - 45
    m.alpha_composite(b, (x, y))
    tw = d.textlength(label, font=f)
    d.text((COL - tw / 2, y + 14), label, font=f, fill=(255, 250, 235), stroke_width=3, stroke_fill=(40, 24, 10))
small = ImageFont.load_default()
m.convert("RGB").save(DOCS_ART / "menu_mockup.jpg", quality=92)

# 2) Íconos
files = sorted(glob.glob(str(UI_ICONS / "*.png")))
cols, cell, pad = 4, 170, 20
rows = (len(files) + cols - 1) // cols
sheet = Image.new("RGBA", (cols*cell + pad, rows*(cell+24) + pad), (58, 40, 24, 255))
d = ImageDraw.Draw(sheet)
for i, fp in enumerate(files):
    im = Image.open(fp).convert("RGBA").resize((cell - pad, cell - pad))
    x = (i % cols) * cell + pad; y = (i // cols) * (cell + 24) + pad
    sheet.alpha_composite(im, (x, y)); d.text((x, y + cell - pad + 4), os.path.basename(fp), fill=(240, 225, 200))
sheet.convert("RGB").save(DOCS_ART / "iconos_preview.jpg", quality=92)

# 3) Texturas en mosaico 2x2 (demuestra que no tienen costuras)
names = ["pasto", "tierra_camino", "plaza_empedrado", "madera_tablones", "muro_piedra", "techo_tejas",
         "yeso_pared", "agua_rio", "madera_vetas"]
cell = 300
sheet = Image.new("RGB", (3*cell + 40, 3*(cell + 30) + 20), (58, 40, 24))
d = ImageDraw.Draw(sheet)
for i, n in enumerate(names):
    im = Image.open(ENV_TEX / f"{n}.png").convert("RGB"); s = im.width
    t = Image.new("RGB", (2 * s, 2 * s))
    for a in (0, s):
        for b in (0, s): t.paste(im, (a, b))
    x = 10 + (i % 3) * (cell + 10); y = 10 + (i // 3) * (cell + 30)
    sheet.paste(t.resize((cell, cell), Image.LANCZOS), (x, y)); d.text((x, y + cell + 6), f"{n}.png  (mosaico 2x2)", fill=(240, 225, 200))
sheet.save(DOCS_ART / "texturas_preview.jpg", quality=92)
print("previews ->", DOCS_ART)
