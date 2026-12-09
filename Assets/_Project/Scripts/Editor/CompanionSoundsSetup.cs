using System.Linq;
using TheLastBeat.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Tarea 65: el fuego de Brasa y la tierra de Gromm, cada habilidad con su aviso y su golpe (CompanionSounds en
    /// Prefabs/Heroes/Brasa y Gromm), y los golpes lejanos de Gromm en Nivel1_v2 (GolpesDeGromm, hijo de Audio, en PuntoTanque,
    /// con sonido 3D por el grupo Efectos). Repetible. Los WAV son los de la tarea 62 (Tools/Audio/sfx.py).
    /// Menú: The Last Beat > Audio > Sonidos de Brasa y Gromm (tarea 65).
    /// </summary>
    public static class CompanionSoundsSetup
    {
        private const string Tag = "Sonidos";
        private const string Heroes = "Assets/_Project/Prefabs/Heroes/";
        private const string Sfx = "Assets/_Project/Audio/SFX/";
        private const string MixerPath = "Assets/_Project/Audio/MainMixer.mixer";
        private const string DistantHitsName = "GolpesDeGromm";

        [MenuItem("The Last Beat/Audio/Sonidos de Brasa y Gromm (tarea 65)")]
        public static void Setup()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;

            Apply("Brasa", EnemySoundsSetup.Cue("Fuego_Impacto", 2, 1f, 0.08f),
                Ability("FireballAbility", EnemySoundsSetup.Cue("Fuego_Aviso", 2, 0.8f, 0.2f), EnemySoundsSetup.Cue("Fuego_Bola", 2, 0.9f, 0.1f)),
                Ability("SparkAbility", null, EnemySoundsSetup.Cue("Fuego_Bola", 2, 0.35f, 0.15f)),
                Ability("FlameCurtainAbility", EnemySoundsSetup.Cue("Fuego_Aviso", 2, 0.8f, 0.2f), EnemySoundsSetup.Cue("Fuego_Impacto", 2, 0.9f, 0.1f)));
            Apply("Gromm", null,
                Ability("QuakeAbility", EnemySoundsSetup.Cue("Tierra_Aviso", 2, 0.9f, 0.2f), EnemySoundsSetup.Cue("Tierra_Golpe", 2, 1f, 0.1f)),
                Ability("RockWallAbility", EnemySoundsSetup.Cue("Tierra_Aviso", 2, 0.7f, 0.2f), EnemySoundsSetup.Cue("Tierra_Golpe", 2, 0.8f, 0.1f)));
            AssetDatabase.SaveAssets();
            SetupDistantHits();
        }

        private static CompanionSounds.AbilitySounds Ability(string type, SfxCue windup, SfxCue release) =>
            new CompanionSounds.AbilitySounds { ability = type, windup = windup ?? new SfxCue(), release = release ?? new SfxCue() };

        private static void Apply(string prefab, SfxCue fireballImpact, params CompanionSounds.AbilitySounds[] abilities)
        {
            string path = $"{Heroes}{prefab}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var sounds = root.GetComponent<CompanionSounds>() ?? root.AddComponent<CompanionSounds>();
                sounds.abilities = abilities;
                sounds.fireballImpact = fireballImpact ?? new SfxCue();
                var owned = root.GetComponentsInChildren<TheLastBeat.Companions.Abilities.CompanionAbility>(true).Select(a => a.GetType().Name).ToList();
                foreach (CompanionSounds.AbilitySounds a in abilities)
                    if (!owned.Contains(a.ability)) Debug.LogError($"[{Tag}] {prefab} no tiene la habilidad {a.ability}.");
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[{Tag}] {prefab}: {string.Join(", ", abilities.Select(a => $"{a.ability} (aviso {a.windup.clips.Length}, golpe {a.release.clips.Length})"))}" +
                          (sounds.fireballImpact.IsEmpty ? "" : $", estallido {sounds.fireballImpact.clips.Length}") + ".");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetupDistantHits()
        {
            if (EditorSceneManager.GetActiveScene().path != Nivel1V2Builder.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Nivel1V2Builder.ScenePath, OpenSceneMode.Single);
            }

            GameObject audio = SetupUtils.FindRoot("Audio");
            GameObject point = GameObject.Find("PuntoTanque");
            if (audio == null || point == null)
            {
                Debug.LogError($"[{Tag}] Nivel1_v2 no tiene el objeto Audio o el punto PuntoTanque.");
                return;
            }

            Transform old = audio.transform.Find(DistantHitsName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(DistantHitsName);
            go.transform.SetParent(audio.transform, false);
            go.transform.position = point.transform.position + Vector3.up;

            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 12f; // desde el puente (~37 m de la cámara) se oye a un tercio; en la plaza, entero
            source.maxDistance = 90f;
            source.dopplerLevel = 0f;
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            AudioMixerGroup[] groups = mixer != null ? mixer.FindMatchingGroups("Efectos") : new AudioMixerGroup[0];
            if (groups.Length > 0) source.outputAudioMixerGroup = groups[0];
            else Debug.LogError($"[{Tag}] No encuentro el grupo Efectos en {MixerPath}.");

            var hits = go.AddComponent<DistantHits>();
            hits.hits = new[] { Clip("Tierra_Golpe_01"), Clip("Tierra_Golpe_02") };
            hits.grunts = new[] { Clip("Demonio_Grunido_01"), Clip("Demonio_Grunido_02"), Clip("Demonio_Grunido_03") };
            EditorUtility.SetDirty(hits);
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] {DistantHitsName} en Nivel1_v2, en {go.transform.position}: suena desde que se abre el puente hasta que empieza el rescate.");
        }

        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Sfx}{name}.wav");
            if (clip == null) Debug.LogError($"[{Tag}] Falta {Sfx}{name}.wav (Tools/Audio/sfx.py).");
            return clip;
        }
    }
}
