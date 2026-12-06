# Pack de arte cálido: menú, habilidades y nivel 1 (v2)

Arte medieval en tonos cálidos: atardecer dorado, madera, piedra, terracota y bronce. Los héroes conservan sus colores
de identidad (azul para el caballero, morado para la bardo). Todo sale de código en `Tools/Art/` a partir del concept
art del equipo, sin imágenes de terceros.

![Menú principal con el pack](arte/menu_mockup.jpg)

## Novedades de la v2

- **Portada estilo JRPG** (referencias: Golden Sun, Final Fantasy, Trails of Cold Steel). Los cuatro héroes con sus
  diseños reales, la horda de soldados demonio subiendo la colina y la silueta del Rey Demonio en el cielo: solo
  cuernos, corona, ojos y la batuta del «Compás Único». Es el nuevo `fondo_menu.png` y hay dos portadas con logo en
  `docs/arte`: una 16:9 y otra vertical tipo caja de juego.
- **Íconos rediseñados**: cada uno es una mini-ilustración con el espadón y el laúd reales y muestra qué hace la
  habilidad. Se leen a 130 px (la ranura del HUD) y a 64 px.
- **Recortes de los personajes** con fondo transparente en `Art/UI/Personajes`, listos para retratos y diálogos.
- **Menú con logo y botones a la izquierda** (`MainMenuUI.logoOnLeft`), para no tapar a los personajes.
- El pueblo de día de la v1 se conserva como `fondo_pueblo.png`.

## Instalación (5 minutos)

1. Descomprime el zip **en la raíz del repo**. Cada archivo cae en su carpeta.
2. Abre Unity y espera a que importe. `ArtPackSetup.cs` configura solo los PNG nuevos:
   - los de UI quedan como Sprite (2D y UI), con bordes 9-slice en botones y panel;
   - las texturas quedan con Repeat y mipmaps, y las `_normal` como Normal Map.
3. Menú **The Last Beat > Arte > Todo (íconos, materiales, pueblo y menú)**.
4. Dale Play desde `MainMenu`.

Si algún PNG se importó antes que el script y quedó como Default, usa **Arte > 0. Reaplicar importación del pack de arte**.

> **Ojo:** el zip trae una versión nueva de `Assets/_Project/Scripts/UI/MainMenuUI.cs`. Es compatible hacia atrás:
> con los campos de arte vacíos y `logoOnLeft` apagado, el menú se ve igual que antes. Revisa el cambio con `git diff`.
> Si ya instalaste la v1, descomprime encima y vuelve a correr **Arte > Todo**.

## Qué hace cada paso del menú Arte

| Paso | Qué cambia |
|---|---|
| 1. Asignar íconos de habilidades | Pone el `icon` de `Embestida`, `GiroConExplosion`, `GolpeDeSuelo` y `OndaGiratoria`. El HUD los muestra solo, sin tocar código. |
| 2. Crear materiales URP del pueblo | Crea 8 materiales URP Lit en `Art/Environment/Pueblo/Materials` con su normal map y el tiling en metros. |
| 3. Vestir el blockout del Pueblo | Pone materiales en suelos, muros, casas, tarima y escombros. Agrega `Blockout/Suelos_Vestidos` con dos quads sin collider: la calle de tierra (y = 0.01) y la plaza empedrada (y = 0.02). |
| 4. Aplicar arte al menú principal | Asigna fondo, logo, botones y fuentes al `MainMenuUI` de `MainMenu.unity` y enciende `logoOnLeft`. Si están `logo_menu.png`, `marco_boton.png`, sus adornos y la fuente Gupter, también los asigna y el menú pasa al estilo ornamentado. |

Todos los pasos se pueden repetir y deshacer con Ctrl+Z o con git.

## Contenido

### Menú (`Assets/_Project/Art/UI/Menu`)

| Archivo | Tamaño | Uso |
|---|---|---|
| `fondo_menu.png` | 1920 × 1080 | Portada JRPG sin logo. El tercio izquierdo queda más oscuro para el logo y los botones. |
| `fondo_pueblo.png` | 1920 × 1080 | El pueblo de día de la v1, para pantallas de carga o de fin. |
| `logo_titulo.png` | 1600 × 660, transparente | «THE LAST BEAT / EL ÚLTIMO COMPÁS» en oro y bronce. Una barra del ecualizador está apagada: es el Gran Silencio. |
| `boton_normal.png` / `boton_hover.png` | 128 × 128, 9-slice de 32 px | Botón de madera con borde de bronce, y su versión dorada para resaltado y selección. |
| `panel.png` | 160 × 160, 9-slice de 40 px | Panel de madera oscura con filete dorado, para pausa, diálogos o pantallas de fin. |
| `nota_beat.png` | 256 × 256, transparente | Corchea de oro a morado, para adornos o el ícono de la canción. |
| `corona_rey.png` | 256 × 256, transparente | El emblema del rey que llevan las tropas. |
| `logo_menu.png` | 2688 × 1152, transparente | Logo ornamentado «THE LAST BEAT / EL ÚLTIMO COMPÁS» con alas, clave de sol y pentagramas. Si está, el paso 4 lo usa en lugar de `logo_titulo.png`. |
| `marco_boton.png` | 2688 × 1152, transparente | Marco dorado de los botones del menú. El dibujo ocupa la franja central (380 px de alto). `MainMenuUI` lo recorta y solo estira el tramo central, así las puntas y sus estrellas no se deforman. |
| `brillo_boton.png` | 640 × 200, transparente | Resplandor que aparece detrás del botón resaltado o seleccionado. |
| `estrella_menu.png` | 96 × 96, transparente | Estrella de cuatro puntas que separa los controles. |
| `linea_pie.png` | 360 × 28, transparente | Línea dorada a cada lado del pie, con el rombo a la derecha (la del otro lado se voltea por código). |

