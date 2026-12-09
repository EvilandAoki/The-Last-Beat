# The Last Beat (El Último Compás)

Juego de acción con cámara cenital en Unity: un caballero, una bardo cuya canción potencia a sus aliados,
y hordas de demonios en un pueblo corrupto. Proyecto de equipo de 3 personas con dos entregas, para el curso
Desarrollo de Videojuegos de la Universidad del Valle.

![Combate en la plaza de Pueblo](docs/capturas/combate.jpg)

## Entrega final (v1.0)

**Capítulo 1 · El silencio de Retumbar.** Aldren, el caballero que controlas, protege a Lira, la bardo cuya canción
por capas es el corazón del combate. Los acompañan Brasa (bruja de fuego) y Gromm (demonio tanque, se une en la
plaza). Al final espera Varkas, el teniente corrupto.

Flujo: menú principal → prólogo (historieta de 6 viñetas) → nivel `Nivel1_v2` → victoria → epílogo.

- **Nivel:** llegada a la puerta, mercado (soldados y luego arqueros solos), desvío opcional al granero, patio del
  pozo (soldados y luego brutos solos), puente, y la plaza con el rescate de Gromm y el jefe.
- **Granero opcional, 3 caminos:** sin granero todo sigue normal; con granero las aldeanas trancan la puerta de
  los brutos y el puente se abre antes. Puedes cruzar o acercarte a ayudarlas (salen los brutos).
- **Enemigos:** soldado, arquero (dispara y huye; lluvia de flechas), bruto (embestida y mazazo) y Varkas
  (2 fases: silencio en anillo, barrido, lanzada y salto). Todos los ataques avisan en el suelo.
- **Compañeros con IA:** Lira canta y potencia; Brasa lanza fuego; Gromm golpea la tierra.
- **Diálogos** en el nivel (llegada, descubrimiento, puente) y música que cambia según lo que pase.
- **Audio:** música por capas que crece con el combate y se frena si golpean a la bardo; música del jefe; tema del
  pueblo liberado al final; sonido de aviso y de golpe para las habilidades de Brasa y Gromm.
- **Saltos de prueba** (solo en el editor o en una development build): `F1` inicio, `F2` mercado, `F3` patio,
  `F4` rescate de Gromm, `F5` Varkas.

Guías de la entrega (pruebas con personas, video y sustentación): [docs/entrega/](docs/entrega/).

## Primera entrega (v0.1)

En esta entrega se jugó el tramo del pueblo (escena `Pueblo`): menú principal, caballero con combo y habilidades,
bardo que canta y potencia, tres hordas de soldados en la plaza, y victoria o derrota con Reintentar y Menú.
La canción se corta si un demonio golpea a la bardo y toda la música se frena. Sigue disponible en la escena
`Assets/_Project/Scenes/Pueblo.unity` y en la etiqueta `v0.1`.

## Capturas

| | |
|---|---|
| ![Menú principal](docs/capturas/menu.jpg) | ![Prólogo en historieta](docs/capturas/prologo.jpg) |
| Menú principal. | El prólogo en historieta, narrado por Lira. |
| ![Llegada a Retumbar](docs/capturas/llegada.jpg) | ![Combate en el mercado](docs/capturas/combate.jpg) |
| La llegada: los estandartes del rey sobre la puerta de Retumbar. | Combate en el mercado contra los soldados del rey. |
| ![Varkas](docs/capturas/varkas.jpg) | ![El pueblo vuelve a sonar](docs/capturas/final.jpg) |
| Varkas sale del ayuntamiento y manda a sus soldados contra Lira. | El final: Retumbar recupera el color y las aldeanas celebran. |

Las capturas se sacan solas jugando el juego: `-executeMethod TheLastBeat.DebugTools.CapturasProbe.Run` (con pantalla, 1920 × 1080).

## Jugar sin Unity

1. Descarga `TheLastBeat-v1.0-windows.zip` de la sección [Releases](../../releases) del repositorio.
2. Descomprime la carpeta completa y abre `The Last Beat.exe` (Windows 10 u 11, 64 bits).

