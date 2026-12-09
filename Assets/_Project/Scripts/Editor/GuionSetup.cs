using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TheLastBeat.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Guion del capítulo 1 en el juego (tarea 122). Menú The Last Beat > Diálogos > Letreros del guion en Nivel1_v2: importa las
    /// escenas de docs/DIALOGOS.md y pone en el nivel los letreros de su tabla «Letreros del nivel», así el texto vive en un solo
    /// lugar. Cada fila dice dónde va: `LevelFlow.campo` o `Nivel1Director.campo` (textos de la escena) o `Ola_X`, horda N
    /// (nombre de la horda en su WaveData, que se muestra al empezar). Lo demás de la tabla es informativo. Repetible.
    /// </summary>
    public static class GuionSetup
    {
        private const string Tag = "Guion";
        private const string Source = "docs/DIALOGOS.md";
        private const string ScenePath = "Assets/_Project/Scenes/Nivel1_v2.unity";
        private const string WavesFolder = "Assets/_Project/ScriptableObjects/Waves/Nivel1_v2";

        private static readonly Regex FieldRow = new Regex(@"^`(LevelFlow|Nivel1Director)\.(\w+)`$");
        private static readonly Regex WaveRow = new Regex(@"^`(Ola_\w+)`(?:, horda (\d+))?$");

        [MenuItem("The Last Beat/Diálogos/Letreros del guion en Nivel1_v2")]
        public static void Apply()
        {
            if (!SetupUtils.NotPlaying(Tag)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            DialogueImporter.Import();

            List<(string where, string text)> rows = ReadSigns();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var flow = Object.FindFirstObjectByType<LevelFlow>();
            var director = Object.FindFirstObjectByType<Nivel1Director>();
            int applied = 0;
            var skipped = new List<string>();
            foreach ((string where, string text) in rows)
            {
                Match field = FieldRow.Match(where);
                Match wave = WaveRow.Match(where);
                if (field.Success)
                {
                    Object target = field.Groups[1].Value == "LevelFlow" ? flow : director;
                    if (SetString(target, field.Groups[2].Value, text)) applied++;
                    else Debug.LogError($"[{Tag}] No encontré {where} en {ScenePath}.");
                }
                else if (wave.Success)
                {
                    int index = wave.Groups[2].Success ? int.Parse(wave.Groups[2].Value) - 1 : 0;
                    var data = AssetDatabase.LoadAssetAtPath<WaveData>($"{WavesFolder}/{wave.Groups[1].Value}.asset");
                    if (data == null || data.waves == null || index >= data.waves.Length)
                    {
                        Debug.LogError($"[{Tag}] No existe la horda {where} en {WavesFolder}.");
                        continue;
                    }

                    data.waves[index].name = text;
                    EditorUtility.SetDirty(data);
                    applied++;
                }
                else skipped.Add(where);
            }

            EditorSceneManager.MarkSceneDirty(flow != null ? flow.gameObject.scene : director.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[{Tag}] {applied} letreros puestos en Nivel1_v2." +
                      (skipped.Count > 0 ? $" Sin destino automático (se ponen en otro lado): {string.Join(", ", skipped)}." : ""));
        }

        // Filas de la tabla que sigue al título «## Letreros del nivel»: (dónde, texto).
        private static List<(string, string)> ReadSigns()
        {
            var rows = new List<(string, string)>();
            bool inside = false;
            foreach (string raw in File.ReadAllLines(Source))
            {
                string line = raw.Trim();
                if (line.StartsWith("## ")) inside = line == "## Letreros del nivel";
                if (!inside || !line.StartsWith("|") || line.StartsWith("|---")) continue;
                string[] cells = line.Trim('|').Split('|');
                if (cells.Length < 2) continue;
                string where = cells[0].Trim(), text = cells[1].Trim();
                if (where == "Dónde está") continue;
                rows.Add((where, text));
            }

            return rows;
        }

        private static bool SetString(Object target, string field, string value)
        {
            if (target == null) return false;
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || property.propertyType != SerializedPropertyType.String) return false;
            property.stringValue = value;
            serialized.ApplyModifiedProperties();
            return true;
        }
    }
}
