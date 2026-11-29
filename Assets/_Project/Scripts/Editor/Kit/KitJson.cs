using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace TheLastBeat.EditorTools.Kit
{
    /// <summary>
    /// Lector mínimo de JSON para los kits (docs/arte/kits/*.json). JsonUtility no lee diccionarios ni listas mixtas,
    /// y el proyecto no trae Newtonsoft. Devuelve Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, string,
    /// bool o null, y trae accesos cortos para leer medidas.
    /// </summary>
    public static class KitJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            object value = ReadValue(text, ref i);
            return value;
        }

        // ------------------------------------------------------------------ accesos
        public static Dictionary<string, object> Obj(object o, string key) =>
            (o as Dictionary<string, object>) != null && ((Dictionary<string, object>)o).TryGetValue(key, out object v)
                ? v as Dictionary<string, object>
                : null;

        public static List<object> List(object o, string key) =>
            (o as Dictionary<string, object>) != null && ((Dictionary<string, object>)o).TryGetValue(key, out object v)
                ? v as List<object>
                : null;

        public static bool Has(object o, string key) =>
            o is Dictionary<string, object> d && d.TryGetValue(key, out object v) && v != null;

        public static float F(object o, string key, float fallback = float.NaN)
        {
            if (o is Dictionary<string, object> d && d.TryGetValue(key, out object v) && v is double n) return (float)n;
            if (float.IsNaN(fallback)) throw new KeyNotFoundException($"Falta la medida '{key}' en el JSON del kit.");
            return fallback;
        }

        public static string S(object o, string key, string fallback = null) =>
            o is Dictionary<string, object> d && d.TryGetValue(key, out object v) && v is string s ? s : fallback;

        public static bool B(object o, string key) =>
            o is Dictionary<string, object> d && d.TryGetValue(key, out object v) && v is bool b && b;

        public static float At(List<object> list, int i) => (float)(double)list[i];

        public static Vector3 V3(object o, string key)
        {
            List<object> l = List(o, key) ?? throw new KeyNotFoundException($"Falta '{key}' (x, y, z) en el JSON del kit.");
            return new Vector3(At(l, 0), At(l, 1), At(l, 2));
        }

        public static Vector2 V2(object o, string key)
        {
            List<object> l = List(o, key) ?? throw new KeyNotFoundException($"Falta '{key}' (a, b) en el JSON del kit.");
            return new Vector2(At(l, 0), At(l, 1));
        }

        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : throw new FormatException($"Color inválido: {hex}");

        // ------------------------------------------------------------------ lector
        private static object ReadValue(string s, ref int i)
        {
            SkipSpace(s, ref i);
            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '[') return ReadArray(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
            return ReadNumber(s, ref i);
        }

        private static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            SkipSpace(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                SkipSpace(s, ref i);
                string key = ReadString(s, ref i);
                SkipSpace(s, ref i);
                i++; // ':'
                d[key] = ReadValue(s, ref i);
                SkipSpace(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                return d;
            }
        }

        private static List<object> ReadArray(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            SkipSpace(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ReadValue(s, ref i));
                SkipSpace(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                return l;
            }
        }

        private static string ReadString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    char e = s[i];
                    if (e == 'u')
                    {
                        sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16));
                        i += 4;
                    }
                    else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                }
                else sb.Append(s[i]);
                i++;
            }

            i++;
            return sb.ToString();
        }

        private static double ReadNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        private static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }
}
