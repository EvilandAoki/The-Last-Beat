# Guía de arte, animación y audio

Para quien reemplaza el héroe y la bardo provisionales por los modelos reales y añade música y efectos de sonido.
Todo lo de aquí ya funciona en `main`; esta guía dice dónde engancharse sin tocar código.

## 1. Reglas de archivos

- Modelos en `Assets/_Project/Art/Models/<Nombre>/` (FBX, texturas y materiales juntos). Concept art en `Art/ConceptArt/`.
- Música en `Audio/Music/` y efectos en `Audio/SFX/`.
- **Extensiones en minúscula** (`.png`, `.jpg`, `.fbx`, `.wav`, `.ogg`): Git LFS solo reconoce esas, y un `.PNG` o `.JPEG`
  se subiría como archivo normal. Tras clonar: `git lfs install && git lfs pull`.
- Siempre commitea el `.meta` de cada archivo.

## 2. Reemplazar al caballero

Medidas y orientación: **1.8 m de alto, origen en los pies, mirando a +Z**. Rig **Humanoid** (el de Mixamo sirve).

1. Importa el FBX. En su Inspector: **Rig → Animation Type: Humanoid → Create From This Model → Configure** y comprueba que
   todos los huesos salen en verde.
2. Abre `Prefabs/Heroes/Knight.prefab`. **Borra** el hijo `Modelo_Heroe` (no basta con desactivarlo) y arrastra tu modelo como hijo, en posición 0,0,0.
3. A tu modelo añádele un **Animator** con `Art/Models/Hero/Hero.controller` (**Apply Root Motion desactivado**) y el componente
   **`CombatAnimationEvents`**.
4. Asigna ese Animator al campo `Animator` de los tres componentes que lo usan: `PlayerController`, `PlayerCombat` y `AbilityCaster`.

### Animaciones: los nombres importan

`Hero.controller` tiene estos estados, que el código activa por nombre. Para cambiar una animación, abre el controller y arrastra
tu clip al campo **Motion** del estado:

| Estado | Cuándo | En bucle |
|---|---|---|
| `Idle`, `Run` | quieto / corriendo (parámetro `Speed`) | sí |
| `Light1`, `Light2` | ataque débil (J) | no |
| `Heavy1`, `Heavy2` | ataque fuerte (K) | no |
| `Spin` | durante el Giro (E); el código rota el modelo | sí |
| `Charge` | durante la Embestida (Q) | sí |

### El evento de impacto (importante)

Cada clip de ataque (`Light1`, `Light2`, `Heavy1`, `Heavy2`) lleva un **Animation Event llamado `OnHit`** en el frame en que el
golpe conecta. Sin él, el ataque se anima pero **no hace daño**. En el Inspector del FBX: pestaña **Animation → selecciona el clip
→ Events → añade `OnHit`** en el frame del golpe. La duración del clip es la del golpe y el combo se encadena por ella.

## 3. La bardo (modelo de Tripo3D ya integrado)

`Prefabs/Heroes/Bardo.prefab` ya lleva el modelo 3D de la bardo con su guitarra: `Art/Models/Bard/Bard.fbx` (esqueleto Humanoid
`mixamorig:*`, unos 16 000 triángulos entre cuerpo, guitarra y correa) como hijo `Modelo`, con `Bard.controller` y el componente
`BardAnimator` en la raíz. La cápsula quedó con el `MeshRenderer` apagado y el collider (0.4 x 1.7 m) apoyado en el suelo; los
componentes de comportamiento (`NavMeshAgent`, `BardCompanion`, `SongBuff`, `Health`) no cambian.

- **Animator**: parámetros `Speed` (float), `Singing` (bool), `Hit`, `Die` y `Attack` (triggers; `Attack` no se usa, la bardo no ataca).
  `BardAnimator` los mueve solo: velocidad del agente, estado de `SongBuff`, `Health.Damaged` y `BardCompanion.Died`. Al revivir
  (`BardCompanion.Revive`) reinicia el Animator.
- **Clips**: `Idle`, `Run`, `Sing` (bucle de 2 tiempos a 100 BPM), `Hit` y `Die`. La guitarra va rígida al torso (cuelga de una correa) y
  las manos la agarran con IK, así que puede correr o caminar tocando. En `Hit` y `Die` las manos se sueltan.
- **Si cambia el modelo**: el FBX se genera con `Tools/Blender/build_bard_tripo.py` a partir de los FBX de Tripo guardados en
  `Tools/Blender/fuentes/Bard/` (cuerpo y guitarra; el comando completo está en la cabecera del script). Después, en Unity,
  ejecuta **The Last Beat > Bardo > Instalar modelo 3D**: reconfigura el rig Humanoid, los clips, el controller, los materiales con
  textura y el prefab. Es repetible.
