using System.Collections;
using TheLastBeat.Level;
using UnityEngine;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Golpes de Gromm a lo lejos (tarea 65). Desde que se abre el puente (termina la arena del patio) hasta que empieza el
    /// rescate, en PuntoTanque suenan tandas de 2 a 4 golpes de tierra y algún gruñido, con sonido 3D: desde el patio y el puente
    /// se oyen lejos y crecen al acercarse a la plaza. Cuentan que alguien pelea al otro lado del puente (la escena puente:
    /// «No es un tambor. Son golpes»), así que van a destiempo, no al compás. Siguen durante los diálogos (tiempo real) y callan
    /// con el menú de pausa. Se arma con The Last Beat > Audio > Sonidos de Brasa y Gromm.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class DistantHits : MonoBehaviour
    {
        public AudioClip[] hits = new AudioClip[0];
        public AudioClip[] grunts = new AudioClip[0];
        [Range(0f, 1f)] public float gruntChance = 0.3f;
        [Tooltip("Golpes por tanda (mínimo y máximo).")]
        public Vector2Int burst = new Vector2Int(2, 4);
        [Tooltip("Segundos entre golpes de una tanda.")]
        public Vector2 hitGap = new Vector2(0.3f, 0.55f);
        [Tooltip("Segundos de pausa entre tandas.")]
        public Vector2 pause = new Vector2(1.2f, 2.6f);
        [Range(0f, 0.3f)] public float pitchVariation = 0.08f;

        private AudioSource source;
        private Coroutine loop;
        private Nivel1Director director;

        /// <summary>Están sonando (para las pruebas).</summary>
        public bool IsPlaying => loop != null;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
        }

        private void OnEnable()
        {
            director = FindFirstObjectByType<Nivel1Director>();
            if (director == null) return;
            if (director.ArenaPatio != null) director.ArenaPatio.Cleared += Begin;
            if (director.ArenaRescate != null) director.ArenaRescate.Started += Stop;
        }

        private void OnDisable()
        {
            if (director != null)
            {
                if (director.ArenaPatio != null) director.ArenaPatio.Cleared -= Begin;
                if (director.ArenaRescate != null) director.ArenaRescate.Started -= Stop;
            }

            Stop();
        }

        public void Begin()
        {
            if (loop != null || hits.Length == 0) return;
            if (director != null && director.ArenaRescate != null && director.ArenaRescate.IsStarted) return;
            loop = StartCoroutine(Loop());
        }

        public void Stop()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
        }

        private IEnumerator Loop()
        {
            while (true)
            {
                int count = Random.Range(burst.x, burst.y + 1);
                for (int i = 0; i < count; i++)
                {
                    while (AudioListener.pause) yield return null; // menú de pausa: no se acumulan golpes
                    PlayOne(hits);
                    yield return new WaitForSecondsRealtime(Random.Range(hitGap.x, hitGap.y));
                }

                if (Random.value < gruntChance) PlayOne(grunts);
                yield return new WaitForSecondsRealtime(Random.Range(pause.x, pause.y));
            }
        }

        private void PlayOne(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.PlayOneShot(clip);
        }
    }
}
