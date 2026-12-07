# Prompt 03 para Claude · Montar los efectos de estado en el nivel (aturdido, ralentizado y silenciada)

> **Cuándo usarlo:** con el PR de los efectos de estado (rama `tarea-63-efectos-de-estado`) ya fusionado en `main`. Haz `git switch main && git pull && git lfs pull`, abre Claude Code en la raíz del repo con Unity **cerrado** y escribe: *"Lee docs/prompts/03_estados_en_el_nivel.md y ejecútalo."* Si usas la app de Claude en vez de Claude Code, conéctale la carpeta del repo y pídele lo mismo.

---

## Tarea

Los tres efectos de estado ya existen y ya están registrados en la biblioteca. Falta **montarlos bien en los personajes del nivel**: que salgan sobre la cabeza de cada uno, que no se dupliquen con lo que ya había y que las pruebas automáticas del equipo sigan pasando.

El resultado se juzga jugando `Nivel1_v2.unity` con la cámara cenital: cuando un enemigo queda aturdido o ralentizado, o cuando Varkas silencia a Lira, se tiene que entender de un vistazo y sobre el personaje correcto.

La escena del nivel no se toca. Los efectos llegan por los prefabs de juego (`Prefabs/Heroes` y `Prefabs/Enemies`), que el nivel ya usa.

Antes de escribir código:

- lee los archivos de la sección siguiente;
- comprueba que lo que dice este documento sigue siendo cierto en `main` (el repo se mueve rápido: si algo ya está hecho, sáltalo y dímelo);
- propónme un plan corto y espera mi visto bueno.

## Cómo funciona hoy (para no rehacerlo)

| Pieza | Dónde | Qué hace |
|---|---|---|
| `VFX_Aturdido`, `VFX_Ralentizado`, `VFX_Silenciado` | `Assets/_Project/VFX/Prefabs/` | Prefabs con `PooledEffect`. Los genera por código el menú **The Last Beat > Arte > Estados: crear los efectos** (`Scripts/Editor/StatusVfxSetup.cs`), con sus texturas y materiales en `VFX/Estados/`. |
| `VfxLibrary.asset` | `Assets/_Project/VFX/Resources/` | Las entradas `StunStars` (8 creados de antemano), `SlowFrost` (8) y `Silenced` (1) ya apuntan a su prefab. `Burning` y `TauntMark` siguen vacías. |
| `StatusEffectVfx` | `Scripts/VFX/StatusEffectVfx.cs` | Escucha `StatusEffects.Started` y `Ended` y llama a `Vfx.Follow(KindFor(kind), ancla, offset, scale)`. `FindAnchor` busca en toda la jerarquía un hijo llamado `Anclaje_Cabeza` (`StatusEffectVfx.AnchorName`); si no lo hay, pone el efecto sobre la raíz a `fallbackHeight` (2,4 m). |
| `SongSilenceVfx` | `Scripts/VFX/SongSilenceVfx.cs` | El silencio de Lira no es un `StatusEffects`: lo lleva `SongBuff.IsSilenced`. Este componente lo mira y enciende `VfxKind.Silenced`. Ya está en `Prefabs/Heroes/Bardo.prefab`. Usa el mismo `Anclaje_Cabeza`; sin él, 2,2 m. |
| `StatusEffectDebugView` | `Scripts/Combat/StatusEffectDebugView.cs` | El ícono dibujado por código. No dibuja un estado si `StatusEffectVfx.HasEffect(kind)` es `true`: aturdido y ralentizado ya los lleva el prefab; quemado y provocado siguen con el ícono. No lo quites. |
| `Vfx` | `Scripts/VFX/Vfx.cs` | `Pool(kind)` guarda un pool por tipo y `Prewarm()` lo llena cuando aparece el héroe. `Follow` compensa la escala del padre, así que el efecto mide lo mismo en un bruto que en un soldado. |

Quién provoca cada estado en el juego (sirve para probar):

| Estado | Lo provoca |
|---|---|
| Aturdido | Temblor de Gromm (`QuakeAbility.cs`, `effects.Stun`), Golpe de bajo de Lira (`BassDropAbility.cs`, `soldier.Stun`) y el bruto cuando choca contra un muro (`BruteAttack.cs`, `soldier.Stun(crashStun)`). En los enemigos todo pasa por `EnemySoldier.Stun`, que llama a `StatusEffects.Stun`. |
| Ralentizado | Cortina de fuego de Brasa (`FlameCurtain.cs`, `effects.Slow`). |
| Silenciada | Orden de silencio de Varkas (`Varkas.cs`, `song.Silence(silenceSeconds)`, 6 s). |

## Qué hay que hacer

### 1. `Anclaje_Cabeza` en los prefabs de juego que no lo tienen

Así está `main` al escribir esto:

