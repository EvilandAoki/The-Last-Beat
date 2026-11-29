# Prompt 01 para Claude Code · Nivel 1 v2 (blockout jugable desde el boceto)

> **Cómo usarlo:** descomprime `TheLastBeat_EntregaNivel1.zip` en la raíz del repo (lee `docs/prompts/00_GUIA_ENTREGA.md`). Abre Claude Code en la raíz, con Unity cerrado y después de `git pull` y `git lfs pull`, y pega todo lo que hay debajo de la línea. O escribe: *"Lee docs/prompts/01_nivel1_v2_blockout.md y ejecútalo"*.

---

## Tarea

Construye el **Nivel 1 v2** de *The Last Beat* como una escena nueva y jugable en blockout, a partir del boceto `docs/arte/nivel1_v2_lofi.png`. Hazlo con un script de editor idempotente que monte la escena desde datos, y con unos pocos componentes de runtime para encadenar las arenas. Antes de escribir código, **lee el boceto** (es una imagen; ábrela) y los archivos que cito abajo. Después propónme un plan corto y espera mi visto bueno antes de implementar.

## La historia del nivel (manda sobre todo lo demás)

Es el **rescate del pueblo demonio** (documento de diseño, acto 2):

- **El pueblo es de demonios**, y son las víctimas.
- Los que atacan son **tropas del propio ejército del Rey Demonio**, al mando de un teniente corrupto que quiere las tierras del pueblo.
- **El ejército es el corrupto, no el pueblo.**
- Un demonio del pueblo, el **demonio tanque**, defiende solo la plaza. El grupo lo rescata y él se une a ellos. Ese es el centro del nivel.

Los 7 pasos del documento de diseño (que es la fuente de verdad):

1. **Llegada.** El caballero, la bardo y la bruja entran a un pueblo en silencio: solo viento y pasos.
2. **Primera horda.** Soldados del ejército. La bardo empieza a cantar y se aprende la mecánica central.
3. **Descubrimiento.** Entre las casas dañadas encuentran a los habitantes escondidos: **también son demonios**. El grupo entiende que el ejército ataca a los suyos.
4. **Segunda horda**, con brutos. Los arqueros quedan para después.
5. **Se une el tanque.** Defiende solo la plaza; el grupo lo ayuda y él pasa a pelear con ellos.
6. **El teniente corrupto.** Miniboss en la plaza.
7. **Vuelve la música.** Al caer el teniente, la canción del pueblo entra completa, los habitantes salen y **el tanque declara su deuda** con el grupo.

Consecuencias para el código:

- **Ni los aldeanos ni el tanque son enemigos.** Nunca van en el bando `Team.Demons` ni en la capa `Enemy`.
- En el código actual, `Team.Demons` quiere decir "el ejército del rey". **No lo renombres** en esta tarea, porque toca muchos archivos; solo apúntalo como duda abierta para el PR, por ejemplo renombrarlo a `KingArmy` más adelante.
- En los textos que se ven en el juego, habla de "soldados del ejército" o "tropas del rey", no de "demonios" a secas.

## Reglas del repo (de `CONTRIBUTING.md`, obligatorias)

- Trabaja en una rama nueva: `git switch main && git pull && git switch -c tarea-XX-nivel1-v2-blockout`. Pregúntame el número de issue; si no lo hay, usa `XX`.
- **No toques `Assets/_Project/Scenes/Pueblo.unity`.** Es de la línea B. El nivel v2 va en una escena nueva: `Assets/_Project/Scenes/Nivel1_v2.unity`.
- Namespace `TheLastBeat.*`. Runtime en `Assets/_Project/Scripts/Level/` (o en la carpeta del área que toque) y editor en `Assets/_Project/Scripts/Editor/`.
- Commitea siempre los `.meta`. No commitees cambios automáticos en `Packages/`, `ProjectSettings/` ni `Assets/Settings/`. Revisa `git status` antes de cada commit.
- La consola debe quedar sin errores al entrar en Play.
- Commits en español, en imperativo y pequeños. Al final, abre un PR hacia `main` usando la plantilla del repo.
- No puedo abrir Unity por ti: escribe el código para que compile a la primera. Revisa las APIs de Unity 6 (6000.3), AI Navigation 2.0.16 y ProBuilder 6.1.4 que uses, y dime exactamente qué menús ejecutar y en qué orden.