### Portadas (`docs/arte`)

| Archivo | Tamaño | Uso |
|---|---|---|
| `portada_16x9.jpg` | 1920 × 1080 | Portada con logo: README, presentación de la sustentación, miniatura del video de la demo. |
| `portada_caja.jpg` | 1200 × 1800 | Portada vertical tipo caja de juego: póster, página de itch.io, carátula de la entrega. |

![Portada 16:9](arte/portada_16x9.jpg)

<img src="arte/portada_caja.jpg" width="360" alt="Portada vertical">

### Personajes (`Assets/_Project/Art/UI/Personajes`)

Son los recortes del concept art de `Art/ConceptArt` con fondo transparente, borde suave y sin halo blanco: los cuatro
héroes, el soldado y sus armas por separado. Se importan como Sprite y sirven para retratos en el HUD, diálogos y
pantallas de selección.

### Habilidades (`Assets/_Project/Art/UI/Icons`)

Son íconos de 256 × 256 con marco de bronce. Cada uno es una escena pequeña que muestra qué hace la habilidad, con las
armas reales del concept art. El color de fondo indica el tipo: azul para los ataques del caballero, naranja para el
golpe pesado, tierra para el empuje, turquesa para el área y morado para la bardo. En `Icons/SinMarco/` están las
mismas escenas sin el marco, por si prefieres que el borde de estado del HUD (verde o gris) sea el único marco.

| Archivo | Habilidad o acción | Qué muestra |
|---|---|---|
| `atk_debil.png` | Combo débil (J) | El espadón y 3 cortes en arco, más 3 rombos: es un combo de tres golpes. |
| `atk_fuerte.png` | Golpe fuerte (K) | El espadón cayendo con estelas, estallido y grietas en el suelo: un golpe lento y pesado. |
| `hab_embestida.png` | Embestida (Q) | El espadón cargando hacia delante con estela y polvo, y dos demonios golpeados en la línea. |
| `hab_giro.png` | Giro con explosión (E) | Vista desde arriba: el espadón girando con una flecha de giro y la explosión del final. |
| `hab_golpe_suelo.png` | Golpe de suelo | El espadón clavado, una onda en cono hacia delante y dos demonios empujados. |
| `hab_onda_giratoria.png` | Onda giratoria | Vista desde arriba: el héroe al centro y la onda alcanzando a los seis enemigos que lo rodean. |
| `cancion_bardo.png` | Canción de la bardo | El laúd con notas y flechas doradas: potencia al grupo. |

![Íconos](arte/iconos_preview.jpg)

### Nivel 1 (`Assets/_Project/Art/Environment/Pueblo/Textures`)

Son nueve texturas de 1024 × 1024 que se repiten sin costuras, con filtro trilineal y anisotropía 8. Todas traen
normal map menos el pasto (los suelos del nivel son cajas sin tangentes: el relieve va pintado) y la veta de madera.

| Textura | Una repetición cubre | Va en |
|---|---|---|
| `pasto` | 6 m | `Suelo_Pueblo` (patios y bordes) |
| `tierra_camino` | 5 m | `Suelo_Entrada` y el quad de la calle |
| `plaza_empedrado` | 4 m | Quad de la plaza |
| `muro_piedra` | 2 m | `Muro_*` |
| `techo_tejas` | 2.5 m | `Casa_*` (vistas desde la cámara cenital) |
| `madera_tablones` | 3 m | `Tarima` y `Escombro_*` |
| `yeso_pared` | 3 m | Paredes de las casas del Nivel 1 v2 |
| `agua_rio` | 3 m | Río y fuente del Nivel 1 v2 |
| `madera_vetas` | 2 m | Vigas, marcos y puertas del kit (`Mat_Kit_Viga`, `Mat_Kit_Marco`, `Mat_Kit_Puerta`): casi blanca, el color lo pone el material |

![Texturas en mosaico 2x2](arte/texturas_preview.jpg)

Si alguna se ve muy grande o muy pequeña, cambia el **Tiling** del material: los UV de ProBuilder usan 1 unidad = 1 m.

### Camino, bordes de pasto y parpadeos (Nivel 1 v2)

