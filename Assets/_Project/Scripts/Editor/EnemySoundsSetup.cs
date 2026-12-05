using System.Linq;
using TheLastBeat.Audio;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Pone los sonidos de la tarea 62 en los prefabs de enemigos (componente EnemySounds): voz al aparecer, aviso antes
    /// del golpe, golpe y muerte. Los WAV salen de Tools/Audio/sfx.py. Repetible: rehace los campos cada vez.
    /// </summary>
    public static class EnemySoundsSetup
    {
        private const string Sfx = "Assets/_Project/Audio/SFX/";
        private const string Prefabs = "Assets/_Project/Prefabs/Enemies/";

        [MenuItem("The Last Beat/Audio/Sonidos de enemigos (tarea 62)")]
        public static void Setup()
        {
            // prefab: aparecer, aviso, golpe, muerte (vacío = el genérico del soldado en GameSfx)
            Apply("Soldado", Cue("Demonio_Grunido", 3, 0.7f, 0.35f), null, null, null);
            Apply("Bruto", Cue("Demonio_Grunido_03", 0, 0.9f, 0.5f), Cue("Bruto_Aviso", 2, 1f, 0.15f),
                Cue("Bruto_Golpe", 2, 1f, 0.1f), Cue("Bruto_Muerte_01", 0, 1f, 0.2f));
            Apply("Teniente", Cue("Teniente_Grito_01", 0, 1f, 1f), Cue("Teniente_Aviso", 2, 1f, 0.15f),
                Cue("Teniente_Golpe", 2, 1f, 0.1f), Cue("Teniente_Muerte_01", 0, 1f, 1f));
            // El arquero (tarea 55): apunta y dispara con sus sonidos; la voz y la muerte, las del soldado.
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}Arquero.prefab") != null)
                Apply("Arquero", Cue("Demonio_Grunido", 3, 0.55f, 0.4f), Cue("Flecha_Aviso", 2, 0.9f, 0.12f),
                    Cue("Flecha_Disparo", 2, 0.9f, 0.08f), null);
            AssetDatabase.SaveAssets();
        }

        internal static SfxCue Cue(string name, int variants, float volume, float minInterval)
        {
            string[] names = variants == 0 ? new[] { name } : Enumerable.Range(1, variants).Select(i => $"{name}_{i:00}").ToArray();
            var cue = new SfxCue { volume = volume, minInterval = minInterval, pitchVariation = 0.06f };
            cue.clips = names.Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Sfx}{n}.wav")).ToArray();
            if (cue.clips.Any(c => c == null)) Debug.LogError($"[Sonidos] Falta algún WAV de {name}: corre Tools/Audio/sfx.py.");
            return cue;
        }

        private static void Apply(string prefab, SfxCue spawn, SfxCue windup, SfxCue swing, SfxCue death)
        {
            string path = $"{Prefabs}{prefab}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var sounds = root.GetComponent<EnemySounds>() ?? root.AddComponent<EnemySounds>();
                sounds.spawn = spawn ?? new SfxCue();
                sounds.windup = windup ?? new SfxCue();
                sounds.swing = swing ?? new SfxCue();
                sounds.death = death ?? new SfxCue();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[Sonidos] {prefab}: aparecer {sounds.spawn.clips.Length}, aviso {sounds.windup.clips.Length}, " +
                          $"golpe {sounds.swing.clips.Length}, muerte {sounds.death.clips.Length}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