## Lo que ya existe (léelo antes de diseñar)

| Archivo | Qué hace y qué importa aquí |
|---|---|
| `Scripts/Level/LevelFlow.cs` | Estados `Exploring → Combat → Victory/Defeat`. `StartCombat()` enciende la canción (`SongBuff`) y llama a `WaveSpawner.StartWaves()`. Da victoria con `OnAllWavesCleared`. En `Awake` **busca un único `WaveSpawner` con `FindFirstObjectByType`**. Los eventos `StateChanged` y `Message` son de solo lectura desde fuera. |
| `Scripts/Level/WaveSpawner.cs` | Un `WaveData`, un `EnemyPool` y un `spawnPointsRoot`. Recorre las oleadas en orden, respeta `maxAlive` y descarta los puntos sin NavMesh a menos de 4 m. Tiene `AutoStart`, `StartWaves()` y los eventos `OnWaveStarted`, `OnWaveCleared` y `OnAllWavesCleared`. |
| `Scripts/Level/WaveData.cs` | ScriptableObject con `Wave[]` (`name`, `count`, `spawnInterval`, `maxAlive`, `delayBefore`). |
| `Scripts/Level/ZoneTrigger.cs` | Collider trigger con un `UnityEvent` que se dispara cuando entra el caballero (`PlayerController`). |
| `Scripts/Enemies/EnemyPool.cs`, `EnemySoldier.cs` | Pool por prefab (`Prefabs/Enemies/Soldado.prefab`). El soldado usa NavMeshAgent y Health. |
| `Scripts/Companions/BardCompanion.cs` | La bardo sigue a un `leader` con NavMeshAgent. Tiene `AddMoveLock()`, `RemoveMoveLock()`, `Revive(Vector3)` y el evento `Died`. |
| `Scripts/Enemies/HeroTargets.cs` | A quién atacan los soldados: **hoy solo el caballero y la bardo**, con prioridad para la bardo. Hay que ampliarlo para que también ataquen al tanque (ver A.7). |
| `Scripts/Combat/Team.cs`, `Health.cs`, `DamageInfo.cs`, `IDamageable.cs` | Bandos (`Neutral`, `Heroes`, `Demons`, donde `Demons` es el ejército) y la API de daño. El tanque provisional golpea con esa API. |
| `Scripts/UI/LevelBannerUI.cs`, `Scripts/Audio/MusicLayerController.cs` | Leen `flow.Spawner` (o buscan un `WaveSpawner`). **Con varias arenas esto hay que resolverlo** (ver más abajo). |
| `Scripts/Editor/SetupUtils.cs` | Helpers: `GetOrCreateRoot`, `GetOrCreateChild`, `GetOrAdd`, `Set*` por SerializedObject, `EnsureFolder`, `CreateMaterial`, `EnsureInBuild`, `SaveScene`. |
| `Scripts/Editor/PuebloHeroesSetup.cs`, `LevelFlowSetup.cs`, `WaveSetup.cs`, `EnemyPoolSetup.cs`, `HudSetup.cs`, `AudioSetup.cs`, `PauseSetup.cs`, `MenuSetup.cs` | Montan héroes, HUD, cámara, audio, pausa y pantallas de fin **en Pueblo**. Reutiliza esa lógica en la escena nueva. Si para eso tienes que refactorizarlos (por ejemplo, para que trabajen sobre la escena activa en lugar de abrir Pueblo), su comportamiento en Pueblo tiene que quedar idéntico. |
| `Scripts/Editor/ArtPackSetup.cs` (si está) | Materiales URP en `Assets/_Project/Art/Environment/Pueblo/Materials`: `Mat_Pasto`, `Mat_Tierra`, `Mat_Empedrado`, `Mat_Madera`, `Mat_MuroPiedra` y `Mat_Tejas`. Úsalos si existen. Si no, crea materiales de color con `SetupUtils.CreateMaterial`. Para el río hay una textura nueva, `Art/Environment/Pueblo/Textures/agua_rio.png` (+ `_normal`), con tile de 3 m. |
| `Scripts/Core/GameLayers.cs` | Capas por nombre (Ground, Player, Ally, Enemy…). El suelo y los muros van en **Ground**. |