*The Last Beat > Nivel v2 > Arreglos del mapa: parpadeos, camino y bordes (sin regenerar)* aplica a la escena lo que
no cabe en una textura (código en `Assets/_Project/Scripts/Editor/Nivel1V2Mapa.cs`). Es repetible y no toca colliders
ni el NavMesh:

- **Camino de entrada continuo** (`Ambiente/Camino_y_Bordes/Camino_Cinta`): una sola cinta con las curvas redondeadas,
  en vez de tramos rectos montados uno sobre otro (parpadeaban). Los tramos viejos se quedan sin renderer, solo como
  suelo de gameplay.
- **Bordes de pasto** (`Bordes_Pasto`): una franja irregular de pasto, 6 mm sobre la orilla de caminos, calles y
  plazas, para que no terminen en una línea recta. Usa `Mat_Pasto` con las mismas UV del terreno.
- **Sin parpadeos**: los postes de los puestos van 12 mm dentro del mostrador, las murallas laterales 4 mm más altas
  y una casa en ruinas 1 cm corrida (eran caras de dos piezas en el mismo plano).
- **Antialiasing SMAA** en la cámara de la escena y **veta de madera** en vigas, marcos y puertas del kit.

Las dos mallas se guardan en `Assets/_Project/Art/Environment/Pueblo/Meshes/Mapa`. *Nivel v2 > 1. Construir escena* y
*Ambiente: luz, cielo y detalles* también lo aplican, y *3. Validar nivel* comprueba que esté.

### Mapa del nivel

- `docs/arte/mapa_nivel1_anotado.png` es el plano de diseño a escala real (19 px = 1 m), sacado de `Pueblo.unity`.
  Trae la grilla en coordenadas de Unity cada 5 m, las zonas con su textura, los spawns, el trigger, los puntos de
  inicio y la cámara, las propuestas de ambientación (P1 a P5) y lo que falta para la entrega final.
- `Assets/_Project/Art/UI/Mapa/mapa_nivel1_minimapa.png` es la misma vista sin textos (16 px = 1 m), lista para un
  minimapa en el HUD. Cubre x de −14 a 14 y z de −46 a 31.5.

![Mapa del nivel 1](arte/mapa_nivel1_anotado.png)

## Fuentes (`Assets/_Project/Art/Fonts`)

Todas tienen licencia **SIL Open Font License 1.1**, así que se pueden usar y redistribuir en el repo público. La
licencia va al lado de cada fuente.

| Fuente | Para qué |
|---|---|
| `Anton-Regular.ttf` | Títulos, botones, banners de horda («PRIMERA HORDA»), victoria y derrota |
| `FiraSans-SemiBold.ttf` | HUD, controles, diálogos |
| `FiraSans-Bold.ttf` | Números de daño y contadores |
| `Gupter-Bold.ttf` | Botones, controles y pie del menú principal ornamentado |

`UiKit` usa `UI.Text` (legacy), que acepta los TTF tal cual. Si después pasan a TextMeshPro, creen el Font Asset en
**Window > TextMeshPro > Font Asset Creator** desde estos mismos TTF. Para un toque de 8 bits en los números de daño,
*Press Start 2P* o *Silkscreen* (Google Fonts, también OFL) combinan con la canción.

## Paleta cálida

| Cielo | Sol | Pasto | Tierra | Piedra | Madera | Teja | Oro |
|---|---|---|---|---|---|---|---|
| `#6FB6E0` | `#F6C64F` | `#74A33C` | `#9C7345` | `#C7B48F` | `#8C5A32` | `#B4532E` | `#E7C14B` |

Para la luz del nivel conviene una Directional Light cálida (cerca de `#FFE9C4`, intensidad de 1.1 a 1.3) y un
ambiente de cielo azul claro. Para que el pueblo «empiece apagado», un Volume de URP con Color Adjustments
(Saturation −60) que suba a 0 cuando la música vuelva da el efecto sin tocar las texturas.

## Regenerar el arte

```
git lfs pull
pip install pillow numpy scipy
python Tools/Art/build_all.py
```

Necesita `rsvg-convert` (librsvg) y las fuentes Anton y Montserrat instaladas. El concept art está en Git LFS: sin
`git lfs pull`, el recorte se detiene con un aviso. Detalles en [`Tools/Art/README.md`](../Tools/Art/README.md).

## Para CREDITS.md

Agregar a la tabla de **Arte**:

```
| `Assets/_Project/Art/UI/**`, `Assets/_Project/Art/Environment/Pueblo/**`, `docs/arte/portada_*` | Pack de arte | Originales del equipo, generados con `Tools/Art/*.py` a partir del concept art del equipo |
| `Assets/_Project/Art/Fonts/Anton-Regular.ttf` | Pack de arte | Anton, The Anton Project Authors · SIL OFL 1.1 |
| `Assets/_Project/Art/Fonts/FiraSans-*.ttf` | Pack de arte | Fira Sans, The Mozilla Foundation y Telefonica S.A. · SIL OFL 1.1 |
```
