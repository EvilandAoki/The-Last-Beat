# Guía de arte, animación y audio

Cómo están montados los personajes y dónde engancharse para cambiar un modelo, una animación, un efecto o un sonido.
Todo lo de aquí ya funciona en `main`; esta guía dice dónde engancharse sin tocar código.

## 1. Reglas de archivos

- Modelos en `Assets/_Project/Art/Models/<Nombre>/` (FBX, texturas y materiales juntos). Concept art en `Art/ConceptArt/`.
- Música en `Audio/Music/` y efectos en `Audio/SFX/`.
- **Extensiones en minúscula** (`.png`, `.jpg`, `.fbx`, `.wav`, `.ogg`): Git LFS solo reconoce esas, y un `.PNG` o `.JPEG`
  se subiría como archivo normal. Tras clonar: `git lfs install && git lfs pull`.
- Siempre commitea el `.meta` de cada archivo.

## 2. El caballero, la bardo y el soldado

Los tres están montados igual que los personajes de la sección 8: un **prefab de modelo** en `Prefabs/Modelos/` (el FBX con rig
Humanoid de Mixamo, su Animator, los materiales y el arma) anidado en su prefab de juego. Todo lo hace un menú, que se puede
repetir las veces que haga falta:

| Menú (The Last Beat > Arte) | Qué hace |
|---|---|
| **Caballero, bardo y soldado: montar los tres** | Los tres menús de montaje, en orden |
| **Caballero: montar el modelo** | Importa `Art/Models/Caballero/`, crea `Caballero.controller`, `Prefabs/Modelos/Caballero.prefab` y lo pone en `Prefabs/Heroes/Knight.prefab`; ajusta el combo y los tiempos del Giro y la Embestida; monta los efectos |
| **Caballero: montar solo los efectos** | Rehace los efectos de `Knight.prefab` |
| **Bardo: montar el modelo** | Importa `Art/Models/Bard/`, crea `Bard.controller`, `Prefabs/Modelos/Bardo.prefab` y lo pone en `Prefabs/Heroes/Bardo.prefab`; vuelve a conectar la Nota, las habilidades y sus efectos |
| **Soldado: montar el modelo** | Importa `Art/Models/Soldado/`, crea `Soldado.controller`, `Prefabs/Modelos/Soldado.prefab` y lo pone en `Prefabs/Enemies/Soldado.prefab` |
| **…: verlo en la escena de prueba Test_47_Personajes** | Pone el prefab de modelo en la fila de prueba con su pasarela de animaciones |

El caballero va primero: la bardo y el soldado reutilizan sus clips de reposo, caminar, correr, reacciones al golpe y muerte
(`Art/Models/Caballero/Clips/`) por retargeting Humanoid. Si cambias un FBX, una textura o un valor del prefab del que depende
la animación (la velocidad del `NavMeshAgent`, el `Windup Time` del soldado), vuelve a ejecutar el menú.

En los tres, **`CharacterAnimationBridge`** (en la raíz del prefab de juego) dispara la reacción al golpe según de dónde vino
(`Hit` + `HitType`: 0 de frente, 1 desde la derecha, 2 desde la izquierda), la muerte (`Die`) y reinicia el Animator al revivir.
Las reacciones van en la capa `Reacciones` (solo el tren superior).

### Caballero: `Prefabs/Modelos/Caballero.prefab`

| Estado de `Caballero.controller` | Cuándo | En bucle |
|---|---|---|
| `Idle` (mezcla reposo, caminar y correr) | parámetro `Speed`, de 0 a 1 | sí |
| `Attack1`, `Attack2`, `Attack3` | combo: **J** encadena los tres; **K** lanza `Attack3` directo, y en mitad del combo salta a él | no |
| `Charge` | Embestida (Q): estocada baja | no |
| `Spin` → `SpinFinish` | Giro (E): pose con el espadón extendido mientras el código rota el modelo, y remate clavándolo en el suelo | sí / no |
| `Die` | muerte | no |

- Los tres golpes salen de un solo clip (`Caballero@AttackCombo.fbx`), recortado al importar. Cada uno lleva el **Animation Event
  `OnHit`** en el instante del impacto: ahí es cuando `PlayerCombat` aplica el daño (lo recibe `CombatAnimationEvents`, en el
  modelo). Los instantes están en `KnightModelSetup` (`Attack1Hit`, `Attack2Hit`, `Attack3Hit`).
- Los estados de ataque van acelerados, así que cada golpe de `PlayerCombat` fija su `duration` (0,40 s, 0,42 s y 0,65 s).
  El menú conserva el daño y el empuje que ya tuviera el prefab.
- El espadón cuelga de `SwordSocket`, en la mano derecha. Si lo acomodas a mano en el prefab de modelo, el menú conserva el ajuste.

| Efecto (hijos de `Knight.prefab`) | Cuándo |
|---|---|
| `VFX_SpinArc` | media luna azul hija del modelo: gira con él durante el Giro |
| `VFX_SpinWave`, `VFX_SpinSparks` | anillo que se abre hasta el radio de la explosión y chispas, cuando remata el Giro |
| `VFX_ChargeDust`, `VFX_ChargeStreak` | polvo a sus pies y estela en la punta del espadón durante la Embestida |
| `VFX_BuffRing` | anillo dorado a sus pies mientras la canción lo potencia |

Los enciende `KnightAbilityVfx`, que solo escucha a `AbilityCaster.Cast` y `BuffReceiver.BuffChanged`. Las habilidades del
caballero tienen apagado `Pooled Effects` (los efectos genéricos del pool) para que no se vean los dos a la vez.

### Bardo: `Prefabs/Modelos/Bardo.prefab`

`Bard.controller` tiene cinco capas: base (reposo, caminar, correr y muerte), `Tocar` (el bucle del laúd, solo tren superior),
`Ataque` (la Nota, trigger `Note`, tren superior: dispara caminando), `Habilidades` (`BassDrop` y `DanceFloor`, cuerpo completo)
y `Reacciones`.

- `BardAnimator` escribe `Speed` (la velocidad del agente, en m/s), `Singing` y el peso de la capa `Tocar`: toca mientras canta,
  quieta o en movimiento.
- El laúd (`Laud.fbx`) cuelga de `LuteSocket`, en el pecho. **`LuteHandIK`** lo mueve con las manos durante la Nota y las
  habilidades (trayectorias de `BardLuteTracks`) y lleva las manos al laúd mientras toca. El sitio del laúd y de las marcas de
  las muñecas sale de las constantes de `BardModelSetup`: son las de la animación, no las cambies a mano.
- `BardBasicAttack` dispara el trigger `Note`, y **`AbilityAnimationBridge`** dispara `BassDrop` y `DanceFloor` cuando empieza cada
  habilidad. `BardActionMoments` lee el Animator y avisa del instante del efecto.
- El resplandor del laúd y los efectos de la Nota, el Golpe de bajo y la Pista de baile los monta `BardVfxSetup`.
- La cápsula de la raíz queda con el `MeshRenderer` apagado; el collider y los componentes de comportamiento no cambian.

### Soldado: `Prefabs/Modelos/Soldado.prefab`

Parámetros de `Soldado.controller`: `Speed` (0 a 1), `Attack`, `Stagger`, `Hit`, `HitType` y `Die`.

