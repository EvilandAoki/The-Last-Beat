# Guion de la demo · línea A (Sebastian)

Parte de #70: lo que explica y muestra Sebastian en la sustentación: **los héroes, la IA de compañeros y el jefe**. Calculado para **unos 5 minutos** dentro de la demo de 10 a 15.
Los nombres son los propuestos en `docs/DIALOGOS.md` (Aldren, Lira, Brasa, Gromm y Varkas); si el equipo cambia alguno (#39), reemplázalo en el guion.

## Antes de empezar (5 minutos antes)

1. `git pull` y `git lfs pull` con Unity **cerrado**; abrir Unity y esperar a que termine de compilar. Consola sin errores.
2. Abrir `Scenes/Test_Fase2.unity` (la escena de pruebas de la línea A) y dar Play una vez; luego parar. Después abrir `Scenes/Nivel1_v2.unity`.
3. Ventana de juego en pantalla completa («Maximize on Play») y volumen general a un nivel razonable (Esc abre las opciones).
4. **Las teclas F1 a F12 solo existen en el editor y en una build de desarrollo** (`Development Build`). Si la demo es con la build final de #69, comprobarlo antes: sin ellas no se puede saltar al jefe.
5. Plan B: tener a mano el video de #69 por si algo falla (ver el final).

## El recorrido (5 minutos)

| Min | Qué se ve | Qué se dice | Teclas |
|---|---|---|---|
| 0:00 | `Nivel1_v2`, el grupo al inicio: Aldren, Lira y Brasa | «Son tres héroes que se mueven solos: yo solo controlo a Aldren. Lira canta y potencia al grupo, Brasa dispara a distancia y la IA decide a quién ayudar.» | WASD para caminar un poco; J y K para golpear; Q (Embestida) y E (Giro) |
| 0:45 | Lira: el HUD con el ícono de la canción y el aura morada | «La canción de Lira da más daño, más área y esquiva. Si un enemigo la golpea se corta, y el ícono se pone rojo.» | — |
| 1:15 | F2 o F3: llegar a una arena con soldados | «Cada enemigo avisa con un círculo rojo antes de golpear: ese tiempo es lo que deja esquivar. Los compañeros no se amontonan: cada uno tiene su puesto a un lado de Aldren.» | F2 (mercado) o F3 (patio) |
| 2:00 | F4: el rescate. Gromm defendiendo su punto, de rodillas | «Gromm, el demonio tanque, defiende su sitio y no puede morir hasta que lo rescatamos. Al limpiar la arena se une al grupo.» | F4 |
| 2:45 | Gromm ya en el grupo: Temblor aturde, Muro de roca, Lira detrás de él | «Gromm se interpone entre los enemigos y Lira, aturde en área con el Temblor y levanta un Muro de roca que frena enemigos y bloquea sus ataques. Lira se refugia detrás de él.» | (solo mirar) |
| 3:15 | Panel del grupo (HUD): vida y recargas de Brasa y Gromm | «El HUD muestra a todo el grupo: la vida y la recarga de cada habilidad. Si alguien cae queda fuera de combate, solo perder a Aldren o a Lira es derrota.» | — |
| 3:30 | F5: sale Varkas, con su barra arriba | «Varkas es el jefe: dos fases. Cada ataque avisa en el suelo: media luna, línea, círculo y un anillo que crece.» | F5 |
| 4:15 | Varkas pasa a la fase 2: «¡Basta de ruido!», Orden de silencio | «A media vida grita: corta la canción y los hechizos y Lira no canta 6 s. El Muro de Gromm la bloquea: por eso se guarda para ese momento.» | — |
| 4:45 | Varkas cae, final del nivel | «Y al caer, vuelve la música.» | — |

## Lo que hay detrás (para decir en una frase cada uno, o responder si preguntan)

- **Una base para todos los compañeros** (`CompanionBrain`): cada rol (apoyo, distancia, tanque) es un asset con sus valores; sigue sin estorbar, huye, sale a pelear o se interpone según el rol. Lira, Brasa y Gromm usan la misma. Un nuevo compañero es solo un prefab con un rol.
- **Efectos de estado comunes** (`StatusEffects`): aturdir, ralentizar, quemar y provocar, con topes para que no se acumulen. Lo usan los héroes y los enemigos.
- **El arte entra sin tocar código:** los modelos y los efectos de Kevin se enganchan con prefabs y una biblioteca; hay un revisor que dice si una entrega está completa.
- **Está probado con datos, no a ojo:** una prueba automática de 145 comprobaciones juega la lógica en Play; otra juega el nivel de punta a punta hasta la victoria; una simulación pelea contra Varkas decenas de veces para ajustar su vida y su daño.

## Números que se pueden citar (de `docs/RENDIMIENTO.md` y `docs/BALANCE.md`)

| Dato | Valor |
|---|---|
| Rendimiento con la horda completa (30 soldados, 3 brutos, Varkas y 4 héroes) | unos 95 fps en una gráfica integrada, a 1080p, unos 300 draw calls |
| Triángulos del nivel en el encuadre de la cámara | 3.200 de media, 11.200 como máximo |
| Pelea contra Varkas | unos 45 s; el grupo solo no gana, quien juega bien sí |
| Memoria asignada en combate | 540 KB en 25 s (antes 911 KB) |
| Pruebas automáticas | 145 comprobaciones de las mecánicas, más el recorrido completo del nivel |

## Preguntas que pueden hacer

- **¿Por qué la IA no hace todo sola?** Porque Lira cae en unos 20 s si el jugador no ayuda: es lo que se buscó, que los compañeros ayuden sin jugar por él.
- **¿Qué pasa si cae Brasa o Gromm?** Quedan fuera de combate y el nivel sigue; solo es derrota si cae Aldren o Lira.
- **¿Cómo se esquiva a Varkas?** Cada ataque tiene un aviso rojo en el suelo con su forma; el Barrido (media luna) se esquiva alejándose, la Lanzada (línea) apartándose de lado y el Salto (círculo) saliendo del círculo.
- **¿Qué es lo que falta?** Los modelos y los efectos definitivos de Kevin (hoy son cápsulas con color) y los diálogos nuevos de Alejandro; el juego funciona completo con lo provisional.
- **¿Se puede ajustar la dificultad?** Sí, sin tocar código: la vida y los daños de Varkas y de Lira están en sus prefabs (`docs/BALANCE.md` explica cuáles).

## Si algo falla

| Problema | Qué hacer |
|---|---|
| Unity no abre o la escena da error | Mostrar el video de la demo (#69) y contar lo mismo con el video de fondo |
| Las teclas F no responden | Revisar que sea el editor o una build de desarrollo; si no, jugar el nivel desde el inicio hasta el rescate con WASD |
| Varkas no sale con F5 | Pulsar F4 antes (el salto al teniente necesita el rescate) y esperar 3 s |
| Lira cae demasiado pronto en vivo | Es una pelea de verdad: reiniciar con la pantalla de derrota y repetir; explicar que Lira es la que hay que proteger |
| Se cuelga el nivel | `Esc` abre la pausa y desde ahí se puede reiniciar |

## Ensayo

- Cronometrar el recorrido completo dos veces antes de la sustentación (la tabla de arriba suma 5 minutos).
- Ensayar los saltos F2 a F5 para no tener que buscar la tecla delante de todos.
- Dejar la escena en el estado inicial (Play parado, `Nivel1_v2` abierta) para empezar sin esperas.
