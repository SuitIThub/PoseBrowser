using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    public enum SuggestTarget
    {
        Pose,
        Group
    }

    /// <summary>Rejected (pose|group, tag) pairs — never suggested again until reset (spec §4.5).
    /// File: header <c>HS2SANDBOX_POSE_SUGGEST\t1</c>, rows <c>p|g \t relPath-or-groupId \t tag</c>. Thread-safe.</summary>
    public sealed class SuggestionStore
    {
        private const string Header = "HS2SANDBOX_POSE_SUGGEST";
        private readonly string _path;
        private readonly object _lock = new object();
        private readonly HashSet<string> _keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _dirty;

        public SuggestionStore(string path)
        {
            _path = path;
        }

        public int Count
        {
            get { lock (_lock) return _keys.Count; }
        }

        public bool Dirty
        {
            get { lock (_lock) return _dirty; }
        }

        private static string Key(SuggestTarget t, string key, string tag) =>
            (t == SuggestTarget.Pose ? "p\t" : "g\t") + (key ?? "").Replace('\\', '/') + "\t" + (tag ?? "");

        private static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        public void Load()
        {
            lock (_lock)
            {
                _keys.Clear();
                try
                {
                    if (!File.Exists(_path)) return;
                    var lines = File.ReadAllLines(_path, Encoding.UTF8);
                    if (lines.Length == 0 || !lines[0].StartsWith(Header, StringComparison.Ordinal)) return;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var c = lines[i].Split('\t');
                        if (c.Length < 3 || (c[0] != "p" && c[0] != "g")) continue;
                        _keys.Add(c[0] + "\t" + c[1] + "\t" + c[2]);
                    }
                }
                catch (Exception)
                {
                    _keys.Clear();
                }
                _dirty = false;
            }
        }

        public void Save()
        {
            string[] rows;
            lock (_lock)
            {
                rows = _keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();
                _dirty = false;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
                string tmp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                var sb = new StringBuilder(Header).Append("\t1\n");
                foreach (var r in rows) sb.Append(r).Append('\n');
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (Exception)
            {
                lock (_lock) _dirty = true;
            }
        }

        public void Reject(SuggestTarget t, string key, string tag)
        {
            lock (_lock)
                if (_keys.Add(Key(t, Clean(key), Clean(tag)))) _dirty = true;
        }

        public bool IsRejected(SuggestTarget t, string key, string tag)
        {
            lock (_lock) return _keys.Contains(Key(t, key, tag));
        }

        public void Clear()
        {
            lock (_lock)
            {
                if (_keys.Count > 0) _dirty = true;
                _keys.Clear();
            }
        }

        public void RemapPose(string oldRel, string newRel) => Remap(k => string.Equals(k, Norm(oldRel), StringComparison.OrdinalIgnoreCase) ? Norm(newRel) : null);

        public void RemapFolder(string oldDir, string newDir)
        {
            string o = Norm(oldDir).TrimEnd('/') + "/", n = Norm(newDir).TrimEnd('/');
            n = n.Length == 0 ? "" : n + "/";
            Remap(k => k.StartsWith(o, StringComparison.OrdinalIgnoreCase) ? n + k.Substring(o.Length) : null);
        }

        private static string Norm(string s) => (s ?? "").Replace('\\', '/');

        private void Remap(Func<string, string?> map)
        {
            lock (_lock)
            {
                var changes = new List<(string from, string to)>();
                foreach (var k in _keys)
                {
                    if (!k.StartsWith("p\t", StringComparison.Ordinal)) continue;
                    var c = k.Split('\t');
                    string? to = map(c[1]);
                    if (to != null) changes.Add((k, "p\t" + to + "\t" + c[2]));
                }
                foreach (var (from, to) in changes)
                {
                    _keys.Remove(from);
                    _keys.Add(to);
                    _dirty = true;
                }
            }
        }
    }
}
