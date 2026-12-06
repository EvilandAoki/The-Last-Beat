# Audio de The Last Beat

Todo el audio del juego se genera con estos scripts: composición y diseño de sonido originales, sin samples ni
grabaciones de terceros (ver `CREDITS.md`).

| Script | Tarea | Genera |
|---|---|---|
| `musica.py` | #29, #30, #61 | `Assets/_Project/Audio/Music/`: canción de la bardo, música de combate por capas, ambiente del pueblo, música del jefe y tema del pueblo liberado |
| `sfx.py` | #31, #62 | `Assets/_Project/Audio/SFX/`: golpes, impactos, habilidades, daño, muerte del soldado, canción interrumpida; bruto, teniente, fuego, tierra, flechas, voces de demonio e interfaz |
| `chiptune.py` | — | Sintetizador de 8 bits compartido (pulso, triángulo, ruido LFSR, envolventes y filtros) |

## Regenerar

```bash
pip install numpy scipy soundfile
python Tools/Audio/musica.py
python Tools/Audio/sfx.py
```

Los resultados son siempre los mismos (semillas fijas). Si cambias algo, regenera y commitea los archivos de
audio junto con el script.

## Música (`Audio/Music/`, OGG estéreo, 48 kHz)

Toda la música comparte **tempo (120 BPM), tonalidad (La menor), acordes (Am F C G, uno por compás) y duración
(16 compases = 32,000 s)**. Por eso cualquier combinación de capas suena junta, a tempo y en armonía. Cada archivo
es un bucle exacto: el final empalma con el principio.

