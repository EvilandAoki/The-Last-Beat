using System;
using System.Collections;
using TheLastBeat.Companions;
using TheLastBeat.Level;
using UnityEngine;
using UnityEngine.Audio;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Música por capas (tarea 32) con las pistas de las tareas 29 y 30, según el mapa de Tools/Audio/README.md:
    ///  - Al empezar el combate arranca todas las capas a la vez con PlayScheduled (el mismo dspTime) y en bucle. Desde
    ///    ahí solo suben y bajan de volumen; nunca se paran, así que no se desfasan (todas duran 16 compases a 120 BPM).
    ///  - La base y la percusión de combate suenan todo el combate; la melodía de combate, solo mientras hay una horda.
    ///  - La melodía y el laúd de la bardo siguen a SongBuff.OnSongStateChanged: cantando = arriba; interrumpida = se
    ///    cortan al instante; recuperándose = vuelven con un fundido que dura lo que falta para que vuelva a cantar.
    ///  - Al cortarse, una copia de las capas de la bardo se frena como una cinta (el tono baja hasta cero). Las capas
    ///    reales solo se callan, así vuelven en sincronía con el combate.
    ///  - Al volver de un corte entra primero el laúd; la melodía se suma unos compases después, en un inicio de compás.
    ///  - Con Hit Stops All Music (encendido por defecto), el golpe que corta la canción frena toda la música y no solo
    ///    las capas de la bardo: la base, la percusión y la melodía de combate (o la música del jefe) también se frenan
    ///    como una cinta y queda el silencio. Mientras ella se recupera solo se oye volver el laúd; cuando canta otra
    ///    vez regresan la base y la percusión, y las dos melodías se suman unos compases después. Otro golpe durante la
    ///    recuperación corta también el laúd. Beat sigue marcando el compás aunque no suene nada.
    ///  - Beat avisa de cada tiempo del compás para que los efectos latan con la música (BeatPulse).
    ///  - Victoria: todas las capas arriba. Derrota: todo se apaga en Defeat Fade segundos.
    ///  - Tarea 65 (opcional, si están los clips): el jefe (Jefe.ogg) reemplaza a las capas de combate mientras dura su
    ///    arena, con la bardo encima; al empezar el final (Nivel1Director.FinaleStarted) sube el tema del pueblo liberado
    ///    (Pueblo_Liberado.ogg) y todo lo demás baja. Los dos arrancan con las capas, en silencio, así entran a tempo.
    ///    Así el audio cuenta la historia: silencio al llegar, combate, jefe y la música completa al liberar el pueblo.
    /// Antes del combate no suena música (el pueblo en silencio: de eso se encarga AmbiencePlayer).
    /// Usa tiempo real porque la derrota congela el juego. Sale por el grupo Música del Audio Mixer.
    /// </summary>
    public class MusicLayerController : MonoBehaviour
    {
        private class Layer
        {
            public AudioSource source;
            public float level;
            public float target;
            public float speed = 1f;
        }

        [SerializeField] private LevelFlow flow;
        [Tooltip("Grupo Música del Audio Mixer.")]
        [SerializeField] private AudioMixerGroup output;

        [Header("Combate (tarea 30)")]
        [SerializeField] private AudioClip combatBase;
        [SerializeField] private AudioClip combatPercussion;
        [SerializeField] private AudioClip combatMelody;

        [Header("Canción de la bardo (tarea 29)")]
        [SerializeField] private AudioClip bardMelody;
        [SerializeField] private AudioClip bardLute;

        [Header("Jefe y final (tarea 65)")]
        [Tooltip("Música del teniente (Jefe.ogg). Mientras dura su arena reemplaza a las capas de combate; la bardo sigue encima.")]
        [SerializeField] private AudioClip bossMusic;
        [Tooltip("Arena del jefe: al empezar sube su música; si termina sin final, vuelve el combate.")]
        [SerializeField] private ArenaEncounter bossArena;
        [Tooltip("Tema del pueblo liberado (Pueblo_Liberado.ogg). Sube al empezar el final y tapa todo lo demás.")]
        [SerializeField] private AudioClip finaleMusic;
        [Tooltip("Vacío = lo busca en la escena.")]
        [SerializeField] private Nivel1Director director;
        [SerializeField, Min(0.01f)] private float bossFade = 2f;
        [SerializeField, Min(0.01f)] private float finaleFade = 3f;

        [Header("Ritmo y corte")]
        [SerializeField, Min(30f)] private float bpm = 120f;
        [SerializeField, Min(1)] private int beatsPerBar = 4;
        [Tooltip("Segundos que tarda en frenarse la canción de la bardo cuando un golpe la corta.")]
        [SerializeField, Min(0.05f)] private float tapeStopTime = 0.6f;

        [Tooltip("Compases que tarda la melodía en volver después del laúd. 0 = vuelven juntos.")]
        [SerializeField, Min(0)] private int melodyReturnBars = 2;
        [Tooltip("Un golpe que corta la canción de la bardo frena toda la música (el combate y el jefe incluidos) y deja el silencio " +
                 "hasta que ella vuelve a cantar. Apagado: solo se callan las capas de la bardo.")]
        [SerializeField] private bool hitStopsAllMusic = true;
        [Tooltip("Segundos que tardan la base y la percusión (o la música del jefe) en volver cuando la bardo canta otra vez.")]
        [SerializeField, Min(0.01f)] private float backingReturnFade = 0.6f;

        [Header("Mezcla")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
        [Tooltip("Volumen de la melodía de combate entre una horda y la siguiente (0 = callada).")]
        [SerializeField, Range(0f, 1f)] private float melodyBetweenWaves = 0f;
        [Tooltip("Segundos que tarda una capa en entrar.")]
        [SerializeField, Min(0.01f)] private float fadeIn = 1.5f;
        [Tooltip("Segundos que tardan las capas de la bardo en cortarse cuando la interrumpen.")]
        [SerializeField, Min(0.01f)] private float cutTime = 0.12f;
        [Tooltip("Segundos que tarda la música en apagarse en la derrota.")]
        [SerializeField, Min(0.01f)] private float defeatFade = 2.5f;

        private Layer baseLayer, percussionLayer, melodyLayer, bardMelodyLayer, luteLayer, bossLayer, finaleLayer;
        private Layer[] layers;
        private WaveSpawner spawner;
        private SongBuff song;
        private bool started;
        private bool waveActive;
        private bool subscribed;
        private double startDsp;
        private long lastBeat = -1;
        private double melodyReturnsAt;    // dspTime en el que vuelve la melodía de la bardo (0 = no hay regreso pendiente)
        private bool returning;            // la canción se cortó y todavía no ha vuelto entera
        private bool boss;                 // suena la música del jefe en lugar del combate
        private bool finale;               // suena el tema del pueblo liberado: nada más cambia
        private bool songCut;              // un golpe cortó la canción y, con ella, toda la música
        private bool melodyHeld;           // la melodía de combate espera a volver junto con la de la bardo

        public bool IsPlaying => started;

        /// <summary>Un tiempo de la música. El número es el tiempo dentro del compás: 0 es el primero.</summary>
        public event Action<int> Beat;

        private void Awake()
        {
            if (flow == null) flow = FindFirstObjectByType<LevelFlow>();
            spawner = flow != null ? flow.Spawner : FindFirstObjectByType<WaveSpawner>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            if (bard != null) song = bard.GetComponent<SongBuff>();

            baseLayer = CreateLayer("Combate_Base", combatBase);
            percussionLayer = CreateLayer("Combate_Percusion", combatPercussion);
            melodyLayer = CreateLayer("Combate_Melodia", combatMelody);
            bardMelodyLayer = CreateLayer("Bardo_Melodia", bardMelody);
            luteLayer = CreateLayer("Bardo_Laud", bardLute);
            if (director == null) director = FindFirstObjectByType<Nivel1Director>();
            if (bossMusic != null) bossLayer = CreateLayer("Jefe", bossMusic);
            if (finaleMusic != null) finaleLayer = CreateLayer("Pueblo_Liberado", finaleMusic);
            var all = new System.Collections.Generic.List<Layer> { baseLayer, percussionLayer, melodyLayer, bardMelodyLayer, luteLayer };
            if (bossLayer != null) all.Add(bossLayer);
            if (finaleLayer != null) all.Add(finaleLayer);
            layers = all.ToArray();

            if (flow == null) Debug.LogWarning("[MusicLayerController] No hay LevelFlow en la escena: la música no va a empezar.", this);
        }

        private void OnEnable() => Subscribe(true);
        private void OnDisable() => Subscribe(false);

        private void Subscribe(bool on)
        {
            if (on == subscribed) return;
            subscribed = on;

            if (flow != null)
            {
                if (on)
                {
                    flow.StateChanged += HandleLevelState;
                    flow.SpawnerChanged += ChangeSpawner;
                }
                else
                {
                    flow.StateChanged -= HandleLevelState;
                    flow.SpawnerChanged -= ChangeSpawner;
                }
            }

            SubscribeSpawner(on);

            if (bossArena != null && bossLayer != null)
            {
                if (on)
                {
                    bossArena.Started += HandleBossStarted;
                    bossArena.Cleared += HandleBossCleared;
                }
                else
                {
                    bossArena.Started -= HandleBossStarted;
                    bossArena.Cleared -= HandleBossCleared;
                }
            }

            if (director != null && finaleLayer != null)
            {
                if (on) director.FinaleStarted += HandleFinale;
                else director.FinaleStarted -= HandleFinale;
            }

            if (song != null)
            {
                if (on)
                {
                    song.OnSongStateChanged += HandleSongState;
                    song.OnInterrupted += HandleSongInterrupted;
                }
                else
                {
                    song.OnSongStateChanged -= HandleSongState;
                    song.OnInterrupted -= HandleSongInterrupted;
                }
            }
        }

        private void SubscribeSpawner(bool on)
        {
            if (spawner == null) return;
            if (on)
            {
                spawner.OnWaveStarted += HandleWaveStarted;
                spawner.OnWaveCleared += HandleWaveCleared;
            }
            else
            {
                spawner.OnWaveStarted -= HandleWaveStarted;
                spawner.OnWaveCleared -= HandleWaveCleared;
            }
        }

        /// <summary>Con varias arenas (Nivel 1 v2), la música sigue al spawner que va saliendo.</summary>
        private void ChangeSpawner(WaveSpawner next)
        {
            SubscribeSpawner(false);
            spawner = next;
            SubscribeSpawner(subscribed);
        }

        private void Update()
        {
            if (!started) return;
            TickBeat();
            if (melodyReturnsAt > 0.0 && AudioSettings.dspTime >= melodyReturnsAt)
            {
                melodyReturnsAt = 0.0;
                SetTarget(bardMelodyLayer, 1f, 0.5f);
                ReleaseCombatMelody();
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < layers.Length; i++)
            {
                Layer layer = layers[i];
                if (layer.source == null) continue;
                layer.level = Mathf.MoveTowards(layer.level, layer.target, layer.speed * dt);
                layer.source.volume = layer.level * volume;
            }
        }

        private void TickBeat()
        {
            double elapsed = AudioSettings.dspTime - startDsp;
            if (elapsed < 0.0) return;
            long beat = (long)(elapsed * bpm / 60.0);
            if (beat == lastBeat) return;
            lastBeat = beat;
            Beat?.Invoke((int)(beat % beatsPerBar));
        }

        // ---------------------------------------------------------------- Corte como cinta

        /// <summary>Copia lo que suena de una capa y frena la copia; la capa real se calla al instante.</summary>
        private void TapeStop(Layer layer)
        {
            if (layer == null || layer.source == null || !layer.source.isPlaying || layer.level <= 0.01f) return;

            var holder = new GameObject("Cinta_" + layer.source.clip.name);
            holder.transform.SetParent(transform, false);
            AudioSource copy = holder.AddComponent<AudioSource>();
            copy.clip = layer.source.clip;
            copy.outputAudioMixerGroup = layer.source.outputAudioMixerGroup;
            copy.spatialBlend = 0f;
            copy.dopplerLevel = 0f;
            copy.priority = 0;
            copy.volume = layer.source.volume;
            copy.timeSamples = layer.source.timeSamples;
            copy.Play();
            StartCoroutine(SlowDown(copy));

            layer.level = 0f;
            layer.source.volume = 0f;
        }

        private IEnumerator SlowDown(AudioSource copy)
        {
            float startVolume = copy.volume;
            float t = 0f;
            while (t < tapeStopTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / tapeStopTime);
                copy.pitch = Mathf.Max(0.02f, 1f - k);
                copy.volume = startVolume * (1f - k * k);
                yield return null;
            }

            Destroy(copy.gameObject);
        }

        // ---------------------------------------------------------------- Eventos

        private void HandleLevelState(GameState state)
        {
            if (state == GameState.Victory || state == GameState.Defeat)
            {
                melodyReturnsAt = 0.0;
                songCut = false;
                melodyHeld = false;
            }

            switch (state)
            {
                case GameState.Combat:
                    StartMusic();
                    break;
                case GameState.Victory:
                    if (finale) break; // el tema del pueblo liberado ya está arriba
                    for (int i = 0; i < layers.Length; i++)
                        SetTarget(layers[i], layers[i] == bossLayer || layers[i] == finaleLayer ? 0f : 1f, fadeIn);
                    break;
                case GameState.Defeat:
                    for (int i = 0; i < layers.Length; i++) SetTarget(layers[i], 0f, defeatFade);
                    break;
            }
        }

        private void HandleWaveStarted(int index, Wave wave)
        {
            waveActive = true;
            if (started && !boss && !finale && !songCut && !melodyHeld) SetTarget(melodyLayer, 1f, 1f);
        }

        private void HandleWaveCleared(int index)
        {
            waveActive = false;
            if (started && !boss && !finale && !songCut && !melodyHeld) SetTarget(melodyLayer, melodyBetweenWaves, 2f);
        }

        private void HandleSongState(SongState state)
        {
            if (!started || finale) return;
            if (state == SongState.Interrupted)
            {
                TapeStop(bardMelodyLayer);
                TapeStop(luteLayer);
                if (hitStopsAllMusic) CutBacking();
            }

            ApplySong(state);
        }

        /// <summary>
        /// Un golpe con la canción ya cortada no cambia su estado, pero reinicia la espera. Si el laúd ya estaba volviendo
        /// (Recovering), se corta otra vez y empieza a entrar de nuevo con el tiempo que falta ahora.
        /// </summary>
        private void HandleSongInterrupted(bool restarted)
        {
            if (!restarted || !started || finale || song == null || song.State != SongState.Recovering) return;
            TapeStop(bardMelodyLayer);
            TapeStop(luteLayer);
            ApplySong(SongState.Recovering);
        }

        private void HandleBossStarted()
        {
            if (finale) return;
            StartMusic();
            boss = true;
            SetTarget(bossLayer, songCut ? 0f : 1f, bossFade);
            SetTarget(baseLayer, 0f, bossFade);
            SetTarget(percussionLayer, 0f, bossFade);
            SetTarget(melodyLayer, 0f, bossFade);
        }

        private void HandleBossCleared()
        {
            if (finale || !boss) return;
            boss = false;
            SetTarget(bossLayer, 0f, bossFade);
            SetTarget(baseLayer, songCut ? 0f : 1f, bossFade);
            SetTarget(percussionLayer, songCut ? 0f : 1f, bossFade);
            SetTarget(melodyLayer, songCut || melodyHeld ? 0f : CombatMelodyLevel(), bossFade);
        }

        private void HandleFinale()
        {
            StartMusic();
            finale = true;
            boss = false;
            songCut = false;
            melodyHeld = false;
            melodyReturnsAt = 0.0;
            for (int i = 0; i < layers.Length; i++) SetTarget(layers[i], layers[i] == finaleLayer ? 1f : 0f, finaleFade);
        }

        // ---------------------------------------------------------------- Capas

        private void StartMusic()
        {
            if (started) return;
            started = true;

            // Todas a la vez, en el mismo instante del reloj de audio: así quedan alineadas para siempre.
            double startAt = AudioSettings.dspTime + 0.1;
            startDsp = startAt;
            lastBeat = -1;
            melodyReturnsAt = 0.0;
            returning = false;
            melodyHeld = false;
            // Si el combate empieza con la canción cortada, la música espera a que la bardo vuelva a cantar.
            songCut = hitStopsAllMusic && song != null && song.enabled && song.State != SongState.Singing;
            for (int i = 0; i < layers.Length; i++)
            {
                Layer layer = layers[i];
                if (layer.source == null) continue;
                layer.level = 0f;
                layer.source.volume = 0f;
                layer.source.PlayScheduled(startAt);
            }

            SetTarget(baseLayer, songCut ? 0f : 1f, fadeIn);
            SetTarget(percussionLayer, songCut ? 0f : 1f, fadeIn);
            SetTarget(melodyLayer, songCut ? 0f : CombatMelodyLevel(), fadeIn);
            if (song != null && song.enabled) ApplySong(song.State);
            else SetBard(0f, cutTime);
        }

        private void ApplySong(SongState state)
        {
            switch (state)
            {
                case SongState.Singing:
                    SetTarget(luteLayer, 1f, 0.5f);
                    bool staged = returning && melodyReturnBars > 0;
                    if (staged) melodyReturnsAt = NextBar(melodyReturnBars);
                    else SetTarget(bardMelodyLayer, 1f, 0.5f);
                    returning = false;
                    if (songCut) RestoreBacking(staged);
                    break;
                case SongState.Interrupted:
                    returning = true;
                    melodyReturnsAt = 0.0;
                    SetBard(0f, cutTime);
                    break;
                case SongState.Recovering:
                    melodyReturnsAt = 0.0;
                    SetTarget(luteLayer, 1f, Mathf.Max(0.25f, song.StateTimeRemaining));
                    if (!returning || melodyReturnBars == 0) SetTarget(bardMelodyLayer, 1f, Mathf.Max(0.25f, song.StateTimeRemaining));
                    break;
            }
        }

        // ---------------------------------------------------------------- Toda la música se corta con la canción

        /// <summary>
        /// Frena como una cinta lo que suena debajo de la bardo (combate o jefe) y lo deja callado hasta que vuelva a cantar.
        /// Las capas reales no se paran: solo bajan a cero, así regresan en sincronía.
        /// </summary>
        private void CutBacking()
        {
            songCut = true;
            melodyHeld = false;
            TapeStop(baseLayer);
            TapeStop(percussionLayer);
            TapeStop(melodyLayer);
            TapeStop(bossLayer);
            SetTarget(baseLayer, 0f, cutTime);
            SetTarget(percussionLayer, 0f, cutTime);
            SetTarget(melodyLayer, 0f, cutTime);
            SetTarget(bossLayer, 0f, cutTime);
        }

        /// <summary>
        /// La bardo canta otra vez: vuelven la base y la percusión (o la música del jefe). Con holdMelody, la melodía de
        /// combate espera a entrar junto con la de la bardo, unos compases después.
        /// </summary>
        private void RestoreBacking(bool holdMelody)
        {
            songCut = false;
            SetTarget(bossLayer, boss ? 1f : 0f, backingReturnFade);
            SetTarget(baseLayer, boss ? 0f : 1f, backingReturnFade);
            SetTarget(percussionLayer, boss ? 0f : 1f, backingReturnFade);
            melodyHeld = holdMelody;
            if (!holdMelody) SetTarget(melodyLayer, CombatMelodyLevel(), backingReturnFade);
        }

        /// <summary>Suelta la melodía de combate que esperaba a la de la bardo.</summary>
        private void ReleaseCombatMelody()
        {
            if (!melodyHeld) return;
            melodyHeld = false;
            if (!songCut && !finale) SetTarget(melodyLayer, CombatMelodyLevel(), 0.5f);
        }

        /// <summary>Volumen que le toca a la melodía de combate: callada con el jefe, arriba con una horda y, entre hordas, Melody Between Waves.</summary>
        private float CombatMelodyLevel() => boss ? 0f : waveActive ? 1f : melodyBetweenWaves;

        /// <summary>Momento (dspTime) del inicio de compás que llega "bars" compases adelante.</summary>
        private double NextBar(int bars)
        {
            double bar = beatsPerBar * 60.0 / bpm;
            double done = System.Math.Floor(System.Math.Max(0.0, AudioSettings.dspTime - startDsp) / bar);
            return startDsp + (done + bars) * bar;
        }

        private void SetBard(float target, float seconds)
        {
            SetTarget(bardMelodyLayer, target, seconds);
            SetTarget(luteLayer, target, seconds);
        }

        /// <summary>Lleva la capa a target (0 a 1) en más o menos "seconds" segundos desde donde esté.</summary>
        private static void SetTarget(Layer layer, float target, float seconds)
        {
            if (layer == null) return;
            layer.target = target;
            float distance = Mathf.Abs(target - layer.level);
            layer.speed = distance > 0f ? distance / Mathf.Max(0.01f, seconds) : 1f;
        }

        private Layer CreateLayer(string name, AudioClip clip)
        {
            var layer = new Layer();
            if (clip == null)
            {
                Debug.LogWarning($"[MusicLayerController] Falta el clip de la capa {name}.", this);
                return layer;
            }

            var holder = new GameObject("Capa_" + name);
            holder.transform.SetParent(transform, false);
            AudioSource source = holder.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.priority = 0; // la música no se queda sin voz aunque suenen muchos efectos
            source.volume = 0f;
            source.outputAudioMixerGroup = output;
            layer.source = source;
            return layer;
        }
    }
}