Como el ejecutable no está firmado, Windows puede mostrar un aviso azul la primera vez:
`Más información` y luego `Ejecutar de todas formas`.

## Controles

Verificados contra `Assets/_Project/Input/GameControls.inputactions`.

| Acción | Teclado y ratón | Mando |
|---|---|---|
| Mover | WASD o flechas | Stick izquierdo |
| Ataque débil (combo) | Clic izquierdo o `J` | Botón oeste (X en Xbox) |
| Ataque fuerte (combo) | `K` | Botón sur (A en Xbox) |
| Embestida | `Q` o clic derecho | Botón norte (Y en Xbox) |
| Giro con explosión | `E` | Botón este (B en Xbox) |
| Pausa (reanudar, opciones, menú) | `Esc` | Start |
| Avanzar un diálogo | `Espacio` o `Enter` | Botón sur (A en Xbox) |
| Saltar la historieta del prólogo | `Esc` | Start |

Lira (la bardo), Brasa y Gromm no se controlan: se mueven, esquivan y usan sus habilidades solos.
En la historieta, `Espacio` o `Enter` pasa a la siguiente viñeta.

## Requisitos

- **Unity 6000.3.28f1** (Unity 6.3), render pipeline **URP**.
- **Git** y **Git LFS** (los modelos, texturas y audio van por LFS).
- Una llave SSH asociada a tu cuenta de GitHub.

## Cómo empezar

```bash
git clone git@github.com:EvilandAoki/The-Last-Beat.git
cd The-Last-Beat
git lfs install
git lfs pull
```

Abre la carpeta con Unity Hub (**Add → Add project from disk**). Debe detectar la versión `6000.3.28f1` sola.
Si ves errores como `could not be imported because the format is unsupported`, falta `git lfs pull`.

Para jugar desde el editor abre `Assets/_Project/Scenes/MainMenu.unity` (primera escena de *Build Settings*) y dale
Play. El orden de escenas es `MainMenu`, `Prologo`, `Nivel1_v2`, `Epilogo` y `Pueblo` (el nivel de la v0.1).
Para probar el nivel por partes abre `Nivel1_v2.unity` y usa `F1` a `F5`.

## Estructura

```
Assets/_Project/
  Scripts/
    Core/        capas (GameLayers), IRespawnable
    Combat/      Health, DamageInfo, KnockbackReceiver
    Player/      PlayerController, PlayerCombat, PlayerInputReader
    Abilities/   AbilityData y las habilidades del caballero
    Companions/  BardCompanion (IA) y SongBuff (canción)
    Buffs/       BuffReceiver y BuffEffect (la potenciación de la canción)
    Enemies/     EnemySoldier (IA del soldado), EnemyPool, HeroTargets
    Level/       WaveData y WaveSpawner (hordas), LevelFlow y ZoneTrigger (flujo del nivel)
    Audio/       SfxPlayer y GameSfx (efectos), MusicLayerController (música por capas), AmbiencePlayer
    UI/          GameHud (vida, recargas y canción), mensajes del nivel, pantallas de fin y menú principal
    VFX/         Vfx (pool de partículas) y VfxLibrary
    Debug/       herramientas de prueba (TheLastBeat.DebugTools)
    Editor/      menús de configuración (The Last Beat > ...)
  Scenes/        MainMenu, Prologo, Nivel1_v2 (el nivel), Epilogo, Pueblo (nivel de la v0.1) y escenas Test_*; cada nivel con su NavMesh
  Prefabs/       Heroes/ (Knight, Bardo)  Enemies/ (Soldado)  UI/ (Hud)
  ScriptableObjects/  Abilities/  Buffs/  Waves/ (Hordas_Pueblo)
  Art/{Models,ConceptArt}   Audio/{Music,SFX} y MainMixer   Input/
  VFX/           Prefabs/  Materials/  Textures/  Resources/ (VfxLibrary)
Tools/Blender/     genera el héroe provisional (build_hero.py)
Tools/Audio/       genera la música y los efectos (ver Tools/Audio/README.md)
Tools/Planeacion/  scripts que crean issues, hitos y tablero en GitHub
docs/              guías del equipo y capturas
```