| Prefab de juego | `StatusEffectVfx` | `Anclaje_Cabeza` |
|---|---|---|
| `Heroes/Brasa`, `Heroes/Gromm` | sí | sí, a 2,0 m y 2,6 m (lo ajusta `Fase2ModelIntegration.MountCompanion` con `headHeight`) |
| `Heroes/Knight` | sí | **no** |
| `Heroes/Bardo` | sí, y además `SongSilenceVfx` | **no** |
| `Enemies/Soldado` | sí | **no** |
| `Enemies/Arquero`, `Bruto` y `Teniente` (variantes de `Soldado` con el modelo de `Prefabs/Modelos` como hijo `Modelo`) | heredado | **no** |

Sin el ancla todo sale a 2,4 m del suelo: flota muy arriba sobre el soldado y sobre Lira, y se mete en la cabeza o los cuernos de los grandes. `docs/ARTE_Y_AUDIO.md` (sección 6, «Anclajes para los efectos») ya dice que `Anclaje_Cabeza` va en todos los prefabs de juego.

Lo que quiero:

- **Un solo `Anclaje_Cabeza` por prefab de juego**, hijo de la raíz y no de un hueso, para que el efecto no tiemble con la animación (así están Brasa y Gromm). `FindAnchor` se queda con el primero que encuentra por nombre, así que no puede haber dos en la misma jerarquía.
- **Puesto por código de editor repetible**, no a mano. Los menús del equipo que ya tocan estos prefabs son `Fase2TestSetup.AddStatus` (menú **Fase 2 > 1**: `Soldado`, `Knight` y `Bardo`) y `Fase2ModelIntegration.MountEnemy` (menú **Fase 2 > 12**: `Arquero`, `Bruto` y `Teniente`). `MountCompanion` ya hace lo que busco con su parámetro `headHeight`. Si ves un sitio mejor, propónlo en el plan.
- **Altura = alto del modelo más unos 0,3 m.** Referencias ya montadas: Brasa mide 1,85 m y su ancla está a 2,0; Gromm 2,35 y 2,6; la aldeana 1,64 y 1,95. `ModelSetupUtils.MeasureHeight(GameObject)` mide un modelo con `Renderer.bounds`; cuenta también lo que sobresale (la alabarda de Varkas, el arco), así que si la medida no cuadra usa el hueso de la cabeza como referencia. Deja la altura final como constante o parámetro con nombre por prefab, para poder afinarla a ojo, y escribe en la consola lo medido y dónde quedó el ancla. No inventes una altura sin medir.
- **Variantes:** heredan el ancla de `Soldado.prefab` y cada una sobrescribe su altura. `Bruto` y `Teniente` llevan escala en la raíz (1,5 y 1,3 según el comentario de `MountEnemy`, que ya la compensa para el modelo). El ancla cuelga de esa raíz, así que su Y local es la altura en el mundo dividida por la escala.

### 2. El bruto se ve con estrellas dobles

`BruteChargeVfx` (`Scripts/Feedback/BruteChargeVfx.cs`, en `Prefabs/Modelos/Bruto.prefab`) ya dibujaba sus propias estrellas sobre la cabeza en `UpdateStars`, mientras está en `BrutePhase.Stunned` y desde el choque. Ahora `StatusEffectVfx` enciende además `VFX_Aturdido` sobre el mismo bruto. Tiene que quedar una sola.

Prefiero que gane `VFX_Aturdido`, para que el aturdimiento se lea igual en todos los enemigos: apaga las del bruto solo cuando tenga un `StatusEffectVfx` por encima y la biblioteca traiga el prefab (`StatusEffectVfx.HasEffect(StatusKind.Stun)`). Así el modelo suelto en `Test_47_Personajes`, que no tiene `StatusEffects`, conserva las suyas. Es un script de la línea de arte: cambio mínimo y menciónalo en el PR.

### 3. Dos pruebas que daban por hecho que `StunStars` no tenía prefab

- **`Fase2TestSetup.CheckIntegration()`** (`Scripts/Editor/Fase2TestSetup.cs`, escribe `Logs/fase2_integracion.txt`). La línea `Check(!Vfx.Has(VfxKind.StunStars), "sin prefab, Vfx.Has es false (se ve la esfera provisional)")` ahora falla. Lo que quiere probar es que un tipo sin prefab devuelve `false`: que no dependa de un tipo concreto que mañana tendrá prefab. La comprobación de `FireballMark`, justo encima, tiene el mismo riesgo.
- **`Fase2Probe.StatusVfx()`** (`Scripts/Debug/Fase2Probe.cs`, corre sobre `Test_Fase2` y escribe `Logs/fase2_probe.txt`). Empieza con `Check(entry != null && entry.prefab == null, "StunStars sin prefab al empezar")`, cambia el prefab por uno falso y en el `finally` hace `entry.prefab = null`. Con el prefab de verdad pasan tres cosas:
  1. falla la primera comprobación;
  2. **deja la biblioteca sin estrellas en memoria durante el resto de la sesión del editor**;
  3. la última comprobación espera 1,6 s a que el efecto vuelva al pool, pero el aturdimiento dura 1 s y el efecto de verdad tarda hasta 1,2 s en apagarse después de `Vfx.Stop`.

  Además el pool de `StunStars` ya está lleno de instancias de verdad desde `Vfx.Prewarm()`, así que el falso ni se usa. Reescríbela para que pase con la biblioteca como está hoy y la deje exactamente como la encontró.

