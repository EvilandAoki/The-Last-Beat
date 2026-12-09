using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheLastBeat.Dialogue;
using UnityEditor;
using UnityEngine;

namespace TheLastBeat.EditorTools
{
    /// <summary>
    /// Convierte docs/DIALOGOS.md (tarea 40) en la biblioteca de diálogos que usa el juego (tarea 59):
    /// Assets/_Project/Resources/DialogueLibrary.asset. La tabla "Personajes" da los nombres y el retrato de cada uno
    /// (imagen de Art/UI/Personajes o Art/ConceptArt); cada "## id · Título" con su tabla "| Quién | Línea |" es una
    /// escena. El recorte del retrato (cabeza y hombros) se calcula de la imagen. Repetible.
    /// </summary>
    public static class DialogueImporter
    {
        private const string Source = "docs/DIALOGOS.md";
        private const string AssetPath = "Assets/_Project/Resources/DialogueLibrary.asset";
        // Art/UI/Retratos va primero: copias limpias para el cuadro de diálogo (Tools/Art/retratos_dialogo.py), sin el halo blanco.
        private static readonly string[] PortraitFolders = { "Assets/_Project/Art/UI/Retratos", "Assets/_Project/Art/UI/Personajes", "Assets/_Project/Art/ConceptArt" };

        [MenuItem("The Last Beat/Diálogos/Importar docs/DIALOGOS.md")]
        public static void Import()
        {
            string[] lines = File.ReadAllLines(Source);
            var lib = AssetDatabase.LoadAssetAtPath<DialogueLibrary>(AssetPath);
            bool isNew = lib == null;
            if (isNew) lib = ScriptableObject.CreateInstance<DialogueLibrary>();
            lib.speakers.Clear();
            lib.scenes.Clear();

            DialogueLibrary.Scene current = null;
            bool inCast = false;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith("## "))
                {
                    string head = line.Substring(3).Trim();
                    inCast = head == "Personajes";
                    current = null;
                    int dot = head.IndexOf(" · ");
                    if (!inCast && dot > 0)
                    {
                        current = new DialogueLibrary.Scene { id = head.Substring(0, dot).Trim(), title = head.Substring(dot + 3).Trim() };
                        lib.scenes.Add(current);
                    }
                    continue;
                }
                if (!line.StartsWith("|") || line.StartsWith("|---")) continue;
                string[] cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                if (inCast && cells.Length >= 4 && cells[0] != "Personaje")
                    lib.speakers.Add(Speaker(cells[1].Trim('*'), cells[3]));
                else if (current != null && cells.Length >= 2 && cells[0] != "Quién")
                    current.lines.Add(new DialogueLibrary.Line { speaker = cells[0].Trim('*'), text = cells[1] });
            }

            var unknown = lib.scenes.SelectMany(s => s.lines).Select(l => l.speaker).Distinct()
                .Where(n => lib.FindSpeaker(n) == null).ToList();
            if (isNew)
            {
                SetupUtils.EnsureFolder(Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(lib, AssetPath);
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Diálogos] {lib.scenes.Count} escenas ({string.Join(", ", lib.scenes.Select(s => $"{s.id}: {s.lines.Count} líneas"))}), " +
                      $"{lib.speakers.Count} personajes, {lib.speakers.Count(s => s.portrait != null)} con retrato." +
                      (unknown.Count > 0 ? $" ⚠ Hablan sin estar en la tabla de personajes: {string.Join(", ", unknown)}." : ""));
        }

        private static DialogueLibrary.Speaker Speaker(string name, string portraitName)
        {
            var s = new DialogueLibrary.Speaker { name = name };
            foreach (string folder in PortraitFolders)
            {
                string path = $"{folder}/{portraitName}.png";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) continue;
                s.portrait = tex;
                s.portraitUv = HeadCrop(path);
                break;
            }
            return s;
        }

        /// <summary>
        /// Recorte cuadrado de cabeza y hombros: la franja superior (32 %) de la silueta, centrada en lo que hay en ella.
        /// Se lee el PNG del disco para no tocar la configuración de importación de la textura.
        /// </summary>
        private static Rect HeadCrop(string path)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            bool Solid(Color32 c) => c.a > 25 && !(c.r > 235 && c.g > 235 && c.b > 235);
            int top = -1, bottom = h;
            for (int y = h - 1; y >= 0 && top < 0; y--)
                for (int x = 0; x < w; x++) if (Solid(px[y * w + x])) { top = y; break; }
            for (int y = 0; y < h && bottom == h; y++)
                for (int x = 0; x < w; x++) if (Solid(px[y * w + x])) { bottom = y; break; }
            if (top < 0) return new Rect(0f, 0f, 1f, 1f);
            int band = Mathf.Max(8, Mathf.RoundToInt((top - bottom) * 0.32f));
            int minX = w, maxX = 0;
            for (int y = top - band; y <= top; y++)
                for (int x = 0; x < w; x++)
                    if (y >= 0 && Solid(px[y * w + x])) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
            float side = Mathf.Max(band, maxX - minX) * 1.08f;
            float cx = (minX + maxX) / 2f, cy = top - band / 2f;
            var r = new Rect((cx - side / 2f) / w, (cy - side / 2f) / h, side / w, side / h);
            return r;
        }
    }
}