## Qué hay que entregar

### A. Runtime (pocas piezas, sin romper Pueblo)

1. **`Barricade`**: barricada que cierra una arena.
   - Lleva un BoxCollider y un `NavMeshObstacle` con carve.
   - `Close()` / `Open()`, con una animación simple: sube y baja en Y durante unos 0,4 s, o se activa y desactiva.
   - `startClosed` (por defecto `false`).
2. **`ArenaEncounter`**: una arena del nivel.
   - Referencias:
     - una lista ordenada de `WaveSpawner` (cada uno con su pool, su `WaveData` y sus spawns, y `AutoStart = false`);
     - las barricadas que se cierran al empezar;
     - las que se abren al terminar;
     - y las "puertas internas", que se abren entre un spawner y el siguiente (para los brutos).
   - `Begin()` cierra las barricadas y lanza los spawners uno detrás de otro; al terminar todos, abre las barricadas.
   - Eventos `Started`, `Cleared` y `SpawnerChanged(WaveSpawner)`.
   - Propiedad `ActiveSpawner`.
3. **`Nivel1Director`**: orquesta los 7 pasos del nivel (ver *Secuencia*).
   - Escucha los `ZoneTrigger`, arranca las arenas y manda mensajes al banner.
   - Al final lanza la escena de la tarima y da la victoria.
   - Expone el evento `FinaleStarted` para el punto 4 (Volume de URP y saturación): no lo implementes ahora, solo deja el gancho.
4. **`VillagerPlaceholder`**: aldeano demonio provisional.
   - Cápsula de piel gris violácea con dos conos pequeños de cuernos, NavMeshAgent y sin Health.
   - Bando `Neutral` y fuera de la capa `Enemy`: los soldados no los atacan.
   - Métodos `Cower()` (quieto y agachado: escala Y 0,8) y `GoTo(Vector3)`.
   - Al llegar a su punto mira hacia `LookTarget`.
5. **Cambios mínimos en `LevelFlow`**, compatibles hacia atrás. En Pueblo todo tiene que seguir igual.
   - `[SerializeField] bool useEncounters = false`. Si es `true`:
     - no busca ni se suscribe a un `WaveSpawner`;
     - `StartCombat()` solo enciende la canción y cambia el estado;
     - la victoria llega desde fuera.
   - `public void Announce(string text)`: dispara `Message`.
   - `public void Win()`: el mismo camino que la victoria actual, con `victoryDelay`.
   - `public WaveSpawner Spawner`: con `useEncounters`, devuelve el spawner activo del director. Agrega un evento `SpawnerChanged` para que `LevelBannerUI` y `MusicLayerController` se re-suscriban. Ajusta esos dos scripts lo justo para que lo usen; si no hay director, se comportan como hoy.
6. **Variantes provisionales de enemigos** (prefab variants de `Soldado.prefab`; no crees clases nuevas de IA):
   - **`Bruto`:** escala 1,5, tinte rojo oscuro, vida ×3, velocidad ×0,7, daño ×2. Usa los campos que ya existan en `Health` y `EnemySoldier`; si alguno no está, dímelo y no lo inventes.
   - **`Teniente`:** escala 1,3, tinte dorado, vida ×6, daño ×1,5. Es el miniboss.
   - Cada variante tiene su propio `EnemyPool` en la escena (pool del bruto: 2; pool del teniente: 1).
   - Los enemigos a distancia (flechas y esferas) **quedan fuera de esta tarea**. Deja un comentario `// TODO enemigos a distancia` donde irían.
7. **`HeroTargets`: aliados extra.** Agrega `RegisterAlly(Health)` y `UnregisterAlly(Health)`.
   - `FindBest` y `NearestDistance` cuentan también a los aliados registrados y vivos. La bardo conserva su prioridad.
   - Sin aliados registrados, el resultado es idéntico al de hoy (Pueblo no cambia).
   - Limpia la lista en `ResetStatics` y al cargar escena.
