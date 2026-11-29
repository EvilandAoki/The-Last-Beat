"""Exporta las medidas de los kits de casas y props a JSON, para que Claude Code genere los prefabs en Unity.
Los valores salen de los mismos parámetros que usan house_kit.py y props_kit.py (las hojas dibujadas).
Uso: python kit_specs.py <carpeta_salida>"""
import json, os, sys

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)

CONV = {
    "unidades": "metros",
    "pivote": "centro de la planta, a ras de suelo (y = 0)",
    "ejes": "x = ancho (W), z = fondo (D), y = alto. La fachada principal (puerta) mira a +Z local.",
    "fachada_frontal": "pared en z = +D/2. Cada item lleva 'u' = distancia desde la esquina x = -W/2 (x_local = -W/2 + u) y 'v' = altura del borde inferior.",
    "lateral": "pared con gablete en x = +W/2. 'u' se mide desde la esquina z = +D/2 hacia -Z (z_local = D/2 - u). La pared x = -W/2 es igual pero sin items.",
    "tejado": "a dos aguas, cumbrera paralela a X a la altura muro + alto_tejado, alero 'alero' m hacia fuera en los 4 lados. Gabletes en x = ±W/2.",
    "uvs": "en metros de mundo (proyección por cara). Los materiales del pack ya tienen tiling = 1 / tile_m.",
    "texturas": "Assets/_Project/Art/Environment/Pueblo/Textures/<nombre>.png (+ _normal.png si existe)",
}

MATERIALES = {
    "yeso_pared": {"textura": "yeso_pared", "tile_m": 3.0, "material": "Mat_Yeso (nuevo)"},
    "muro_piedra": {"textura": "muro_piedra", "tile_m": 2.0, "material": "Mat_MuroPiedra"},
    "madera_tablones": {"textura": "madera_tablones", "tile_m": 3.0, "material": "Mat_Madera"},
    "techo_tejas": {"textura": "techo_tejas", "tile_m": 2.5, "material": "Mat_Tejas"},
    "techo_tejas_madera": {"textura": "techo_tejas", "tile_m": 2.5, "tinte": "#7A5230", "material": "Mat_Tejas_Madera (nuevo, tinte 35 %)"},
    "plaza_empedrado": {"textura": "plaza_empedrado", "tile_m": 4.0, "material": "Mat_Empedrado"},
    "agua_rio": {"textura": "agua_rio", "tile_m": 3.0, "material": "Mat_Agua (nuevo, smoothness 0.85)"},
    "viga": {"color": "#5A3818", "material": "Mat_Kit_Viga (color)"},
    "marco": {"color": "#3A2410", "material": "Mat_Kit_Marco (color)"},
    "puerta": {"color": "#6E4524", "material": "Mat_Kit_Puerta (color)"},
    "vidrio": {"color": "#9FC8DA", "smoothness": 0.8, "material": "Mat_Kit_Vidrio (color)"},
    "hueco": {"color": "#1E140E", "material": "Mat_Kit_Hueco (color, sin brillo)"},
    "rojo_rey": {"color": "#A81E22", "material": "Mat_Kit_RojoRey"},
    "negro_rey": {"color": "#181010", "material": "Mat_Kit_NegroRey"},
    "oro": {"color": "#E7C14B", "metallic": 0.6, "material": "Mat_Kit_Oro"},
    "tela_crema": {"color": "#ECD6A6", "material": "Mat_Kit_TelaCrema"},
    "follaje": {"color": "#5C8C30", "material": "Mat_Kit_Follaje"},
    "tronco": {"color": "#6B4A2A", "material": "Mat_Kit_Tronco"},
    "llama": {"color": "#FFC450", "emision": "#FF9A3C", "material": "Mat_Kit_Llama (emisivo)"},
    "heroe_azul": {"color": "#3B82F6"}, "heroe_morado": {"color": "#B266E6"},
    "heroe_rojo": {"color": "#C0392B"}, "heroe_oro": {"color": "#F6C64F"},
}