- El tajo (`Soldado@Attack.fbx`) se acelera para que cruce por delante del cuerpo justo al terminar `Windup Time`.
- `Stagger` es un tambaleo de cuerpo entero: lo dispara `EnemySoldier` cuando un golpe pesado le corta el ataque.
- La cimitarra cuelga de `CimitarraSocket`, en la mano derecha (se conserva si la acomodas a mano en el prefab de modelo).
- `Sink Delay` queda en 1,5 s: espera tendido a que termine la caída antes de hundirse.
- Las piezas de prueba (`Cuerpo`, `Cuerno_D`, `Cuerno_I`, `Frente`) dejan de dibujarse. `Bruto.prefab` y `Teniente.prefab` son
  variantes de `Soldado.prefab`, así que heredan el modelo.

## 3. Héroe provisional de pruebas

`Art/Models/Hero/` (`Hero.fbx`, `Hero.controller`) es el héroe de bloques de la escena `Test_Combo` (menú **The Last Beat > Hero**).
Ningún prefab del juego lo usa ya; el arquero toma de ahí su reacción al golpe solo si falta la del caballero.

## 4. Audio: ganchos listos

| Qué suena | Dónde engancharlo |
|---|---|
| Canción interrumpida | Ya lo reproduce `GameSfx` (tarea 32) desde `SongBuff.OnInterrupted`, con los clips `Cancion_Interrumpida_*`. **Deja vacío el campo `Interrupt Clip` de `SongInterruptFeedback`**: si se llena, el sonido se oiría dos veces |
| Capas de música según la canción | `SongBuff.OnSongStateChanged(SongState)`: `Singing`, `Interrupted`, `Recovering` |
| Cada vez que la golpean | `SongBuff.OnInterrupted(bool reiniciado)` (también con golpes repetidos) |
| Inicio de cada golpe del combo | `PlayerCombat.StepStarted(int)` |
| Golpe que conecta con un enemigo | `PlayerCombat.EnemyHit(golpe, enemigo, daño)` |
| Habilidad lanzada | `AbilityCaster.Cast(ranura, habilidad)` |

## 5. Iconos y efectos

- **Iconos de habilidades**: asigna un `Sprite` al campo `Icon` del asset de la habilidad (`ScriptableObjects/Abilities/`). El HUD
  lo muestra en su ranura sin tocar nada más.
- **Efectos de partículas**: viven en `VFX/Prefabs` y se registran en `VFX/Resources/VfxLibrary.asset`. Colores: azul el
  caballero, morado la bardo. Cada sistema tiene `maxParticles`: no lo subas sin necesidad.

## 6. Fase 2: personajes nuevos (animaciones, eventos y efectos)

Esto es lo que la línea C entrega en #46, #47, #63 y K4. Valores y tiempos en `docs/DISENO_COMBATE.md`. **Regla: el código se
adapta a la animación, no al revés.** Los nombres de estados y parámetros son los de los controllers de `Art/Models/<Nombre>/`
(detalle de cada uno en la sección 8); el código del juego los escribe tal cual. Si quieres cambiar un nombre, avisa a la línea A.

### Parámetros del Animator (lo que el código escribe)

| Personaje | Quién lo escribe | Parámetros |
|---|---|---|
| Brasa | `BrasaCompanion`, `CompanionAbilityCaster` | `Speed` (**m/s**), `Hit`, `Die`, `Spark`, `Fireball`, `FireCurtain` (triggers), `CastSpeed` (float; 1,4 con la canción) |
| Gromm | `GrommCompanion`, `CompanionAbilityCaster` | `Speed` (**m/s**), `Hit`, `Die`, `BeatStrike`, `Quake`, `RockWall` (triggers), `Kneeling` (bool) |
| Arquero | `ArcherAttack` | `Speed` (0 a 1), `Attack` (apuntar y soltar), `SkyShot` (Lluvia), `Retreat` (bool) |
| Bruto | `BruteAttack` | `Speed` (0 a 1), `Attack`, `Charge` + `Charging` (bool), `Crash`, `Stunned` (bool: lo escribe mientras dure el aturdimiento) |
| Varkas | `Varkas` | `Speed` (0 a 1), `Attack` (Barrido), `Lunge` + `Lunging` (bool), `Plant` + `Stuck` (bool), `Silence`, `Leap`, `PhaseChange` |
| Aldeanos | `VillagerPlaceholder` | `Speed` (0 a 1), `Cower`, `Push`, `Celebrate` |

`Hit`, `HitType` y `Die` de arquero, bruto, Varkas y soldado los dispara `CharacterAnimationBridge`. Todo pasa por
`AnimatorParams`, que ignora los parámetros que el controller no tenga: un modelo sin alguno no llena la consola de avisos.

**Tiempos que el código ajustó a los clips** (si cambias un clip, cambia el valor): la Chispa sale 0,43 s después del trigger
(`Chispa.castTime`); el Temblor de Gromm clava los puños a 1,2 s (`Temblor.castTime`) y el Muro empuja a 0,5 s (`MuroDeRoca.castTime`);
el puño del Golpe de compás cae 0,43 s después de `BeatStrike`, así que el trigger sale ese tiempo antes del tiempo de la canción
(`GrommCompanion.strikeLead`); el Salto de Varkas despega a mitad del aviso y cae al llenarse (`leapTime` es el vuelo) y la Lanzada la
embiste el código (`lungeSpeed`, `lungeTipReach`).

### Evento `OnHit`

Cada clip de ataque lleva el evento `OnHit` en el frame del golpe (o del disparo, o de la suelta del hechizo). **Sin él no
hay daño.** El tiempo de anticipación de cada clip dura lo que dice el aviso de la tabla de diseño (Mazazo 1,2 s, Barrido 0,9 s,
Lanzada 1 s, Salto 1,2 s, Flecha 0,8 s, casteo de la Bola de fuego 1,5 s, de la Cortina 1 s).

### Anclajes para los efectos

Los puntos de cada modelo son los de la sección 8 (`Cristal`, `PunoIzq`, `ArcoSocket`, `CabezaMaza`, `Hoja`…). En los prefabs de juego
quedan hijos vacíos con los nombres que busca el código: `Anclaje_PuntaBaculo` (cuelga del `Cristal` de Brasa: de ahí sale la Chispa),
`Anclaje_PunoIzq` y `Anclaje_PunoDer` (Gromm) y `Anclaje_Cabeza` en todos (ahí se ponen los efectos y los iconos de estado).

`Anclaje_Cabeza` va **una sola vez** por prefab de juego, hijo de la raíz (no de un hueso, para que no tiemble). En soldado, arquero,
bruto, teniente, caballero y Lira lo pone *The Last Beat > Fase 2 > 15* (`StatusAnchorSetup`, repetible; *Fase 2 > 1* y *> 12* también
lo aplican); en Brasa y Gromm, `Fase2ModelIntegration.MountCompanion`. La altura es el alto del cuerpo más unos 0,3 m, en constantes
de `StatusAnchorSetup` para afinarla a ojo:

