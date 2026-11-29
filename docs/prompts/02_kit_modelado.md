# Prompt 02 para Claude Code · Modelar el kit de casas y props en Unity

> **Cuándo usarlo:** después del prompt 01, con la escena `Nivel1_v2.unity` ya armada en blockout y funcionando. Abre Claude Code en la raíz del repo, con Unity cerrado, y escribe: *"Lee docs/prompts/02_kit_modelado.md y ejecútalo"*. También puedes pegar todo lo que hay debajo de la línea.

---

## Tarea

Convierte los kits de arte del Nivel 1 en **prefabs reales de Unity**, modelados por código con ProBuilder a partir de las medidas en JSON. Después, cambia la parte visual de los placeholders de `Nivel1_v2.unity` por esos prefabs.

Antes de escribir código:
- **lee los JSON**;
- **mira las hojas y los renders** (son imágenes; ábrelas) para entender cómo se ve cada pieza;
- propónme un plan corto y espera mi visto bueno.

## Material de referencia (ya está en el repo)

| Archivo | Para qué |
|---|---|
| `docs/arte/kits/kit_casas.json` | **Fuente de verdad** de las 6 casas: planta, alto del muro y del tejado, alero, zócalo, entramado, chimenea, puertas y ventanas (con posición `u`/`v`), extras de la casa dañada, del granero y del ayuntamiento. Al principio trae `_convenciones`; léelas primero. |
| `docs/arte/kits/kit_props.json` | **Fuente de verdad** de los 17 props: muralla (torre, puerta, módulo), puente, río, tarima, fuente, pozo, puestos, barricada, escombros, árbol, seto, valla, estandarte y antorcha. |
| `docs/arte/casas/kit_casas_nivel1.png` y `docs/arte/casas/*.png` | Cómo se ve cada casa, en vista isométrica con las texturas reales. |
| `docs/arte/props/kit_props_nivel1.png` y `docs/arte/props/*.png` | Cómo se ve cada prop. |
| `docs/arte/nivel1_v2_lofi.png` | El mapa, para entender dónde va cada pieza. |
| `Assets/_Project/Art/Environment/Pueblo/Textures/` | Texturas tileables con normal maps: `pasto`, `tierra_camino`, `plaza_empedrado`, `madera_tablones`, `muro_piedra`, `techo_tejas`, `yeso_pared` (nueva) y `agua_rio` (nueva). |
| `Assets/_Project/Art/Environment/Pueblo/Materials/` | Materiales URP Lit del pack (`Mat_Pasto`, `Mat_Tierra`, `Mat_Empedrado`, `Mat_Madera`, `Mat_MuroPiedra`, `Mat_Tejas`…), con tiling = 1 / tile en metros. |
| `Assets/_Project/Scripts/Editor/ArtPackSetup.cs` | Cómo se crean esos materiales (`GetOrCreateMaterial`) y cómo los importa el `ArtPackImporter`. Reutilízalo para los materiales nuevos. |
| `Assets/_Project/Scripts/Editor/SetupUtils.cs` | Helpers de editor del proyecto. |
| `KitPlaceholder` (lo creó el prompt 01) | Cada placeholder del nivel dice qué `modelo` (el `slug` del JSON) va en su lugar. |

## Reglas

- Las mismas del prompt 01 y de `CONTRIBUTING.md`:
  - rama propia: `tarea-XX-kit-modelado`;
  - no tocar `Pueblo.unity`, `Packages/` ni `ProjectSettings/`;
  - commitear los `.meta`;
  - la consola sin errores;
  - commits en español;
  - PR hacia `main`.
- **Todo sale de los JSON.** No dejes medidas sueltas en el C#. Si una medida falta o no se entiende, dímelo y no la inventes.
- Unity 6 (6000.3), URP y **ProBuilder 6.1.4**, que ya está en el proyecto. Revisa su API antes de usarla (`ProBuilderMesh.Create`, `ShapeGenerator`, `AutoUnwrapSettings`, `ToMesh` / `Refresh`). Si algo es más simple con un `Mesh` normal, úsalo y dime por qué.
- No puedo abrir Unity por ti. Si el CLI de Unity está disponible en esta máquina, compila y corre los menús en batchmode (`-batchmode -quit -executeMethod`) y revisa el log. Si no lo está, dime exactamente qué ejecutar.

## Qué hay que entregar

### 1. Materiales que faltan (`Kit/1. Crear materiales del kit`)

- Con texturas:
  - `Mat_Yeso`: `yeso_pared`, tile 3 m;
  - `Mat_Agua`: `agua_rio`, tile 3 m, smoothness 0,85;
  - `Mat_Tejas_Madera`: `techo_tejas` con tinte `#7A5230`, para el granero.
- De color, en `Materials/Kit/`: los `Mat_Kit_*` del bloque `materiales` del JSON (viga, marco, puerta, vidrio, hueco, rojo y negro del rey, oro, telas, follaje, tronco, llama emisiva y los 4 colores de los héroes para los banderines).
- Si un material ya existe, no lo pises.

### 2. Generador de casas (`Kit/2. Generar prefabs de casas`)

Un `KitHouseBuilder` que lee `kit_casas.json` y crea un prefab por casa en `Assets/_Project/Prefabs/Environment/Casas/<prefab>.prefab`.

- **Pivote** en el centro de la planta, a ras de suelo. **Fachada principal hacia +Z local** (la convención del JSON).
- **Jerarquía** de cada prefab: `Cuerpo` (muros), `Zocalo`, `Entramado`, `Tejado` (los dos faldones, con alero en los 4 lados), `Gabletes`, `Chimenea`, `Aberturas` (puertas y ventanas) y `Extras`.
- **Muros con grosor de 0,25 m** y gabletes triangulares en x = ±W/2.
- **Puertas y ventanas:**
  - el marco es una caja delgada que sobresale 3 cm de la pared;
  - la hoja o el vidrio queda 2 cm hacia dentro;
  - las ventanas llevan cruz de parteluz;
  - las tapiadas llevan dos tablas cruzadas encima.
  - No hace falta abrir huecos reales en el muro: el blockout se ve desde arriba.