def ventana(u, v, w=1.0, h=1.2, tapiada=False):
    d = {"tipo": "ventana", "u": u, "v": v, "ancho": w, "alto": h, "marco": 0.12}
    if tapiada: d["tapiada"] = True
    return d

def puerta(u, w=1.2, h=2.1, doble=False, refuerzo=False):
    return {"tipo": "puerta", "u": u, "ancho": w, "alto": h, "marco": 0.15, "doble": doble, "refuerzo_en_X": refuerzo}

def casa(slug, nombre, W, D, H, Hr, muro="yeso_pared", zocalo=0.8, entramado=True, tejado="techo_tejas",
         chimenea=None, frente=(), lateral=(), extras=(), mapa="", tinte_muro=None, notas=""):
    c = {"slug": slug, "prefab": f"Casa_{slug.split('_', 1)[-1].title().replace('_', '')}" if slug.startswith("casa") else slug.title(),
         "nombre": nombre, "planta": {"W": W, "D": D}, "muro": {"alto": H, "material": muro},
         "zocalo": {"alto": zocalo, "material": "muro_piedra"} if zocalo else None,
         "entramado": {"material": "viga", "grosor": 0.18, "patron": "marco perimetral + viga horizontal a media altura + diagonales en los extremos"} if entramado else None,
         "tejado": {"alto": Hr, "alero": 0.5, "grosor": 0.2, "material": tejado, "cumbrera": H + Hr},
         "chimenea": {"x_desde_esquina": chimenea[0], "ancho": chimenea[1], "fondo": 1.0, "desde_y": H + Hr - 0.6, "hasta_y": H + Hr + 1.1, "material": "muro_piedra"} if chimenea else None,
         "fachada_frontal": list(frente), "lateral": list(lateral), "extras": list(extras),
         "collider": "BoxCollider del cuerpo (W × muro × D) + uno del tejado; capa Ground; Static",
         "en_el_mapa": mapa}
    if tinte_muro: c["tinte_muro"] = tinte_muro
    if notas: c["notas"] = notas
    return c