| Prefab | Cuerpo medido | Ancla |
|---|---|---|
| Soldado y arquero | 1,80 m | 2,10 m |
| Bruto | 2,30 m | 2,60 m |
| Teniente (Varkas) | 2,45 m | 2,75 m |
| Caballero | 1,75 m | 2,05 m |
| Lira | 1,60 m | 1,90 m |

Las variantes del soldado heredan el ancla y solo cambian su altura (la Y local es la altura del mundo dividida por la escala de la raíz).

### Entradas nuevas de `VfxKind` (#63 y K4)

Cada una es un prefab con `PooledEffect` registrado en `VfxLibrary.asset`. Ya existen en el `enum` y en la lista **Extras** de la biblioteca (menú *The Last Beat > Fase 2 > 3*): solo hay que arrastrar el prefab. Detalle en `docs/INTEGRACION.md`, sección 8. Mientras no exista el prefab, `Vfx.Play` no hace nada
y el juego funciona igual.

| Quién | Entradas |
|---|---|
| Brasa (naranja) | `SparkTrail`, `SparkImpact`, `FireballMark`, `FireballFlight`, `FireballExplosion`, `FireCurtain` (línea de 8 m), `Burning` (llama pequeña sobre el enemigo) |
| Gromm (ocre) | `BeatWave`, `QuakeRing`, `QuakeCracks`, `RockWallRise`, `RockWallCrumble`, `TauntMark` |
| Estados | `StunStars`, `SlowFrost`, `Silenced` (Lira) |
| Arquero, bruto, Varkas (K4) | `ArrowTrail`, `ArrowImpact`, `ArrowRain`, `SmashImpact`, `ChargeDust`, `ChargeCrash`, `SweepTrail`, `LanceTrail`, `SilenceWave`, `LeapImpact`, `PhaseChange`, `EnemyDeath` |

Los efectos de estado se enganchan a `StatusEffects.Started(StatusKind)` y `Ended(StatusKind)` del enemigo o del héroe, sin tocar
código de combate. Hoy hay un indicador provisional (`StatusEffectDebugView`: una esfera de color) que se quita o apaga cuando
llegue el definitivo.

## 7. Revisar tu entrega antes del PR (línea C)

Menú **The Last Beat > Fase 2 > 10. Revisar animaciones y modelos entregados**. No cambia nada: lee los controllers, los clips y los prefabs, los compara con lo que el
código espera y deja un informe en `Logs/revision_animaciones.md` (y un resumen en la consola). Cada fila sale **✅** (bien), **❌** (hay que corregirlo), **⚠️** (revisarlo a mano)
o **⏳** (todavía no se entregó). Conviene correrlo antes de abrir el PR de cada tarea; en batchmode: `-executeMethod TheLastBeat.EditorTools.AnimationReview.RunBatch`
(sale con código 1 si hay algo ❌).

Qué comprueba, por tarea:

| Tarea | Revisa |
|---|---|
| **K1 · caballero** | Los parámetros `Speed`, `MoveX` y `MoveZ`; los 10 estados (`Idle`, `Run`, `Light1`, `Light2`, `Heavy1`, `Heavy2`, `Spin`, `Charge`, `Hit`, `Die`); el evento `OnHit` en cada clip de ataque y en qué fotograma está; que los estados que usan las habilidades existan; si la animación del Giro y la de la Embestida duran lo que sus assets (para S1); peso y altura |
| **K2 · bardo** | Los 7 parámetros (`Speed`, `Singing`, `Hit`, `Die`, `Note`, `BassDrop`, `DanceFloor`) con su tipo; las capas `Tocar`, `Ataque` y `Habilidades`; los fotogramas de la Nota, el Golpe de bajo y la Pista de baile frente a los instantes de `BardActionMoments` (si cambian, avisa cuál valor ajustar); que los clips no lleven malla; menos de 20 000 triángulos |
| **K3 · soldado** | `Speed`, `Attack`, `Hit`, `Die`; que la anticipación del ataque dure lo que el aviso (`windupTime`, 0,6 s) comparando el `OnHit` del clip; que el peso no suba de los 13 491 triángulos de hoy (objetivo propuesto: 5 000, ver `docs/RENDIMIENTO.md`) |
| **#43 a #47** | Brasa y Gromm de juego: parámetros que escribe el código y anclajes; los 9 prefabs de `Prefabs/Modelos` (parámetros de su controller, puntos de anclaje, sin colliders, triángulos); si el bruto y Varkas ya tienen el modelo de Kevin montado (menú *Fase 2 > 12*) |

Lo que el informe dice hoy (5 de diciembre): lo del caballero, la bardo y el soldado está **✅ sin errores**; quedan dos ⚠️ para K3 (el golpe del clip de ataque del soldado sale a los 0,30 s y su aviso dura 0,60 s,
y el soldado pesa 13 491 triángulos para una horda de 30) y lo de Brasa, Gromm, aldeanos, bruto y Varkas aparece como ⏳ hasta que lleguen los modelos.

## 8. Personajes de la fase 2: prefabs de modelo

Los personajes nuevos llegan como **prefab de modelo** en `Prefabs/Modelos/`: malla, materiales, `Animator` y arma en la mano, sin
código de juego. El prefab de juego lo lleva como hijo `Modelo` y solo usa su `Animator`; así arte y código no editan el mismo
prefab. Cada modelo se rehace con su menú de **The Last Beat > Arte** (es repetible) y se revisa sin abrir el nivel en
`Scenes/Test_47_Personajes.unity`: al dar Play, cada modelo recorre sus animaciones (Espacio pausa, flecha derecha pasa a la
siguiente y L es cámara lenta).

### Brasa: `Prefabs/Modelos/Brasa.prefab`