- **Para reemplazarla por otro modelo**: pon el tuyo como hijo y desactiva el `MeshRenderer` de la cápsula; deja intactos el collider
  y los componentes. Los parpadeos y el icono de la canción usan los renderers de los hijos, así que funcionan con tu material.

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

Esto es lo que la línea C entrega en #46, #47, #63 y K4. Valores y tiempos en `docs/DISENO_COMBATE.md`. Regla general: el
nombre de cada estado y de cada parámetro es el de la tabla; si hay que cambiar uno, avisa a la línea A antes.

### Parámetros del Animator

| Personaje | Parámetros | Estados (clips) |
|---|---|---|
| Brasa | `Speed` (float), `Hit`, `Die`, `Spark`, `FireballCast`, `FireballThrow`, `CurtainCast`, `CastInterrupted` (triggers) | Idle, Run, Spark, FireballCast, FireballThrow, CurtainCast, CastInterrupted, Hit, Die |
| Gromm | `Speed` (float), `Hit`, `Die`, `Beat`, `Quake`, `Wall` (triggers), `Kneel` (bool) | Idle, Run, Beat, Quake, Wall, Kneel, Down, Hit, Die |
| Arquero | `Speed` (float), `Attack`, `Hit`, `Die`, `Aim`, `Rain`, `Retreat` (triggers) | Idle, Run, Aim, Shoot, Rain, Retreat, Hit, Die |
| Bruto | `Speed` (float), `Attack`, `Hit`, `Die`, `Charge`, `Stunned` (triggers) | Idle, Run, Smash, Charge, Crash, Stunned, Hit, Die |
| Varkas | `Speed` (float), `Hit`, `Die`, `Sweep`, `Lance`, `Silence`, `Leap`, `PhaseChange` (triggers) | Idle, Run, Sweep, Lance, LanceStuck, Silence, Leap, PhaseChange, Hit, Die |
| Aldeanos | `Speed` (float), `Cower`, `Celebrate`, `Push` (bool/trigger) | Idle, Walk, Cower, Push, Celebrate |

Los de los enemigos de horda siguen la convención del soldado (`Speed`, `Attack`, `Hit`, `Die`). Los parámetros de ataque
de los héroes nuevos siguen la de la bardo (un disparador por ataque).

### Evento `OnHit`

Cada clip de ataque lleva el evento `OnHit` en el frame del golpe (o del disparo, o de la suelta del hechizo). **Sin él no
hay daño.** El tiempo de anticipación de cada clip dura lo que dice el aviso de la tabla de diseño (Mazazo 1,2 s, Barrido 0,9 s,
Lanzada 1 s, Salto 1,2 s, Flecha 0,8 s, casteo de la Bola de fuego 1,5 s, de la Cortina 1 s).

### Anclajes para los efectos

Un hijo vacío en el prefab de modelo, con estos nombres: `Anclaje_PuntaBaculo` (Brasa), `Anclaje_PunoIzq` y
`Anclaje_PunoDer` (Gromm), `Anclaje_Arco` (arquero), `Anclaje_Maza` (bruto), `Anclaje_Alabarda` (Varkas), y `Anclaje_Cabeza`
en todos (ahí se ponen los iconos de estado: aturdido, ralentizado, quemado y provocado).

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
| **K2 · bardo** | Los 8 parámetros (`Speed`, `Singing`, `Hit`, `Die`, `Attack`, `Note`, `BassDrop`, `DanceFloor`) con su tipo; las capas `Tocar`, `Ataque` y `Habilidades`; los fotogramas de la Nota, el Golpe de bajo y la Pista de baile frente a los instantes de `BardActionMoments` (si cambian, avisa cuál valor ajustar); que los clips no lleven malla; menos de 20 000 triángulos |
| **K3 · soldado** | `Speed`, `Attack`, `Hit`, `Die`; que la anticipación del ataque dure lo que el aviso (`windupTime`, 0,6 s) comparando el `OnHit` del clip; que el peso no suba de los 13 491 triángulos de hoy (objetivo propuesto: 5 000, ver `docs/RENDIMIENTO.md`) |
| **#43 a #47** | Brasa y Gromm: parámetros de Animator, anclajes para los efectos (`Anclaje_*`) y peso; `Prefabs/Modelos/Gromm.prefab` y `Aldeano.prefab` (parámetros, `Anclaje_Cabeza`, sin colliders); si el bruto y Varkas ya tienen modelo propio |

Lo que el informe dice hoy (5 de diciembre): lo del caballero, la bardo y el soldado está **✅ sin errores**; quedan dos ⚠️ para K3 (el golpe del clip de ataque del soldado sale a los 0,30 s y su aviso dura 0,60 s,
y el soldado pesa 13 491 triángulos para una horda de 30) y lo de Brasa, Gromm, aldeanos, bruto y Varkas aparece como ⏳ hasta que lleguen los modelos.

