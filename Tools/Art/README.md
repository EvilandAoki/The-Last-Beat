# Generadores de arte

Producen el pack de arte cálido (menú, íconos, texturas del pueblo y mapa del nivel 1) desde código: SVG convertido a
PNG para lo vectorial y numpy para las texturas que se repiten. La guía de uso en Unity está en
[`docs/ARTE_PACK.md`](../../docs/ARTE_PACK.md).

## Requisitos

- Python 3.10 o superior, con `pip install pillow numpy scipy`
- El concept art descargado de Git LFS (`git lfs pull`)
- `rsvg-convert` (librsvg). En Windows: MSYS2 (`pacman -S mingw-w64-x86_64-librsvg`) o WSL. En macOS: `brew install librsvg`.
- Las fuentes **Anton** y **Montserrat** instaladas en el sistema (Google Fonts, OFL). Solo se usan para el logo y el mapa,
  que salen ya rasterizados.

## Uso

Desde la raíz del repo:

```
python Tools/Art/build_all.py
```

Para escribir en otra carpeta: `TLB_REPO=/ruta/a/otra/copia python Tools/Art/build_all.py`.

| Script | Escribe |
|---|---|
| `cutout.py` | `Art/UI/Personajes/*.png`: el concept art de `Art/ConceptArt` con fondo transparente |
| `icons.py` | `Art/UI/Icons/*.png` y `Art/UI/Icons/SinMarco/*.png`, usando el espadón y el laúd recortados |
| `ui.py` | Botones, panel, nota y corona en `Art/UI/Menu` |
| `logo.py` | `Art/UI/Menu/logo_titulo.png` |
| `menu_ornaments.py` | `Art/UI/Menu/estrella_menu.png`, `linea_pie.png` y `brillo_boton.png`. Solo necesita Pillow y se ejecuta aparte: `python Tools/Art/menu_ornaments.py` |
| `menu_bg.py` | `Art/UI/Menu/fondo_pueblo.png` (el pueblo de día) |
| `cover.py` | `Art/UI/Menu/fondo_menu.png` (portada JRPG sin logo), `docs/arte/portada_16x9.jpg` y `docs/arte/portada_caja.jpg` |
| `textures.py` | `Art/Environment/Pueblo/Textures/*.png` (con `_normal`): pasto, tierra, empedrado, tablones, muro, tejas y la veta de madera del kit, a 1024 × 1024 |
| `tex_yeso.py` | `yeso_pared` y `agua_rio` (con `_normal`) en la misma carpeta |
| `map.py` | `docs/arte/mapa_nivel1_anotado.png` y `Art/UI/Mapa/mapa_nivel1_minimapa.png` |
| `preview.py` | Vistas previas en `docs/arte` |
| `parse_scene.py` | Solo lee: lista objetos, posiciones y escalas de una escena (`python Tools/Art/parse_scene.py Assets/_Project/Scenes/Pueblo.unity`) |

`fx.py` tiene los efectos que comparten íconos y portada: halos, cortes en arco, estallidos, estelas, siluetas y
cabezas de demonio. `cover.py` define las dos composiciones (`MENU` y `CAJA`) como diccionarios: para mover un
personaje, cambia sus pies y su altura ahí.

`common.py` tiene la paleta (`SKY_T`, `GRASS`, `ROOF`, `BRONZE`, `GOLD`…) y las rutas. Para cambiar un color en todo el
pack, cámbialo ahí y vuelve a correr `build_all.py`.

## Si cambia el blockout

`map.py` lleva las medidas del blockout copiadas de `Pueblo.unity`: suelos, muros, casas, tarima, escombros, spawns,
trigger, puntos de inicio y cámara. Si mueven algo en la escena, corran `parse_scene.py`, actualicen las constantes del
principio de `map.py` y regeneren. Los quads de calle y plaza que crea `ArtPackSetup.DressPueblo` usan las mismas
medidas.