Menú **The Last Beat > Arte > Brasa: montar el modelo**. Parámetros de `Art/Models/Brasa/Brasa.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | Velocidad del `NavMeshAgent` en m/s, como en la bardo (`BardAnimator`): por encima de 0,1 camina (`Walk`) y por encima de 1,8 corre (`Run`) |
| `Spark` | trigger | Chispa: apunta con el báculo a dos manos y la chispa sale del cristal a los 0,43 s. El clip entero dura 1,1 s, así que cabe una cada 1,2 s |
| `Fireball` | trigger | Bola de fuego: 1,5 s de casteo con el báculo en alto (estado `FireballCast`) y la lanza (`FireballThrow`); se recupera en otros 1,5 s |
| `FireCurtain` | trigger | Cortina de fuego: 1 s de casteo reuniendo el fuego delante del pecho (`CurtainCast`) y abre los brazos para levantarla (`CurtainRaise`); se recupera en otros 1,5 s |
| `CastSpeed` | float | Multiplica la velocidad de los dos casteos. Vale 1; con la canción de Lira se pone en 1,4 (castea 40 % más rápido). No cambia la Chispa ni los lanzamientos |
| `Hit` | trigger | Reacción al golpe. Entra desde cualquier estado, así que corta el hechizo en curso: es el casteo interrumpido |
| `Die` | trigger | Se tambalea, suelta el báculo, cae de espaldas y se le vuela el sombrero. Queda tendida hasta que un `Rebind` la reinicia (al revivir) |

- **Casteo y lanzamiento**: la Bola y la Cortina son dos estados seguidos, hechos con la misma toma partida en dos clips. El de casteo
  va a la velocidad que haga falta para que el hechizo salga justo al cumplirse el tiempo de la tabla de #42, contado desde el
  trigger; el de lanzamiento va a velocidad normal. Mientras está en el casteo, un golpe (`Hit`) lo cancela; una vez en el
  lanzamiento, el hechizo ya salió.
- **Eventos**: `OnSparkFire` (sale la Chispa), `OnFireballThrow` (lanza la Bola) y `OnCurtainRaise` (levanta la Cortina). Los recibe
  `BrasaSpellVisual`, que va en el objeto del `Animator`, y los reenvía en `SparkFired`, `FireballThrown` y `CurtainRaised`. Usarlos
  es opcional: si la IA lleva su propio reloj, el evento no hace nada.
- **`BrasaSpellVisual`** dice en qué va Brasa: `Phase` (`Spark`, `FireballCast`, `FireballThrow`, `CurtainCast`, `CurtainRaise` o
  `None`), `IsCasting` (está en uno de los dos casteos), `Windup01` (0 al empezar el hechizo y 1 cuando sale), `PhaseStarted`,
  `CastInterrupted` (el casteo se cortó antes de que el hechizo saliera) y los anclajes `Crystal` y `StaffTop`.
- **Si cambian los tiempos o las velocidades**: son las constantes de `BrasaModelSetup`. `FireballCastTime` (1,5 s) y
  `CurtainCastTime` (1 s) fijan la velocidad de los casteos: el de la Bola va a 0,78 de la velocidad del clip y el de la Cortina a
  1,88, porque el clip tarda 1,77 s en llegar a ese punto. `MoveSpeed` (5,5 m/s, la de la bardo, provisional hasta que exista su
  prefab de juego) acelera el trote hasta 1,4 veces como mucho (`RunSpeedLimit`): a esa velocidad los pies todavía patinan un poco
  bajo la bata. Después hay que volver a ejecutar el menú.
- **Rig Generic, no Humanoid**, igual que Varkas (`ModelSetupUtils.ImportGeneric` e `ImportGenericClip`). Además del esqueleto de
  Mixamo, el modelo tiene 11 huesos propios: `Sombrero` (el sombrero es una pieza aparte de la cabeza y se cae al morir), `Baculo` y
  sus tres huesos de ayuda, `Manga_L1`, `Manga_L2`, `Manga_R1` y `Manga_R2` (la campana de cada manga) y `Falda_L` y `Falda_R` (la
  mitad de atrás de la bata). Con ellos, en cada clip se evitó cuadro a cuadro que los brazos, las piernas o el báculo atraviesen la
  bata o el sombrero. Lo que implica: Brasa no puede usar clips de otro personaje; sus huesos se buscan por nombre
  (`ModelSetupUtils.FindDeep`); y cada `Brasa@*.fbx` trae la malla, como el modelo. `Walk` y `Run` vienen en el sitio; `Death` lleva
  dentro la caída (termina 0,85 m detrás de donde estaba).
- **Puntos de anclaje**: `BaculoSocket` con `Cristal` (el centro del cristal, de donde salen la Chispa y la Bola) y `Punta` (el extremo
  de arriba). El socket cuelga del hueso `Baculo`, no de la mano: ese hueso se desliza por el puño en la Chispa y se suelta al morir,
  y el báculo va con él.
- **Báculo**: `Art/Models/Brasa/Baculo.fbx` (976 triángulos), con el agarre en el origen, el cristal hacia +Y y el frente hacia +Z. El
  cuerpo tiene 5.776 triángulos y mide 1,85 m con el sombrero.
#### Efectos de Brasa (#63)

Van en el hijo `VFX_Brasa` del prefab de modelo, que la primera vez que Brasa aparece se suelta a la raíz de la escena
(`DetachedEffects`): una chispa o una bola ya lanzadas llegan, y la cortina sigue ardiendo, aunque Brasa muera. Solo dibujan; el
daño, la ralentización y la quemadura son del código de Brasa. Se rehacen con **The Last Beat > Arte > Brasa: montar solo los
efectos** y sus texturas y materiales están en `VFX/Brasa/`. Todo va en naranja, que es su color.

| Componente | Qué dibuja | Cómo lo usa la IA |
|---|---|---|
| `BrasaStaffVfx` | Resplandor y ascuas en el cristal del báculo; mientras castea, el resplandor crece y sale una llama (grande en la Bola de fuego, más pequeña en la Cortina); destello de rayos cuando sale cada hechizo | Nada: sale con la animación |
| `BrasaSparkVfx` | La Chispa vuela recta desde el cristal (32 m/s) con estela y, al llegar, revienta en un destello con chispas y ascuas | `Aim(pies del enemigo)` antes de lanzar la Chispa; golpea a 1,15 m de alto y no pasa de `Range` (10 m). El evento `Hit` avisa cuando llega. Con reloj propio: apagar `Play With Animation` y llamar a `Fire(desde, hasta)` |
| `BrasaFireballVfx` | Durante el casteo, círculo de runas de 3 m de radio que crece, gira y se va encendiendo; al lanzar, la bola cae en arco (0,55 s); al caer, destello, onda, bolas de fuego que se vuelven humo, brasas, marca quemada y sacudida de cámara | `Aim(centro)` antes de lanzar el hechizo y `Radius` para su tamaño (con la canción, 30 % más). `Target` es donde cae y el evento `Exploded` avisa cuando explota: ahí va el daño. Con reloj propio: apagar `Play With Animation` y llamar a `Throw(desde, centro, segundos)` o a `Explode(centro)`. Si el aviso lo dibuja A1, apagar `Draw Marker` |
| `BrasaFireCurtainVfx` | Durante el casteo, línea naranja que se abre desde el centro hasta los 8 m; al levantarla, fogonazo y muro de llamas con la base encendida, humo y ascuas, que arde 5 s y deja la marca quemada | `Aim(centro, dirección de la línea)` antes de lanzar el hechizo; `Length` y `Duration` para el largo y el tiempo. `IsBurning`, `Centre`, `Along` y `Length` dicen dónde está el muro, para ralentizar y quemar a quien lo cruce. Con reloj propio: apagar `Play With Animation` y llamar a `Raise(centro, dirección, largo, segundos)` y a `Extinguish()` |

Sin IA (`Play With Animation` encendido, como viene) todo sale solo con la animación: así se ve en `Test_47_Personajes`, donde la
Chispa revienta 6 m por delante de Brasa, la Bola cae a 7 m y la Cortina sale atravesada a 3,5 m. Si el casteo se corta con un
golpe, el círculo o la línea se apagan y el hechizo no sale. `BrasaProjectileVfx` es el proyectil que comparten la Chispa y la
Bola. La llama pequeña de quemadura sobre los enemigos no está aquí: va con los efectos de estado de #63, cuando exista el
sistema de estados (#50).

### Gromm: `Prefabs/Modelos/Gromm.prefab`

Menú **The Last Beat > Arte > Gromm: montar el modelo**. Parámetros de `Art/Models/Gromm/Gromm.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | Velocidad del agente en m/s, como la bardo: por encima de 0,1 camina (`Walk`, 1,22 m/s) y por encima de 2 corre (`Run`) |
| `BeatStrike` | trigger | Golpe de compás: sube un puño y lo clava en el suelo. Dura 1 s (dos tiempos a 120 BPM) y el puño cae a los 0,43 s |
| `LeftFist` | bool | Con qué puño sale el próximo `BeatStrike`. `GrommAttackVisual` lo alterna solo; no hace falta tocarlo |
| `Quake` | trigger | Temblor: sube los dos puños, los sostiene y los clava a los 1,2 s; se queda clavado hasta los 2 s y se levanta (2,8 s en total) |
| `RockWall` | trigger | Muro de roca: paso al frente y empuje con las palmas a los 0,5 s; sostiene el empuje hasta 1,5 s (2,2 s en total) |
| `Kneeling` | bool | Mientras sea `true` se queda arrodillado; al pasar a `false` se levanta. Arrodillado no ataca |
| `Hit` | trigger | Reacción al golpe; corta el ataque que esté en curso |
| `Die` | trigger | Cae de espaldas y queda tendido (fuera de combate) hasta que un `Rebind` lo levanta. El cuerpo queda 1,3 m por detrás |

