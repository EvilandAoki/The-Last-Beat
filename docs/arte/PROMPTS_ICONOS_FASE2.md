# Íconos de las habilidades de Brasa y Gromm (fase 2)

Los necesita el HUD del grupo (#64). Mismo estilo que los de `Assets/_Project/Art/UI/Icons` (ver `docs/ARTE_PACK.md`): **256 × 256**, marco de
bronce, una escena pequeña que muestra qué hace la habilidad, vista desde arriba o de tres cuartos como los del caballero. El color de fondo indica el
héroe: **naranja y brasa** para Brasa y **tierra ocre** para Gromm. Sin texto dentro de la imagen.

Cada uno se entrega **dos veces**: con marco de bronce (`hab_*.png`) y sin marco en `SinMarco/` (`hab_*.png` con el mismo nombre). Se dejan en
`Assets/_Project/Art/UI/Icons/` (extensión en minúscula, van a Git LFS) y se asignan con *The Last Beat > Fase 2 > 8. Asignar íconos de Brasa y Gromm*.
La bruja y el demonio tanque son los de `Art/ConceptArt/Bruja.png` y `DemonioTanque.png`.

## Prompt base (se pega antes de cada uno)

> Icono de habilidad de videojuego, 256x256, estilo anime de colores planos con sombreado suave y atardecer cálido, el mismo del arte del juego
> «El Último Compás». Marco cuadrado de bronce con esquinas redondeadas. Una escena pequeña y clara, legible a 64 píxeles, con un solo punto de
> interés, sin texto ni letras. Fondo con degradado del color indicado.

## Los cinco

| Archivo | Habilidad | Fondo | Qué muestra |
|---|---|---|---|
| `hab_chispa.png` | **Chispa** (básico de Brasa) | naranja | Una pequeña bola de fuego dorada saliendo de la punta de un báculo, con una estela corta y chispas; un demonio soldado al fondo recibiéndola |
| `hab_bola_de_fuego.png` | **Bola de fuego** | rojo brasa | Vista desde arriba: un círculo rojo marcado en el suelo, una gran bola de fuego en arco hacia él y varios demonios dentro del círculo |
| `hab_cortina_de_fuego.png` | **Cortina de fuego** | naranja oscuro | Una larga línea de llamas cruzando de lado a lado; dos demonios atravesándola, ralentizados y con llamitas sobre ellos |
| `hab_temblor.png` | **Temblor** (Gromm) | tierra ocre | Vista de tres cuartos: el demonio tanque golpeando el suelo con los dos puños, grietas que salen en círculo y estrellitas amarillas sobre los demonios aturdidos |
| `hab_muro_de_roca.png` | **Muro de roca** | tierra ocre y gris | Un muro de roca saliendo del suelo con polvo, entre el demonio tanque y una flecha que choca contra él |

## Después de recibirlos

1. Copiar los PNG (con y sin marco) a `Assets/_Project/Art/UI/Icons/` y `Icons/SinMarco/`. Unity los importa como Sprite por el importador del pack.
2. Menú *The Last Beat > Fase 2 > 8. Asignar íconos de Brasa y Gromm*.
3. Anotar la procedencia en `CREDITS.md` (herramienta y licencia).

# Íconos de estado sobre la cabeza (aturdido, ralentizado, quemado y provocado)

Salen sobre la cabeza de quien tiene el estado (enemigos y héroes), así que tienen que leerse **a 64 píxeles y de un vistazo**, y no
confundirse entre sí. Hoy el juego los dibuja por código (estrellas, copo, llama y «!»); si se entregan los PNG, **el código los usa solo**.

- **Tamaño y formato:** 256 × 256, PNG con **fondo transparente**, sin marco ni texto. Un solo símbolo grande y centrado, con contorno oscuro
  grueso para que se lea sobre el empedrado y el pasto. Estilo plano del arte del juego, colores saturados.
- **Dónde se dejan:** `Assets/_Project/Resources/Estados/` (extensión en minúscula, van a Git LFS). **No hay que asignar nada en Unity**: el juego busca el
  archivo por nombre al empezar.
- **Prompt base:** «Icono de estado de videojuego, 256x256, fondo transparente, un solo símbolo grande y centrado con contorno oscuro grueso, estilo
  anime de colores planos y saturados, el del juego "El Último Compás". Legible a 64 píxeles. Sin texto ni letras.»

| Archivo | Estado | Colores | Qué muestra |
|---|---|---|---|
| `estado_aturdido.png` | **Aturdido** (Temblor de Gromm, choque del bruto) | amarillo | Tres estrellas amarillas en círculo, como las de un dibujo animado cuando alguien se marea. Es la que más se ve, la que más se confundía |
| `estado_ralentizado.png` | **Ralentizado** (Cortina de fuego) | azul hielo | Un copo de nieve de seis puntas, simple y grande |
| `estado_quemado.png` | **Quemado** (Cortina de fuego) | naranja y amarillo | Una llama con el centro amarillo |
| `estado_provocado.png` | **Provocado** (golpe de compás de Gromm) | rojo | Un signo de exclamación rojo grande. Si Gromm está en la escena, su marca ocre ya lo representa y este no se dibuja |

Tras recibirlos: copiarlos a `Assets/_Project/Resources/Estados/`, abrir el nivel y aturdir enemigos con el Temblor de Gromm. Anotar la procedencia en `CREDITS.md`.