8. **`TankPlaceholder`**: el demonio tanque provisional. Todavía no es el compañero final.
   - Cápsula grande (escala 1,6), gris piedra, con un cuerno roto y sin arma.
   - Bando `Heroes`, capa `Ally`, Health alta (×8 la del caballero) y NavMeshAgent.
   - **Estado `Defending`** (antes del rescate):
     - se queda en su punto de la plaza y se registra como aliado en `HeroTargets`, para que los soldados lo rodeen y lo ataquen;
     - cada 1,5 s da un golpe en área (radio 2,5 m) a los enemigos cercanos con la API de daño existente;
     - **no puede morir durante el rescate**: su vida no baja de 1 y, si llega al 15 %, se arrodilla (escala Y 0,8) pero sigue ahí. No hay derrota por el tanque.
   - **`Join(Transform leader)`**: pasa a `Following`.
     - Sigue al caballero con una distancia y un desvío distintos a los de la bardo, para no encimarse.
     - Ataca con el mismo golpe en área a los enemigos que estén a menos de 6 m de él o de la bardo, porque cubre a la bardo.
     - Ya puede morir. Si muere: mensaje y sigue el nivel, sin derrota; el tanque se queda arrodillado.
   - Sus habilidades reales (aturdir, barreras de tierra) **no** van en esta tarea. Deja `// TODO habilidades del tanque`.
   - Revisa si `BardCompanion` o `BardCombatAI` tienen lógica de seguimiento que puedas reutilizar sin acoplarlos.

### B. Editor: `Nivel1V2Builder.cs`

Menú **The Last Beat > Nivel v2**:

1. **`1. Construir escena Nivel1_v2`**
   - Crea o abre la escena y borra y regenera solo la raíz `Nivel1_v2/Generado` (idempotente: ejecutarlo dos veces da el mismo resultado).
   - Coloca la geometría, las casas provisionales, los props provisionales, las arenas, los spawns, los triggers, las barricadas, los aldeanos, el `PuntoBardo` y la `CamaraFinal`.
   - Monta héroes, cámara, HUD, audio, pausa y pantallas de fin reutilizando los setups existentes.
   - Añade la escena a Build Profiles con `EnsureInBuild`.
2. **`2. Hornear NavMesh`**: `NavMeshSurface` en la raíz, sobre la capa Ground. El agua no se camina: se excluye o se marca *Not Walkable*.
3. **`3. Validar nivel`**: escribe en la consola un informe ✅/❌ (ver *Validación*).
4. Opcional, **`Generar WaveData`**: crea los assets de oleadas en `Assets/_Project/ScriptableObjects/Waves/Nivel1_v2/`. Si ya existen, no los pisa.

Todos los datos de posiciones van en **tablas `static readonly` al principio del builder**, para poder retocar el nivel cambiando números. Pon en cada tabla un comentario con su zona del boceto.

## Datos del boceto

**Convención:** 1 unidad = 1 m. X del boceto = X de Unity; Z del boceto = Z de Unity (el norte es +Z); Y es la altura (el suelo está en 0). Las posiciones son el **centro** de cada pieza.

### Suelos (capa Ground)

| Pieza | Rango X | Rango Z | Material |
|---|---|---|---|
| Terreno base (fuera y dentro de la muralla) | −34 … 34 | −80 … 78 | Pasto |
| A · Camino (polilínea de 6 m de ancho) | puntos (−1,−80) (−5,−70) (−2,−60) (2,−52) (0,−46) | | Tierra |
| B · Mercado | −14 … 14 | −44 … −22 | Empedrado |
| Callejón oeste del mercado | −28 … −14 | −35 … −31 | Tierra |
| Callejón este del mercado | 14 … 28 | −32 … −28 | Tierra |
| C · Calle principal | −4 … 4 | −22 … −6 | Tierra |
| Desvío al refugio | −18 … −4 | −13 … −9 | Tierra |
| D · Patio del pozo | −12 … 12 | −6 … 16 | Empedrado |
| Patio lateral de los brutos | 12 … 26 | 2 … 10 | Tierra |
| Salida al puente | −3 … 3 | 16 … 29 | Tierra |
| F · Gran plaza (círculo) | centro (0, 46), radio 17 | | Empedrado |
| Callejones de la plaza | −28 … −16 y 16 … 28 | 42 … 46 | Tierra |

Los suelos de las zonas van 1–2 cm por encima del terreno base para que no parpadeen.

### Río, puente y muralla