Las dos corren en batchmode: `-executeMethod TheLastBeat.EditorTools.Fase2TestSetup.CheckIntegration` y `-executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunProbe`. Tú no puedes abrir Unity: dame los comandos y las corro yo.

### 4. El silencio de Lira

`SongSilenceVfx` ya está en `Prefabs/Heroes/Bardo.prefab`. Comprueba que sigue ahí y con `song` asignado. Con el ancla del punto 1 quedará sobre su cabeza. No hay más código que escribir aquí, salvo que la validación diga lo contrario.

### 5. Documentación

Actualiza lo que cambie en `docs/ARTE_Y_AUDIO.md` (sección «Estados: aturdido, ralentizado y silenciada (#63)» y «Anclajes para los efectos») y en `docs/INTEGRACION.md` si todavía habla de la esfera provisional o de anclajes que falten.

## Reglas

- Las de `CONTRIBUTING.md`: rama propia `tarea-XX-estados-en-el-nivel` desde `main` actualizado (pregúntame el número del issue), commits en español, los `.meta` commiteados, PR hacia `main` con la plantilla y nada en `Packages/`, `ProjectSettings/` ni `Assets/Settings/`.
- **No edites a mano** `VFX/Prefabs/VFX_*.prefab`, `VFX/Estados/**` ni esas tres entradas de `VfxLibrary.asset`: el menú de Estados los regenera y pisa lo que haya. Si un efecto tiene que verse distinto (tamaño, color, cuántos se crean de antemano), es un cambio en las constantes de `StatusVfxSetup.cs` y le toca a Kevin: anótalo, no lo hagas.
- No toques `Assets/_Project/Art/**` ni `Prefabs/Modelos/**` a mano: los regeneran los menús `*ModelSetup`.
- Los cambios en prefabs de juego van por código de editor repetible. No edites el YAML de un prefab ni de una escena.
- No toques `Nivel1_v2.unity` ni `Pueblo.unity`.
- No cambies el combate (cuánto dura cada estado ni quién lo provoca) ni `StatusEffects`.
- No puedes compilar: revisa la sintaxis con cuidado y sigue el estilo de los scripts vecinos (CRLF, UTF-8 sin BOM, `TheLastBeat.EditorTools` para el editor). Si Unity da un error, te lo pego.

## Validación (la hago yo en Unity)

Dime los pasos exactos. Lo que tiene que cumplirse:

1. La consola compila sin errores.
2. Los menús que hayas tocado se pueden correr dos veces seguidas y la segunda no cambia nada (`git status` igual).
3. **`Test_Fase2`, Play.** F1 saca soldados, F2 brutos, F3 aturde y F4 ralentiza (`Fase2DebugKeys`). Estrellas y escarcha justo encima de la cabeza de cada tipo de enemigo, una sola serie de estrellas en el bruto, y F5 (quemar) y F6 (provocar) siguen mostrando el ícono dibujado por código.
4. **`Nivel1_v2`, Play.** Temblor de Gromm, Golpe de bajo de Lira, Cortina de fuego de Brasa, un bruto que choca contra un muro y la Orden de silencio de Varkas: la nota tachada sobre Lira durante los 6 s, sin taparse con el aura de la canción.
5. `Logs/fase2_integracion.txt` y `Logs/fase2_probe.txt` sin ninguna línea `FALLA`, y después de correrlas `git status` no muestra cambios en `VfxLibrary.asset`.
6. **Fase 2 > 10. Revisar animaciones y modelos entregados** no da fallos nuevos.
7. Con más de 8 aturdidos a la vez el pool crea los que falten sobre la marcha. Si se nota un tirón, anótalo para Kevin (`StunPrewarm` y `SlowPrewarm` en `StatusVfxSetup.cs`).

## Fuera de alcance

- Los efectos de `Burning` y `TauntMark`, que todavía no tienen prefab.
- Cambiar cómo se ven los tres efectos.
- Poner arqueros en el nivel: `Prefabs/Enemies/Arquero.prefab` todavía no lo usa ninguna escena. Dale su ancla igual, para cuando entre.
- Íconos de estado en el HUD.

## Cómo quiero el resultado

1. Primero el plan corto. Espera mi OK.
2. Después los cambios y, al final:
   - los archivos tocados, con una línea por cada uno;
   - los menús que tengo que correr, en orden;
   - qué mirar en cada escena;
   - lo que no pudiste comprobar y lo que no coincidía con este documento.
3. El mensaje de commit y el texto del PR con la plantilla del repo.
