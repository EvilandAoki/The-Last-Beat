# Guía de integración

Para quien conecta sistemas entre sí: enemigos, hordas, flujo del nivel y la escena principal. Todo lo de aquí ya
existe en `main`; esta guía dice cómo engancharse sin tocar el código de los demás.

## 1. Dónde va cada cosa

| Qué | Dónde |
|---|---|
| Código de enemigos | `Scripts/Enemies/` (namespace `TheLastBeat.Enemies`) |
| Hordas y flujo del nivel | `Scripts/Level/` (namespace `TheLastBeat.Level`) |
| Prefabs de demonios | `Prefabs/Enemies/` |
| Datos de hordas (`WaveData`) | `ScriptableObjects/Waves/` |
| Héroes (Knight, Bardo) | `Prefabs/Heroes/` |
| Escenas | `Scenes/<Nombre>.unity` y, si tiene NavMesh, `Scenes/<Nombre>/NavMesh-*.asset` |

## 2. Qué necesita un enemigo para funcionar con el héroe

Un enemigo funciona con el combo, las tres habilidades y la huida de la bardo si cumple esto, sin tocar nada más:

1. Está en la capa **`Enemy`** y tiene un **collider que no es trigger** (los ataques buscan con `Physics.Overlap*`
   ignorando triggers).
2. Tiene un **`Health`** con equipo **`Demons`**, en el mismo objeto o en un padre del collider.
3. Para que reaccione al empuje, añade **`KnockbackReceiver`** (usa `NavMeshAgent`, `CharacterController` o `Transform`,
   y expone `IsBeingPushed` por si la IA debe esperar).
4. Al morir, `Health.Died` avisa. Un enemigo muerto deja de recibir golpes (`IsDead`).

Para que el enemigo dañe al héroe:

```csharp
var info = DamageInfo.Create(amount, gameObject, Team.Demons, hitPoint, direction, knockback);
target.TakeDamage(info);   // target: IDamageable del Knight o de la Bardo
```

`Interrupts` es `true` por defecto: un golpe a la bardo corta su canción al instante y, si ya estaba cortada, reinicia el
contador de recuperación (seguir golpeándola la mantiene sin cantar). Ponlo en `false` para daño que no debe interrumpir
(veneno, quemadura).

**Objetivos válidos**: el Knight está en la capa `Player` y la Bardo en `Ally` (`GameLayers.HeroesMask` agrupa ambas).
Ambos tienen `Health`. La bardo huye de cualquier enemigo vivo en la capa `Enemy` que entre en su radio de peligro.

**Pooling**: al reutilizar un enemigo, `Health.ResetHealth()` devuelve la vida y lo revive; `KnockbackReceiver` cancela
su empuje solo al desactivarse. Ni el combo ni las habilidades reservan memoria por golpe.

## 3. Poner al héroe y a la bardo en `Pueblo`

`Pueblo.unity` es de la línea B, así que esto se hace en su rama:

1. **Knight**: abre `Pueblo`, menú **The Last Beat > Hero > 2. Reemplazar el Knight de la escena por el prefab**.
   Conserva su posición y reenlaza la cámara de Cinemachine.
2. **Bardo**: arrastra `Prefabs/Heroes/Bardo.prefab` a la escena, cerca del Knight y **sobre el NavMesh** de Pueblo.
   Encuentra sola al `PlayerController`; no hay que asignar nada.
3. Dale Play: la bardo debe seguir al caballero y la canción potenciarlo (los multiplicadores están en `BuffReceiver`).

Menús de configuración: **The Last Beat > Habilidades** y **> Bardo** son seguros de repetir. **Hero > Crear escenario de
prueba de combate** solo sirve la primera vez; con el Knight ya como prefab solo reconfigura el FBX y el controller.

## 4. Eventos para el flujo del nivel

| Para | Qué escuchar |
|---|---|
| **Derrota** (bardo cae) | `BardCompanion.Died` |
| **Derrota** (caballero cae) | `Health.Died` del Knight |
| Estado de la canción (audio, VFX, UI) | `SongBuff.OnSongStateChanged`, `SongBuff.State`, `StateTimeRemaining` |
| Canción interrumpida (sonido, aviso), también golpes repetidos | `SongBuff.OnInterrupted(bool reiniciado)`; `SongInterruptFeedback` ya hace parpadear a la bardo. El sonido lo pone `GameSfx` (tarea 32): deja vacío su campo `Interrupt Clip` para no duplicarlo |
| HUD (vida, recargas y canción) | Arrastra `Prefabs/UI/Hud.prefab` a la escena: encuentra solo al caballero y a la bardo y se actualiza por eventos |
| Recargas de habilidades (HUD) | `AbilityCaster.CooldownRemaining(slot)`, `CooldownNormalized(slot)`, eventos `Cast`, `CooldownStarted`, `CooldownFinished` |
| Golpes del héroe a enemigos | `PlayerCombat.EnemyHit` |
| Sensación de impacto (pausa, sacudida, números de daño) | `ImpactFeedback.Hit(punto, daño, ImpactKind.X)` una vez por enemigo golpeado. Los valores se editan en `VFX/Resources/ImpactSettings.asset` (sin él usa valores por defecto). La cámara no necesita configuración: se añade sola el listener de Cinemachine |
| Efectos visuales (partículas con pooling) | `Vfx.Play(VfxKind.X, posición)` (una vez) o `Vfx.Follow(...)` + `Vfx.Stop(ref fx)` (acompañan a un objeto). Los prefabs viven en `VFX/Prefabs` y se registran en `VFX/Resources/VfxLibrary.asset`; para añadir uno nuevo, un valor en `VfxKind` y una entrada en la biblioteca |
| Caballero potenciado | `BuffReceiver.IsBuffed`, `BuffChanged`; los valores (daño, área de habilidades, esquiva) viven en el asset `ScriptableObjects/Buffs/PotenciacionDeCancion.asset` |
| Esquiva automática | `KnightAutoDodge.Dodged`, `DodgeCount` (es un `IDamageFilter` del Knight; el aviso lo da `DodgeFeedback`) |

## 5. Reiniciar el nivel sin recargar la escena

Todo el estado del héroe se puede limpiar con dos llamadas (la derrota o "Reintentar" de la tarea 35):

```csharp
knight.Respawn(spawnPoint.position, spawnPoint.rotation);  // vida, posición, golpes, habilidades y recargas
bard.Revive(spawnPoint.position + offset);                  // vida, posición y vuelve a cantar
```

`Respawn` llama a `ResetForRestart()` de todo componente que implemente `IRespawnable` (hoy `PlayerCombat` y
`AbilityCaster`). Si añades algo con estado al héroe, impleméntalo ahí. Recargar la escena también funciona.

## 6. Capas y colisiones

Las capas están en `Scripts/Core/GameLayers.cs` y deben coincidir con **Project Settings > Tags and Layers**.
El Knight ignora la capa `Ally` al moverse (`CharacterController.excludeLayers`) para que la bardo no lo bloquee.

> Aviso: la matriz de colisiones física (`Project Settings > Physics`) está con todas las capas activadas entre sí;
> el commit de la tarea 3 no la cambió. Si con muchos enemigos se empujan entre ellos, desactiva allí `Enemy` con `Enemy`.

## 7. Fase 2: acuerdos entre las líneas A y B

### Efectos de estado (`StatusEffects`, tarea #50)

Componente junto al `Health`. Todo enemigo nuevo que pueda ser aturdido, ralentizado, quemado o provocado debe llevarlo y
respetarlo (el prefab del soldado ya lo tiene; Bruto y Teniente lo heredan):

