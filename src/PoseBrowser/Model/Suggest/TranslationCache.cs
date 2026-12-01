using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Persistent source → English cache for CJK pose/folder names (spec §5): each name is translated once.
    /// File <c>pose_name_translations.tsv</c>: header line, then <c>source \t translated</c> with \t \n \\ escaped. Thread-safe.</summary>
    public sealed class TranslationCache
    {
        private const string Header = "HS2SANDBOX_POSE_TRANSLATIONS\t1";
        private readonly string _path;
        private readonly object _lock = new object();
        private readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _dirty;

        public TranslationCache(string path)
        {
            _path = path;
        }

        public static bool HasCjk(string? s) => Words.HasCjk(s);

        public int Count
        {
            get { lock (_lock) return _map.Count; }
        }

        public bool TryGet(string source, out string translated)
        {
            lock (_lock) return _map.TryGetValue(source ?? "", out translated!);
        }

        public void Put(string source, string translated)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrWhiteSpace(translated)) return;
            translated = translated.Trim();
            if (string.Equals(source, translated, StringComparison.Ordinal)) return;
            lock (_lock)
            {
                if (_map.TryGetValue(source, out var cur) && cur == translated) return;
                _map[source] = translated;
                _dirty = true;
            }
        }

        public void Load()
        {
            lock (_lock)
            {
                _map.Clear();
                _dirty = false;
                try
                {
                    if (!File.Exists(_path)) return;
                    var lines = File.ReadAllLines(_path, Encoding.UTF8);
                    if (lines.Length == 0 || lines[0] != Header) return;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int tab = lines[i].IndexOf('\t');
                        if (tab <= 0) continue;
                        _map[Unescape(lines[i].Substring(0, tab))] = Unescape(lines[i].Substring(tab + 1));
                    }
                }
                catch (Exception)
                {
                    _map.Clear();
                }
            }
        }

        /// <summary>Writes the file when something changed; true when written.</summary>
        public bool SaveIfDirty()
        {
            KeyValuePair<string, string>[] rows;
            lock (_lock)
            {
                if (!_dirty) return false;
                rows = _map.OrderBy(k => k.Key, StringComparer.Ordinal).ToArray();
                _dirty = false;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
                var sb = new StringBuilder(Header).Append('\n');
                foreach (var kv in rows) sb.Append(Escape(kv.Key)).Append('\t').Append(Escape(kv.Value)).Append('\n');
                string tmp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
                return true;
            }
            catch (Exception)
            {
                lock (_lock) _dirty = true;
                return false;
            }
        }

        private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

        private static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 't' ? '\t' : n == 'n' ? '\n' : n == 'r' ? '\r' : n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