- **Golpe de compás al ritmo**: el puño toca el suelo 0,43 s después del trigger (`GrommModelSetup.BeatStrikeLead`). Para que caiga
  sobre el tiempo de la canción, la IA dispara `BeatStrike` 0,43 s antes. Un trigger por segundo los encadena sin pausa, alternando puños.
- **Eventos**: los clips llevan `OnBeatStrike`, `OnQuake` y `OnWallRaise` en el cuadro exacto. Los recibe `GrommAttackVisual`, que va
  en el objeto del `Animator`, y los reenvía en `BeatStruck` (con `true` si fue el puño izquierdo), `QuakeLanded` y `WallRaised`.
- **`GrommAttackVisual`** dice en qué va: `Phase` (`BeatStrikeRight`, `BeatStrikeLeft`, `Quake`, `RockWall` o `None`), `Windup01`
  (0 al empezar y 1 en el momento clave), `PhaseStarted`, `Interrupted` (el ataque se cortó antes de su momento clave) y los
  anclajes `LeftFist` y `RightFist`.
- **Si cambian los tiempos**: son las constantes de `GrommModelSetup`. `QuakeSpeed` acelera el Temblor entero (la tabla de #42 no le
  fija casteo) y `MoveSpeed` (4,5 m/s, la de `TankPlaceholder`) ajusta el trote. Después hay que volver a ejecutar el menú.
- **Rig Generic**, como Brasa y Varkas: esqueleto de Mixamo reparado en Blender (la cabeza es una pieza aparte sobre `Head`, las manos
  se pesaron de nuevo) más dos huesos para el taparrabos, `Tap_F` y `Tap_B`. El cuerpo tiene 6.010 triángulos y mide 2,35 m con el cuerno.
- **Puntos de anclaje**: `PunoIzq` y `PunoDer`, en los nudillos de cada mano.

#### Efectos de Gromm (#63)