| Archivo | Qué es |
|---|---|
| `Bardo_Cancion_Completa.ogg` | La canción de la bardo (dembow en 8 bits), todas las pistas |
| `Bardo_Cancion_Bateria.ogg`, `_Bajo`, `_Laud`, `_Melodia` | Sus pistas por separado; sumadas dan la completa |
| `Combate_Base.ogg`, `_Percusion`, `_Melodia` | Música de combate por capas |
| `Combate_Completa.ogg` | Las tres capas de combate juntas (referencia para escuchar) |
| `Ambiente_Pueblo.ogg` | Pueblo en silencio: viento y pasos lejanos (48 s, bucle) |
| `Jefe.ogg` | El teniente (#61): batería más densa, bajo en semicorcheas, golpes de acorde saturados en 3+3+2, la melodía de combate una octava abajo y la campana del ayuntamiento cada dos compases |
| `Pueblo_Liberado.ogg` | El final (#61), la versión más completa: la canción de la bardo entera, una segunda voz una tercera abajo (el pueblo canta con ella), colchón de acordes y campanas de fiesta |

`Jefe.ogg` y `Pueblo_Liberado.ogg` son temas enteros (no capas), con las mismas reglas: arrancan junto a las capas y
se cruzan con ellas. Su RMS es el de la pelea (combate + bardo) más 1 dB y 1,5 dB, con pico máximo en −1 dBFS.

**Niveles:** las 7 capas (4 de la bardo y 3 de combate) tienen una sola ganancia común. Sonando todas a volumen 1 al
mismo tiempo, el pico queda en −1 dBFS: ninguna combinación satura.

## Mapa para la integración (#32)

Sugerencia; quien integra decide:

1. Al entrar en combate, arrancar **todas** las capas a la vez con `AudioSource.PlayScheduled` (el mismo `dspTime`) y en
   bucle. Desde ahí, las capas solo suben y bajan de volumen: nunca se paran, así no se desfasan.
2. Combate sin la bardo: `Combate_Base` + `Combate_Percusion`; `Combate_Melodia` cuando haya horda.
3. `SongBuff.OnSongStateChanged`:
   - `Singing`: suben `Bardo_Cancion_Melodia` y `Bardo_Cancion_Laud` (y, si se quiere, su batería y bajo en lugar de
     los de combate).
   - `Interrupted`: esas capas bajan a 0 al instante. El efecto `Cancion_Interrumpida_*` ya lo puede tocar solo el
     campo `Interrupt Clip` de `SongInterruptFeedback` en `Bardo.prefab`.
     Así quedó en `MusicLayerController` (campo `Hit Stops All Music`, encendido): el golpe frena **toda** la música,
     también las capas de combate y la del jefe, y queda el silencio. En `Recovering` solo vuelve el laúd; al cantar
     otra vez regresan la base y la percusión, y las dos melodías se suman dos compases después.
   - `Recovering`: vuelven con un fundido de la duración de la recuperación (`recoveryDuration`, 3 s por defecto).
4. Fuera de combate: `Ambiente_Pueblo` en su propio grupo del AudioMixer.
5. Jefe y final (#65, ya integrado en `MusicLayerController`): `Jefe` arranca con las capas en silencio y sube cuando
   empieza la arena del teniente, en lugar de las capas de combate (la bardo sigue encima); con
   `Nivel1Director.FinaleStarted` sube `Pueblo_Liberado` en 3 s y todo lo demás baja. Silencio al llegar, música
   completa al final.

En la importación de Unity conviene **Load Type: Streaming** para la música y el ambiente.

## Efectos (`Audio/SFX/`, WAV mono, 48 kHz)

Cada categoría tiene 2 o 3 variantes distintas (para escoger una al azar) y un volumen de referencia común, con pico
máximo en −1 dBFS.

| Archivo | Cuándo | Gancho en el código |
|---|---|---|
| `Combo_Ataque_Debil_01..03` | Empieza un golpe débil | `PlayerCombat.StepStarted(paso)`, pasos 0 y 1 (`Light1`, `Light2`) |
| `Combo_Ataque_Fuerte_01..03` | Empieza un golpe fuerte | `PlayerCombat.StepStarted(paso)`, pasos 2 y 3 (`Heavy1`, `Heavy2`) |
| `Impacto_Debil_01..03`, `Impacto_Fuerte_01..03` | El golpe conecta con un enemigo | `PlayerCombat.EnemyHit(paso, enemigo, daño)` |
| `Giro_01..02` | Habilidad Giro (1,4 s, 3 vueltas) | `AbilityCaster.Cast(ranura, habilidad)` |
| `Explosion_01..02` | Explosión al final del Giro | No hay evento propio: 1,52 s después del `Cast` del Giro (`spinDuration` + `explosionDelay`) |
| `Embestida_01..02` | Habilidad Embestida (0,7 s) | `AbilityCaster.Cast(ranura, habilidad)` |
| `Dano_Recibido_01..03` | El caballero recibe daño | `Health.Damaged` del Knight |
| `Soldado_Muerte_01..02` | Muere un demonio soldado | `Health.Died` del soldado |
| `Cancion_Interrumpida_01..02` | Golpean a la bardo | Campo `Interrupt Clip` de `SongInterruptFeedback` (sin código) |

La variación de tono que pide #32 (±5 % en `AudioSource.pitch`) se suma bien a estas variantes.

### Efectos de la tarea 62

Semilla propia (62): regenerar no cambia los de la tarea 31. Los avisos quedan un poco por encima del combate (−12 a
−15 dBFS de RMS máximo) porque son lo que deja esquivar.

| Archivos | Dónde suenan |
|---|---|
| `Bruto_Aviso_01..02`, `Bruto_Golpe_01..02`, `Bruto_Muerte_01` | `Bruto.prefab` (componente `EnemySounds`): gruñido que sube antes del golpe al suelo |
| `Teniente_Aviso_01..02`, `Teniente_Golpe_01..02`, `Teniente_Grito_01`, `Teniente_Muerte_01` | `Teniente.prefab`: espada que se desenvaina, tajo, rugido al aparecer y muerte con la armadura cayendo |
| `Demonio_Grunido_01..03` | Voz de los demonios al aparecer (`Soldado.prefab`; el bruto usa el más grave) |
| `Fuego_Aviso/Bola/Impacto_01..02` | Listos para la bruja (#41): llama que se carga, bola y estallido |
| `Tierra_Aviso/Golpe_01..02` | Listos para el golpe al suelo del demonio tanque: retumbo y suelo que se parte |
| `Flecha_Aviso/Disparo/Impacto_01..02` | Listos para el arquero: arco que se tensa, disparo y flecha que se clava |
| `UI_Dialogo_01..02`, `UI_Objetivo_01`, `UI_Volver_01` | Listos para pasar línea de diálogo (#59), el checkpoint del minimapa y volver en los menús: se conectan cuando esas ramas estén en `main` |

`EnemySounds` se arma con **The Last Beat > Audio > Sonidos de enemigos (tarea 62)**. `GameSfx` usa el sonido del
enemigo si lo tiene y, si no, el genérico del soldado. Para un enemigo nuevo basta con ponerle `EnemySounds` a su
prefab con su aviso.