casas = [
    casa("casa_pequena", "Casa pequeña", 8, 6, 3.0, 2.2,
         frente=[puerta(2.6), ventana(5.8, 1.2)], lateral=[ventana(3.0, 1.2)],
         mapa="P · 3 enteras + 1 dañada (D·P)"),
    casa("casa_mediana", "Casa mediana", 8, 8, 3.2, 2.8, chimenea=(5.6, 0.9),
         frente=[puerta(4.0), ventana(1.9, 1.3), ventana(6.1, 1.3)], lateral=[ventana(4.0, 1.3)],
         mapa="M · 3 enteras"),
    casa("casa_larga", "Casa larga", 10, 8, 3.5, 2.8, chimenea=(2.2, 0.9),
         frente=[puerta(5.0)] + [ventana(u, 1.4) for u in (1.8, 3.4, 6.6, 8.2)], lateral=[ventana(2.4, 1.4), ventana(5.6, 1.4)],
         mapa="L · 4 enteras (en el mapa van giradas 90°)"),
    casa("casa_danada", "Casa dañada (variante de la mediana)", 8, 8, 3.2, 2.8, tinte_muro="#968C7D",
         frente=[puerta(4.0), ventana(1.9, 1.3)], lateral=[ventana(4.0, 1.3, tapiada=True)],
         extras=[{"tipo": "boquete_muro", "cara": "frontal", "poligono_uv": [[5.3, 0.8], [6.0, 2.3], [6.9, 2.0], [7.4, 1.1], [7.0, 0.8]], "material": "hueco"},
                 {"tipo": "agujero_tejado", "faldon": "frontal (el que mira a +Z)", "poligono_uv": [[3.9, 1.1], [4.4, 3.2], [6.0, 3.5], [7.2, 2.6], [6.8, 1.0], [5.2, 1.5]],
                  "uv": "u a lo largo de X desde el alero en x = -W/2 - alero; v a lo largo de la pendiente desde el alero", "vigas_rotas": 3, "hollin": "decal oscuro alrededor, radio 1 m"},
                 {"tipo": "escombros", "zona": "frente a la fachada, x 0,6…4,4 desde el centro hacia +X, z D/2 + 0,2…1,8", "piezas": 26, "tam": [0.15, 0.4], "vigas": 2}],
         mapa="D · 3 (mediana) + variante D·P sobre la pequeña con el mismo tratamiento"),
    casa("granero", "Granero / refugio", 14, 10, 4.0, 3.5, muro="madera_tablones", zocalo=0.5, entramado=False, tejado="techo_tejas_madera",
         frente=[ventana(3.5, 2.2), ventana(10.5, 2.2), puerta(7.0)],
         lateral=[puerta(5.0, w=3.4, h=3.2, doble=True, refuerzo=True), {"tipo": "puerta_pajar", "u": 5.0, "v": 4.4, "ancho": 1.8, "alto": 1.5, "en": "gablete"}],
         mapa="G · 1 · los aldeanos demonio se esconden aquí (paso 3). En el mapa va girado 90° con el portón lateral hacia el desvío"),
    casa("ayuntamiento", "Ayuntamiento", 20, 10, 7.0, 3.0, muro="muro_piedra", zocalo=0, entramado=False,
         frente=[puerta(10.0, w=3.0, h=3.6, doble=True)] + [ventana(u, v, 1.1, 1.6) for v in (1.4, 4.4) for u in (3, 6, 14, 17)],
         lateral=[ventana(u, v, 1.1, 1.6) for u in (3, 7) for v in (1.4, 4.4)],
         extras=[{"tipo": "balcon", "x_desde_esquina": 8, "ancho": 4, "vuelo": 1.4, "piso_y": [3.9, 4.2], "baranda": 0.8, "material": "madera_tablones",
                  "notas": "por aquí aparece el teniente corrupto (paso 6)"},
                 {"tipo": "estandarte_rey", "u": [7.0, 13.0], "ancho": 1.2, "de_y": 6.6, "a_y": 3.4, "punta": True, "franja_negra": 0.4, "corona_oro": True},
                 {"tipo": "campanario", "x_desde_esquina": 8.5, "z_desde_fondo": 3.5, "planta": 3, "de_y": 9.0, "a_y": 13.5, "material": "muro_piedra",
                  "arcos": "un vano de campana por cara visible, 1,4 × 1,8 m", "tejado": "pirámide de 2,4 m con techo_tejas"}],
         mapa="A · 1 · fachada hacia la plaza; el ejército lo tomó (estandartes del rey)"),
]
# nombres de prefab legibles
for c, p in zip(casas, ["Casa_Pequena", "Casa_Mediana", "Casa_Larga", "Casa_Danada", "Granero", "Ayuntamiento"]):
    c["prefab"] = p