- **Río:** X −34 … 34, Z 20 … 24. Lámina de agua 0,3 m por debajo del suelo, con `agua_rio`. Pon un collider invisible en cada orilla, salvo en el hueco del puente.
- **Puente:** X −3 … 3, Z 18,5 … 25,5. Tablero a 0,3–0,55 m, rampas suaves en los extremos y barandas de 1 m.
- **Muralla:** 1 m de grosor y 4 m de alto.
  - Tramos: (−30…−3, z −46) y (3…30, z −46) con la **puerta** de 6 m en X −3 … 3; los laterales en x = ±30, de z −46 a 74; y el norte en z = 74.
  - Torres de 3×3×6 m a cada lado de la puerta.
  - Estandarte del rey en cada torre (placeholder: un quad rojo).

### Casas provisionales (kit de casas)

Cada casa es un cuerpo + un tejado a dos aguas: un Prism de ProBuilder o, si no, una caja rotada. Medidas del kit (planta × alto del muro + alto del tejado):

| Letra | Modelo | Planta del kit (X×Z) | Muro | Tejado |
|---|---|---|---|---|
| P | `casa_pequena` | 8 × 6 | 3,0 | 2,2 |
| M | `casa_mediana` | 8 × 8 | 3,2 | 2,8 (+ chimenea) |
| L | `casa_larga` | 10 × 8 | 3,5 | 2,8 |
| D | `casa_danada` (mediana dañada) | 8 × 8 | 3,2 | 2,8, con un hueco en el tejado: tinte gris y un poco más baja |
| D·P | pequeña dañada | 8 × 6 | 3,0 | 2,2, mismo tratamiento |
| G | `granero` / refugio | 14 × 10 | ≈ 4,5 | ≈ 3,5 |
| A | `ayuntamiento` | 20 × 10 | 7,0 | 3,0 + campanario |

Posiciones. La planta es la que ocupa en el mundo; **L y G van giradas 90°**.

| Centro (x, z) | Planta en el mundo (X×Z) | Modelo | Giro Y |
|---|---|---|---|
| (−19, −39) | 8×8 | M | 0 |
| (−19, −26) | 8×6 | P | 0 |
| (19, −38) | 8×10 | L | −90 |
| (19, −25) | 8×6 | P | 180 |
| (−8, −17,5) | 8×8 | D | 0 |
| (8, −18) | 8×8 | D | 180 |
| (8, −9,8) | 8×8 | D | 180 |
| (−17, 2) | 8×10 | L | 90 |
| (17, −2) | 8×6 | D·P | 180 |
| (17, 13) | 8×6 | P | 180 |
| (−21, 34) | 8×8 | M | 0 |
| (−23, 54) | 8×10 | L | 90 |
| (21, 34) | 8×8 | M | 180 |
| (23, 54) | 8×10 | L | −90 |
| (−23, −11) | 10×14 | G (refugio) | 90, con la puerta hacia el desvío (+X) |
| (0, 68) | 20×10 | A (ayuntamiento) | 180, con la fachada hacia la plaza (−Z); puerta en (0, 62,8) |

Las casas llevan BoxCollider en la capa Ground y son `Static`. Nómbralas `Casa_<letra>_<n>`.

**`KitPlaceholder`.** Crea este componente: `{ string modelo; bool danada; }`, donde `modelo` es el `slug` de `docs/arte/kits/kit_casas.json` o de `kit_props.json`.
- Ponlo en **cada** placeholder: casas, granero, ayuntamiento, torres, puerta y módulos de muralla, puente, tarima, fuente, pozo, puestos, barricadas, escombros, árboles, setos, vallas, estandartes y antorchas.
- El prompt 02 lo usa para cambiar la parte visual por el prefab modelado **sin tocar la lógica**: barricadas, triggers y puntos se quedan donde están.

### Props provisionales (kit de props)

