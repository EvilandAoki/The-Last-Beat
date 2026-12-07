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
| `Assets/_Project/Audio/SFX/Bard_*`, `Hit_Note_*`, `BassDrop_*`, `DanceFloor_*`, `Heal_Tick`, `Footstep_*`, `UI_Click*`, `UI_Hover*`, `Ability_Ready`, `Buff_*`, `Dodge`, `Knight_Death`, `Soldier_*`, `Wave_*`, `Victory`, `Defeat` (`.wav`) | #31, #32 | Kevin Aristizabal, sintetizados por código con ayuda de Claude (Anthropic) | Original del proyecto |

## Arte

| Archivos | Tarea | Origen |
|---|---|---|
| `Assets/_Project/Art/Models/Caballero/Caballero.fbx` y `Caballero_Color.jpg` | #22 | Modelo y textura generados con Tripo3D (plan de pago) a partir del concept art del equipo; esqueleto con el autorig de Mixamo (Adobe) |
| `Assets/_Project/Art/Models/Caballero/Espadon.fbx` y `Espadon_Color.jpg` | #22 | Generado con Tripo3D (plan de pago) desde el concept art del espadón |
| `Assets/_Project/Art/Models/Soldado/Soldado.fbx`, `Soldado_Color.jpg`, `Cimitarra.fbx` y `Cimitarra_Color.jpg` | #24 | Generados con Tripo3D (plan de pago) desde el concept art; esqueleto con el autorig de Mixamo (Adobe) |
| Animaciones de la Nota, el Golpe de bajo y la Pista de baile (`Art/Models/Bard/Clips/`), y texturas de `VFX/Bard/` | #26, #33 | Originales del equipo (Kevin Aristizabal): animadas en Blender y generadas por código |
| Materiales y texturas de `VFX/Knight/` | #33 | Originales del equipo (Kevin Aristizabal), generados por código |
| Animaciones del caballero (`Art/Models/Caballero/Clips/`) | #25 | Reposo, caminar, correr, el combo, las reacciones al golpe y la muerte son de Mixamo (Adobe). La Embestida, el Giro y su remate están animados en Blender por el equipo (Kevin Aristizabal) sobre ese mismo esqueleto |
| Animaciones del soldado | #27 | Las del caballero, por retargeting Humanoid. El tajo (`Art/Models/Soldado/Clips/Soldado@Attack.fbx`) es de Mixamo (Adobe) |
| `Assets/_Project/Art/Models/Bard/Bard.fbx`, `Laud.fbx` y sus texturas (`Textures/BardBody.jpg`, `Textures/BardLaud.jpg`) | #23 | Generados con Tripo3D (plan de pago) desde el concept art; esqueleto con el autorig de Mixamo (Adobe) |
| Bucle de tocar el laúd (`Art/Models/Bard/Clips/Bard@Play.fbx`) | #26 | Original del equipo (Kevin Aristizabal), animado en Blender |
| Héroe provisional de la escena de pruebas (`Art/Models/Hero/Hero.fbx`) | #8 | Original del equipo, generado con `Tools/Blender/build_hero.py` |
| `Assets/_Project/Art/UI/**`, `Assets/_Project/Art/Environment/Pueblo/**`, `docs/arte/portada_*` | Pack de arte | Originales del equipo, generados con `Tools/Art/*.py` a partir del concept art del equipo |
| `Assets/_Project/Art/UI/Icons/hab_golpe_de_bajo.png`, `hab_pista_de_baile.png` y sus versiones en `SinMarco/` | Pack de arte | Generados con IA (herramienta externa) a partir del concept art de la bardo y el caballero; recortados a esquinas redondeadas con transparencia por script |
| `Assets/_Project/Art/Fonts/Anton-Regular.ttf` | Pack de arte | Anton, The Anton Project Authors · SIL OFL 1.1 |
| `Assets/_Project/Art/Fonts/FiraSans-*.ttf` | Pack de arte | Fira Sans, The Mozilla Foundation y Telefonica S.A. · SIL OFL 1.1 |
| `Assets/_Project/Art/Fonts/Gupter-Bold.ttf` | Menú principal | Gupter, The Gupter Project Authors · SIL OFL 1.1 |
| `Assets/_Project/Art/UI/Menu/logo_menu.png` y `marco_boton.png` | Menú principal | Logo y marco de los botones, generados con IA (modelo de imagen GPT Image, a través de Higgsfield) siguiendo el diseño del menú hecho por el equipo |
| `Assets/_Project/Art/UI/Menu/estrella_menu.png`, `linea_pie.png` y `brillo_boton.png` | Menú principal | Originales del equipo, generados con `Tools/Art/menu_ornaments.py` |
| `Assets/_Project/Art/Models/Arquero/Arquero.fbx`, `Arco.fbx`, `Carcaj.fbx` y sus texturas `*_Color.jpg` | #44 | Generados con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto del arquero con el autorig de Mixamo (Adobe) |
| Animaciones del arquero (`Art/Models/Arquero/Clips/`) | #46 | `Run`, `Retreat` y `Death` son de Mixamo (Adobe). `Shoot` y `SkyShot` parten de clips de Mixamo, ajustados en Blender a los tiempos de la tabla de combate, e `Idle` está hecho en Blender. La reacción al golpe es la del caballero, por retargeting Humanoid |
| `Assets/_Project/Art/Models/Arquero/Flecha.fbx` y `Flecha_Color.png` | #47 | Originales del equipo, generados por código en Blender |
| `Assets/_Project/VFX/Arquero/**` y `Assets/_Project/Art/Models/Arquero/FlechaClavada.fbx` | #116 | Originales del equipo, generados por código |
| `Assets/_Project/Art/Models/Bruto/Bruto.fbx`, `Maza.fbx` y sus texturas `*_Color.jpg` | #44 | Generados con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto del bruto con el autorig de Mixamo (Adobe), con los pesos de la cabeza corregidos en Blender |
| Animaciones del bruto (`Art/Models/Bruto/Clips/`) | #46 | `Idle`, `Walk`, `Run`, `Hit` y `Death` parten de clips de Mixamo (Adobe), con el brazo de la maza rehecho en Blender. `Charge` es la carrera de Mixamo, acelerada e inclinada en Blender. `Smash`, `ChargeWindup`, `Crash` y `Stunned` están hechos en Blender siguiendo los videos de referencia del equipo |
| `Assets/_Project/VFX/Bruto/**` | #116 | Originales del equipo, generados por código |
| `Assets/_Project/Art/Models/Varkas/Varkas.fbx`, `Alabarda.fbx` y sus texturas `*_Color.jpg` | #44 | Generados con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto de Varkas con el autorig de Mixamo (Adobe), con los codos recolocados y los pesos de los brazos rehechos en Blender. La capa (malla, huesos y textura `Capa_Color.jpg`) es original del equipo, hecha por código en Blender |
| Animaciones de Varkas (`Art/Models/Varkas/Clips/`) | #46 | `Idle`, `Walk`, `Run`, `Hit`, `Hit2` y `Death` parten de clips de Mixamo (Adobe), con el brazo de la alabarda rehecho en Blender. `Sweep`, `LungeWindup`, `Lunge`, `LungePlant`, `Stuck`, `LungeRecover`, `Silence`, `Leap` y `PhaseChange` están hechos en Blender siguiendo los videos de referencia del equipo. El movimiento de la capa de todos los clips es una simulación propia hecha en Blender |
| `Assets/_Project/VFX/Varkas/**` | #116 | Originales del equipo, generados por código |
| `Assets/_Project/Art/Models/Brasa/Brasa.fbx`, `Baculo.fbx` y sus texturas `*_Color.jpg` | #43 | Generados con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto de Brasa con el autorig de Mixamo (Adobe), con los codos recolocados y los pesos de los brazos rehechos en Blender. El sombrero se separó de la cabeza y se añadieron los huesos del sombrero, el báculo, las mangas y la falda |
| Animaciones de Brasa (`Art/Models/Brasa/Clips/`) | #46 | `Walk`, `Run`, `Hit` y `Death` parten de clips de Mixamo (Adobe), con los brazos rehechos en Blender. `Fireball` y `FireCurtain` son «Standing 2H Magic Attack 01» y «Standing 2H Magic Area Attack 02» de Mixamo, ajustados en Blender para que las manos y el báculo no atraviesen la bata ni el sombrero. `Idle` y `Spark` están hechos en Blender; `Spark`, siguiendo el video de referencia del equipo. El movimiento del sombrero, las mangas, la falda y el báculo de todos los clips es original del equipo |
| `Assets/_Project/VFX/Brasa/**` | #63 | Originales del equipo, generados por código |
| `Assets/_Project/Art/Models/Gromm/Gromm.fbx` y su textura `Gromm_Color.jpg` | #43 | Generado con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto con el autorig de Mixamo (Adobe), reparado en Blender: la cabeza como pieza aparte, las manos pesadas de nuevo y dos huesos añadidos para el taparrabos |
| Animaciones de Gromm (`Art/Models/Gromm/Clips/`) | #46 | `Idle`, `Walk`, `Hit`, `Death` y `Kneel` parten de clips de Mixamo (Adobe) leídos sobre el rig reparado; `Run` adapta el «Standing Run Forward» descargado para el bruto. `BeatStrike`, `Quake` y `RockWall` son originales del equipo, animados en Blender a partir de videos de referencia generados con Seedance (a través de Higgsfield) |
| `Assets/_Project/VFX/Gromm/**` | #63 | Originales del equipo, generados por código |
| `Assets/_Project/VFX/Estados/**` y los prefabs `VFX/Prefabs/VFX_Aturdido`, `VFX_Ralentizado` y `VFX_Silenciado` | #63 | Originales del equipo, generados por código |
| `Assets/_Project/Art/Models/Aldeana/Aldeana.fbx` y sus texturas `Aldeana_Color.jpg`, `Aldeana_Color_Verde.jpg` y `Aldeana_Color_Amarilla.jpg` | #45 | Generado con Tripo3D (modelo H3.1, a través de Higgsfield) a partir del concept art del equipo; esqueleto con el autorig de Mixamo (Adobe), reparado en Blender: los dedos fundidos en la mano y el pandero como pieza rígida. Las texturas verde y amarilla son la original recoloreada por el equipo siguiendo su concept art de variantes |
| Animaciones de la aldeana (`Art/Models/Aldeana/Clips/`) | #46 | Parten de clips de Mixamo (Adobe) leídos sobre el rig reparado: «Standing Idle», «Standing Walk Forward», «Standing Run Forward», «Terrified», «Push», «Cheering» (dos versiones) y «Clapping». En Blender se enderezaron el andar y la carrera y se les añadió el braceo, se sacaron las manos del vestido y de la cabeza, y las palmas se llevaron al compás. `Push`, con los pies plantados, es original del equipo a partir de una pose de «Push» |
| `Assets/_Project/Art/UI/Prologo/Prologo_1.png` a `Prologo_6.png` y `Epilogo.png` | #119 | Viñetas del prólogo y del epílogo, generadas con IA (modelo de imagen GPT Image, a través de Higgsfield) a partir de la portada y el concept art del equipo |

Cuando se agregue audio o arte de terceros (por ejemplo, packs de Kenney o sonidos CC0 de Freesound), se anota
aquí con su autor, su enlace y su licencia.
