# Entrega para Claude Code · Nivel 1 v2

Este paquete trae todo lo que Claude Code necesita para armar el Nivel 1 (el rescate del pueblo demonio) en Unity, primero en blockout jugable y luego vestido con los kits.

## 1. Qué trae el zip y dónde queda

El zip ya está armado con las rutas del repo: **descomprímelo en la raíz de `The-Last-Beat`**. No pisa nada que ya esté en `main`.

| Ruta | Qué es | Lo usa |
|---|---|---|
| `docs/prompts/00_GUIA_ENTREGA.md` | Esta guía | Tú |
| `docs/prompts/01_nivel1_v2_blockout.md` | Prompt 01: arma `Nivel1_v2.unity` jugable con placeholders (arenas, barricadas, tanque, teniente y final en la tarima) | Claude Code |
| `docs/prompts/02_kit_modelado.md` | Prompt 02: modela las casas y los props con ProBuilder desde los JSON y viste el nivel | Claude Code |
| `docs/arte/nivel1_v2_lofi.png` | El boceto del mapa: zonas, medidas, los 7 pasos, spawns y barricadas | Prompts 01 y 02 |
| `docs/arte/kits/kit_casas.json` | **Medidas exactas de las 6 casas** (puertas, ventanas, tejado, extras) | Prompt 02 |
| `docs/arte/kits/kit_props.json` | **Medidas exactas de los 17 props** | Prompt 02 |
| `docs/arte/casas/` | Hoja del kit de casas + render de cada casa | Prompt 02 (referencia visual) |
| `docs/arte/props/` | Hoja del kit de props + render de cada prop | Prompt 02 (referencia visual) |
| `Assets/_Project/Art/Environment/Pueblo/Textures/yeso_pared*.png` | Textura nueva de las paredes (+ normal) | Prompt 02 |
| `Assets/_Project/Art/Environment/Pueblo/Textures/agua_rio*.png` | Textura nueva del río (+ normal) | Prompts 01 y 02 |
| `Tools/Art/*.py` | Los generadores de los kits, el boceto y los JSON, por si hay que cambiar una medida y regenerar | Tú o Claude Code |

Lo que **ya está en `main`** y no hace falta volver a entregar: las otras 6 texturas, los materiales `Mat_*`, `ArtPackSetup.cs`, los íconos, el menú, la portada, el concept art y los prefabs del caballero, la bardo y el soldado.

> **¿Por qué los JSON?** Claude Code ve las imágenes, pero de una imagen no puede sacar medidas exactas. Los JSON tienen los mismos números con los que se dibujaron las hojas, así que lo que modela coincide con lo que ven ustedes. Si quieren cambiar una medida, cámbienla en `Tools/Art/kit_specs.py` (o directo en el JSON) y vuelvan a correr el prompt 02.

## 2. Orden de trabajo

1. `git switch main && git pull && git lfs pull`, con Unity **cerrado**.
2. Descomprime `TheLastBeat_EntregaNivel1.zip` en la raíz del repo. Revisa con `git status` que solo aparezcan archivos nuevos.
3. Commitea la entrega en su propia rama (`tarea-XX-entrega-nivel1`) o en la del prompt 01, como prefieran.
4. Abre Claude Code en la raíz y escribe:
   *"Lee docs/prompts/01_nivel1_v2_blockout.md y ejecútalo."*
   Va a proponer un plan. Revísalo y responde OK. Al terminar, abre Unity y corre los menús que te indique (*The Last Beat > Nivel v2 > 1, 2, 3*). Juega el nivel de punta a punta.
5. Cuando el blockout funcione, en otra sesión:
   *"Lee docs/prompts/02_kit_modelado.md y ejecútalo."*
   Menús: *The Last Beat > Kit > 1 → 6*.
6. Después viene el **punto 4**: Volume de URP, desaturación del pueblo en silencio y luz del final. Se conecta al evento `FinaleStarted` que deja el prompt 01.

## 3. Qué falta y quién lo entrega

Nada de esto bloquea los prompts: el nivel funciona con placeholders. Pero conviene tenerlo en cuenta.

| Falta | Para qué | Quién | Mientras tanto |
|---|---|---|---|
| **Textos de la historia** (refugio, rescate del tanque, deuda final) | Los mensajes del nivel | Kevin | Textos provisionales en campos serializados del `Nivel1Director`, fáciles de cambiar |
| Concept art del **tanque**, el **teniente**, el **bruto** y los **aldeanos demonio** | Modelos y retratos | Arte / Kevin | Cápsulas con colores e indicios (cuernos, tamaño) |
| **La bruja** en el código | Que entre con el grupo en el paso 1 | Línea de héroes | Punto `Inicio_Bruja` con un TODO |
| Enemigos **a distancia** (flechas y esferas) | Paso 4 completo | Línea de enemigos | Solo brutos en el patio |
| **Habilidades del tanque** (aturdir, barreras de tierra) | El tanque como compañero de verdad | Línea de compañeros | Golpe en área simple |
| **Tema del pueblo liberado** (audio) | El final del paso 7 | Audio | La música de capas actual |
| Número de **issue** para las ramas | Convención del repo | Quien organiza el tablero | `tarea-XX` |

## 4. Si algo sale mal

- **Compila con errores:** pídele a Claude Code: *"Unity da este error: (pega el error). Corrígelo."*
- **Una medida se ve mal:** dile la pieza y el número correcto. Si es del kit, que lo cambie en el JSON y regenere, no en el C#.
- **Los enemigos no salen:** casi siempre es NavMesh. Corre *Nivel v2 > 2. Hornear NavMesh* y luego *3. Validar nivel*.
- **Pueblo dejó de funcionar:** no debería pasar. Los dos prompts piden compatibilidad. Pide que revise los cambios en `LevelFlow`, `HeroTargets`, `LevelBannerUI` y `MusicLayerController`.