- Aturdido (`IsStunned`): no se mueve, no ataca ni lanza nada. `EnemySoldier.Stun(s)` ya delega en él.
- Ralentizado (`SpeedMultiplier`): multiplica la velocidad del `NavMeshAgent` (el soldado lo hace solo).
- Quemado: `StatusEffects.Burn(dps, segundos, fuente, equipoDeLaFuente)`. Daña con `Interrupts=false` y `Quiet=true`.
- Provocado (`TauntTarget`): si no es null, es el objetivo obligado. El soldado ya lo respeta en `UpdateChase`.
- Eventos `Started(StatusKind)` y `Ended(StatusKind)` para efectos y sonido.

Un enemigo propio de la línea B (arquero, bruto) solo tiene que: leer `IsStunned` antes de moverse o atacar, multiplicar su
velocidad por `SpeedMultiplier` y usar `TauntTarget` si no es null. Sin el componente se comporta como antes.

### Aviso de ataque (A1)

Componente `Telegraph` (`Scripts/Combat/Telegraph.cs`, tarea #121). Una llamada por forma, con posición, tamaño y duración:

- `Telegraph.Circle(posición, radio, segundos)`, `Line(origen, dirección, largo, ancho, segundos)`,
  `Cone(origen, dirección, radio, ángulo, segundos)` y `Ring(centro, radioFinal, segundos)`.
- Devuelven un `TelegraphShape` que se apaga solo al llenarse; `Cancel()` lo apaga antes (si aturden al atacante).
  `Progress` (0 a 1) y `Remaining` dicen cuánto falta.
- Tres capas: área en rojo oscuro, relleno que crece hasta el borde y destella los últimos 0,12 s, y un borde de 12 cm que
  marca el límite exacto desde el primer instante. Se apoya en el suelo que haya debajo (capa `Ground`).
- Salen de un pool y no reservan memoria en combate. `Telegraph.Prewarm(n)` los crea de antemano; `CancelAll()` los apaga todos.
- Quien dibuja el aviso es la línea B; el tiempo de aviso y el daño los pone quien programa el ataque.
- Fotos de prueba sobre el empedrado, la tierra y el pasto del nivel: *The Last Beat > Avisos de ataque > 2. Fotos en Nivel1_v2*.

### Caída de héroes y compañeros

Aldren o Lira caen = derrota (`LevelFlow`). Brasa y Gromm caen = `Fell`, fuera de combate, sin derrota.

### Escena de pruebas de la línea A

Las mecánicas nuevas se prueban en `Scenes/Test_Fase2.unity` (menú *The Last Beat > Fase 2 > 2. Construir Test_Fase2*), no en
`Nivel1_v2`, que es de la línea B. Brasa y Gromm entran a `Nivel1_v2` en un PR aparte, acordado con la línea B.

## 8. Guía para la línea C: cómo entra tu trabajo al nivel sin tocar código

Todo lo de esta sección se probó con `The Last Beat > Fase 2 > ...` y con las pruebas automáticas de `Test_Fase2`.

### Efectos visuales (#63 y K4)
1. Corre una vez *The Last Beat > Fase 2 > 3. Preparar biblioteca de efectos y carpeta de modelos*. Deja en
   `VFX/Resources/VfxLibrary.asset` una entrada vacía por cada `VfxKind` nuevo (lista **Extras**).
2. Haz tu prefab con `PooledEffect` en `VFX/Prefabs` y arrástralo a la entrada de su tipo. Nada más: el código ya llama a
   `Vfx.Play` y `Vfx.Follow` con ese tipo. Mientras la entrada esté vacía no pasa nada (no hay errores).
3. **Estados** (`StunStars`, `SlowFrost`, `Burning`, `TauntMark`): salen solos sobre quien tiene el estado, en el hijo
   `Anclaje_Cabeza` del prefab de juego (todos lo traen: ver «Anclajes para los efectos» en `ARTE_Y_AUDIO.md`; sin él, a 2,4 m del
   suelo). `StunStars`, `SlowFrost` y `Silenced` (Lira) ya tienen prefab (#63); quemado y provocado siguen con el ícono dibujado por
   código, que desaparece solo cuando se les ponga el suyo.
4. Los efectos de ataque de Brasa, Gromm, el arquero, el bruto y Varkas se enganchan cuando se programa cada ataque
   (#53, #54, #55, #56 y #57): los tipos ya existen en `VfxKind`.

### Modelos de Gromm y de los aldeanos (#43, #45, #47)
- Deja el **prefab de modelo** en `Assets/_Project/Prefabs/Modelos/`: `Gromm.prefab` y `Aldeano.prefab` (malla, materiales,
  `Animator` y el hijo `Anclaje_Cabeza`). Pivote en los pies, mirando a +Z, **sin colliders** (los quita el builder).
- *The Last Beat > Nivel v2 > 1. Construir* los usa en lugar de las cápsulas si existen. Avisa a la línea B antes de
  correrlo: ese menú borra y regenera `Nivel1_v2/Generado` (y el vestido del kit); después del kit usa solo el menú de
  Ambiente. Si solo cambias el modelo, mejor pídele a la línea B que lo ponga a mano como hijo `Modelo`.
- Parámetros de Animator opcionales, solo se escriben los que tu controller tenga (nada falla si falta alguno):
  - Gromm provisional (`TankPlaceholder`): `Speed` (float), `Kneel` (bool), `Hit` y `Die` (triggers).
  - Aldeano (`VillagerPlaceholder`): `Speed` (float), `Cower` y `Push` (bool) y `Celebrate` (trigger).
- Con modelo animado, el aldeano y Gromm ya no se achatan para agacharse: lo hace su clip.
- **Aldeanas en `Nivel1_v2` (#45):** *The Last Beat > Nivel v2 > Integrar aldeanas (sin regenerar)* cambia la cápsula de los 8 aldeanos por
  `Aldeano.prefab` (repetible, no toca la escena más allá del hijo `Modelo`). El color y la celebración de cada una salen de su puesto entre
  hermanos (`Aldeano_1`...`Aldeano_8`), así que no hay que reordenarlos. En el final, `Nivel1Director` dispara `Celebrate` en todas sobre el
  siguiente tiempo de la música. `SetPushing` (parámetro `Push`) sigue sin quien lo llame: el desvío del granero no está hecho.

### Avisos de ataque en el suelo (#116)
Los avisos usan cuatro materiales de `Resources/Avisos`: `Aviso_Area`, `Aviso_Relleno`, `Aviso_Borde` y `Aviso_Destello` (el relleno en
los últimos 0,12 s). Se pueden editar o cambiar por otros **con el mismo nombre** (textura, brillo, otro shader) sin tocar código. Las
formas son mallas planas hacia arriba: círculo y media luna de radio 1, línea de 1 × 1 hacia +Z y anillo de radio 1. Ojo: con el
pueblo apagado el posprocesado le quita color a todo; prueba el material con las fotos del menú *Avisos de ataque*.

### Casas y props (K5)
- Para que *Kit > 2* y *Kit > 3* no pisen una pieza que mejoraste, añade el componente **`KitProtegido`** a la raíz de su
  prefab (en `Scripts/Level`). Los generadores se la saltan y lo avisan en la consola. Para regenerarla, quita el componente.
- Los prefabs conservan nombre, pivote y colliders: la escena no se toca.

### Modelos del soldado, bruto y Varkas
`Bruto.prefab` y `Teniente.prefab` son variantes de `Soldado.prefab`: cambia el hijo del modelo en la variante. Los
parámetros de Animator son los de la sección 6 de `ARTE_Y_AUDIO.md`.

## 9. Base de IA de compañeros (tarea #51)

Para Gromm, Brasa y, más adelante, Lira (#52). Todo está en `Scripts/Companions`.

### Cómo se monta un compañero
Un objeto con `NavMeshAgent`, `Health`, `StatusEffects` y `CompanionBrain` (más el caster si tiene habilidades). El
comportamiento sale de un `CompanionRole` (ScriptableObject en `ScriptableObjects/Companions/`):

| Rol | Asset | Qué hace |
|---|---|---|
| Apoyo (Lira) | `Rol_Apoyo` | Se queda atrás y huye. Perderlo es derrota |
| Daño a distancia (Brasa) | `Rol_Distancia` | Se queda a distancia y se aleja si alguien se acerca |
| Tanque (Gromm) | `Rol_Tanque` | No huye: sale a pelear con el enemigo más cercano a él o al caballero |

Todo se ajusta en el asset (puesto, radios, velocidades, correa, si los enemigos lo atacan, si caerlo es derrota). Los
assets no se pisan al regenerar la escena de pruebas.

### Qué hace el cerebro
- **Puesto sin estorbar:** a `Follow Distance` del caballero, a un lado de su espalda (`Slot Angle`), nunca por delante.
  Se aparta de los demás compañeros y de Lira (`Separation`).
- **Peligro:** huye con histéresis (entra en `Danger Radius`, sale en `Safe Radius`).
- **Atascos:** se recoloca; si el caballero se aleja mucho, se teletransporta junto a él.
- **Efectos de estado:** aturdido no se mueve, ralentizado va más lento (`StatusEffects`).
- **Caída:** `Fell` avisa y queda fuera de combate; `Defeated` solo si el rol lo marca. Los enemigos dejan de atacarlo.
- **Depuración:** selecciona al compañero en Play para ver sus Gizmos (puesto, radios, objetivo y estado).

### Lo que el cerebro le ofrece a las habilidades
`Enemies`, `NearestEnemy(radio)`, `CountEnemiesNear(punto, radio)`, `BestCluster(alcance, radioGrupo)` (el centro del grupo
más grande, para la Bola de fuego), `AnyoneWindingUpAgainst(héroe)` (reaccionar a un golpe preparado) y
`AddMoveLock`/`RemoveMoveLock`. No reserva memoria durante el combate.

### Habilidades
Subclasa `CompanionAbility` y `CompanionAbilityData` (ver `Debug/DebugAreaAbility.cs` como ejemplo mínimo). El
`CompanionAbilityCaster` lleva la recarga, el casteo, la quietud y el "una a la vez":
- Un golpe que interrumpe (`DamageInfo.Interrupts`), un aturdimiento o la caída **cancelan el casteo** y dejan una recarga corta.
- Eventos para animación, efectos y HUD: `CastStarted`, `Released`, `Cancelled`, `CooldownStarted`, `CooldownFinished`.
- `CastSpeedMultiplier` y `AreaMultiplier` los pide quien los necesite (la canción de Lira, en #54).
- Animación opcional: el trigger de `animTrigger` al empezar y `CastInterrupted` al cortarse, solo si el controller los tiene.

### Probarlo
`Test_Fase2` trae un compañero de distancia (**Aprendiz**, con un golpe de prueba) y un tanque (**Roca**): se ponen junto al
caballero, el Aprendiz huye de quien se le acerca, la Roca sale a pelear, y **F11** hace que el Aprendiz castee sobre el
enemigo más cercano (un golpe que interrumpe lo cancela).

## 10. Gromm, el demonio tanque (tarea #53)

Prefab: `Prefabs/Heroes/Gromm.prefab` (modelo provisional: cápsula ocre con cuernos; la línea C cambia el hijo `Modelo` por el
definitivo y conserva los anclajes `Anclaje_Cabeza`, `Anclaje_PunoIzq` y `Anclaje_PunoDer`). Componentes: `CompanionBrain` con
`Rol_Tanque`, `CompanionAbilityCaster`, `QuakeAbility`, `RockWallAbility`, `GrommCompanion` y `GrommAI`. Valores en
`ScriptableObjects/Companions/Gromm/` (Temblor y Muro de roca) y en `docs/DISENO_COMBATE.md`.

### Para el director del nivel (línea B)
`GrommCompanion` conserva la API de `TankPlaceholder`: `Join(Transform)`, `MoveTo(Vector3)`, `Warp(Vector3)`, `HasArrived`,
`IsJoined` y el evento `Fell`. Además `StartDefending()` lo deja defendiendo su punto como antes del rescate (no baja de 1 de
vida, se arrodilla al 15 %). Cambiar el tanque provisional por Gromm en `Nivel1Director` es cambiar el tipo del campo `tank`; no se
hizo aquí para no tocar `Nivel1_v2` (se acuerda con la línea B).

### Para los enemigos a distancia (línea B: arquero #55, bruto #56 y Varkas #57)
Un enemigo que prepara un ataque contra un aliado desde lejos avisa con
`GrommAI.BroadcastThreat(posiciónDelAtacante, healthDelObjetivo)` y Gromm decide si levanta el Muro de roca entre ambos. El muro está
en la capa `Ground`: para saber si tapa un disparo o la Orden de silencio usa `Physics.Linecast` con `GameLayers.ObstacleMask` o
`RockWall.Blocks(desde, hasta)`. Aturdir (Temblor) y provocar (Golpe de compás) pasan por `StatusEffects`: ver la sección 7.

### Comportamiento
- **Golpe de compás (básico):** cada dos tiempos de `MusicLayerController.Beat`, 15 de daño en 2,5 m y provoca 3 s. Solo si Lira
  canta y lo potencia (`RequireSong`). Sin música usa un metrónomo.
- **Temblor:** con 3 o más enemigos a 4 m, o si uno prepara un golpe contra Lira o Brasa. Aturde 1,5 s (+0,5 s con la canción).
- **Muro de roca:** ante un aviso de amenaza o con un grupo de 4 o más acercándose a un aliado frágil. Dura 5 s (+2 s con la canción).
- **Se interpone:** `CompanionBrain` con `guardAllies` lo coloca entre el enemigo y Lira o Brasa.
- **Animator (opcional):** `Speed`, `Kneel`, `Hit`, `Die`, `Beat`, `Quake`, `Wall`. Efectos: `BeatWave`, `QuakeRing`, `QuakeCracks`,
  `RockWallRise`, `RockWallCrumble` y `TauntMark`.

> Aviso para quien cree ScriptableObjects por código: cada clase de datos debe estar en un archivo con **su mismo nombre**
> (`QuakeAbilityData.cs`). Si no, Unity guarda el asset sin script y las referencias salen vacías.

## 11. Brasa, la bruja de fuego (tarea #54)

Prefab: `Prefabs/Heroes/Brasa.prefab` (modelo provisional: cápsula naranja con sombrero; la línea C cambia el hijo `Modelo` por el
definitivo y conserva los anclajes `Anclaje_PuntaBaculo` y `Anclaje_Cabeza`). Componentes: `CompanionBrain` con `Rol_Distancia`,
`CompanionAbilityCaster`, `SparkAbility`, `FireballAbility`, `FlameCurtainAbility`, `BrasaCompanion` y `BrasaAI`. Valores en
`ScriptableObjects/Companions/Brasa/` y en `docs/DISENO_COMBATE.md`. Tiene 90 de vida; si cae queda fuera de combate (`Fell`), no es derrota.

### Para el director del nivel (línea B)
Brasa "acompaña desde el inicio": basta con poner el prefab en la escena junto al caballero; busca solo a quién seguir. No necesita
`Join`. Los enemigos la atacan (se registra en `HeroTargets`). Para reiniciar el nivel: `CompanionBrain.Revive(posición)`.

### Hechizos
| Hechizo | Qué hace |
|---|---|
| **Chispa** (básico) | Proyectil sin casteo: 12 de daño, 10 m, uno cada 1,2 s. Se detiene contra paredes y el Muro de roca de Gromm |
| **Bola de fuego** | Castea 1,5 s con una marca en el suelo que se puede esquivar; bola en arco; explota en 3 m con 45 de daño; recarga 9 s |
| **Cortina de fuego** | Castea 1 s; línea de 8 m durante 5 s que ralentiza (a la mitad) y quema 8 por segundo durante 3 s; recarga 14 s |

Todo lo que castea se **cancela** si la golpean con algo que interrumpe (`DamageInfo.Interrupts`). **Con la canción de Lira** castea un 40 %
más rápido (`BuffEffect.castSpeedMultiplier`) y con un 30 % más de área; el área extra solo vale para Brasa, no para Gromm.

### Qué decide la IA (`BrasaAI`)
- Con un enemigo a menos de 4 m no castea Bola ni Cortina: `CompanionBrain` la hace alejarse. Solo dispara la Chispa.
- **Bola de fuego:** a los enemigos que Gromm aturdió, o al centro del grupo más grande (3 o más).
- **Cortina de fuego:** entre el grupo que se acerca y Lira (3 o más enemigos, ninguno encima ya).
- **Chispa:** al enemigo más cercano a su alcance, si ninguna pared lo tapa.

### Para la línea C
Efectos (`VfxKind`): `SparkTrail`, `SparkImpact`, `FireballMark`, `FireballFlight`, `FireballExplosion`, `FireCurtain` y `Burning` (llama sobre el enemigo
quemado, sale solo por `StatusEffectVfx`). Animator (opcional): `Speed`, `Hit`, `Die` y los triggers `Spark`, `FireballCast`, `FireballThrow`,
`CurtainCast` y `CastInterrupted`. Los materiales de los proyectiles y las marcas son provisionales: están en los assets de datos de cada hechizo.

## 12. Varkas, el teniente corrupto (tarea #57)

`Varkas` es un componente que va en `Prefabs/Enemies/Teniente.prefab` junto al `EnemySoldier` (menú *The Last Beat > Fase 2 > 6. Convertir el
Teniente en Varkas*, que también le pone 600 de vida). El soldado le da el movimiento, la muerte y el pool, así que **`Nivel1_v2` lo usa sin
cambios**: sigue siendo el Teniente del pool de la arena F2 y `ArenaEncounter` lo cuenta como siempre. Mientras Varkas ataca, el soldado no se
mueve (`EnemySoldier.AddHold`) y no prepara sus propios golpes (`SuppressOwnAttacks`).

### Ataques
| Fase | Ataque | Qué hace |
|---|---|---|
| 1 | **Barrido** | Media luna de 4,5 m, 20 de daño, aviso de 0,9 s |
| 1 | **Lanzada** | Línea de 9 m hacia Lira, 25 de daño, aviso de 1 s; después queda **clavado 1,5 s** y recibe un 50 % más de daño. La detienen las paredes y el Muro de roca |
| 2 | **Orden de silencio** | Anillo que crece hasta 9 m en 1,5 s; corta la canción y el casteo de los compañeros y Lira no canta durante 6 s (`SongBuff.Silence`). **El Muro de roca de Gromm la bloquea** |
| 2 | **Salto** | Círculo de 3 m sobre Lira o Brasa, 30 de daño, aviso de 1,2 s |

A media vida (`phase2At` = 0,5) pasa a la fase 2, avisa con el letrero **«Varkas: ¡Basta de ruido!»** (`LevelFlow.Announce`) y sigue usando el Barrido.
Un **aturdimiento** (el Temblor de Gromm) cancela el ataque en curso y apaga su aviso.

### Para el HUD y las escenas (líneas A y B)
`Varkas.Health`, `Normalized` (para la barra de jefe de #64, con la marca en `Phase2Threshold`), `Phase`, los eventos `PhaseChanged(int)` y `Defeated(Varkas)`
(para la escena `teniente_cae` de #60), y los estáticos `Varkas.AnyPhaseChanged` y `Varkas.AnyDefeated`. `SongBuff.IsSilenced` dice si Lira está silenciada
(el ícono de la canción en #64). `Varkas.AutoAttack = false` lo deja sin elegir ataques (cinemáticas); `DebugForceAttack(ataque, blanco)` lanza uno ya.

### Avisos en el suelo (A1)
Varkas usa el componente de A1 (`Telegraph`, tarea #121, sección 7): media luna en el Barrido, línea en la Lanzada, anillo que crece en la Orden de silencio y
círculo en el Salto. Reemplazó a `PlaceholderTelegraph`, que dibujaba el círculo y la media luna de espaldas a la cámara cenital (no se veían).

### Sonidos y arte (líneas B y C)
Usa los `EnemySounds` del prefab: `windup` (Teniente_Aviso) al empezar cada ataque, `swing` (Teniente_Golpe) al soltarlo y `spawn` (Teniente_Grito) en la Orden de silencio y
en el cambio de fase. Animator (opcional): `Speed`, `Sweep`, `Lance`, `Silence`, `Leap` y `PhaseChange`. Efectos de la línea C: `SweepTrail`, `LanceTrail`, `SilenceWave`,
`LeapImpact` y `PhaseChange`.

## 13. Interfaz de la fase 2 (tarea #64)

`PartyHud` va en `Prefabs/UI/Hud.prefab` junto a `GameHud` (menú *The Last Beat > Fase 2 > 7*). Como `GameHud`, construye su Canvas por código y se
arma sola con lo que haya en la escena; no hay que cablear nada.

- **Panel del grupo** (debajo del panel del caballero y la bardo): una fila por cada `CompanionBrain` que no sea de apoyo (Brasa y Gromm): nombre,
  barra de vida y las recargas de sus habilidades (una casilla por ranura del `CompanionAbilityCaster`; borde dorado mientras castea). Si cae, la fila
  queda en gris con «FUERA DE COMBATE». El nombre sale de `CompanionBrain.DisplayName` (vacío = el nombre del objeto).
- **Barra de Varkas** (arriba al centro): vida, marca del cambio de fase a media vida (`Varkas.Phase2Threshold`) y el aviso «FASE 2». Aparece cuando hay un
  `Varkas` vivo en la escena y desaparece 2 s después de caer.
- **Ícono de la canción** (en `GameHud`): cuando Varkas la silencia (`SongBuff.IsSilenced`) se ve violeta con la X, con el temporizador del silencio largo y la
  etiqueta «SILENCIO» en lugar de «CANCIÓN».
- **Íconos de las habilidades de Brasa y Gromm:** salen de `CompanionAbilityData.icon`. Hasta que existan se ve un recuadro de color con la inicial. Los prompts y
  los nombres de archivo están en `docs/arte/PROMPTS_ICONOS_FASE2.md`; con los PNG en `Art/UI/Icons`, el menú *Fase 2 > 8* los asigna.
- **Volumen y pausa (revisado):** el volumen por grupo (`VolumeSettings`: general, música, efectos y ambiente) usa los cuatro parámetros expuestos de
  `MainMixer` y se aplica al arrancar cada escena. La pausa pone `Time.timeScale = 0` y `AudioListener.pause = true`, así que se detiene el audio de combate
  (música, efectos y ambiente); los sonidos de los menús usan `ignoreListenerPause` y siguen sonando. No hizo falta cambiar nada.

## 14. La bardo sobre la IA de compañeros (tarea #52)

Lira ahora se mueve con el mismo `CompanionBrain` que Brasa y Gromm, con el rol de apoyo (`Rol_Apoyo`, ya está en `Bardo.prefab`). `BardCompanion` **conserva
toda su API** (`State`, `StateChanged`, `Died`, `AddMoveLock`/`RemoveMoveLock`, `AimAt`, `Revive`, `DangerRadius`, `IsStunned`, `Health`, `IsDead`), así que
`LevelFlow`, `Nivel1Director`, el HUD, el minimapa, la música, `BardCombatAI`, las habilidades y `BardAnimator` funcionan sin cambios. Lo único que sigue
siendo solo suyo es apuntar mientras lanza una habilidad (`AimAt`), avisar de su caída (perderla es una derrota: `Rol_Apoyo.lossIsDefeat`) y reiniciar su
canción y sus habilidades al revivir.

- **Mismos valores que antes** (los de `Rol_Apoyo`): se queda a 3,5 m del caballero, huye con histéresis de los enemigos a menos de 5 m (vuelve a 7,5 m), correa
  de 7 m, se recoloca si se atasca y se teletransporta si el caballero se aleja más de 25 m.
- **Mejoras:** se coloca a la espalda del caballero (nunca por delante), no se amontona con Gromm ni con Brasa, respeta el aturdimiento y la ralentización
  (`StatusEffects`) y **busca refugio detrás de Gromm** cuando huye y él está en el grupo (`CompanionRole.seeksShelter`, `shelterDistance`).
- Los valores se ajustan en `ScriptableObjects/Companions/Rol_Apoyo.asset`. Si un prefab de la bardo no tiene el rol asignado, usa unos valores de respaldo iguales a los
  del asset (`CompanionRole.CreateSupport`).
- Para poner la bardo sobre la IA en un proyecto que no la tenga: *The Last Beat > Fase 2 > 9. Poner la bardo sobre la IA de compañeros*. Las instancias del prefab
  (Pueblo, Nivel1_v2, Test_Combo) lo reciben solas, sin cambios en las escenas.

## 15. Brasa, Gromm y Varkas en Nivel1_v2 (tarea #60)

Están integrados en `Nivel1_v2.unity` con los modelos provisionales:

- **Gromm** (`Prefabs/Heroes/Gromm.prefab`, objeto `DemonioTanque`) reemplazó al tanque provisional, en el mismo punto y mirando al mismo lado. `Nivel1Director` lo usa por la interfaz
  `IRescuedCompanion` (`Join`, `MoveTo`, `Warp`, `HasArrived`, `IsJoined`, `Fell`) que cumplen Gromm y el tanque provisional, y al empezar el nivel le ordena `StartDefending()`: defiende su
  punto (no baja de 1 de vida) hasta que se limpia la arena del rescate (F1), donde se une al grupo.
- **Brasa** (`Prefabs/Heroes/Brasa.prefab`) acompaña al grupo desde el inicio, junto a la bardo. No hay que hacerle nada desde el director.
- **Varkas** va en `Teniente.prefab`, el del pool de la arena F2: sale como siempre y la arena cuenta su muerte. Sale el letrero «Varkas: ¡Basta de ruido!» al pasar a la fase 2.
- El HUD (`Hud.prefab`) ya trae el panel del grupo y la barra de Varkas.

**Cómo se hizo sin pisar el vestido del kit:** *The Last Beat > Nivel v2 > Integrar Brasa, Gromm y Varkas (sin regenerar)* cambia solo esas piezas y se puede repetir.
*Nivel v2 > 1. Construir* también coloca ahora a Gromm y a Brasa (con las mismas piezas), pero sigue regenerando `Generado` y borra el vestido: después del kit, usar solo el menú de integración y el de Ambiente.

**Para cambiar los modelos** (línea C): editar el hijo `Modelo` de los prefabs `Gromm`, `Brasa` y `Teniente` (Varkas), nunca la escena.

**Comprobado:** *Nivel v2 > 3. Validar nivel* da todo ✅ y `Nivel1V2Builder.RunLevelProbe` (con pantalla) juega el nivel de punta a punta (rescate con Gromm, Varkas con las dos fases y el final) hasta la victoria, con 0 errores en la consola.

## 16. Demonio arquero (tarea #55, línea B)

`Prefabs/Enemies/Arquero.prefab` es una variante del soldado (más bajo, verde oliva y con un arco provisional) con el componente
`ArcherAttack`. Como Varkas, el soldado le da el movimiento, la muerte, el pool y los estados (`SuppressOwnAttacks`), y se planta a
distancia de tiro (`attackRange` 10 m). Menú *The Last Beat > Enemigos > Crear o actualizar el arquero*.

| Acción | Qué hace |
|---|---|
| **Flecha apuntada** | Línea de aviso de 0,8 s hasta la primera pared; dispara en esa dirección: 12 de daño, 14 m. Se clava en paredes y en el Muro de roca |
| **Lluvia de flechas** | Círculo de 2,5 m bajo su blanco; a los 1,2 s caen las flechas: 14 de daño a quien siga dentro. Recarga 9 s |
| **Huida** | Si un héroe se acerca a 4 m, se aleja 1,2 s por el NavMesh (abriéndose a los lados si choca); después puede disparar |

- Blanco: el que lo provocó (`StatusEffects.TauntTarget`), si no Lira, si no Brasa (o la compañera a distancia más cercana), y siempre con
  línea de tiro limpia. Al apuntar avisa a Gromm con `GrommAI.BroadcastThreat`, que puede levantar el muro antes del disparo.
- Un aturdimiento (o un golpe pesado) cancela el disparo y su aviso. `AutoAttack = false` lo deja quieto; `DebugForce(acción, blanco)` lanza una.
- Flechas: `EnemyArrow`, con pool. Sonidos: `windup` = `Flecha_Aviso`, `swing` = `Flecha_Disparo` (EnemySounds) e `impact` = `Flecha_Impacto`.
- Línea C: Animator `Speed`, `Aim`, `Attack`, `Rain`, `Retreat`; efectos `ArrowTrail`, `ArrowImpact` y `ArrowRain`; anclaje `Anclaje_Arco`.
  El modelo definitivo (#47) se cambia en el hijo del modelo de la variante.
- Prueba automática: `-executeMethod TheLastBeat.DebugTools.ArcherProbe.Run` (sin `-quit`) sobre `Test_Fase2`; resultado en `Logs/arquero_probe.txt`.

## 17. Demonio bruto (tarea #56, línea B)

`Prefabs/Enemies/Bruto.prefab` (la variante grande del soldado que ya usa la arena del patio) lleva el componente `BruteAttack` y una maza
provisional en la mano derecha. Como el arquero, el soldado le da movimiento, muerte, pool y estados (`SuppressOwnAttacks`). No se tambalea
con los golpes pesados (`heavyHitStun` 0): solo el aturdimiento le corta un ataque. Menú *The Last Beat > Enemigos > Actualizar el bruto*.

| Ataque | Qué hace |
|---|---|
| **Mazazo** | Círculo de 3,5 m delante de él, 1,2 s de aviso; 25 de daño, empuja y corta la canción de Lira y el casteo de Brasa (golpe que interrumpe). Después queda 1,2 s recuperándose (`IsRecovering`) |
| **Arremetida** | Línea de 10 × 1,6 m con 1 s de aviso; corre en línea recta y arrolla (20 de daño, aparta a un lado). Si choca con una pared o con el Muro de roca queda aturdido 2 s (`Crashed`) |

- Blanco: el que lo provocó (`TauntTarget`) y si no el que persigue el soldado. La Arremetida avisa a Gromm con `GrommAI.BroadcastThreat`.
- `AutoAttack = false` lo deja quieto; `DebugForce(ataque, blanco)` lanza uno. Eventos `ActionStarted`, `ActionLanded` y `Crashed`.
- Sonidos: `windup` = `Bruto_Aviso` y `swing` = `Bruto_Golpe` (también en el choque). Línea C: Animator `Speed`, `Attack` (Mazazo), `Charge`
  y `Stunned`; efectos `SmashImpact`, `ChargeDust` y `ChargeCrash`; anclaje `Anclaje_Maza`.
- Prueba automática: `-executeMethod TheLastBeat.DebugTools.BruteProbe.Run` (sin `-quit`) sobre `Test_Fase2`; resultado en `Logs/bruto_probe.txt`.
  Fotos del soldado, el arquero y el bruto en el mercado: *The Last Beat > Enemigos > Fotos de soldado, arquero y bruto*.

## 18. Los modelos de Kevin en los prefabs de juego

Menú **The Last Beat > Fase 2 > 12. Montar los modelos de Kevin en los prefabs de juego** (se puede repetir). Pone `Prefabs/Modelos/<Nombre>.prefab`
como hijo `Modelo` de `Heroes/Brasa`, `Heroes/Gromm`, `Enemies/Arquero`, `Enemies/Bruto` y `Enemies/Teniente` (Varkas). En las tres variantes
del soldado apaga el `Modelo_Soldado` heredado, anula la escala del prefab de juego en el modelo (el modelo de Kevin ya viene a su tamaño),
apunta `EnemySoldier` y `CharacterAnimationBridge` al Animator nuevo y apaga el arco y la maza provisionales. El prefab de Kevin no se toca.

**Animaciones:** el código se adaptó a los controllers (parámetros y tiempos en `docs/ARTE_Y_AUDIO.md`, sección 6).

**Efectos:** cada habilidad busca el efecto de Kevin del modelo (`GetComponentInChildren<...>(true)` en `Awake`, antes de que se suelte a la raíz de la
escena) y le dice dónde apuntar justo antes de lanzar el trigger (`Aim`, `Radius`, `Length`, `Duration`). El efecto sale solo con el evento de la
animación. Cuando el efecto de Kevin existe, el provisional correspondiente deja de dibujarse (el daño y la lógica no cambian):

| Personaje | Efectos de Kevin conectados | Provisional que se apaga |
|---|---|---|
| Brasa | `BrasaSparkVfx`, `BrasaFireballVfx` (círculo de runas, bola y explosión), `BrasaFireCurtainVfx` | esfera y estela de la Chispa; marca del suelo, bola y explosión; muro de llamas |
| Gromm | `GrommSlamVfx` (Golpe de compás y Temblor), `GrommRockWallVfx`, `GrommTauntMarkVfx` (`Mark` por cada provocado) | onda del compás, anillo y grietas del Temblor, rocas del Muro (el collider y el `NavMeshObstacle` siguen) |
| Bruto | `BruteSmashVfx`, `BruteChargeVfx` (con `PlayCrash`) | impacto, polvo y choque provisionales, y el aviso genérico de A1 (el aviso del suelo es el de Kevin, `drawWarning` encendido) |
| Varkas | `VarkasSweepVfx`, `VarkasLungeVfx`, `VarkasLeapVfx` (con su aviso del suelo), `VarkasSilenceVfx` (su anillo es el aviso y el efecto) y los que salen solos (cambio de fase, estela) | los avisos genéricos de A1 en esos ataques |
| Arquero | `ArcherAimedShotVfx` (la flecha con estela y chispas) y `ArcherArrowRainVfx` (la flecha que sube y la lluvia), llamados desde `ArcherAttack` | la flecha de cubos de `EnemyArrow` y las flechas y el polvo de la lluvia provisionales; su línea y su aro los sustituyen al aviso genérico de A1 (`Telegraph`), que solo sale sin modelo |

Pendiente de la línea C: el evento `OnHit` en el tajo del soldado.

## 19. Ajustes tras probar el nivel (pista curativa, íconos, alcance de los aliados)

- **Pista de baile** (`DanceFloorAbility`): cura también a los `CompanionBrain` vivos dentro del radio y avisa con el evento estático `FloorOpened(centro, radio, segundos)`.
  Cada compañero con `seeksHealingFloor` decide una vez según su vida (`CompanionRole`, ver `docs/DISENO_COMBATE.md`) y pasa a `BrainState.Healing`.
  `DebugOpenAt(punto)` la abre sin lanzar la habilidad (pruebas).
- **Íconos de estado** (`StatusEffectDebugView`): un cartel que mira a la cámara, distinto por estado (estrellas, copo, llama, «!»), dibujado por código. Si existe
  `Resources/Estados/estado_aturdido|ralentizado|quemado|provocado.png`, lo usa en su lugar; si el estado tiene prefab en `VfxLibrary`, ese manda. El provocado no
  se dibuja si Gromm tiene su marca (`GrommTauntMarkVfx`). Prompts de los PNG en `docs/arte/PROMPTS_ICONOS_FASE2.md`.
- **Alcanzar al caballero** (`CompanionBrain`): corren hasta `catchUpMaxMultiplier` (1,8) veces más rápido cuanto más lejos de su puesto
  (`catchUpStartDistance` a `catchUpFullDistance`). El teletransporte es el último recurso: tras `stuckTime` (4 s) fuera de cámara o `stuckTimeVisible` (8 s) a la vista,
  con un destello de salida y de llegada.
- **Arena** (`ArenaEncounter.Begin`): antes de cerrar la barricada reúne al grupo; los compañeros y la bardo corren hasta estar a menos de `gatherRadius` (8 m) del caballero
  y la puerta se cierra entonces, o a los `gatherTimeout` (3,5 s) llevando junto a él a quien no llegó. `CompanionBrain.Regroup`, `IsNear` y `TeleportToLeader` son la API.
  **Línea B:** `ArenaEncounter` es de Alejandro; el cambio solo retrasa el cierre y no toca los spawners.
- **Enemigos que heredan del soldado** (`InheritedModelCleanup`): el bruto, el arquero y el Teniente destruyen al nacer el `Modelo_Soldado` heredado cuando el modelo de Kevin ya está: ahorran
  cerca de 6.000 triángulos y 60 transforms por enemigo del pool. `HitFlash` ahora elige el primer Animator **encendido**, no el soldado apagado.
- **Build Profiles:** menú *The Last Beat > Fase 2 > 13. Registrar las escenas del juego* pone MainMenu, Prologo, Nivel1_v2 y Epilogo en ese orden (sin él, Jugar falla con
  «La escena 'Prologo' no está en Build Profiles»).

**Pendiente (línea B):** en los videos el caballero rodea la barricada de la plaza por el pasto. Con la reunión previa los aliados ya no dependen de eso, pero conviene
revisar los colliders alrededor de la barricada de `Nivel1_v2`.

## Arqueros en Nivel1_v2 (#55, #44)

- **Dónde salen** (tarea 58: cada tipo se presenta solo antes de mezclarlo): **2 solos en el mercado**, en una horda corta con `Count` 0 entre «Primera
  horda» y «¡Vienen más!»; después mezclados: +2 con los soldados del patio (los brutos que entran por la puerta lateral llegan solos), +2 en los refuerzos
  del rescate y +2 en la 2.ª horda de los adds del teniente. Mismo total de enemigos que antes: los 2 del mercado salieron de «¡Vienen más!» y los del
  patio pasaron de la horda de los brutos a la de los soldados. El validador comprueba la presentación y el tope de 3 arqueros vivos. Mecanismo: `Wave.extraCount` (cuántos extra) y `WaveSpawner.extraPool` (de qué pool), repartidos a intervalos iguales dentro de
  la horda; cuentan para `maxAlive`. Con `Pool_Arquero` compartido (máximo 2 a la vez por horda: la tarea 58 limita la horda a 3 flechas). Se ponen con
  *The Last Beat > Nivel v2 > Integrar arqueros (sin regenerar)* (repetible; `ArchersPerWave` en el builder) y "1. Construir" ya los incluye. Para cambiar la
  cantidad se edita `Extra Count` en el WaveData de cada horda.
- **Efectos de Kevin conectados:** `ArcherAttack` busca `ArcherAimedShotVfx` y `ArcherArrowRainVfx` en Awake (antes de que se suelten a la raíz).
  Flecha apuntada: al soltar, `EnemyArrow.Fire(..., showModel: false)` solo daña y `ArcherAimedShotVfx.Fire` dibuja el vuelo hasta donde
  `EnemyArrow.Preview` dice que acabaría (héroe, pared o Muro de roca). Lluvia: `ArcherArrowRainVfx.Play(centro, radio, aviso)` al marcar el círculo;
  un aturdimiento la corta con `Cancel()`. La flecha que sube al cielo sale sola con el evento `OnHit` del clip. Sin los efectos en el prefab,
  todo vuelve a lo provisional.
- **Pendiente de ver en pantalla:** que la flecha de Kevin salga de la mano del arco y que la lluvia caiga sobre su aro.
- **Animator del arquero:** `Attack` y `SkyShot` se interrumpen hacia `Run` o `Retreat` con `Speed > 0,1` desde 0,1 s después de soltar la flecha. Antes solo salían
  por tiempo (al 1,18 s de 1,30) y pasaban por `Idle`, así que el arquero ya se movía pero resbalaba sin animar los pies. Menú *Arte > Arquero: arreglar que al
  disparar se quede sin andar* (sobre el controller existente); *montar el modelo* ya lo incluye.
- **Brutos extra:** además, +1 bruto (`Wave.heavyCount` y `WaveSpawner.heavyPool`, con `Pool_Bruto`) en los refuerzos del rescate (F1) y en la 2.ª horda de los
  adds del teniente (F2). Se reparte junto a los arqueros en la misma horda (cuenta para `maxAlive`). *Nivel v2 > Integrar brutos extra (sin regenerar)*
  (repetible; `BrutesPerWave` en el builder); "1. Construir" ya lo incluye.
- **Bruto como en Test_47:** la Arremetida va a 7 m/s (`BruteAttack.chargeSpeed`) con el estado `Charge` a x1,63, y el Mazazo mide 3,5 m (`smashRadius`), el tamaño de su efecto: aviso y daño
  coinciden. Antes la carga iba a 13 m/s (con las piernas patinando o, tras un ajuste mal hecho, a x3,02 también en `Test_47`) y el Mazazo a 2,2 m, más pequeño que en la referencia. El choque
  contra un muro ya no sale dos veces (`playWithAnimation` apagado en `BruteChargeVfx`: lo dispara `BruteAttack`). Menú *Arte > Bruto: carga y Mazazo como en Test_47*.
- **Efecto en la dificultad:** los 10 m de la carga tardan 1,4 s en vez de 0,8 (algo más fácil de esquivar) y el Mazazo abarca bastante más (más peligroso). Mirarlo en las pruebas con personas (#67).
- **Ver al bruto:** `BruteShotsProbe` (juego) y `BruteReferenceShots` (`Test_47`) guardan fotos y tiempos en `Logs/bruto_fotos/`.

## Ajustes del teniente (Varkas)

- **Rugido del cambio de fase:** al pasar a la fase 2 Varkas se queda quieto `phaseChangePause` (1,2 s; el golpe de la contera cae a los 0,73 s del clip) y corta el
  ataque que estuviera haciendo. Antes seguía andando (y podía seguir un ataque) mientras el clip rugía. Es un campo de `Varkas` en `Teniente.prefab`: con 0 vuelve a
  como estaba. Es una ventana en la que se le puede pegar; si la pelea queda corta, se baja.
- **Animator:** `Attack` (Barrido), `Silence`, `Leap`, `LungeRecover` y `PhaseChange` se interrumpen hacia `Walk` (y de ahí a `Run`) con `Speed > 0,1` justo después
  del golpe de cada clip. Antes solo salían por tiempo, cerca del final de un clip largo (el Barrido dura 2,2 s y el ataque acaba a los 1,4 s), y Varkas se movía sin
  animar los pies. Menú *Arte > Varkas: arreglar que al atacar se quede sin andar* (sobre el controller existente); *montar el modelo* ya lo incluye.

## Ajustes del soldado
- **`Speed` del Animator contra la velocidad base:** `EnemySoldier` (y Varkas) calculan `Speed` como velocidad ÷ `EnemySoldier.BaseSpeed`, no ÷ `agent.speed`. Con una ralentización
  (hielo...) `agent.speed` baja, y dividiendo por ella marcaba siempre 1: el enemigo corría con las piernas a ritmo normal avanzando a la mitad. Ahora pasa a caminar. Vale para el
  soldado y para el bruto, el arquero y el teniente, que heredan de él. El soldado ya salía bien al atacar: su `Attack` va en una capa de torso con máscara y el tajo cae a los
  0,6 s del `windupTime`, igual que el clip.

## Los efectos del nivel son los de Test_47_Personajes
- **Regla:** el nivel muestra los efectos tal como se ven en `Test_47_Personajes`, **avisos del suelo incluidos**. Test_47 no toca ninguna bandera; en el juego solo se apaga lo que el código
  ya dispara por su cuenta (`Fase2ModelIntegration.ConfigureEffects`): la flecha apuntada y la lluvia del arquero (`playWithAnimation`, las llama `ArcherAttack` al salir la flecha de verdad)
  y la marca de provocados de Gromm. Los avisos de Kevin (`drawWarning` del bruto y de Varkas, `drawRing` del arquero) están encendidos. Menú *Fase 2 > 14. Efectos de Kevin en los prefabs de
  juego* (repetible, sin remontar los modelos); *12. Montar los modelos* ya lo aplica.
- **El aviso genérico (`Telegraph`) solo sale sin modelo de Kevin:** `ArcherAttack`, `BruteAttack` y `Varkas` no lo crean si tienen su efecto. Con modelo, la línea de apuntado del arquero
  se enciende con `ArcherAimedShotVfx.Aim`, y la lluvia, el Mazazo, la Arremetida, el Barrido, la Lanzada y el Salto muestran su aviso con el progreso de la animación (`Windup01`).
- **Si cancelan un ataque** (aturdimiento...), la animación no se entera sola y seguiría con su aviso: el arquero y Varkas la cortan con la reacción al golpe (`Hit`); el bruto ya sale del
  Mazazo con `Stunned`. Cada efecto dice si su aviso se ve con `IsWarning` (lo usan las pruebas, `GroundWarnings`).
- **Orden de silencio de Varkas:** el aviso y el efecto son el anillo de Kevin, que lo da el clip a los 0,53 s (`OnSilence`) y crece hasta 9 m en 1,5 s. El silencio llega a cada héroe cuando el
  anillo lo alcanza (antes silenciaba a todos a los 1,5 s, con el anillo a poco más de la mitad, y además se dibujaba encima el anillo genérico).
- **`AnimationTimingProbe`** (con pantalla, `-executeMethod TheLastBeat.DebugTools.AnimationTimingProbe.Run`) escribe `Logs/anim_timing.txt` con los tiempos reales entre el código y las animaciones del
  arquero, el bruto y el silencio de Varkas. No comprueba nada: sirve para mirar.

## Huida del arquero
- Al huir **se da la vuelta y corre** (`Run`). `ArcherAttack` lo mueve con `agent.Move`, que no cambia `agent.velocity`, así que él mismo escribe `Speed` con lo que de verdad se movió; sin eso el
  valor quedaba en 0 y se deslizaba en reposo (el «no camina después de disparar»). El `Retreat` de `Arquero.controller` (caminar de espaldas, clip a 1 m/s) ya no se usa: huye a unos 4 m/s y
  patinaba. Si más adelante se quiere que retroceda mirando al héroe, hay que bajar la huida a unos 1,5 m/s. La prueba del arquero (`ArcherProbe`) comprueba que huye corriendo.

## 20. Guion del capítulo 1 y letreros (tarea #122, línea B)

- **Fuente única:** `docs/DIALOGOS.md` trae las 17 escenas (el prólogo y el epílogo son los de Kevin, #123) y al final la tabla «Letreros del nivel».
- **Menú *Diálogos > Letreros del guion en Nivel1_v2*** (`Editor/GuionSetup.cs`): importa las escenas y pone cada letrero donde dice su fila: `LevelFlow.campo`,
  `Nivel1Director.campo` o `Ola_X`, horda N (el nombre de la horda, que sale al empezar). Solo cambia textos y es repetible.
- **Después de *Nivel v2 > 1. Construir*** (que vuelve a poner los nombres provisionales de las hordas) hay que correrlo otra vez.
- **Retratos del diálogo:** salen de `Art/UI/Retratos` (antes que `Art/UI/Personajes`), copias limpias que hace
  `Tools/Art/retratos_dialogo.py`: sin el halo blanco del recorte, sin los huecos blancos encerrados y con aire alrededor para que el
  recorte de la cabeza no se salga. Varkas (`Teniente`) y la aldeana (`Habitante`) salen del arte de Kevin en `Art/ConceptArt`.
  Si cambia un dibujo: correr el script y *Diálogos > Importar docs/DIALOGOS.md*.
- **Escenas del nivel:** `mercado_fin`, `puente`, `revelacion` y `teniente_cae` las engancha #60 y `aldeanos_despedida`, #124 (sección 21). El letrero
  del cambio de fase de Varkas es `phase2Text` en `Teniente.prefab` y ya coincide con el guion.

## 21. El guion en el nivel y el granero opcional (tareas #60 y #124, línea B)

- **Disparadores nuevos** (menú *Nivel v2 > Guion: puerta, puente y granero (sin regenerar)*, `Editor/Nivel1V2Guion.cs`; *1. Construir*
  también los crea): `T_Puerta`, de la cara de la muralla hacia el camino, hace sonar `llegada` (espera a que se vaya el letrero de entrada);
  `T_Puente`, entre `Barricada_Patio_N` y la rampa, hace sonar `puente` solo con el patio ya terminado (por eso no es de un solo uso).
- **Director:** `mercado_fin` al limpiar el mercado (y después el letrero `mercadoClearedText`); `revelacion` antes de `union_tanque` si el
  grupo no pasó por el granero; `teniente_cae` al caer Varkas (`Varkas.AnyDefeated`; el diálogo pausa el juego aunque queden adds) y el final
  espera a que termine antes de mover la cámara.
- **Granero (#124): los aldeanos trancan la puerta de los brutos.** Si el grupo pasó por `T_Refugio`, al empezar el patio las 4 primeras
  aldeanas de `Nivel1Director.aldeanos` aparecen en `Salida_Granero` y empujan `Barricada_Brutos` desde `Aldeanos_Puerta_1..4` (animación
  `Push` de Kevin). `ArenaEncounter.Hold(1)` deja salir a los brutos detrás de esa puerta, que no se abre, y la arena termina con los
  soldados: se abre el puente y salen los letreros `aldeanosHoldText` y `bridgeFreeText`. Cruzar el puente es seguir (los brutos se quedan
  trancados). Acercarse a menos de `ayudarRadius` (4 m) de las aldeanas es quedarse a ayudar: sueltan la puerta (`ArenaEncounter.Release`),
  salen los brutos y, al caer, suena `aldeanos_despedida` y vuelven a la salida. Sin granero el patio es el de siempre.
- **`Salida_Granero` está en la calle, no en el granero:** `Escombros_3` (collider de 0,8 m en la capa Ground) tapa la boca del desvío y lo
  deja aislado en el NavMesh. El caballero llega rodeándolo por el pasto, pero los agentes (aldeanas, compañeros) no. El validador comprueba
  que las aldeanas puedan caminar de la salida a sus puestos.
- **Tomas de cámara (#125):** `CamaraLlegada` (los estandartes de las torres de la puerta) y `CamaraTeniente` (el portón del ayuntamiento),
  apagadas como `CamaraFinal`. El director quita el control, enciende la toma `tomaSeconds` (3 s; Espacio, Enter o el botón sur del mando
  la saltan), abre `llegada` o `teniente` con la cámara ya puesta (el diálogo pausa el juego) y al terminar la apaga y devuelve el control.
  Las crea el mismo menú *Guion: puerta, puente y granero*. Varkas sale del ayuntamiento al empezar su toma (la arena F2 empieza ahí, no
  después del diálogo), así ya se le ve en el portón cuando se abre `teniente`.
- **Barricadas del puente (aviso de Sebastián):** el menú *Muros invisibles en los bordes* suma 4 tramos a los lados de `Barricada_Patio_N`
  (z 16) y `Barricada_Puente` (z 29), hasta la muralla, con `NavMeshObstacle` para que tampoco las rodeen los enemigos ni los compañeros.
- **Pruebas:** `GuionProbe` (con pantalla, `-executeMethod TheLastBeat.DebugTools.GuionProbe.Run`, variable `GUION_CAMINO` = `directo`,
  `cruzar` o `ayudar`) juega el nivel entero con los diálogos encendidos y comprueba qué escenas suenan y en qué orden, los letreros del
  granero, los brutos trancados y las aldeanas en la puerta (`Logs/guion_probe_{camino}.txt`). Usa `DialogueRunner.SceneStarted` y
  `DialogueRunner.AutoAdvance` (solo pruebas: pasa las líneas sin teclado). `Editor/BatchmodeMute.cs` deja sin sonido cualquier prueba en
  batchmode (`AudioListener.volume = 0` al entrar en Play; no cambia nada al abrir Unity normal).

## 22. Audio que cuenta la historia (tarea #65, línea B)

- **Habilidades de Brasa y Gromm:** `Audio/CompanionSounds.cs` en `Prefabs/Heroes/Brasa` y `Gromm` escucha a su `CompanionAbilityCaster`
  (`CastStarted` = aviso, `Released` = golpe) sin tocar las habilidades. Brasa: Bola de fuego (`Fuego_Aviso` y `Fuego_Bola`, y
  `Fuego_Impacto` al estallar, con `FireballProjectile.AnyExploded`), Chispa (`Fuego_Bola` bajo, sale cada 1,2 s) y Cortina de fuego
  (`Fuego_Aviso` y `Fuego_Impacto`). Gromm: Temblor y Muro de roca (`Tierra_Aviso` y `Tierra_Golpe`). Las flechas, el bruto y Varkas ya
  sonaban con `EnemySounds` (tarea 62).
- **Golpes de Gromm a lo lejos:** `Audio/DistantHits.cs` en `Audio/GolpesDeGromm` (en `PuntoTanque`, sonido 3D por el grupo Efectos):
  tandas de 2 a 4 `Tierra_Golpe` y algún gruñido, desde que termina el patio (se abre el puente) hasta que empieza el rescate. Van a
  destiempo («No es un tambor. Son golpes») y en tiempo real, así que se oyen durante el diálogo `puente`.
- **Menú:** *Audio > Sonidos de Brasa y Gromm (tarea 65)*, repetible: arma los dos prefabs y `GolpesDeGromm`. Los volúmenes salen de ahí
  (o se ajustan en el inspector); la mezcla final la revisa Alejandro con audífonos y con parlantes.
- **Ya estaba:** el prólogo de Kevin (#123) baja de 4 capas a 1 y queda en silencio en la última viñeta, el nivel empieza solo con el
  ambiente, `Jefe.ogg` entra con Varkas y `Pueblo_Liberado.ogg` con `FinaleStarted`.
- **Pruebas:** `GuionProbe` comprueba que los golpes suenen con el puente abierto y callen con el rescate, que Brasa suene en la pelea y,
  con Gromm ya unido, le pide un Temblor (`CompanionAbilityCaster.TryUse`) para oír su aviso y su golpe.