Convención: una carpeta por área dentro de `Scripts/` y el namespace `TheLastBeat.<Área>`.
Guías según tu línea de trabajo:
- Enemigos, hordas, flujo del nivel y escena principal: [docs/INTEGRACION.md](docs/INTEGRACION.md).
- Modelos, animaciones, audio e iconos: [docs/ARTE_Y_AUDIO.md](docs/ARTE_Y_AUDIO.md).

Los menús **The Last Beat > Pueblo, Enemigos, Nivel, Audio y Menús** montan en las escenas las piezas de la
línea B (soldado, pool, hordas, flujo del nivel, audio, menú y pantallas de fin) y son seguros de repetir.
**Pueblo > 2. Revisión final de la escena** comprueba que todo esté enlazado.

## Capas físicas

Se resuelven por nombre desde `Assets/_Project/Scripts/Core/GameLayers.cs`. Deben coincidir con
**Project Settings → Tags and Layers**.

| Capa | Uso |
|---|---|
| `Ground` | Suelo y obstáculos que bloquean cargas, proyectiles y línea de visión |
| `Player` | El caballero (héroe controlado por el jugador) |
| `Ally` | Compañeros controlados por IA (bardo, etc.) |
| `Enemy` | Demonios |
| `Projectile` | Proyectiles. Se usa en lugar de la capa `Hitbox` que mencionaba la tarea 3 |

## Equipo y tablero

Las tareas están como issues en GitHub, agrupadas en dos hitos (**Entrega 1** y **Entrega final**) y en el
tablero **El Último Compás** (pestaña *Projects* del repositorio). Reparto de la fase 2:

| Línea | Persona | Alcance |
|---|---|---|
| A | Sebastián (`EvilandAoki`) | Héroes, IA de los compañeros (Brasa, Gromm, Lira), jefe Varkas e integración |
| B | Alejandro (`alejandro9481`) | Enemigos (arquero, bruto, avisos de ataque), nivel `Nivel1_v2` y guion del capítulo, hordas mixtas y audio |
| C | Kevin (`kev405`) | Modelos 3D, animaciones, efectos visuales, interfaz (HUD, menú, minimapa), historieta del prólogo y epílogo |

Filtra los issues por etiqueta `linea-A`, `linea-B` o `linea-C`. El flujo de trabajo está en
[CONTRIBUTING.md](CONTRIBUTING.md).

## Créditos

- **Equipo:** Sebastian Rey (`EvilandAoki`), Kevin Aristizabal (`kev405`) y Alejandro Villamil (`alejandro9481`).
- **Música, ambiente y efectos de sonido:** originales del equipo, sintetizados por código con `Tools/Audio/`. Detalle y
  licencias en [CREDITS.md](CREDITS.md).
- **Concept art:** imágenes generadas con IA a partir de los diseños del equipo, en `Art/ConceptArt`.
- **Modelos y animaciones:** generados con Tripo3D y Mixamo, y ajustados o animados en Blender por el equipo.
  Autoría y licencias archivo por archivo en [CREDITS.md](CREDITS.md). `Tools/Blender/build_hero.py` genera el héroe
  provisional de la escena de pruebas.
- **Historieta del prólogo y epílogo, logo del menú:** imágenes generadas con IA a partir del concept art del equipo.
- **Tipografías:** Anton, Fira Sans y Gupter, con licencia SIL OFL 1.1.
- **Herramientas:** Unity 6 (URP, Input System, Cinemachine, AI Navigation, ProBuilder), Blender y Claude (Anthropic)
  como asistente de programación.

## Regenerar la planeación

Solo en un repositorio nuevo y sin issues. Detalles en `Tools/Planeacion/crear-planeacion.sh`
(Linux/macOS) y `Tools/Planeacion/crear-planeacion.ps1` (Windows).