- **Entramado** (en las casas de yeso): vigas de 0,18 m sobre las caras, con el patrón del JSON: marco perimetral, una viga a media altura y diagonales en los extremos.
- **UVs en metros de mundo**, con proyección por cara, para que las texturas se repitan a la escala correcta con el tiling de los materiales. Revisa que el tejado no quede estirado en la pendiente.
- **Casa dañada:**
  - **boquete** en el muro frontal: el polígono `poligono_uv` en material `hueco`, 1 cm delante;
  - **agujero en el tejado**: el faldón frontal se arma dejando el hueco del polígono, o se tapa con el material `hueco`, más 3 vigas rotas;
  - **hollín**: un decal oscuro o un quad con transparencia;
  - **escombros** al frente.
  - Haz también la variante **`Casa_Danada_Pequena`** aplicando el mismo tratamiento sobre la pequeña: es la D·P del mapa.
- **Ayuntamiento:** balcón, 2 estandartes del rey en la fachada y campanario con tejado en pirámide.
- **Granero:** portón doble lateral con refuerzo en X y puerta de pajar en el gablete.
- **Rendimiento:**
  - combina los meshes por material dentro de cada prefab, como máximo unos 6 materiales por casa;
  - `Static` en todo;
  - colliders simples (BoxCollider del cuerpo y del tejado), capa **Ground**;
  - sin luces dentro del prefab.

### 3. Generador de props (`Kit/3. Generar prefabs de props`)

Un `KitPropBuilder` que lee `kit_props.json` y crea un prefab por prop en `Assets/_Project/Prefabs/Environment/Props/<prefab>.prefab`.

- Las formas redondas (fuente, pozo, barril, troncos, copas y estacas) van con cilindros o esferas de ProBuilder, de pocos lados (12 a 16).
- **Tarima:**
  - lleva un hijo **`PuntoBardo`** en la posición que da el JSON;
  - los faroles con point light **baked**;
  - los banderines en los 4 colores de los héroes.
- **Barricada** y **puente**: solo la parte visual. La lógica (`Barricade` y `NavMeshObstacle`) ya está en el placeholder del prompt 01.
- **Árboles:** 2 o 3 variantes, sin collider.
- **Antorcha:** point light cálida **baked**, más un sistema de partículas pequeño para la llama, que quede compatible con el pool de VFX si existe.

### 4. Vestir el nivel (`Kit/4. Vestir Nivel1_v2 con el kit`)

- Abre `Nivel1_v2.unity` y recorre todos los `KitPlaceholder`.
- Por cada uno:
  - instancia el prefab de su `modelo` como **hijo** llamado `Visual`, con posición y giro locales en 0;
  - **apaga el MeshRenderer** del placeholder; su collider de gameplay se queda;
  - si el prefab trae collider, desactívalo cuando el placeholder ya tenga uno, para no tener colliders dobles.
  - `danada = true` con modelo `casa_pequena` → `Casa_Danada_Pequena`.
- Es **reversible**: el menú `Kit/5. Quitar el kit del nivel` borra los `Visual` y vuelve a encender los placeholders.
- Al terminar, vuelve a hornear el NavMesh (el menú `Nivel v2 > 2` del prompt 01) y corre `Nivel v2 > 3. Validar nivel`.
- Los **suelos** (pasto, tierra y empedrado) y el **río** ya los puso el prompt 01. Revisa que usen `Mat_Pasto`, `Mat_Tierra`, `Mat_Empedrado` y `Mat_Agua` con UVs en metros; si quedaron con colores, cámbialos.

### 5. Hoja de control (`Kit/6. Revisar medidas`)

Por cada prefab compara los `Renderer.bounds` con el JSON (planta, alto del muro y cumbrera) y escribe un informe ✅/❌ con tolerancia de ±5 cm. Cuenta también los materiales por prefab y los triángulos totales del nivel. Como referencia, el nivel completo debería quedar por debajo de unos 150 000 triángulos.

## Validación

- [ ] Los 5 menús corren sin errores y son idempotentes: correrlos dos veces da el mismo resultado.
- [ ] Hay 7 prefabs de casas (las 6 del JSON + `Casa_Danada_Pequena`) y 17 de props.
- [ ] Todas las medidas salen ✅ en `Kit/6`.
- [ ] Las texturas se ven a escala: los ladrillos y las tejas del mismo tamaño en todas las casas, sin estirarse en el tejado.
- [ ] El nivel sigue jugable de principio a fin: las barricadas se cierran y abren, el tanque se une, el teniente sale y el final ocurre en la tarima.
- [ ] `Pueblo.unity` sin cambios en `git status`.

## Fuera de alcance

- Modelos hechos a mano, esculpidos o con IA (Tripo3D, etc.). Esto es el blockout vestido.
- Aldeanos, tanque, bruto y teniente: siguen como placeholders del prompt 01.
- El Volume de URP y la iluminación del final (punto 4).

## Cómo quiero el resultado

1. Primero, el plan. Espera mi OK.
2. Commits pequeños: materiales → casas → props → vestir → revisión.
3. Al final dame:
   - los archivos nuevos;
   - los menús a correr, en orden: `Kit/1 → 2 → 3 → 4 → Nivel v2/2 → Nivel v2/3 → Kit/6`;
   - el informe de medidas;
   - lo que tuviste que interpretar del JSON;
   - el enlace al PR.