| Prop | Posición | Medidas | Notas |
|---|---|---|---|
| Fuente | (0, 36) | Ø 6 × 0,8 m, columna de 2,4 m | NavMeshObstacle carve |
| Pozo | (0, 5) | Ø 2 × 0,9 m, techito a 2,6 m | NavMeshObstacle carve |
| **Tarima de la bardo** | centro (0, 56,5), giro Y = 180 | 12 × 6 × 0,6 m | Dos escalones centrados en (0, 52,9), de 4 × 1,2 m. Marco trasero de 4,4 m con banderines. **Debe ser caminable** (sube 0,6 m: revisa el Step Height del agente, o usa una rampa) |
| Puestos del mercado | 4 a 6 repartidos en B, sin tapar los callejones | 3 × 1,4 m, toldo a 2,4 m | Uno o dos volcados, como cobertura |
| Escombros | 6 a 8, en C y D, fuera del recorrido | 5 × 3 m, ≤ 0,8 m de alto | NavMeshObstacle carve |
| Antorchas | en la puerta y a los lados de la tarima | 2,4 m | Point light **baked**, cálida, rango 6 m |
| Árboles | fuera de la muralla, junto al camino A | Ø 3–4 m | Sin collider: el jugador no llega hasta ellos |

### Barricadas (abiertas al empezar el nivel)

| Nombre | Desde → hasta (x, z) | Función |
|---|---|---|
| `Barricada_Mercado_N` | (−4, −22) → (4, −22) | Cierra la salida norte del mercado durante la arena B |
| `Barricada_Patio_N` | (−3, 16) → (3, 16) | Cierra la salida al puente durante la arena D |
| `Barricada_Brutos` | (12, 2) → (12, 10) | **Empieza cerrada.** Es la puerta del patio lateral; se abre cuando salen los brutos |
| `Barricada_Puente` | (−3, 29) → (3, 29) | Se cierra detrás del jugador al entrar a la plaza (arena F1) y ya no se abre |

Las barricadas miden 2 m de alto y 0,6 m de fondo, y sobra 0,5 m por cada lado para que no quede ningún hueco.

### Arenas, spawns y oleadas

Los spawns son hijos de `Arena_X/Spawns_<n>`, a ras de suelo y mirando hacia el centro de la arena. **Cada spawn tiene que quedar dentro de su arena cerrada.**

**Arena B · Mercado** (paso 2), con el pool de soldados.
- Spawns: `B_Callejon_O` (−25, −33), `B_Callejon_E` (25, −30) y `B_Calle_N` (0, −25). Este último se movió desde (0, −17) del boceto para que quede dentro de la barricada.
- Oleadas:
  - "Primera horda": 6 soldados, `maxAlive` 4, `spawnInterval` 0,8.
  - "¡Vienen más!": 8, `maxAlive` 5.
- Cierra `Barricada_Mercado_N` y la abre al terminar.

**Arena D · Patio del pozo** (paso 4), dos spawners en orden:
1. Soldados. Spawns: (0, 13), (−10, 8) y (10, 13). Oleada "Segunda horda": 8 soldados, `maxAlive` 5.
2. Brutos. Spawns: (24, 6) y (21, 8), en el patio lateral. Oleada "¡Brutos!": 2 brutos, `maxAlive` 2. Antes de este spawner se abre `Barricada_Brutos` (puerta interna).
- Cierra `Barricada_Patio_N` y la abre al terminar.

**Arena F1 · Rescate del tanque** (paso 5), con el pool de soldados.
- El tanque está en `PuntoTanque` (8, 43), en `Defending`.
- Spawns:
  - alrededor del tanque: `F1_Tanque_SO` (3, 40), `F1_Tanque_E` (13, 41) y `F1_Tanque_N` (11, 47);
  - en los callejones: `F1_Callejon_O` (−26, 44) y `F1_Callejon_E` (26, 44).
- Dos spawners en orden:
  1. Junto al tanque, con los spawns `F1_Tanque_*`. Oleada "¡Defiendan al demonio de la plaza!": 6 soldados, `maxAlive` 6, `spawnInterval` 0,3. **`minDistanceFromHeroes` = 0**: con el tanque registrado como aliado, si no, el spawner descartaría los puntos que están junto a él.
  2. En los callejones, con los spawns `F1_Callejon_*`. Oleada "Refuerzos del ejército": 6, `maxAlive` 5, `delayBefore` 2.
- Cierra `Barricada_Puente` al empezar y **no la vuelve a abrir**.
- Al terminar: `tank.Join(caballero)` y el mensaje del tanque (ver *Secuencia*).

