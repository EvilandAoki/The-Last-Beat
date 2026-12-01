# Créditos

## Audio

Toda la música, el ambiente y los efectos de sonido son originales del equipo, sin samples ni grabaciones de
terceros. Salvo los de la última fila de la tabla, están sintetizados por código con los generadores de [`Tools/Audio/`](Tools/Audio/README.md).

| Archivos | Tarea | Autor | Licencia |
|---|---|---|---|
| `Assets/_Project/Audio/Music/Bardo_Cancion_*.ogg` | #29 | Equipo The Last Beat (línea C) | Original del proyecto |
| `Assets/_Project/Audio/Music/Combate_*.ogg`, `Ambiente_Pueblo.ogg` | #30 | Equipo The Last Beat (línea C) | Original del proyecto |
| `Assets/_Project/Audio/Music/Jefe.ogg`, `Pueblo_Liberado.ogg` | #61 | Equipo The Last Beat (línea C) | Original del proyecto |
| `Assets/_Project/Audio/SFX/*.wav` | #31 | Equipo The Last Beat (línea C) | Original del proyecto |
| `Assets/_Project/Audio/SFX/Bruto_*`, `Teniente_*`, `Fuego_*`, `Tierra_*`, `Flecha_*`, `Demonio_Grunido_*`, `UI_Dialogo_*`, `UI_Objetivo_*`, `UI_Volver_*` (`.wav`) | #62 | Equipo The Last Beat (línea C), sintetizados por código (`Tools/Audio/sfx.py`) | Original del proyecto |
| `Assets/_Project/Audio/SFX/Bard_*`, `Hit_Note_*`, `BassDrop_*`, `DanceFloor_*`, `Heal_Tick`, `Footstep_*`, `UI_Click*`, `UI_Hover*`, `Ability_Ready`, `Buff_*`, `Dodge`, `Knight_Death`, `Soldier_*`, `Wave_*`, `Victory`, `Defeat` (`.wav`) | #31, #32 | Kevin Aristizabal (repositorio `kev405/The-Last-Beat`), sintetizados por código con ayuda de Claude (Anthropic) | Original del proyecto |

## Arte

| Archivos | Tarea | Origen |
|---|---|---|
| `Assets/_Project/Art/Models/Caballero/Caballero.fbx` y `Caballero_Color.jpg` | #22 | Modelo y textura generados con Tripo3D (plan de pago) a partir del concept art del equipo; esqueleto con el autorig de Mixamo (Adobe) |
| `Assets/_Project/Art/Models/Caballero/Espadon.fbx` y `Espadon_Color.jpg` | #22 | Generado con Tripo3D (plan de pago) desde el concept art del espadón |
| `Assets/_Project/Art/Models/Soldado/Soldado.fbx`, `Soldado_Color.jpg`, `Cimitarra.fbx` y `Cimitarra_Color.jpg` | #24 | Generados con Tripo3D (plan de pago) desde el concept art; esqueleto con el autorig de Mixamo (Adobe) |
| Animaciones de la Nota, el Golpe de bajo y la Pista de baile (`Art/Models/Bard/Clips/`), y texturas de `VFX/Bard/` | #26, #33 | Originales del equipo (Kevin Aristizabal): animadas en Blender y generadas por código |
| Materiales y texturas de `VFX/Knight/` | #33 | Originales del equipo (Kevin Aristizabal), generados por código |
| Reacciones al golpe del caballero (`Art/Models/Hero/Clips/`) | #25 | Animaciones de Mixamo (Adobe), tomadas del repositorio de Kevin |
| Animaciones del soldado | #27 | Las del caballero (`Hero.fbx`), por retargeting Humanoid |
| Animaciones del caballero (`Art/Models/Hero/Hero.fbx`) | #8, #25 | Originales del equipo, generadas con `Tools/Blender/build_hero.py` |
| `Assets/_Project/Art/UI/**`, `Assets/_Project/Art/Environment/Pueblo/**`, `docs/arte/portada_*` | Pack de arte | Originales del equipo, generados con `Tools/Art/*.py` a partir del concept art del equipo |
| `Assets/_Project/Art/UI/Icons/hab_golpe_de_bajo.png`, `hab_pista_de_baile.png` y sus versiones en `SinMarco/` | Pack de arte | Generados con IA (herramienta externa) a partir del concept art de la bardo y el caballero; recortados a esquinas redondeadas con transparencia por script |
| `Assets/_Project/Art/Fonts/Anton-Regular.ttf` | Pack de arte | Anton, The Anton Project Authors · SIL OFL 1.1 |
| `Assets/_Project/Art/Fonts/FiraSans-*.ttf` | Pack de arte | Fira Sans, The Mozilla Foundation y Telefonica S.A. · SIL OFL 1.1 |

Cuando se agregue audio o arte de terceros (por ejemplo, packs de Kenney o sonidos CC0 de Freesound), se anota
aquí con su autor, su enlace y su licencia.
