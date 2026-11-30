using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Lucide icons from the embedded atlas (<c>assets/pb-icons.png/.json</c>, built by scripts/IconAtlas).
    /// White glyphs, tinted at draw time.</summary>
    internal static class Icons
    {
        private static Texture2D? _atlas;
        private static readonly Dictionary<string, Rect> _uv = new Dictionary<string, Rect>(StringComparer.Ordinal);
        private static readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
        private static bool _loaded;

        public static bool Has(string name)
        {
            EnsureLoaded();
            return _uv.ContainsKey(name);
        }

        public static void Draw(Rect r, string name, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureLoaded();
            if (_atlas == null) return;
            if (!_uv.TryGetValue(name, out var uv))
            {
                if (_warned.Add(name)) SandboxServices.Log.LogWarning("PoseBrowser: missing icon '" + name + "'");
                return;
            }
            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, _atlas, uv, true);
            GUI.color = prev;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string prefix = asm.GetName().Name;
                byte[]? png = ReadResource(asm, prefix + ".pb-icons.png");
                byte[]? json = ReadResource(asm, prefix + ".pb-icons.json");
                if (png == null || json == null)
                {
                    SandboxServices.Log.LogWarning("PoseBrowser: icon atlas resources missing");
                    return;
                }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                tex.LoadImage(png, false);
                tex.Apply(true, true);
                _atlas = tex;
                ParseJson(System.Text.Encoding.UTF8.GetString(json));
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: icon atlas failed: " + ex.Message);
            }
        }

        private static byte[]? ReadResource(Assembly asm, string name)
        {
            using var s = asm.GetManifestResourceStream(name);
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        // {"cell":64,"size":1024,"icons":{"name":[x,y],...}}  (x,y = top-left pixel)
        private static void ParseJson(string j)
        {
            float cell = ReadNumber(j, "\"cell\":");
            float size = ReadNumber(j, "\"size\":");
            int i = j.IndexOf("\"icons\":{", StringComparison.Ordinal);
            if (i < 0 || cell <= 0 || size <= 0) return;
            i += 9;
            while (i < j.Length)
            {
                int q1 = j.IndexOf('"', i);
                if (q1 < 0) break;
                int q2 = j.IndexOf('"', q1 + 1);
                string name = j.Substring(q1 + 1, q2 - q1 - 1);
                int b1 = j.IndexOf('[', q2), comma = j.IndexOf(',', b1), b2 = j.IndexOf(']', comma);
                float x = float.Parse(j.Substring(b1 + 1, comma - b1 - 1), System.Globalization.CultureInfo.InvariantCulture);
                float y = float.Parse(j.Substring(comma + 1, b2 - comma - 1), System.Globalization.CultureInfo.InvariantCulture);
                _uv[name] = new Rect(x / size, 1f - (y + cell) / size, cell / size, cell / size);
                i = b2 + 1;
                if (i < j.Length && j[i] == '}') break;
            }
        }

        private static float ReadNumber(string j, string key)
        {
            int i = j.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return 0;
            i += key.Length;
            int e = i;
            while (e < j.Length && (char.IsDigit(j[e]) || j[e] == '.')) e++;
            return float.Parse(j.Substring(i, e - i), System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
