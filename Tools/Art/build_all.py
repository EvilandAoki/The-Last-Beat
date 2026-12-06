"""Regenera todo el pack de arte en orden. Uso, desde la raíz del repo:  python Tools/Art/build_all.py"""
import os, subprocess, sys
here = os.path.dirname(os.path.abspath(__file__))
for step in ["cutout.py", "icons.py", "ui.py", "logo.py", "menu_bg.py", "cover.py", "textures.py", "tex_yeso.py", "map.py", "preview.py"]:
    print(f"== {step}")
    subprocess.run([sys.executable, os.path.join(here, step)], check=True)
print("Listo. En Unity: The Last Beat > Arte > Todo.")
