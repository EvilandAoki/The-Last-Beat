using TheLastBeat.UI;
using UnityEngine;
using UnityEngine.Audio;

namespace TheLastBeat.Audio
{
    /// <summary>
    /// Volumen por grupo del MainMixer (tarea 64). Guarda cada valor lineal (0 a 1) en PlayerPrefs y lo convierte a dB
    /// para el parámetro expuesto del mixer. El mixer se toma de UiTheme (Resources). Se aplica solo al arrancar cada
    /// escena, así el volumen elegido en el menú vale también dentro del juego.
    /// Si el mixer no tiene los parámetros expuestos, no pasa nada: solo se guarda el valor.
    /// </summary>
    public static class VolumeSettings
    {
        public const int Count = 4;

        /// <summary>Nombres de los parámetros expuestos del mixer (los crea AudioSetup).</summary>
        public static readonly string[] Parameters = { "VolMaster", "VolMusica", "VolEfectos", "VolAmbiente" };

        public static readonly string[] Labels = { "GENERAL", "MÚSICA", "EFECTOS", "AMBIENTE" };

        private const string KeyPrefix = "vol_";
        private const float MinDb = -80f;

        private static AudioMixer Mixer => UiTheme.Current != null ? UiTheme.Current.mixer : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyOnStart() => ApplyAll();

        /// <summary>Volumen guardado del grupo, de 0 a 1 (1 si nunca se cambió).</summary>
        public static float Get(int index) => PlayerPrefs.GetFloat(KeyPrefix + Parameters[index], 1f);

        public static void Set(int index, float linear)
        {
            linear = Mathf.Clamp01(linear);
            PlayerPrefs.SetFloat(KeyPrefix + Parameters[index], linear);
            Apply(index, linear);
        }

        public static void ApplyAll()
        {
            for (int i = 0; i < Count; i++) Apply(i, Get(i));
        }

        public static void Save() => PlayerPrefs.Save();

        /// <summary>0 a 1 lineal → decibelios (−80 dB es silencio).</summary>
        public static float ToDecibels(float linear) => linear <= 0.0001f ? MinDb : Mathf.Max(MinDb, 20f * Mathf.Log10(linear));

        private static void Apply(int index, float linear)
        {
            AudioMixer mixer = Mixer;
            if (mixer == null) return;
            mixer.SetFloat(Parameters[index], ToDecibels(linear)); // false si el parámetro no está expuesto: se ignora
        }
    }
}