**Arena F2 · El teniente corrupto** (paso 6). Empieza 3 s después de que el tanque se une. Tiene dos spawners **en paralelo**; la arena termina cuando el teniente y todos los adds han caído.
- Teniente:
  - spawn `F2_Ayuntamiento` en (−6, 63), junto a la puerta del ayuntamiento;
  - 1 teniente, que camina hacia el centro, a (−9, 41), antes de atacar;
  - si es simple de hacer, con un destino inicial antes de pasar a la IA normal; si no, se deja.
- Adds:
  - spawns `F2_Callejon_O` (−26, 44) y `F2_Callejon_E` (26, 44);
  - 2 oleadas de 4 soldados, `maxAlive` 4, `delayBefore` 6.
- `Barricada_Puente` sigue cerrada desde F1: el nivel termina aquí.

Si `ArenaEncounter` lanza los spawners en orden, añade una opción `parallel` para la arena F2.

### Triggers (`ZoneTrigger`, una sola vez cada uno)

| Nombre | Centro (x, z) | Tamaño (X×Z, alto 4 m) | Qué dispara |
|---|---|---|---|
| `T_Mercado` | (0, −42) | 20 × 4 | `LevelFlow.StartCombat()` (empieza la canción) + arena B |
| `T_Refugio` | (−15, −11) | 5 × 4 | Paso 3: mensaje y aldeanos descubiertos |
| `T_Patio` | (0, −4) | 8 × 3 | Arena D (solo si la B terminó) |
| `T_Plaza` | (0, 31) | 6 × 3 | Arena F1, el rescate del tanque (solo si la D terminó). La F2 la lanza el director, no un trigger |

### Personajes y puntos clave

- Inicio del caballero en (−1, −78), mirando a +Z. La bardo empieza en (1, −79).
- `Inicio_Bruja` en (3, −79): un Transform vacío con `// TODO bruja`. La bruja todavía no existe en el código; no la crees.
- **`PuntoTanque`**: (8, 0, 43), mirando hacia el ayuntamiento.
- **`PuntoTanqueFinal`**: (8,5, 0, 52), junto a los escalones de la tarima y mirando al público.
- Aldeanos escondidos en el granero, con `Cower()`: (−26, −15), (−24, −13), (−21, −14), (−25, −9), (−22, −8), (−20, −11), (−26, −11) y (−20, −15).
- **Público frente a la tarima**: (−9, 49), (−6, 47,5), (−3, 46,8), (3, 46,8), (6, 47,5), (9, 49), (−4,5, 50,5) y (4,5, 50,5). Todos miran a la tarima, `LookTarget` = (0, 1,5, 57).
- **`PuntoBardo`**: (0, 0,6, 57), mirando a −Z (hacia el público).
- **`CamaraFinal`**: unos (0, 7, 38), mirando a (0, 1,5, 55), de modo que se vean la tarima, la bardo y el público. Ajústala si el encuadre no cabe.

## Secuencia del nivel (`Nivel1Director`)

1. **Llegada (A).** `Exploring`, en silencio. Mensaje de intro: el de `LevelFlow`.
2. **Mercado (B).** `T_Mercado` → `StartCombat()` → arena B. Al terminar: "¡Horda superada! Sigue la calle".
3. **Descubrimiento (C).** `T_Refugio` → mensajes en secuencia:
   - "Hay gente escondida en el granero…"
   - "¡Son demonios! El ejército del rey está atacando a su propio pueblo."

   Los aldeanos siguen en `Cower()`. Los textos son provisionales: el director de historia, Kevin, los reescribe. Ponlos todos en un solo lugar del director, como campos serializados.
4. **Patio (D).** `T_Patio` → arena D. Cuando se abre `Barricada_Brutos`: mensaje "¡Brutos!".
5. **Se une el tanque (F1).** `T_Plaza` → arena F1. Mensaje "¡Un demonio del pueblo defiende la plaza solo! ¡Ayúdenlo!". Al terminar:
   - `tank.Join(caballero)`;
   - `HeroTargets` lo mantiene como aliado;
   - mensaje del tanque: "¿Ustedes… pelean por nosotros? Entonces mis puños son suyos.".
