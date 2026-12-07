using System.Collections.Generic;
using TheLastBeat.Enemies;
using TheLastBeat.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Mezcla a los arqueros (Prefabs/Enemies/Arquero.prefab, con el modelo de Kevin) en las hordas de Nivel1_v2 SIN regenerar la
    /// escena. Las hordas siguen siendo las mismas: a la 2.ª etapa de cada arena se le suman ArchersPerWave arqueros, repartidos entre
    /// los demás enemigos (Wave.extraCount + WaveSpawner.extraPool):
    ///  · mercado: «¡Vienen más!» · patio: los brutos · rescate: los refuerzos del ejército · teniente: la 2.ª horda de los adds.
    /// Es repetible. También limpia la primera versión, que ponía un spawner de arqueros al final de las arenas D y F1.
    /// "1. Construir" ya genera lo mismo para una escena nueva.
    /// </summary>
    public static partial class Nivel1V2Builder
    {
        // Spawner, índice de la horda dentro de su WaveData.
        private static readonly (string spawner, int wave)[] ArcherMix =
        {
            ("B_Soldados", 1), ("D_Brutos", 0), ("F1_Callejones", 0), ("F2_Adds", 1),
        };

        // Lo que puso la primera versión y ya no se usa.
        private static readonly string[] OldArcherSpawners = { "D_Arqueros", "F1_Arqueros" };
        private static readonly string[] OldArcherWaves = { "Ola_Patio_Arqueros", "Ola_Rescate_Arqueros" };

        [MenuItem("The Last Beat/Nivel v2/Integrar arqueros (sin regenerar)")]
        public static void IntegrateArchers()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var spawners = new Dictionary<string, WaveSpawner>();
            foreach (WaveSpawner s in SetupUtils.FindAllInScene<WaveSpawner>()) spawners[s.name] = s;
            foreach ((string spawner, int _) in ArcherMix)
            {
                if (spawners.ContainsKey("Spawner_" + spawner)) continue;
                Debug.LogError($"[{Tag}] Falta Spawner_{spawner}. Corre antes 1. Construir escena.");
                return;
            }

            // 1. Quitar lo de la primera versión (spawners sueltos al final de D y F1).
            int removed = 0;
            foreach (ArenaEncounter arena in SetupUtils.FindAllInScene<ArenaEncounter>())
                removed += RemoveSpawners(arena, OldArcherSpawners);
            foreach (string wave in OldArcherWaves) AssetDatabase.DeleteAsset($"{WavesFolder}/{wave}.asset");

            // 2. El pool de arqueros, junto a los otros (Generado/Pools).
            EnemyPool pool = null;
            EnemyPool brutes = null;
            foreach (EnemyPool candidate in SetupUtils.FindAllInScene<EnemyPool>())
            {
                if (candidate.name == "Pool_Arquero") pool = candidate;
                if (candidate.name == "Pool_Bruto") brutes = candidate;
            }

            if (pool == null)
            {
                if (brutes == null)
                {
                    Debug.LogError($"[{Tag}] No encuentro Generado/Pools. Corre antes 1. Construir escena.");
                    return;
                }

                pool = BuildVariantPool(brutes.transform.parent.parent, "Arquero", 3);
                if (pool == null) return;
            }

            // 3. Cada spawner recibe el pool extra y su horda los arqueros.
            int mixed = 0;
            foreach ((string spawner, int wave) in ArcherMix)
            {
                WaveSpawner target = spawners["Spawner_" + spawner];
                SetupUtils.Set(target, "extraPool", pool);

                var data = new SerializedObject(target).FindProperty("data").objectReferenceValue as WaveData;
                if (data == null || wave >= data.waves.Length)
                {
                    Debug.LogError($"[{Tag}] {target.name} no tiene la horda {wave}.");
                    return;
                }

                Wave w = data.waves[wave];
                w.extraCount = ArchersPerWave;
                if (w.maxAlive < w.count + w.extraCount && w.count <= 2) w.maxAlive = w.count + w.extraCount; // brutos: que los arqueros no esperen a que muera uno
                EditorUtility.SetDirty(data);
                mixed++;
            }

            AssetDatabase.SaveAssets();
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Arqueros: {ArchersPerWave} más en {mixed} hordas (2.ª etapa de cada arena); {removed} spawners de la primera versión quitados. " +
                      "Siguiente: The Last Beat > Nivel v2 > 3. Validar nivel.");
        }

        // Spawner, índice de la horda: reciben además BrutesPerWave brutos (heavyCount + heavyPool).
        private static readonly (string spawner, int wave)[] BruteMix = { ("F1_Callejones", 0), ("F2_Adds", 1) };

        [MenuItem("The Last Beat/Nivel v2/Integrar brutos extra (sin regenerar)")]
        public static void IntegrateExtraBrutes()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var spawners = new Dictionary<string, WaveSpawner>();
            foreach (WaveSpawner s in SetupUtils.FindAllInScene<WaveSpawner>()) spawners[s.name] = s;
            EnemyPool brutes = null;
            foreach (EnemyPool candidate in SetupUtils.FindAllInScene<EnemyPool>())
                if (candidate.name == "Pool_Bruto") brutes = candidate;
            if (brutes == null)
            {
                Debug.LogError($"[{Tag}] No encuentro Pool_Bruto. Corre antes 1. Construir escena.");
                return;
            }

            int mixed = 0;
            foreach ((string spawner, int wave) in BruteMix)
            {
                if (!spawners.TryGetValue("Spawner_" + spawner, out WaveSpawner target))
                {
                    Debug.LogError($"[{Tag}] Falta Spawner_{spawner}. Corre antes 1. Construir escena.");
                    return;
                }

                SetupUtils.Set(target, "heavyPool", brutes);
                var data = new SerializedObject(target).FindProperty("data").objectReferenceValue as WaveData;
                if (data == null || wave >= data.waves.Length)
                {
                    Debug.LogError($"[{Tag}] {target.name} no tiene la horda {wave}.");
                    return;
                }

                data.waves[wave].heavyCount = BrutesPerWave;
                EditorUtility.SetDirty(data);
                mixed++;
            }

            // El pool de brutos del patio (2 + margen) ahora también sirve a F1 y F2: no a la vez que el patio, pero sí a 2 brutos juntos.
            AssetDatabase.SaveAssets();
            SetupUtils.SaveScene();
            Debug.Log($"[{Tag}] Brutos: {BrutesPerWave} más en {mixed} hordas (refuerzos del rescate y 2.ª horda de los adds del teniente). " +
                      "Siguiente: The Last Beat > Nivel v2 > 3. Validar nivel.");
        }

        private static int RemoveSpawners(ArenaEncounter arena, string[] names)
        {
            var keep = new List<Object>();
            var drop = new List<GameObject>();
            foreach (WaveSpawner s in arena.Spawners)
            {
                if (s == null) continue;
                bool old = false;
                foreach (string name in names) old |= s.name == "Spawner_" + name;
                if (old) drop.Add(s.gameObject);
                else keep.Add(s);
            }

            if (drop.Count == 0) return 0;
            var serialized = new SerializedObject(arena);
            SerializedProperty list = serialized.FindProperty("spawners");
            list.arraySize = keep.Count;
            for (int i = 0; i < keep.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
            serialized.ApplyModifiedProperties();
            foreach (GameObject go in drop) Object.DestroyImmediate(go);
            return drop.Count;
        }
    }
}