props = [
    {"slug": "muralla_torre", "prefab": "Muralla_Torre", "caja": [3, 6, 3], "material": "muro_piedra",
     "almenas": {"tam": [0.5, 0.6, 0.5], "paso": 1.0, "borde": "perímetro superior"},
     "estandarte": "un estandarte_rey colgado en la cara que mira fuera del pueblo", "collider": "Box", "en_el_mapa": "2, a cada lado de la puerta"},
    {"slug": "muralla_puerta", "prefab": "Muralla_Puerta", "paso_libre": 6, "dintel": {"y": [4.2, 6.0], "fondo": 1.4, "material": "muro_piedra"},
     "hojas": {"cantidad": 2, "tam": [2.2, 4.0, 0.15], "material": "madera_tablones", "estado": "abiertas hacia dentro"},
     "notas": "va entre las dos torres; el paso queda libre para el NavMesh", "en_el_mapa": "1, en x −3…3, z −46"},
    {"slug": "muralla_modulo", "prefab": "Muralla_Modulo", "caja": [3, 4, 1], "material": "muro_piedra",
     "almenas": {"tam": [0.5, 0.6, 0.5], "paso": 1.0}, "notas": "se repite en línea; ≈ 110 módulos para el perímetro", "collider": "Box"},
    {"slug": "puente", "prefab": "Puente", "tablero": {"tam": [6, 0.3, 8], "y_arriba": 0.55, "material": "madera_tablones"},
     "barandas": {"postes_por_lado": 5, "poste": [0.15, 1.05, 0.15], "pasamanos_y": 1.5, "material": "viga"},
     "rampas": "0,6 m en cada extremo para subir de y 0 a 0,55", "en_el_mapa": "1 · x −3…3, z 18,5…25,5, sobre el río (z 20…24)"},
    {"slug": "rio", "prefab": "Rio_Tramo", "lamina": {"ancho": 4, "y": -0.3, "material": "agua_rio"},
     "orillas": "bordes de muro_piedra de 0,3 m", "navmesh": "no caminable", "en_el_mapa": "x −34…34, z 20…24"},
    {"slug": "tarima", "prefab": "Tarima_Bardo", "plataforma": {"tam": [12, 0.6, 6], "material": "madera_tablones"},
     "escalones": [{"tam": [4, 0.4, 0.6], "z_frente": "+0…0,6 m fuera del borde frontal"}, {"tam": [3.2, 0.2, 0.6], "z_frente": "+0,6…1,2 m"}],
     "frente": "los escalones van en el lado +Z local (misma convención que el resto); en el mapa la tarima va con giro Y = 180 para mirar al público, al sur",
     "marco_trasero": {"lado": "−Z local", "postes": 2, "x": [-5.7, 5.7], "alto": 4.4, "travesano_y": 4.3, "material": "viga", "grosor": 0.25},
     "banderines": {"cantidad": 12, "tam_triangulo": [0.7, 0.7], "colgando": "catenaria de 0,35 m", "colores": ["heroe_azul", "heroe_morado", "heroe_rojo", "heroe_oro"]},
     "faroles": {"cantidad": 2, "en": "lo alto de cada poste", "luz": "point light cálida, baked, rango 6"},
     "hijos_obligatorios": {"PuntoBardo": [0, 0.6, -0.5], "MarcaBardo": "anillo morado de 1 m en el piso, opcional"},
     "navmesh": "caminable (el agente debe subir 0,6 m: Step Height o rampa)", "en_el_mapa": "centro (0, 56,5)"},
    {"slug": "fuente", "prefab": "Fuente", "pileta": {"radio": 3.0, "alto": 0.8, "material": "muro_piedra"}, "agua": {"radio": 2.6, "y": 0.75, "material": "agua_rio"},
     "columna": {"radio": 0.45, "y": [0.8, 2.2]}, "taza": {"radio": 1.0, "y": [2.2, 2.4]}, "chorros": "8 arcos de partículas, opcional",
     "collider": "Capsule/Mesh de la pileta", "navmesh": "Obstacle carve", "en_el_mapa": "(0, 36)"},
    {"slug": "pozo", "prefab": "Pozo", "brocal": {"radio": 1.0, "alto": 0.9, "interior": 0.75, "material": "muro_piedra"},
     "postes": {"x": [-1.0, 1.0], "alto": 2.6, "material": "viga"}, "travesano_y": 2.3,
     "techito": {"dos_aguas": True, "cumbrera_y": 2.6, "alero_y": 2.1, "vuelo_z": 0.9, "largo": 2.6, "material": "techo_tejas"},
     "balde": {"tam": [0.3, 0.3, 0.3], "cuelga_de": 2.3, "hasta": 1.3}, "navmesh": "Obstacle carve", "en_el_mapa": "(0, 5)"},
    {"slug": "puesto_mercado", "prefab": "Puesto_Mercado", "mostrador": {"tam": [3, 0.9, 1.4], "material": "madera_tablones"},
     "postes": {"cantidad": 4, "hasta_y": 2.4, "material": "viga"},
     "toldo": {"franjas": 6, "colores": ["rojo_rey", "tela_crema"], "y_atras": 2.6, "y_frente": 2.1, "vuelo": [0.2, 0.4]},
     "fruta": "3 esferas de 0,3 m (naranja, verde, rojo) sobre el mostrador", "en_el_mapa": "4 a 6 en el mercado"},
    {"slug": "puesto_volcado", "prefab": "Puesto_Volcado", "mesa_de_lado": {"tam": [3, 1.4, 0.9], "material": "madera_tablones"},
     "patas_al_aire": 2, "tela_en_suelo": {"tam": [3.5, 1.6], "material": "rojo_rey"}, "fruta_regada": 4, "uso": "cobertura", "en_el_mapa": "1 o 2 en el mercado"},
    {"slug": "barricada", "prefab": "Barricada", "largo": 6, "alto": 2.0, "fondo_collider": 0.6,
     "tronco": {"y": 0.9, "radio": 0.18, "material": "viga"}, "cruces": {"cantidad": 7, "paso": 1.0, "estaca": {"largo": 2.4, "radio": 0.1, "punta": "cono claro de 0,25 m"}},
     "componentes": "conserva Barricade + NavMeshObstacle (carve) del blockout; el prefab es solo la parte visual", "en_el_mapa": "4"},
    {"slug": "escombros", "prefab": "Escombros", "area": [5, 3], "alto_max": 0.8, "piedras": {"cantidad": 40, "tam": [0.18, 0.5], "materiales": ["muro_piedra", "techo_tejas"]},
     "vigas": 3, "barril": {"radio": 0.45, "alto": 0.9, "material": "madera_tablones"}, "navmesh": "Obstacle carve", "en_el_mapa": "6 a 8 en el barrio y el patio"},
    {"slug": "arbol", "prefab": "Arbol", "tronco": {"radio": 0.25, "alto": 1.9, "material": "tronco"},
     "copa": {"esferas": 5, "radio": [0.6, 1.9], "centro_y": 3.0, "material": "follaje"}, "variantes": "2 o 3 con escala 0,8–1,1 y giro aleatorio",
     "collider": "ninguno (fuera de la muralla)", "en_el_mapa": "a los lados del camino A"},
    {"slug": "seto", "prefab": "Seto", "caja": [4, 1.1, 1.0], "material": "follaje", "en_el_mapa": "patios"},
    {"slug": "valla", "prefab": "Valla", "largo": 4, "postes": {"cantidad": 5, "alto": 1.2, "grosor": 0.15}, "travesanos_y": [0.5, 1.0], "material": "viga"},
    {"slug": "estandarte_rey", "prefab": "Estandarte_Rey", "poste": {"alto": 4.0, "material": "viga"},
     "tela": {"ancho": 1.0, "de_y": 3.8, "a_y": 1.6, "punta_abajo": 0.4, "material": "rojo_rey", "franja_superior": {"alto": 0.3, "material": "negro_rey"}, "corona": "oro"},
     "notas": "símbolo del ejército del rey: marca los edificios que tomó", "en_el_mapa": "puerta del pueblo y ayuntamiento"},
    {"slug": "antorcha", "prefab": "Antorcha", "poste": {"alto": 2.2, "material": "viga"}, "llama": {"y": 2.45, "material": "llama"},
     "luz": "point light cálida #FFB060, rango 6, baked", "en_el_mapa": "puerta, tarima y ayuntamiento"},
]

json.dump({"_convenciones": CONV, "materiales": MATERIALES, "casas": casas}, open(os.path.join(OUT, "kit_casas.json"), "w"), ensure_ascii=False, indent=2)
json.dump({"_convenciones": {**CONV, "props": "pivote en el centro de la base; 'caja' = [x, y, z]; el frente de cada prop mira a +Z salvo que se diga otra cosa"},
           "materiales": MATERIALES, "props": props}, open(os.path.join(OUT, "kit_props.json"), "w"), ensure_ascii=False, indent=2)
print("ok", len(casas), "casas,", len(props), "props ->", OUT)
