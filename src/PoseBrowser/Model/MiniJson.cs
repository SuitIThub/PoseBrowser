using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Tiny JSON reader/writer for PoseBrowser's own files (no JSON library is available in game).
    /// Values parse to Dictionary&lt;string, object?&gt;, List&lt;object?&gt;, string, double, bool or null.</summary>
    public static class MiniJson
    {
        public static object? Parse(string json)
        {
            int i = 0;
            object? v = Value(json, ref i);
            Ws(json, ref i);
            if (i != json.Length) throw new FormatException("trailing characters at " + i);
            return v;
        }

        public static bool TryParse(string json, out object? value)
        {
            try
            {
                value = Parse(json ?? "");
                return true;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        private static object? Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end");
            char c = s[i];
            if (c == '{')
            {
                i++;
                var d = new Dictionary<string, object?>(StringComparer.Ordinal);
                Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string key = Str(s, ref i);
                    Ws(s, ref i);
                    Expect(s, ref i, ':');
                    d[key] = Value(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, '}');
                    return d;
                }
            }
            if (c == '[')
            {
                i++;
                var l = new List<object?>();
                Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, ']');
                    return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (Match(s, ref i, "true")) return true;
            if (Match(s, ref i, "false")) return false;
            if (Match(s, ref i, "null")) return null;
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (st == i) throw new FormatException("unexpected '" + c + "' at " + i);
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Str(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("unterminated string");
        }

        private static bool Match(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static void Expect(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c) throw new FormatException("expected '" + c + "' at " + i);
            i++;
        }

        private static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        // ---- writing ----

        public static string Quote(string? s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string Num(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        // ---- typed access helpers ----

        public static Dictionary<string, object?>? Obj(object? v) => v as Dictionary<string, object?>;

        public static string? GetString(Dictionary<string, object?>? o, string key, string? def = null) =>
            o != null && o.TryGetValue(key, out var v) && v is string s ? s : def;

        public static bool GetBool(Dictionary<string, object?>? o, string key, bool def = false) =>
            o != null && o.TryGetValue(key, out var v) && v is bool b ? b : def;

        public static double GetNum(Dictionary<string, object?>? o, string key, double def = 0) =>
            o != null && o.TryGetValue(key, out var v) && v is double d ? d : def;

        public static List<object?> GetList(Dictionary<string, object?>? o, string key) =>
            o != null && o.TryGetValue(key, out var v) && v is List<object?> l ? l : new List<object?>();
    }
}
