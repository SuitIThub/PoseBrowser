using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Built-in JA/ZH/EN vocabulary (spec §5): term → standard tag (+ category) and English display word.
    /// Offline and deterministic; the primary source for deriving tags from names.</summary>
    public sealed class TagDictionary
    {
        public const string ResourceName = "PoseBrowserNext.Suggest.dictionary.tsv";

        private readonly Dictionary<string, string> _tag = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _tagCategory = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _display = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _stop = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _known = new HashSet<string>(StringComparer.Ordinal);
        private int _maxCjkLen = 1;

        private static readonly object Gate = new object();
        private static TagDictionary? _default;

        /// <summary>The embedded dictionary (cached). Empty dictionary when the resource is missing.</summary>
        public static TagDictionary Load()
        {
            lock (Gate)
            {
                if (_default != null) return _default;
                string text = "";
                try
                {
                    using var s = typeof(TagDictionary).Assembly.GetManifestResourceStream(ResourceName);
                    if (s != null)
                        using (var r = new StreamReader(s, Encoding.UTF8))
                            text = r.ReadToEnd();
                }
                catch (Exception)
                {
                    text = "";
                }
                return _default = Parse(text);
            }
        }

        public static TagDictionary Parse(string text)
        {
            var d = new TagDictionary();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                var c = line.Split('|', '\t');
                if (c.Length < 1) continue;
                string term = c[0].Trim().ToLowerInvariant();
                if (term.Length == 0) continue;
                string tag = c.Length > 1 ? c[1].Trim() : "";
                string cat = c.Length > 2 ? c[2].Trim() : "";
                string disp = c.Length > 3 ? c[3].Trim() : "";
                d._known.Add(term);
                if (disp == "-") d._stop.Add(term);
                else if (disp.Length > 0) d._display[term] = disp;
                if (tag.Length > 0)
                {
                    d._tag[term] = tag;
                    if (cat.Length > 0 && !d._tagCategory.ContainsKey(tag)) d._tagCategory[tag] = cat;
                }
                if (Words.IsCjk(term[0])) d._maxCjkLen = Math.Max(d._maxCjkLen, term.Length);
            }
            return d;
        }

        public bool TryTag(string term, out string tag) => _tag.TryGetValue((term ?? "").ToLowerInvariant(), out tag!);

        /// <summary>Category id of a standard tag ("posture", "place", …), null when unknown.</summary>
        public string? CategoryOf(string tag) => _tagCategory.TryGetValue(tag ?? "", out var c) ? c : null;

        public string? DisplayEn(string term) => _display.TryGetValue((term ?? "").ToLowerInvariant(), out var d) ? d : null;

        public bool IsStopword(string term) => _stop.Contains((term ?? "").ToLowerInvariant());

        public bool IsKnown(string term) => _known.Contains((term ?? "").ToLowerInvariant());

        /// <summary>Greedy longest-match segmentation of a CJK run; unmatched stretches are returned whole.</summary>
        public IEnumerable<string> SegmentCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) yield break;
            int i = 0, runStart = -1;
            while (i < s.Length)
            {
                int len = 0;
                for (int l = Math.Min(_maxCjkLen, s.Length - i); l >= 1; l--)
                    if (_known.Contains(s.Substring(i, l)))
                    {
                        len = l;
                        break;
                    }
                if (len == 0)
                {
                    if (runStart < 0) runStart = i;
                    i++;
                    continue;
                }
                if (runStart >= 0)
                {
                    yield return s.Substring(runStart, i - runStart);
                    runStart = -1;
                }
                yield return s.Substring(i, len);
                i += len;
            }
            if (runStart >= 0) yield return s.Substring(runStart);
        }
    }
}
