# Rendimiento de la fase 2 (tarea #66)

Medición de la horda más grande contra los cuatro héroes, con el método para repetirla cuando cambien los modelos, los efectos o el nivel.

## Cómo medir

Con Unity cerrado, en una máquina con pantalla (el render va a una textura de 1920 × 1080):

```bash
# La horda (30 soldados, 3 brutos y Varkas) contra el caballero, Lira, Brasa y Gromm. Resultado en Logs/fase2_perf.txt
DISPLAY=:0 Unity -batchmode -projectPath . -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunPerf
# Peso de los modelos, efectos y triángulos visibles del nivel. Resultado en Logs/fase2_assets.txt
Unity -batchmode -nographics -quit -projectPath . -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.MeasureAssets
```

Para encontrar qué asigna memoria, `PERF_SIN_HUD=1`, `PERF_SIN_IA=1` o `PERF_SIN=brasa|gromm|bard|cerebros` apagan una parte. El tiempo de frame de esta medición es el de **la máquina donde corre**:
la de las pruebas es una gráfica integrada Intel Iris Xe. Para decidir si el PC de la demo aguanta hay que repetirla (o abrir el Profiler en una build de desarrollo) en ese PC.

## Resultados (gráfica integrada Intel Iris Xe, 1080p, 25 s de combate)

| | Antes de los arreglos | Después |
|---|---|---|
| Tiempo de frame (media / p95 / p99) | 10,9 / 10,7 / 16,0 ms (unos 90 fps) | 10,4 / 10,0 / 14,9 ms (unos 95 fps) |
| Draw calls (media / máx.) · SetPass máx. | 351 / 507 · 69 | 311 / 501 · 68 |
| Triángulos en pantalla (media / máx.) | 1,94 M / 2,30 M | 1,70 M / 2,28 M |
| Memoria asignada en combate | 1 280 KB, picos de 415 KB | 911 KB, picos de 340 KB |
| Memoria asignada **sin la IA de compañeros** | 561 KB, pico de 131 KB | **221 KB, pico de 4,6 KB** |
| Frames de más de 10 KB (con / sin IA) | 4 / 2 | 6 / **0** |

(Los frames lentos del principio, de hasta 600 ms, son la carga inicial del editor y no cuentan.)

## Qué se encontró y qué se hizo

1. **HUD:** el panel del grupo y la barra de Varkas reasignaban colores, textos y cadenas en cada frame. Ahora solo actualizan lo que cambia: el pico de 131 KB y las asignaciones por frame del HUD desaparecieron.
2. **Pools de la fase 2** (proyectiles y marcas de Brasa, muro de Gromm, cortina de fuego y avisos de Varkas): se crean de antemano al aparecer el héroe y **sobreviven a una recarga de escena**. Antes, un pool estático podía devolver un objeto destruido al reiniciar el nivel (`PoolUtil.PopLive`).
3. **Triángulos del nivel:** el nivel entero tiene 198 546 triángulos, pero en el encuadre de la cámara solo se ven de media **3 200 y como máximo 11 200**; muy por debajo de lo acordado (menos de 150 000). Los 51 000 «visibles» de antes eran el total de aquel momento.
4. **El peso real está en los personajes.** Un soldado tiene **13 491 triángulos** y 7 renderers, y con 37 en pantalla suman unos 500 000 por pasada (y otra vez por cada cascada de sombras). Es lo más pesado del juego.

| Personaje | Triángulos | Materiales |
|---|---|---|
| Soldado, Bruto y Teniente (el mismo modelo) | 13 491 | 5 a 7 |
| Caballero | 27 306 | 7 |
| Bardo | 16 902 | 11 |
| Brasa (provisional) | 832 | 2 |
| Gromm (provisional) | 2 496 | 2 |

## Para la línea C (Kevin): presupuesto de triángulos