Van en el hijo `VFX_Gromm` del prefab de modelo, que se suelta a la raíz de la escena (`DetachedEffects`). Solo dibujan, en ocre; el
daño, la provocación, el aturdimiento y lo que bloquea el muro son de la IA (#53). Se rehacen con **The Last Beat > Arte > Gromm:
montar solo los efectos** y sus texturas, materiales y la malla del muro están en `VFX/Gromm/`.

| Componente | Qué dibuja | Cómo lo usa la IA |
|---|---|---|
| `GrommSlamVfx` (objeto `GolpeDeCompas`) | Bajo el puño que golpea: onda hasta 2,5 m, grietas pequeñas que se enfrían, polvo, escombros y una sacudida corta | Sale solo con el evento. `Aim(punto)` mueve el centro y `Radius` el tamaño. Con reloj propio: apagar `Play With Animation` y llamar a `Play(centro, radio)` |
| `GrommSlamVfx` (objeto `Temblor`) | Los puños se encienden mientras los sostiene arriba; al clavarlos, anillo hasta 4 m, grietas, polvareda, escombros y sacudida grande | Igual que el anterior. Con la canción el aturdimiento dura más, pero el dibujo es el mismo |
| `GrommRockWallVfx` | Una grieta se abre a lo largo, las rocas salen del suelo en 0,45 s con polvo, aguantan 5 s y se derrumban con escombros | `Aim(centro, a lo largo)` antes del empuje para decir dónde. `Length` (5 m) y `Duration` (5 s; con la canción, 7). Con reloj propio: apagar `Play With Animation` y llamar a `Raise(centro, a lo largo, segundos)` y `Collapse()`. `IsStanding`, `Centre` y `Along` dicen dónde está |
| `GrommTauntMarkVfx` | Marca ocre que salta sobre la cabeza del enemigo provocado, lo sigue 3 s y se apaga | `Mark(enemigo)` por cada enemigo alcanzado por el Golpe de compás; `Clear(enemigo)` si muere antes. Tiene sitio para 8 a la vez. **Apagar `Play With Animation` en el juego**: encendido dibuja tres marcas de muestra alrededor de cada golpe |

Sin IA (`Play With Animation` encendido, como viene) todo sale solo con la animación: así se ve en `Test_47_Personajes`, donde el
muro sale 2,4 m por delante de Gromm. El muro de los efectos no tiene collider. La sacudida usa `CameraShake`, así que solo se nota en
las escenas con cámara de Cinemachine.

### Estados: aturdido, ralentizado y silenciada (#63)

Menú **The Last Beat > Arte > Estados: crear los efectos (aturdimiento, ralentización y silencio)**. Crea tres prefabs con
`PooledEffect` en `VFX/Prefabs` y los registra en `VFX/Resources/VfxLibrary.asset`. Sus texturas y materiales se generan por
código en `VFX/Estados/`.

| Prefab | `VfxKind` | Qué dibuja | Quién lo pone |
|---|---|---|---|
| `VFX_Aturdido` | `StunStars` | Tres estrellas doradas que giran sobre la cabeza | `StatusEffectVfx`, mientras dura `StatusKind.Stun` |
| `VFX_Ralentizado` | `SlowFrost` | Dos flechas hacia abajo que bajan y se repiten, y escarcha que cae despacio alrededor de la cabeza | `StatusEffectVfx`, mientras dura `StatusKind.Slow` |
| `VFX_Silenciado` | `Silenced` | Nota tachada que late sobre Lira y notas apagadas que se le caen | `SongSilenceVfx`, mientras `SongBuff.IsSilenced` sea `true` |

- **Son de `Vfx.Follow`**: quedan encendidos hasta `Vfx.Stop` y se apagan solos en menos de 1,2 s. Están pensados para ir en
  `Anclaje_Cabeza` (o a la altura de reserva de `StatusEffectVfx`), con escala 1.
- **Pooling**: `maxParticles` acotado (50, 22 y 10 por efecto) y de antemano se crean 8 de aturdido, 8 de ralentizado y 1 de
  silenciada. Se cambia en las constantes de `StatusVfxSetup`.
- **Silencio de Lira**: no es un `StatusEffects`, lo lleva su `SongBuff`. Lo dibuja el componente `SongSilenceVfx`, que va en el
  objeto del `SongBuff`. El menú pregunta antes de añadirlo a `Prefabs/Heroes/Bardo.prefab`.
- **Para verlos**: el menú **Estados: verlos en la escena de prueba** pone `Estados_Prueba` (`StatusVfxPreview`) en
  `Test_47_Personajes`: tres postes que encienden y apagan el efecto por turnos. Con enemigos de verdad, en `Test_Fase2` con las
  teclas F3 (aturde) y F4 (ralentiza) de `Fase2DebugKeys`. `StatusShotsProbe` (batchmode) guarda fotos con cámara cenital en
  `Logs/estados_fotos/`.
- **Una sola serie de estrellas en el bruto**: `BruteChargeVfx` apaga las suyas cuando su modelo cuelga de un `StatusEffectVfx` y la
  biblioteca trae `StunStars`; el modelo suelto de `Test_47_Personajes` las conserva.

### Arquero: `Prefabs/Modelos/Arquero.prefab`

Menú **The Last Beat > Arte > Arquero: montar el modelo**. Parámetros de `Art/Models/Arquero/Arquero.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | Velocidad del agente entre su máxima (0 a 1), como el soldado: por encima de 0,1 pasa de `Idle` a `Run` |
| `Attack` | trigger | Flecha apuntada: saca la flecha, tensa y la suelta a los 0,80 s |
| `SkyShot` | trigger | Lluvia de flechas: el mismo disparo apuntando al cielo; suelta a los 0,80 s. El aro del suelo y la caída de las flechas los dibuja `ArcherArrowRainVfx` |
| `Hit` | trigger | Reacción al golpe; corta el disparo que esté en curso |
| `Die` | trigger | Cae y queda tendido hasta que un `Rebind` (el pool) lo reinicia |
| `Retreat` | bool | Con `Speed` por encima de 0,1, camina de espaldas en vez de correr. El clip avanza a 1,0 m/s: si retrocede mucho más rápido, los pies patinan |

- **Evento `OnHit`**: los clips `Shoot` y `SkyShot` lo llevan en el instante en que sale la flecha. Lo recibe `ArcherBowVisual`, que va en
  el objeto del `Animator`, y lo reenvía en su evento `Released`. `ArcherBowVisual.ArrowSpawn` es el punto de salida, con el
  `forward` hacia el blanco. Usarlo es opcional: si la IA lleva su propio reloj, el evento no hace nada.
- **Si cambia el tiempo de aviso**: son las constantes `AimedShotWindup` y `RainShotWindup` de `ArcherModelSetup`. La velocidad de cada
  estado se calcula para que la suelta caiga en ese tiempo; después hay que volver a ejecutar el menú.
- **Cuerda y flecha**: el arco no trae cuerda. `ArcherBowVisual` la dibuja con un `LineRenderer` y enseña una flecha en la mano
  mientras prepara el disparo; no toca nada del combate.
- **Puntos de anclaje**: `ArcoSocket` (mano izquierda) con `SalidaFlecha`, `PuntaArriba` y `PuntaAbajo`; `ManoCuerda` (mano derecha) y
  `CarcajSocket` (espalda).
- **Flecha**: `Art/Models/Arquero/Flecha.fbx` (38 triángulos, la cola en el origen y la punta hacia +Z) sirve también para el proyectil.

#### Efectos del arquero (#116)

Van en el hijo `VFX_Arquero` del prefab de modelo, que la primera vez que el arquero aparece se suelta a la raíz de la escena
(`DetachedEffects`): así lo que ya salió del arco termina aunque el arquero muera o vuelva al pool. Solo dibujan; el daño es de la
IA. Se rehacen con **The Last Beat > Arte > Arquero: montar solo los efectos** y sus texturas y materiales están en `VFX/Arquero/`.

| Componente | Qué dibuja | Cómo lo usa la IA |
|---|---|---|
| `ArcherAimedShotVfx` | Línea roja de aviso en el suelo mientras apunta, que se estrecha hasta soltar; flecha con estela dorada y chispas al llegar | `Aim(punto)` mientras apunta. Para que la flecha termine donde chocó la de verdad: apagar `Play With Animation` y llamar a `Fire(desde, hasta, velocidad)` |
| `ArcherArrowRainVfx` | Flecha que sube al soltar, aro rojo que crece en el suelo, flechas que caen y se clavan levantando polvo | Apagar `Play With Animation` y llamar a `Play(centro, radio, segundosHastaCaer)`. Si el aviso del suelo lo dibuja A1, apagar también `Draw Ring` |

Sin IA (`Play With Animation` encendido, como viene) los dos salen solos con la animación: así se ven en `Test_47_Personajes`. En la
Lluvia de flechas el aro aparece al soltar la flecha y las primeras flechas caen 1,2 s después, como en el video de referencia.
`ArcherBowVisual` dice en qué va el disparo: `Shot`, `Windup01` (0 al empezar y 1 al soltar), `ShotStarted` y `Released`.

### Bruto: `Prefabs/Modelos/Bruto.prefab`

Menú **The Last Beat > Arte > Bruto: montar el modelo**. Parámetros de `Art/Models/Bruto/Bruto.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | Velocidad del agente entre su máxima (0 a 1), como el soldado: por encima de 0,1 camina (`Walk`) y por encima de 0,7 trota (`Run`) |
| `Attack` | trigger | Mazazo: levanta la maza, la sostiene y golpea el suelo a los 1,20 s; después queda clavado y la saca, otros 1,20 s |
| `Charge` | trigger | Arremetida: 1 s de aviso (se agacha y raspa el suelo) y después corre en el sitio, en bucle. Al bruto lo mueve la IA |
| `Charging` | bool | Se pone en `true` junto con `Charge`. Al pasar a `false` deja de correr y vuelve al reposo |
| `Crash` | trigger | Choque contra un muro: golpe, rebote y, al terminar, pasa solo a aturdido |
| `Stunned` | bool | Mientras sea `true` se queda aturdido, tambaleándose. Sirve también para aturdirlo por otra causa: entra desde cualquier estado menos el choque y la muerte |
| `Hit` | trigger | Reacción al golpe; corta el ataque que esté en curso |
| `Die` | trigger | Cae hacia adelante y queda tendido hasta que un `Rebind` (el pool) lo reinicia |

- **Arremetida, paso a paso**: `Charging = true` y `Charge`; pasado el segundo de aviso, la IA lo mueve en línea recta. Si la carrera
  se acaba sin chocar, `Charging = false`. Si choca con un muro: `Charging = false`, `Stunned = true` y `Crash`; a los 2 s,
  `Stunned = false`. `BruteChargePreview`, que es quien lo mueve en la escena de prueba, hace exactamente eso y sirve de ejemplo.
- **Eventos**: el clip `Smash` lleva `OnHit` cuando la maza toca el suelo y el clip `Crash` lleva `OnCrash` cuando golpea el muro. Los
  recibe `BruteAttackVisual`, que va en el objeto del `Animator`, y los reenvía en `SmashLanded` y `Crashed`. Usarlos es opcional.
- **`BruteAttackVisual`** dice en qué va el bruto: `Phase` (`Smash`, `ChargeWindup`, `Charge`, `Crash`, `Stunned` o `None`), `Windup01`
  (0 al empezar el aviso y 1 al golpear o al salir corriendo), `PhaseStarted` y `MaceHead` (el centro de la cabeza de la maza).
- **Si cambian los tiempos o las velocidades**: son las constantes de `BruteModelSetup`. `SmashWindup` (1,2 s) fija la velocidad del
  estado del Mazazo; como el clip es mitad aviso y mitad recuperación, las dos cambian a la vez. `MoveSpeed` (2,24 m/s, la del
  `Bruto.prefab` de hoy) y `ChargeMoveSpeed` (7 m/s, la `chargeSpeed` de `BruteAttack`) ajustan el trote y la carrera para que los pies no patinen. Para aplicar la carga y el Mazazo al prefab de juego y al controller sin rehacerlos: *Arte > Bruto: carga y Mazazo como en Test_47*. Después hay que
  volver a ejecutar el menú.
- **Puntos de anclaje**: `MazaSocket` (mano derecha) con `CabezaMaza`.
- **Maza**: `Art/Models/Bruto/Maza.fbx` (962 triángulos), con la empuñadura en el origen y la cabeza hacia +Y.

#### Efectos del bruto (#116)

Van en el hijo `VFX_Bruto` del prefab de modelo, que se suelta a la raíz de la escena igual que el del arquero (`DetachedEffects`): el
polvo y las grietas se quedan en su sitio aunque el bruto se mueva, muera o vuelva al pool. Solo dibujan; el daño, el empujón y el
aturdimiento son de la IA. Se rehacen con **The Last Beat > Arte > Bruto: montar solo los efectos** y sus texturas y materiales están
en `VFX/Bruto/`.

| Componente | Qué dibuja | Cómo lo usa la IA |
|---|---|---|
| `BruteSmashVfx` | Círculo rojo de aviso que se va encendiendo hasta el golpe, estela de la maza al bajar y, al golpear, onda por el suelo, grietas al rojo que se enfrían, polvareda, escombros y sacudida de cámara | `Aim(centro)` para poner el círculo donde va el daño y `Radius` para su tamaño (viene en 3,5 m, como en el video de referencia: la tabla de #42 no lo fija). Con reloj propio: apagar `Play With Animation` y llamar a `Play(centro, radio)`. Si el aviso lo dibuja A1, apagar `Draw Warning` |
| `BruteChargeVfx` | Línea roja de aviso que crece hasta el final de la carrera y se acorta por donde ya pasó, polvo del pie que raspa, polvareda de la carrera, choque contra el muro (polvo, escombros, grietas y sacudida) y estrellas sobre la cabeza mientras está aturdido | `Aim(punto)` mientras apunta y `Distance` si un muro acorta la carrera. Para que el choque quede en el punto de contacto: apagar `Play With Animation` y llamar a `PlayCrash(punto, normal)`. Si el aviso lo dibuja A1, apagar `Draw Warning` |

Sin IA (`Play With Animation` encendido, como viene) todo sale solo con la animación: así se ve en `Test_47_Personajes`, donde
`BruteChargePreview` lo hace correr 6 m hasta un muro de prueba. La sacudida usa `CameraShake`, así que solo se nota en las escenas
con cámara de Cinemachine.

### Varkas: `Prefabs/Modelos/Varkas.prefab`

Menú **The Last Beat > Arte > Varkas: montar el modelo**. Parámetros de `Art/Models/Varkas/Varkas.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | Velocidad del agente entre su máxima (0 a 1): por encima de 0,1 camina (`Walk`) y por encima de 0,7 trota (`Run`) con la alabarda cruzada |
| `Attack` | trigger | Barrido: carga a su derecha y la hoja cruza el frente a los 0,90 s; se recupera en otros 1,30 s |
| `Lunge` | trigger | Lanzada: 1 s de aviso (se agazapa apuntando) y después embiste en el sitio, en bucle. A Varkas lo mueve la IA |
| `Lunging` | bool | Se pone en `true` junto con `Lunge`. Si pasa a `false` sin clavarse, deja de embestir y vuelve al reposo |
| `Plant` | trigger | Llegó al final de la línea: la punta se clava en el suelo y, al terminar, pasa solo a clavado |
| `Stuck` | bool | Mientras sea `true` se queda clavado, tirando de la alabarda. Al pasar a `false` la arranca, retrocede y vuelve al reposo |
| `Silence` | trigger | Orden de silencio: alza la alabarda, da la orden a los 0,53 s y la sostiene 1,5 s |
| `Leap` | trigger | Salto: se agacha, despega a los 0,50 s y cae golpeando el suelo a los 1,20 s. La altura va en el clip; el avance lo pone la IA |
| `PhaseChange` | trigger | Cambio de fase: se dobla, golpea el suelo con la contera a los 0,73 s y ruge |
| `Hit` / `Hit2` | trigger | Reacción al golpe, de frente o por la derecha; corta el ataque que esté en curso |
| `Die` | trigger | Se tambalea y cae hacia atrás, boca arriba sobre la capa |

- **Lanzada, paso a paso**: `Lunging = true` y `Lunge`; pasado el segundo de aviso, la IA lo mueve por la línea (30 m/s en la escena
  de prueba). Al llegar: `Lunging = false`, `Stuck = true` y `Plant`; a los 1,5 s, `Stuck = false`. El clip de clavarse adelanta el
  cuerpo 1,3 m por su cuenta y la punta entra en el suelo unos 2 m más allá de donde se detiene el objeto: para una línea de 9 m, el
  objeto recorre 7. `VarkasAttackPreview`, que es quien lo mueve en la escena de prueba, hace exactamente eso y sirve de ejemplo.
- **Salto**: entre el despegue y la caída (`LeapOffAt` y `LeapLandAt` de `VarkasAttackVisual`, en parte del clip) la IA lo lleva
  hasta `VarkasLeapVfx.Target`, el centro del círculo.
- **Eventos**: `OnSweepHit` (la hoja cruza el frente), `OnPlant` (la punta entra en el suelo), `OnSilence` (da la orden), `OnLand`
  (cae del salto) y `OnPhaseSlam` (golpea con la contera). Los recibe `VarkasAttackVisual`, que va en el objeto del `Animator`, y
  los reenvía en `SweepHit`, `LungePlanted`, `SilenceStarted`, `LeapLanded` y `PhaseSlammed`. Usarlos es opcional.
- **`VarkasAttackVisual`** dice en qué va Varkas: `Phase` (`Sweep`, `LungeWindup`, `Lunge`, `LungePlant`, `Stuck`, `LungeRecover`,
  `Silence`, `Leap`, `PhaseChange` o `None`), `Windup01` (0 al empezar el aviso y 1 cuando golpea), `PhaseStarted`, y los anclajes
  `Blade` (centro de la hoja del hacha) y `BladeTip` (punta).
- **La capa** es una segunda malla dentro de `Varkas.fbx`, con 15 huesos (`Cape_*`) colgados de la espalda. Su movimiento viene
  grabado en cada clip (se simuló en Blender): no usa tela ni scripts.
- **Si cambian los tiempos o las velocidades**: son las constantes de `VarkasModelSetup`. `SweepWarning` (0,9 s) y `LeapWarning`
  (1,2 s) fijan la velocidad de esos estados; `MoveSpeed` (3 m/s, provisional hasta que exista su prefab de juego) ajusta el trote
  para que los pies no patinen. Después hay que volver a ejecutar el menú.
- **Rig Generic, no Humanoid** (`ModelSetupUtils.ImportGeneric` e `ImportGenericClip`). Todos sus clips se hicieron para él en
  Blender, así que Unity mueve cada hueso tal como se animó. Con Humanoid la alabarda daba tirones: esa conversión reparte a su
  manera el giro del brazo, el antebrazo y la mano, y con un arma de 2,4 m se nota. Lo que implica: Varkas no puede usar clips de
  otro personaje; sus huesos se buscan por nombre (`ModelSetupUtils.FindDeep`), no con `Animator.GetBoneTransform`; y cada
  `Varkas@*.fbx` trae las dos mallas, como el modelo, para tener las mismas rutas de huesos. `Walk` y `Run` vienen en el sitio; los
  demás clips llevan dentro el avance con el que se animaron.
- **Puntos de anclaje**: `AlabardaSocket` (mano derecha) con `Hoja` y `Punta`. El modelo trae tres huesos de ayuda en la mano
  (`Alabarda_Agarre`, `Alabarda_Punta` y `Alabarda_Frente`) que marcan dónde y cómo va la alabarda.
- **Alabarda**: `Art/Models/Varkas/Alabarda.fbx` (968 triángulos), con el agarre en el origen, la punta hacia +Y y el filo hacia +Z.
  El cuerpo y la capa suman 8.092 triángulos.

#### Efectos de Varkas (#116)

Van en el hijo `VFX_Varkas` del prefab de modelo, que se suelta a la raíz de la escena (`DetachedEffects`) igual que los del arquero
y el bruto. Solo dibujan; el daño, el movimiento y cortar la canción son de la IA. Se rehacen con **The Last Beat > Arte > Varkas:
montar solo los efectos** y sus texturas y materiales están en `VFX/Varkas/`.

| Componente | Qué dibuja | Cómo lo usa la IA |
|---|---|---|
| `VarkasSweepVfx` | Media luna roja de 4,5 m que se dibuja de un lado al otro y se va encendiendo; al golpear, tajo blanco, chispas y sacudida; después queda la marca quemada | `Aim(dirección)` antes de lanzar el Barrido y `Radius` para su tamaño |
| `VarkasLungeVfx` | Línea roja de 9 m que crece durante el aviso, polvo de la embestida y, al clavarse, polvo, escombros y grietas en la punta | `Aim(posición de Lira)` antes de lanzar la Lanzada: la línea apunta hacia ella. `Direction` es por donde hay que moverlo y `Distance` el largo de la línea |
| `VarkasSilenceVfx` | Anillo oscuro que crece hasta 9 m en 1,5 s, con una segunda onda detrás, y resplandor morado en la hoja mientras sostiene la orden | `Radius` y `Centre` dicen por dónde va el anillo, para cortar la canción y los hechizos cuando alcanza a cada héroe |
| `VarkasLeapVfx` | Círculo rojo de 3 m que crece mientras se agacha y se enciende hasta que cae; al caer, onda, grietas al rojo, polvareda, escombros y sacudida | `Aim(posición de Lira o Brasa)` antes de lanzar el Salto; `Target` es donde tiene que caer |
| `VarkasPhaseVfx` | Ondas rojas desde la contera, brasas y sacudida en el cambio de fase | Nada: sale con la animación. El letrero «¡Basta de ruido!» es de la interfaz |
| `VarkasHalberdTrail` | Estela de la hoja en el Barrido, la embestida y la caída del Salto | Nada |

Sin IA (`Play With Animation` encendido, como viene) todo sale solo con la animación: así se ve en `Test_47_Personajes`, donde
`VarkasAttackPreview` lo mueve en la Lanzada (4,5 m) y en el Salto. Si el aviso del suelo lo dibuja otro componente (A1), se apaga
`Draw Warning` en cada uno.

### Aldeana: `Prefabs/Modelos/Aldeano.prefab`

Menú **The Last Beat > Arte > Aldeana: montar el modelo**. Parámetros de `Art/Models/Aldeana/Aldeana.controller`:

| Parámetro | Tipo | Qué hace |
|---|---|---|
| `Speed` | float | De 0 a 1, como lo escribe `VillagerPlaceholder`: la velocidad del agente entre su máxima (3,5 m/s). Un árbol de mezcla pasa del reposo al andar (0,27, que son 0,95 m/s) y a la carrera (1) |
| `Cower` | bool | Mientras sea `true` se queda agachada, temblando y con las manos junto a la cara; al pasar a `false` se levanta |
| `Push` | bool | Mientras sea `true` sujeta o empuja: quieta, con los pies plantados y un empujón cada 2 tiempos; si además avanza, empuja caminando |
| `Celebrate` | trigger | Empieza a celebrar y sigue en bucle hasta que eche a andar. Si llega mientras camina, espera a que se detenga |
| `Celebration` | float | 0, 1 o 2: cuál de las tres celebraciones hace (vítores, palmas o mano al aire). Lo pone `VillagerLook` |
| `CycleOffset` y `BeatOffset` | float | Desde qué punto del ciclo arrancan sus animaciones, para que los aldeanos no se muevan todos a la vez. Los pone `VillagerLook` |

- **Un solo prefab para todos**: el nivel instancia `Aldeano.prefab` para cada aldeano y el componente `VillagerLook` del prefab hace
  que cada copia salga distinta. Con su puesto entre sus hermanos (`Aldeano_1`, `Aldeano_2`...) elige uno de los tres colores (roja,
  verde o amarilla: tres materiales sobre la misma malla), una de las tres celebraciones y el desfase de sus animaciones, así que
  cada aldeano sale igual en todas las partidas. Para fijarlos a mano están los campos `Variant` y `Celebration` del componente
  (-1 es automático) y `VillagerLook.Set(variante, celebración)`.
- **Celebraciones al compás**: las tres duran tiempos enteros a 120 BPM (6, 4 y 4) y se desfasan por tiempos enteros, así que los que
  dan palmas las dan a la vez, una por tiempo. Para que caigan sobre la música, `Celebrate` se dispara sobre un tiempo.
- **Empujar**: con `Push` las muñecas quedan fijas a 0,46 m por delante de ella y a 1 m de alto. Lo que empuje o sujete va a medio
  metro por delante.
- **Si cambia la velocidad del aldeano**: `AgentSpeed` en `AldeanaModelSetup` (3,5 m/s, la de `VillagerPlaceholder`) recoloca el
  andar y la carrera dentro de `Speed`. Después hay que volver a ejecutar el menú.
- **Rig Generic**, como Gromm: esqueleto de Mixamo reparado en Blender, con los dedos fundidos en la mano (22 huesos) y el pandero
  como pieza rígida de la cadera. 3.866 triángulos y 1,64 m de alto. Trae `Anclaje_Cabeza` a 1,95 m y no lleva colliders.
- **En el nivel**: *Nivel v2 > 1. Construir* lo usa en lugar de la cápsula con cuernos (antes hay que avisar a la línea B, como dice
  `docs/INTEGRACION.md`), o se pone a mano como hijo `Modelo` de cada aldeano.
- **En `Test_47_Personajes`**: la roja recorre las animaciones; detrás, la verde y la amarilla celebran sin parar.
