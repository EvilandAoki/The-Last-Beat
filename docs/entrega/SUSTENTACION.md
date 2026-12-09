# Demo y sustentación (tarea #70)

Entrega final: **jueves 10/12/2026**. Duración y formato exactos: (confirmar con el curso).

## Orden y tiempos sugeridos (total ~15 min)

| Min | Bloque | Quién |
|---|---|---|
| 0–2 | Presentación: qué es el juego, el equipo y el reparto | Sebastián |
| 2–7 | Demo en vivo del capítulo (prólogo, mercado, granero o no, plaza y Varkas) | Quien juegue, mientras los otros comentan |
| 7–9 | Héroes, IA de los compañeros y jefe | Sebastián |
| 9–12 | Enemigos, nivel y audio | Alejandro |
| 12–14 | Modelos, animaciones, efectos e interfaz | Kevin |
| 14–15+ | Preguntas | Todos |

Para la demo usa los saltos `F1` a `F5` si falta tiempo (solo en editor o development build).

## La parte de Alejandro: puntos clave

- **Avisos de ataque:** todo golpe enemigo se anuncia en el suelo antes de caer. El jugador aprende, no adivina.
- **Arquero y bruto:** el arquero dispara y huye, con lluvia de flechas; el bruto embiste y da mazazo. Cada uno
  obliga a una respuesta distinta.
- **Hordas mixtas, «cada tipo se presenta solo»:** primero soldados, luego arqueros solos, luego brutos solos.
  Se aprende un enemigo por vez antes de mezclarlos.
- **Guion en el nivel con disparadores:** los diálogos (`llegada`, `descubrimiento`, `puente`) y los eventos salen de
  zonas por las que pasa el jugador; el director del nivel (`Nivel1Director`) los ordena.
- **Granero de 3 caminos:** sin granero todo normal; con granero, las aldeanas trancan la puerta de los brutos y el
  puente se abre antes; el jugador puede cruzar o ayudarlas.
- **Audio por capas:** la música crece con el combate y se frena si golpean a la bardo; música del jefe y tema del
  pueblo liberado. Los golpes de Gromm se oyen a lo lejos desde el puente.
- **Pruebas automáticas que juegan el nivel:** no son `[Test]` de Unity sino «sondas» en `Assets/_Project/Scripts/Debug/`
  que Unity corre en batchmode y juegan el nivel de verdad: `GuionProbe` (los tres caminos del granero, con los diálogos, hasta la
  victoria), `Nivel1V2Probe` (el nivel de punta a punta), `HordasProbe` (cada tipo de enemigo se presenta solo), `ArcherProbe` y
  `BruteProbe`. Cada una escribe su informe en `Logs/` y cuenta los errores de la consola (0 en la versión final).

## Plan B

- Si la build falla: abrir el video (`VIDEO.md`) y narrar encima. Si el PC del aula no tiene Unity, no se intenta
  abrir el proyecto.
- Si la build abre pero se traba: pausa (`Esc`), reinicia desde el menú o abre el video.
- Si falla el audio: juega igual y di lo que debería oírse; el video tiene el audio completo.

## Lista de chequeo del día

- [ ] `TheLastBeat-v1.0-windows.zip` descomprimido y **probado en el PC del aula** (o uno igual).
- [ ] Video descargado y probado **sin internet**.
- [ ] Cargadores, adaptador HDMI, mando y teclado de repuesto.
- [ ] Volumen y salida de audio comprobados.
- [ ] Notificaciones y antivirus en silencio. Aviso azul de Windows: `Más información` → `Ejecutar de todas formas`.
- [ ] Quién juega la demo y quién habla en cada parte, ensayado al menos una vez.
- [ ] Copia del repositorio y del zip en un USB.

## Preguntas probables

1. **¿Qué hace diferente al juego?** La canción de la bardo es el centro del combate: potencia al grupo y, si la
   golpean, la música se frena y se pierde la ventaja. Hay que protegerla.
2. **¿Cómo funciona la IA de los compañeros?** (Sebastián) Cada compañero usa estados y decide según enemigos y el
   héroe: sigue, ataca o huye, y usa sus habilidades solo. (confirmar el detalle con el código)
3. **¿Cómo evitan que los enemigos sean injustos?** Todos los ataques tienen aviso en el suelo; las hordas introducen
   un tipo por vez.
4. **¿Cómo está hecho el audio por capas?** Varias pistas con el mismo compás que suben o bajan de volumen según el
   combate (`MusicLayerController`); la música es original, sintetizada por código.
5. **¿Qué se hizo con IA?** Modelos con Tripo3D y animaciones con Mixamo, ajustadas en Blender; imágenes del
   prólogo con IA; asistente de programación Claude. Todo detallado en `CREDITS.md`.
6. **¿Cómo probaron el juego?** Con 3 personas de fuera (tarea #67); sus notas dieron ajustes en hordas, avisos y
   jefe. (confirmar resultados reales)
7. **¿Qué quedó fuera?** (confirmar con el equipo antes de la sustentación).
8. **¿Cómo se repartieron el trabajo y qué falló?** Tres líneas (A, B, C) con pocas dependencias, issues y tablero
   en GitHub; integración con ramas por tarea y revisión de PR. (confirmar la lección principal)
