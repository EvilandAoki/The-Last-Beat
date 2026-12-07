# Diseño de combate · fase 2

Tabla de valores de todo lo que se programa en la fase 2 (tarea #42). Son los valores **de partida del nivel 1** de cada
habilidad: se ajustan jugando. Cada valor vive en un campo serializado o en un asset, no en la lógica, así que cambiarlo
no pide tocar código. Escala de referencia en `main`: soldado con 60 de vida, Embestida de 30 y Nota de 8.

Cada héroe tiene ataque básico y 2 habilidades en este nivel (la tercera, la definitiva, no entra).

## Héroes

| Quién | Ataque | Valores de partida | Cómo se juega |
|---|---|---|---|
| Aldren (caballero), 200 de vida | Combo, Giro con explosión y Embestida | Ya están en `main` | Lo controla el jugador |
| Lira (bardo) | Nota, Golpe de bajo, Pista de baile y la canción | Ya están en `main` | La IA decide; el jugador la protege |
| Brasa, 90 de vida | Chispa (básico) | 12 de daño, alcance 10 m, una cada 1,2 s, sin casteo | Dispara sola al enemigo más cercano |
| | Bola de fuego | Casteo 1,5 s, radio 3 m, 45 de daño, recarga 9 s | Marca el suelo mientras castea: se esquiva |
| | Cortina de fuego | Casteo 1 s, línea de 8 m durante 5 s; ralentiza y quema 8 por segundo durante 3 s; recarga 14 s | Frena al ejército; los enemigos la rodean |
| | Con la canción | Castea 40 % más rápido y con 30 % más de área | Proteger a Lira rinde |
| Gromm, 400 de vida | Golpe de compás (básico) | Cada dos tiempos de la canción, 15 de daño en 2,5 m; provoca 3 s | Si Lira calla, no pega |
| | Temblor | Aturde 1,5 s en 4 m, recarga 10 s | Da una ventana para que Aldren pegue |
| | Muro de roca | Muro de 5 m durante 5 s que frena enemigos y flechas, recarga 14 s | Tapa la línea de las flechas y la Orden de silencio |
| | Con la canción | El aturdimiento dura 0,5 s más y el muro 2 s más | |

## Enemigos y jefe

| Quién | Ataque | Valores de partida | Cómo se responde |
|---|---|---|---|
| Soldado, 60 de vida | Golpe de cimitarra | Ya está en `main` (aviso de 0,6 s) | Esquivar el disco rojo |
| Arquero, 40 de vida | Flecha apuntada | Apunta 0,8 s con una línea, 12 de daño, alcance 14 m; huye si un héroe se acerca a 4 m | Salir de la línea o taparla con el muro de Gromm; perseguirlo |
| | Lluvia de flechas | Círculo de 2,5 m bajo su blanco, cae a los 1,2 s, 14 de daño, recarga 9 s | Salir del círculo |
| Bruto, 180 de vida | Mazazo | Círculo de 3,5 m (el tamaño del efecto de Kevin), aviso de 1,2 s, 25 de daño, empuja y corta canción y hechizos; 1,2 s de recuperación; no se tambalea con golpes pesados | Alejarse; pegarle en la recuperación |
| | Arremetida | Línea de aviso de 1 s, corre 10 m, 20 de daño; si choca con un muro queda aturdido 2 s; recarga 8 s | Apartarse de la línea o ponerle un muro |
| Varkas (1.500 de vida), fase 1 | Barrido | Media luna de 4,5 m, 16 de daño, aviso de 0,9 s | Salir del arco o rodearlo |
| | Lanzada | Línea de 9 m hacia Lira, 18 de daño, aviso de 1 s; queda clavado 1,5 s | Apartar a Lira; pegarle mientras está clavado |
| Varkas, fase 2 (a media vida) | Orden de silencio | Anillo que crece hasta 9 m en 1,5 s; corta canción y hechizos y Lira no canta durante 6 s (un corte normal son 4 s) | Muro de roca entre él y ellos, o salir del anillo |
| | Salto | Círculo de 3 m sobre Lira o Brasa, 22 de daño, aviso de 1,2 s | Salir del círculo |

Toda forma de aviso es roja y se llena durante el tiempo de aviso (componente A1 de la línea B).

## Efectos de estado (tarea #50)

| Estado | Efecto | Límites |
|---|---|---|
| Aturdido | No se mueve ni ataca ni lanza habilidades | Tope de 4 s; una duración nueva solo reemplaza a la actual si es mayor |
| Ralentizado | Velocidad multiplicada por (1 − fracción) | Tope de 6 s; manda la ralentización más fuerte; nunca baja del 20 % de la velocidad |
| Quemado | Daño por segundo en tics de 0,5 s, **sin cortar la canción ni el casteo** | Tope de 6 s; manda el daño más alto |
| Provocado | Solo puede ir por quien lo provocó | Tope de 5 s; se cancela si el objetivo cae |

## Pista de baile y aliados heridos

La Pista de baile de la bardo cura **a todo el grupo que esté dentro**: caballero, Lira, Brasa y Gromm (4 de vida por segundo en 3,5 m durante 6 s).
Al abrirse, Brasa y Gromm deciden **una vez** si entran, según su vida: con menos de **40 %** entran siempre, entre **40 y 80 %** con **60 %** de
probabilidad y con más de **80 %** no entran. Los tres números están en el rol (`healFloorSureBelow`, `healFloorChanceBelow`, `healFloorIgnoreAbove`).
Entrar tiene prioridad sobre seguir al caballero, pero no sobre huir de un enemigo cerca ni sobre castear. Solo van si la pista cae dentro de su correa.

## Si cae un héroe

| Quién cae | Resultado |
|---|---|
| Aldren o Lira | **Derrota** del nivel (como hoy) |
| Brasa | **Queda fuera de combate**: sale de la pelea y el nivel sigue |
| Gromm | **Queda fuera de combate** (como hoy con el tanque provisional): avisa y el nivel sigue |

Decisión de Sebastian para #42: Brasa no pierde el nivel, para que la dificultad dependa de proteger a Lira y no de
cuidar a cuatro personajes a la vez.

## Ajuste por simulación (5 de diciembre)

Varkas tiene **1.500 de vida**, espera **2 s** entre un ataque y el siguiente y sus daños son los de la tabla de arriba; **Lira tiene 110 de vida** (antes 80).
Con los valores de partida la pelea duraba unos 18 s y la perdía el grupo siempre porque caía Lira. El detalle, las cinco configuraciones probadas y cómo repetir
la simulación están en `docs/BALANCE.md`. Son valores de partida para las pruebas con personas (#67).

