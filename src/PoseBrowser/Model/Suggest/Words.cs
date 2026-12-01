using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>A tag derived from words in paths/names (spec §4.2).</summary>
    public sealed class WordCandidate
    {
        /// <summary>The token (unknown words) or the lower-case tag (dictionary words).</summary>
        public string Word = "";
        public string SuggestedTag = "";
        /// <summary>Category id from the dictionary; null = the user picks one.</summary>
        public string? Category;
        /// <summary>Indices into the poses list given to <see cref="Words.Candidates"/>.</summary>
        public int[] PoseIndices = new int[0];
        /// <summary>The English tag came from online translation (less certain).</summary>
        public bool Translated;
        /// <summary>No pose or group carries this tag yet.</summary>
        public bool IsNewTag;
        /// <summary>From the built-in dictionary (vs. a frequent unknown word).</summary>
        public bool FromDictionary;
    }

    /// <summary>Tokenizer and word-based tag candidates.</summary>
    public static class Words
    {
        public const int MinUnknownWordPoses = 8;
        public const int MinUnknownWordFolders = 2;
        public const int MinUnknownWordLength = 4;

        public static bool IsCjk(char c) =>
            (c >= '぀' && c <= 'ヿ') || (c >= 'ㇰ' && c <= 'ㇿ') || (c >= '㐀' && c <= '䶿') ||
            (c >= '一' && c <= '鿿') || (c >= '豈' && c <= '﫿') || (c >= 'ｦ' && c <= 'ﾟ');

        public static bool HasCjk(string? s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s!)
                if (IsCjk(c)) return true;
            return false;
        }

        /// <summary>Lower-case tokens of the path (folders + file name without extension) and the pose name.
        /// Distinct, stopwords/digits/one-letter latin tokens removed, CJK segmented through the dictionary.</summary>
        public static IEnumerable<string> Tokenize(string relPath, string name, TagDictionary dict)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            string path = relPath ?? "";
            string ext = Path.GetExtension(path);
            if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase) || ext.Equals(".dat", StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - ext.Length);
            foreach (var tok in Raw(path + " " + (name ?? ""), dict))
            {
                if (dict.IsStopword(tok)) continue;
                if (!IsCjk(tok[0]) && tok.Length < 2) continue;
                if (seen.Add(tok)) result.Add(tok);
            }
            return result;
        }

        // Splits into letter runs; latin runs split on CamelCase, CJK runs segmented.
        private static IEnumerable<string> Raw(string s, TagDictionary dict)
        {
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (IsCjk(c))
                {
                    int j = i;
                    while (j < s.Length && IsCjk(s[j])) j++;
                    foreach (var seg in dict.SegmentCjk(s.Substring(i, j - i))) yield return seg;
                    i = j;
                }
                else if (char.IsLetter(c) && !char.IsSurrogate(c))
                {
                    int j = i;
                    while (j < s.Length && char.IsLetter(s[j]) && !char.IsSurrogate(s[j]) && !IsCjk(s[j])) j++;
                    foreach (var part in Camel(s.Substring(i, j - i))) yield return part.ToLowerInvariant();
                    i = j;
                }
                else i++;
            }
        }

        private static IEnumerable<string> Camel(string w)
        {
            int start = 0;
            for (int k = 1; k < w.Length; k++)
            {
                bool lowerToUpper = char.IsLower(w[k - 1]) && char.IsUpper(w[k]);
                bool acronymEnd = k + 1 < w.Length && char.IsUpper(w[k - 1]) && char.IsUpper(w[k]) && char.IsLower(w[k + 1]);
                if (lowerToUpper || acronymEnd)
                {
                    yield return w.Substring(start, k - start);
                    start = k;
                }
            }
            yield return w.Substring(start);
        }

        private static string TopFolder(string rel)
        {
            int i = (rel ?? "").IndexOf('/');
            return i < 0 ? "" : rel!.Substring(0, i);
        }

        /// <summary>Author/pack prefixes: a non-dictionary token that appears in the file or pose names of ≥ 90 % of one
        /// top-level folder (≥ 10 files) and in &lt; 2 % of the files elsewhere. Folder names are not judged (a folder named
        /// after its theme is exactly the signal we want).</summary>
        public static ISet<string> PackNames(IReadOnlyList<(string rel, string name)> poses, TagDictionary dict)
        {
            var packs = new HashSet<string>(StringComparer.Ordinal);
            var byFolder = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            var folderSize = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var total = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (rel, name) in poses)
            {
                string f = TopFolder(rel);
                folderSize[f] = folderSize.TryGetValue(f, out int n) ? n + 1 : 1;
                if (!byFolder.TryGetValue(f, out var counts)) byFolder[f] = counts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var t in Tokenize(Path.GetFileName(rel ?? ""), name, dict))
                {
                    counts[t] = counts.TryGetValue(t, out int c) ? c + 1 : 1;
                    total[t] = total.TryGetValue(t, out int a) ? a + 1 : 1;
                }
            }
            int all = poses.Count;
            foreach (var kv in byFolder)
            {
                int size = folderSize[kv.Key];
                if (size < 10) continue;
                int rest = all - size;
                foreach (var tc in kv.Value)
                {
                    if (dict.TryTag(tc.Key, out _)) continue;
                    if (tc.Value < 0.9 * size) continue;
                    int outside = total[tc.Key] - tc.Value;
                    if (rest > 0 && outside >= 0.02 * rest) continue;
                    packs.Add(tc.Key);
                }
            }
            return packs;
        }

        /// <summary>Tag candidates from words: dictionary words map to their standard tag; unknown words in ≥ 8 poses become
        /// new-tag candidates (CJK words only through <paramref name="translate"/>, flagged as translated).</summary>
        public static List<WordCandidate> Candidates(IReadOnlyList<(string rel, string name)> poses, TagDictionary dict,
            Func<string, string?> translate, ISet<string> existingTags, ICollection<string>? untranslated = null)
        {
            var packs = PackNames(poses, dict);
            var buckets = new Dictionary<string, (WordCandidate c, List<int> idx)>(StringComparer.Ordinal);
            var folders = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var nameTokens = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < poses.Count; i++)
            {
                nameTokens.Clear();
                foreach (var t in Tokenize(Path.GetFileName(poses[i].rel ?? ""), poses[i].name, dict)) nameTokens.Add(t);
                string top = TopFolder(poses[i].rel ?? "");
                foreach (var tok in Tokenize(poses[i].rel, poses[i].name, dict))
                {
                    if (packs.Contains(tok)) continue;
                    string key;
                    WordCandidate? proto = null;
                    if (dict.TryTag(tok, out var tag))
                    {
                        key = "t:" + tag.ToLowerInvariant();
                        if (!buckets.ContainsKey(key))
                            proto = new WordCandidate { Word = tag.ToLowerInvariant(), SuggestedTag = tag, Category = dict.CategoryOf(tag), FromDictionary = true };
                    }
                    else if (dict.IsKnown(tok)) continue; // display-only word ("couple")
                    else
                    {
                        // unknown words: only from file/pose names (folder names are mostly pack/author names),
                        // at least 4 latin letters, and they must show up in two or more top-level folders (below)
                        if (!nameTokens.Contains(tok) || (!IsCjk(tok[0]) && tok.Length < MinUnknownWordLength)) continue;
                        key = "w:" + tok;
                        if (!buckets.ContainsKey(key)) proto = new WordCandidate { Word = tok };
                        if (!folders.TryGetValue(tok, out var fs)) folders[tok] = fs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        fs.Add(top);
                    }
                    if (proto != null) buckets[key] = (proto, new List<int>());
                    var idx = buckets[key].idx;
                    if (idx.Count == 0 || idx[idx.Count - 1] != i) idx.Add(i);
                }
            }

            var result = new List<WordCandidate>();
            foreach (var (c, idx) in buckets.Values)
            {
                if (!c.FromDictionary)
                {
                    if (idx.Count < MinUnknownWordPoses) continue;
                    if (!folders.TryGetValue(c.Word, out var fs) || fs.Count < MinUnknownWordFolders) continue;
                    if (HasCjk(c.Word))
                    {
                        string? tr = translate(c.Word);
                        if (string.IsNullOrWhiteSpace(tr) || HasCjk(tr))
                        {
                            untranslated?.Add(c.Word);
                            continue;
                        }
                        c.Translated = true;
                        if (dict.TryTag(tr!.Trim(), out var known))
                        {
                            c.SuggestedTag = known;
                            c.Category = dict.CategoryOf(known);
                        }
                        else c.SuggestedTag = Title(tr!);
                    }
                    else c.SuggestedTag = Title(c.Word);
                    if (c.SuggestedTag.Length < 2) continue;
                }
                c.PoseIndices = idx.ToArray();
                c.IsNewTag = !existingTags.Contains(c.SuggestedTag);
                result.Add(c);
            }
            return result;
        }

        private static string Title(string s)
        {
            var parts = s.Trim().Split(new[] { ' ', '\t', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            foreach (var p in parts)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(char.ToUpperInvariant(p[0])).Append(p.Substring(1).ToLowerInvariant());
            }
            return sb.ToString();
        }
    }
}