6. **El teniente corrupto (F2).** A los 3 s, la arena F2. Mensaje "¡El teniente corrupto sale del ayuntamiento!".
7. **Vuelve la música.** Al terminar la arena F2, `FinaleStarted`:
   - el input del caballero se bloquea (`PlayerInputReader.SetGameplayEnabled(false)`, como en `LevelFlow`);
   - la bardo camina a `PuntoBardo` con su NavMeshAgent (usa `AddMoveLock` o desactiva el seguimiento, lo que encaje con `BardCompanion`). Si en 6 s no llega, se teletransporta con `Warp`;
   - la cámara se mueve suave a `CamaraFinal` en unos 2 s, sin romper el rig actual: desactiva el seguimiento y restáuralo si se reinicia;
   - los aldeanos hacen `Warp` a la entrada de los callejones de la plaza, (−22, 44) y (22, 44), escalonados cada 0,3 s, y caminan a sus puntos de público;
   - el tanque camina a `PuntoTanqueFinal` (o `Warp` si en 6 s no llega);
   - "¡El pueblo vuelve a sonar!", y luego el tanque **declara su deuda**: "Le debo la vida a mi pueblo… y a ustedes. Desde hoy, peleo a su lado." (texto provisional, como los demás);
   - a los ~6 s, `LevelFlow.Win()`.

   Si cae el caballero o la bardo, la derrota sigue funcionando como hoy.

Añade un `Nivel1DebugJump` (solo en el editor o en una development build): F1–F5 teletransportan al grupo al inicio de A, B, D, F1 (rescate) y F2 (teniente, con el tanque ya unido), y marcan como superadas las arenas anteriores. Sirve para probar rápido.

## Validación (menú `3. Validar nivel`)

- [ ] Compila y la escena abre sin errores ni warnings nuevos.
- [ ] Todos los spawns tienen NavMesh a ≤ 4 m (la misma comprobación que `WaveSpawner`).
- [ ] Con todas las barricadas abiertas, `NavMesh.CalculatePath` encuentra camino completo desde el inicio hasta `PuntoBardo` y hasta cada spawn.
- [ ] Con las barricadas de cada arena cerradas, sus spawns **no** tienen camino hacia fuera de la arena. Excepción: los brutos antes de que se abra su puerta.
- [ ] La tarima es caminable y `PuntoBardo` está sobre el NavMesh.
- [ ] El agua no tiene NavMesh y nadie cruza el río salvo por el puente.
- [ ] Hay exactamente 1 `LevelFlow` con `useEncounters = true`, 1 `Nivel1Director`, 4 arenas (B, D, F1 y F2), 4 barricadas, 4 triggers y 1 `TankPlaceholder`.
- [ ] Ningún aldeano ni el tanque está en el bando `Demons` ni en la capa `Enemy`.
- [ ] Pueblo: con `HeroTargets` sin aliados registrados, los soldados eligen objetivo igual que antes.
- [ ] Pueblo.unity no tiene cambios en `git status`.

Prueba manual que espero (descríbemela al final):
1. Play desde el inicio y recorrer las cuatro arenas. Las barricadas se cierran y se abren. En F1 los soldados rodean y golpean al tanque; él aguanta, nunca muere y se une al grupo.
2. Comprobar que el banner y la música reaccionan a cada arena.
3. Ver la escena final y la pantalla de victoria.
4. Repetir con F1–F5.
5. Morir con el caballero y con la bardo: debe salir derrota.
6. Comprobar que Pueblo sigue funcionando igual.

## Fuera de alcance (no lo hagas)

- Arte final, modelos o reemplazar los placeholders por prefabs del kit: eso es el **prompt 02** (`docs/prompts/02_kit_modelado.md`), que usa `KitPlaceholder`.
- El Volume de URP y la saturación (punto 4): solo el evento `FinaleStarted`.
- Enemigos a distancia, la bruja, las habilidades reales del tanque, diálogos con retratos y cinemáticas.
- Cambios en `Pueblo.unity`, en `Packages/` o en `ProjectSettings/`. Si de verdad necesitas una capa o un tag nuevo, **pregúntame antes**.

## Cómo quiero el resultado

1. Primero, un plan corto: los archivos nuevos y los cambiados, y qué haces con `LevelBannerUI` y `MusicLayerController`. Espera mi OK.
2. Implementa en commits pequeños.
3. Al final dame:
   - la lista de archivos;
   - los menús a ejecutar en orden: *Nivel v2 > 1, 2 y 3*;
   - los datos que ajustaste respecto al boceto y por qué;
   - las dudas abiertas;
   - el enlace al PR.
