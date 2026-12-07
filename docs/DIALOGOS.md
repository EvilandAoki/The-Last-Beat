# Capítulo 1 · El silencio de Retumbar

Guion del capítulo 1 en el juego (tareas **#39**, **#40** y **#122**), a partir de «El Último Compás: guion del capítulo 1» de
Kevin. Nombre interno del nivel: *El rescate del pueblo demonio* (no sale en pantalla porque adelanta el giro).

El sistema de diálogos (#59) lee este archivo: menú *The Last Beat > Diálogos > Importar docs/DIALOGOS.md*. Si cambias un
nombre o una línea, edítalo aquí y vuelve a importar. Los letreros (tabla del final) se ponen en el nivel con
*The Last Beat > Diálogos > Letreros del guion en Nivel1_v2*.

Formato que lee el importador: cada escena es un título `## id · Título`, una línea `Cuándo:` y una tabla
`| Quién | Línea |`. "Quién" tiene que ser uno de los personajes de la tabla de abajo. Reglas: máximo 8 líneas por escena
y 120 caracteres por línea (lo que cabe en la caja de diálogo). Lo que pasa en mitad de una pelea va como letrero y no
como diálogo, porque el diálogo pausa el juego.

## Personajes

Nombres confirmados por el equipo el 5 de diciembre de 2026 (#39). El pueblo se llama **Retumbar**. Si algún día se
cambia un nombre, basta con reemplazarlo en este archivo y volver a importar.

| Personaje | Nombre | Cómo habla | Retrato |
|---|---|---|---|
| Caballero azul | **Aldren** | Sobrio, de frases cortas. Protege antes de opinar | Caballero |
| Bardo | **Lira** | Alegre y terca. Usa palabras de música: compás, canción, sonar | Bardo |
| Bruja de fuego | **Brasa** | Seca y sarcástica, para tapar el miedo a su fuego | Bruja |
| Demonio tanque | **Gromm** | Pocas palabras y pesadas. Habla de deuda y de orden | DemonioTanque |
| Teniente corrupto | **Varkas** | Arrogante. Habla de ley y de tierras, nunca de su gente | Teniente |
| Aldeana del pueblo | **Aldeana** | Asustada pero digna. Habla por todo el pueblo | Habitante |

Temas: no aparecen religión, política real, drogas ni sexo (riesgo de la rúbrica señalado en el documento de diseño). Los
enemigos son «soldados del rey» o «el ejército», nunca «demonios» a secas.

Lo que el jugador debe tener claro al terminar: la música es la magia del mundo y el silencio es el arma del rey; los
demonios no son el enemigo, sino un mando corrupto que usa el Silencio como excusa para quedarse con tierras; Lira es el
blanco del ejército; y Gromm se une por una deuda, pero todavía cree que el rey no sabe lo que hacen en su nombre.

## Prólogo en historieta

Escena `Prologo` entre el menú y `Nivel1_v2`, hecha por Kevin en #123: seis viñetas de `Art/UI/Prologo` a pantalla
completa, narradas por Lira. La canción pierde una capa por viñeta (lo dice la línea «Cuándo» de cada una) y la última
queda en silencio. Espacio o Enter pasan de viñeta y Esc salta la historieta. El `epilogo` sale en la escena `Epilogo`,
al pulsar Continuar en la pantalla de victoria. Las dos escenas se arman con *The Last Beat > Historieta > Crear prólogo y
epílogo*, que también importa este archivo.

## prologo_1 · El mundo sonaba

Cuándo: prólogo, viñeta 1 (escena Prologo, antes del nivel). Suena la canción completa.

| Quién | Línea |
|---|---|
| Lira | Me llamo Lira y soy bardo. Les voy a contar cómo empezó a apagarse el mundo. |
| Lira | Antes, cada pueblo tenía su propio compás. De ese compás salían su magia… y sus fiestas. |

## prologo_2 · El Gran Silencio

Cuándo: prólogo, viñeta 2. Se va la batería.

| Quién | Línea |
|---|---|
| Lira | Hasta que el Rey Demonio decidió que el problema era el ruido: demasiados compases chocando. |
| Lira | Su solución fue el Gran Silencio. Un solo compás para todo el mundo: el suyo. |

## prologo_3 · La última que recuerda

Cuándo: prólogo, viñeta 3. Se va el bajo; quedan el laúd y la melodía.

| Quién | Línea |
|---|---|
| Lira | Su ejército llegó a la escuela donde aprendí los ritmos antiguos. En una noche quedó muda. |
| Lira | Yo escapé con lo único que no pudieron apagar: mi laúd y mi memoria. |

## prologo_4 · El caballero sin reino

Cuándo: prólogo, viñeta 4. Siguen el laúd y la melodía.

| Quién | Línea |
|---|---|
| Lira | En el camino encontré a Aldren. Su reino pactó con un general del rey para salvarse. |
| Lira | Él prefirió quedarse sin reino. Habla poco y pega fuerte; yo hablo por los dos. |

## prologo_5 · La bruja y su fuego

Cuándo: prólogo, viñeta 5. Se va la melodía; queda solo el laúd.

| Quién | Línea |
|---|---|
| Lira | Después apareció Brasa, una bruja que viaja sola porque le teme a su propio fuego. |
| Lira | Le prometí que conmigo iba a tener música. No supo decir que no. |

## prologo_6 · El pueblo que no se oía

Cuándo: prólogo, viñeta 6. El laúd se apaga y entra el viento; después carga el nivel.

| Quién | Línea |
|---|---|
| Lira | Llevábamos días huyendo del silencio cuando llegamos a Retumbar, un pueblo con mercado. |
| Lira | Los mercados se oyen desde lejos. Este no. |

## llegada · Llegada al pueblo

Cuándo: paso 1, al llegar a la puerta del pueblo (zona A, disparador `T_Puerta`), bajo los estandartes del rey.

| Quién | Línea |
|---|---|
| Lira | Escuchen… ¿nada? Ni un pájaro, ni una puerta. |
| Aldren | Estandartes con la corona en las torres. El ejército del rey llegó antes que nosotros. |
| Brasa | Huele a ceniza vieja. No me gusta. |
| Lira | Un pueblo sin música es un pueblo sin magia. Alguien le apagó el compás. |
| Aldren | No podemos contra un ejército. Entramos, miramos y salimos. |
| Lira | Si adentro queda alguien, queda una canción. Yo entro. |
| Aldren | …Detrás de mí, entonces. |
| Lira | Mientras yo cante, ustedes pegan más fuerte. ¡Que no me toquen, o se corta la canción! |

## mercado_fin · Después del mercado

Cuándo: paso 2, al caer la última horda del mercado (zona B).

| Quién | Línea |
|---|---|
| Aldren | Soldados rasos, y peleaban por un mercado vacío. ¿Dónde está la gente? |
| Lira | ¿Los oyeron? Gritaban: ¡a la cantante! Venían todos por mí. |
| Aldren | Tienen orden de callarte. Por eso no te separas de mí. |
| Brasa | Encantador. Vine por la música y terminé de escolta. |
| Lira | La calle sube hacia la plaza. Si alguien se quedó en el pueblo, está por allá. |

## descubrimiento · Los escondidos

Cuándo: paso 3, desvío opcional: al llegar al granero del barrio en ruinas (zona C, disparador `T_Refugio`). Quien lo
encuentra recibe la ayuda de los aldeanos en el patio del pozo (#124); quien no, se entera del giro con `revelacion`.

| Quién | Línea |
|---|---|
| Aldren | Salgan. No vamos a hacerles daño. |
| Aldeana | ¿Ustedes no vienen con el ejército? |
| Lira | Son demonios… y los soldados que nos atacan llevan la corona del rey. |
| Aldren | El ejército del rey está atacando a su propia gente. |
| Aldeana | El teniente Varkas quiere estas tierras. Nos quitó la música y, sin ella, las fuerzas. |
| Brasa | Entonces aquí los monstruos son otros. |
| Aldeana | Solo Gromm sigue de pie, en la plaza. Si van a ayudarlo, entretenemos a los soldados del patio. |
| Aldren | Háganlo. Ya miramos suficiente. |

## aldeanos_despedida · Sin fuerzas

Cuándo: paso 4, solo si el grupo pasó por el granero y se quedó a rematar a los soldados del patio del pozo (#124).

| Quién | Línea |
|---|---|
| Aldeana | Gracias por quedarse. Solos no aguantábamos ni un golpe más. |
| Lira | Ustedes nos abrieron el paso. Era lo justo. |
| Aldeana | No nos quedan fuerzas para seguirlos. Volvemos al granero a esperar. |
| Aldeana | Pero Gromm sigue solo en la plaza. Por favor, ayúdenlo. |
| Aldren | Lo haremos. Cierren bien las puertas. |

## puente · Golpes al otro lado

Cuándo: paso 4, al llegar al puente (disparador `T_Puente`), cuando ya se oyen los golpes de Gromm desde la plaza.

| Quién | Línea |
|---|---|
| Lira | Shh. ¿Lo oyen? Pum… pum… pum. ¡Alguien lleva el compás! |
| Aldren | No es un tambor. Son golpes: alguien pelea al otro lado del puente. |
| Brasa | Uno solo contra todos esos. O es muy valiente o está loco. |
| Lira | Es lo primero que suena en este pueblo. ¡Corran, antes de que se apague! |

## revelacion · El demonio de la plaza

Cuándo: paso 5, al terminar el rescate en la plaza (zona F), solo si el grupo no pasó por el granero; va justo antes de
`union_tanque`.

| Quién | Línea |
|---|---|
| Lira | Es un demonio… y los soldados que lo atacaban llevan la corona del rey. |
| Aldren | El ejército del rey está atacando a su propia gente. |
| Gromm | Su gente somos nosotros. Retumbar siempre fue del rey… hasta que llegó el teniente Varkas. |
| Gromm | Quiere estas tierras. Nos quitó la música y, sin ella, las fuerzas. Los demás se esconden en el granero. |
| Brasa | Entonces aquí los monstruos son otros. |

## union_tanque · Se une Gromm

Cuándo: paso 5, cuando el grupo termina de ayudar al demonio que defiende la plaza (zona F).

| Quién | Línea |
|---|---|
| Gromm | ¿Ustedes… pelearon por nosotros? ¿Por demonios? |
| Lira | Peleamos por quien se queda sin canción. Y tus golpes eran lo único que sonaba aquí. |
| Gromm | No era música. Era terquedad. |
| Lira | Casi lo mismo. |
| Gromm | El rey prometió un mundo en orden, y yo le creí. Esto no es orden. |
| Aldren | Puedes seguir defendiendo la plaza solo… o con nosotros. |
| Gromm | Mis puños son suyos. Yo cubro a la cantante y a la del fuego. |
| Brasa | Me llamo Brasa. No necesito que me cubran… pero gracias. |

## teniente · Sale Varkas

Cuándo: paso 6, cuando el teniente corrupto sale del ayuntamiento, antes de la pelea.

| Quién | Línea |
|---|---|
| Varkas | ¿Un caballero sin reino, una bruja asustada y una cantante? ¿Eso viene a quitarme este pueblo? |
| Aldren | Venimos a quitarte la excusa. |
| Varkas | El Silencio es la ley del rey. Y la ley dice que estas tierras son mías. |
| Gromm | Estas tierras tienen dueños. Y te están mirando. |
| Varkas | Y por la cantante que busca el rey, a mí me van a hacer general. |
| Lira | Esta cantante no se calla. ¡Gromm, márcame el compás! |

## teniente_cae · Cae Varkas

Cuándo: paso 6, al caer el teniente (`Varkas.Defeated`), antes de que la cámara vaya a la tarima.

| Quién | Línea |
|---|---|
| Varkas | ¿Creen que al rey le importa este pueblo? Ni sabe que existe… |
| Gromm | Entonces va a oírnos. |

## cierre · Vuelve la música

Cuándo: paso 7, cuando la música vuelve y los habitantes salen a la plaza.

| Quién | Línea |
|---|---|
| Lira | ¿Lo oyen? ¡El pueblo vuelve a sonar! |
| Aldeana | Nuestra música… volvió. |
| Gromm | Le debo la vida a mi pueblo… y a ustedes. Desde hoy, mi deuda camina a su lado. |
| Gromm | Y cuando lleguemos al rey, va a saber lo que hacen en su nombre. |
| Aldren | ¿Y si ya lo sabe? |
| Gromm | Entonces que me lo diga a la cara. |
| Aldren | Bienvenido, Gromm. Hay más pueblos en silencio. |
| Lira | Y cada uno va a sonar más fuerte que el anterior. |

## epilogo · Un pueblo ya suena

Cuándo: epílogo (escena Epilogo), al pulsar Continuar en la pantalla de victoria. Suena el tema del pueblo liberado.

| Quién | Línea |
|---|---|
| Lira | Un pueblo ya suena. Faltan todos los demás. |

## Letreros del nivel

Lo que pasa en mitad de una pelea va como letrero (no pausa el juego). Van en el orden en que salen en el nivel. Los pone
el menú *Letreros del guion en Nivel1_v2*. Los dos del granero solo salen si el grupo pasó por él (#124).

| Dónde está | Texto |
|---|---|
| `LevelFlow.introMessage` | Capítulo 1 · El silencio de Retumbar |
| `LevelFlow.combatMessage` | ¡Defiende la canción de Lira! |
| `Ola_Mercado`, horda 1 | ¡Soldados del rey en el mercado! |
| `Ola_Mercado`, horda 2 | ¡Arqueros! Ve por ellos antes de que apunten a Lira |
| `Ola_Mercado`, horda 3 | Soldado: ¡Es la cantante! ¡Que no cante! |
| `Nivel1Director.mercadoClearedText` | Sigue la calle hacia la plaza |
| `Ola_Patio_Soldados` | ¡Emboscada en el patio del pozo! |
| `Nivel1Director.brutosText` | ¡Rompen la puerta del patio lateral! |
| `Ola_Patio_Brutos` | ¡Brutos! Que no lleguen a Lira |
| `Nivel1Director.aldeanosHoldText` | Los aldeanos de Retumbar entretienen a parte del ejército |
| `Nivel1Director.bridgeFreeText` | Puente libre. Puedes cruzar o ayudar a los aldeanos |
| `Nivel1Director.rescateText` | ¡Un demonio pelea solo contra el ejército! |
| `Ola_Rescate_Tanque` | ¡Defiendan al demonio de la plaza! |
| `Ola_Rescate_Refuerzos` | ¡Más soldados por los callejones! |
| `Ola_Teniente_Adds`, horda 1 | Varkas: ¡Soldados, a la cantante! |
| `Ola_Teniente_Adds`, horda 2 | Varkas: ¡Todos sobre ella! |
| Cambio de fase de Varkas | Varkas: ¡Basta de ruido! |
| `Nivel1Director.finaleText` | Retumbar vuelve a sonar |
| `Nivel1Director.tankFellText` | Gromm cayó, pero sigue respirando |
| `LevelFlow.knightDownMessage` | Aldren cayó |
| `LevelFlow.bardDownMessage` | Lira cayó: la música se apagó |

`Ola_Rescate_Tanque` no nombra a Gromm: quien no pasó por el granero todavía no sabe cómo se llama. Los textos de respaldo
del director (`refugioText1`, `refugioText2`, `tankJoinsText`, `lieutenantText` y `debtText`) solo salen si falta la escena
de diálogo.