La tarea K3 (#115) ya pide no subir el peso del soldado. Con la horda de 30 el objetivo razonable es **soldado y arquero de 5 000 triángulos o menos** (hoy 13 491), bruto de unos 8 000 y los héroes y Varkas de hasta 20 000 (como pide #44). Brasa y Gromm definitivos: hasta 20 000 cada uno (#43). Conviene también que el soldado proyecte sombra solo con el cuerpo: hoy 6 de sus 7 renderers la proyectan.
Cuando lleguen los modelos nuevos, volver a correr las dos mediciones de arriba.

## Picos de memoria: de dónde venían (5 de diciembre)

Los picos de hasta 340 KB en un solo frame **no venían de los hechizos de Brasa**, como se pensó al principio: medidos uno por uno (`Fase2TestSetup.RunAllocs`), cada habilidad asigna entre 2 y 9 KB por uso y
solo el Barrido de Varkas llega a 17 KB la primera vez. Con una captura del Profiler analizada por código (`RunPerf` con `PERF_RAW=1` y luego `AnalyzeProfile`, que lista bajo qué componente cae cada `GC.Alloc`) se encontró:

| Causa | Qué pasaba | Arreglo |
|---|---|---|
| **Registro de cada golpe** | `Knight.prefab` tenía `logHits` activado: 44 mensajes de consola en 25 s, cada uno con su asignación | Desactivado (`logHits: 0`) |
| **Pool de números de daño corto** | Se creaban 16 de antemano y una Bola de fuego sobre la horda reparte unos 30 de golpe: creaba 14 más de una vez (el pico de 131 KB dentro de `FireballProjectile.Update`) | `ImpactSettings.prewarmNumbers` = 40 (el máximo) |
| Esfera de estado provisional | `StatusEffectDebugView` crea su esfera la primera vez que un enemigo arde o se ralentiza (28 KB en total) | Se queda: es provisional y se apaga sola cuando existan los efectos de #63; el enemigo del pool la crea una sola vez |
| Editor | `SceneViewDrawMode` (94 KB) es del editor, no del juego | Nada |

Resultado en la horda completa (30 soldados, 3 brutos, Varkas y los cuatro héroes; dos corridas): memoria total en 25 s **de 911 KB a 540 KB**, frame que más asigna **de 340 KB a unos 105 KB**,
frames de más de 1 KB **de 53 a 20** y 0 mensajes de consola por golpe.

## Tras integrar los modelos de Kevin y las pantallas nuevas (6 de diciembre)

Misma medición (`RunPerf`, horda completa con los cuatro héroes, Intel Iris Xe, 1080p), sobre la rama que reúne a las líneas A, B y C:

| | Línea base (5 dic) | Integrado | Integrado + limpieza del soldado heredado |
|---|---|---|---|
| Tiempo de frame (media / p95 / p99) | 10,4 / 10,0 / 14,9 ms | 9,7 / 10,9 / 15,2 ms | **9,7 / 9,4 / 13,0 ms** (unos 103 fps) |
| Draw calls (media / máx.) | 311 / 501 | 262 / 420 | 277 / 410 |
| Triángulos en pantalla (media / máx.) | 1,70 M / 2,28 M | 0,58 M / 0,89 M | 0,62 M / 0,89 M |
| Memoria asignada en 25 s · pico en un frame | 540 KB · 105 KB | 660 KB · 51 KB | 611 KB · 86 KB (el primer choque de la Bola de fuego) |

- **Lo que mejoró:** los modelos de Kevin pesan menos (caballero 6.841 triángulos, antes 27.306; bardo 7.852, antes 16.902; soldado 5.868, antes 13.491), así que los triángulos en pantalla bajan a la tercera parte.
- **Lo que se corrigió:** el bruto, el arquero y el Teniente heredan de `Soldado.prefab` y arrastraban el soldado apagado (malla, huesos y Animator por cada enemigo del pool).
  `InheritedModelCleanup` lo destruye al nacer. `MeasureAssets` mide el asset y por eso sigue contando ese soldado: en el juego ya no está (Bruto 10.748 y Teniente 14.954 triángulos en el informe; unos 4.900 y 9.100 reales).
  Con eso el p95 baja de 10,9 a 9,4 ms.
- **Asignaciones de memoria:** las que quedan en el juego son los primeros hechizos de Brasa (`FireballProjectile`, `BrasaFireballVfx` y el lanzamiento de `CompanionAbilityCaster`) y el
  apagado de enemigos al volver al pool; ninguna es por frame. El resto (`SceneViewDrawMode`, `MaterialEditor`) es del editor.
- **Error de consola en el menú:** Build Profiles no tenía `Prologo` ni `Epilogo`; el menú *Fase 2 > 13* los registra.

## Lo que queda abierto

- **FPS estables en el PC de la demo:** no se puede comprobar desde aquí; con una gráfica integrada se mantienen unos 95 fps con la horda completa. Repetir `RunPerf` en el PC de la demo.
- **Picos de memoria que quedan:** unos 80 a 110 KB en un par de frames (el primer choque con la horda y alguna explosión de la Bola de fuego), medidos en el editor, donde también cuentan la carga y el JIT. No provocan una recolección por sí solos; conviene confirmarlo con el Profiler en una build de desarrollo en el PC de la demo.
- **Asignaciones por frame en combate:** unos 100 a 400 bytes por frame con toda la IA; sin ella, 93.
- **15 luces puntuales en tiempo real** en el nivel (antorchas y faroles con parpadeo): barato con la cámara cenital porque casi todas quedan fuera del encuadre, pero si falta rendimiento es lo primero que se pasa a luz horneada.
