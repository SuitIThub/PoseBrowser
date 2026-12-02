using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    public enum TriState
    {
        Any,
        Only,
        Without
    }

    public enum SortMode
    {
        LastUsed,
        Modified,
        Created,
        Name
    }

    /// <summary>Everything the filter column controls (spec §6.2). One instance per character (§6.3).</summary>
    public sealed class FilterState
    {
        public string Search = "";
        public bool Regex;

        /// <summary>"Untagged" chip: poses without any tag are OR-ed into the result.</summary>
        public bool IncludeUntagged;
        public HashSet<string> Include = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Category ids whose "fits anywhere" poses are shown (only matters for categories with
        /// MissingMeansAny). Default: every such category.</summary>
        public HashSet<string> ShowUniversal = new HashSet<string>(StringComparer.Ordinal) { "place", "gender" };

        /// <summary>Library-relative folder ("/"-separated, "" = root); null = whole library.</summary>
        public string? Folder;

        public bool FolderRecursive = true;
        public TriState Thumbs;
        public TriState Groups;
        /// <summary>Only poses marked as favourite.</summary>
        public bool FavoritesOnly;
        public SortMode Sort = SortMode.Name;
        public bool Ascending = true;

        public FilterState Clone() => new FilterState
        {
            Search = Search,
            Regex = Regex,
            IncludeUntagged = IncludeUntagged,
            Include = new HashSet<string>(Include, StringComparer.OrdinalIgnoreCase),
            Exclude = new HashSet<string>(Exclude, StringComparer.OrdinalIgnoreCase),
            ShowUniversal = new HashSet<string>(ShowUniversal, StringComparer.Ordinal),
            Folder = Folder,
            FolderRecursive = FolderRecursive,
            Thumbs = Thumbs,
            Groups = Groups,
            FavoritesOnly = FavoritesOnly,
            Sort = Sort,
            Ascending = Ascending
        };

        /// <summary>Select (or clear) every tag of one category: included tags of a category are OR-ed, so this
        /// means "has any tag of this category". Including clears those tags from the exclusions.</summary>
        public bool SetCategory(TagCategories cats, IEnumerable<string> categoryTags, bool include)
        {
            bool changed = false;
            foreach (var t in categoryTags)
            {
                if (include)
                {
                    changed |= Include.Add(t);
                    changed |= Exclude.Remove(t);
                }
                else
                    changed |= Include.Remove(t);
            }
            return changed;
        }

        public bool IsCategoryFullyIncluded(IEnumerable<string> categoryTags)
        {
            bool any = false;
            foreach (var t in categoryTags)
            {
                if (!Include.Contains(t)) return false;
                any = true;
            }
            return any;
        }

        public bool HasContentFilters => IncludeUntagged || Include.Count > 0 || Exclude.Count > 0 || Search.Length > 0 || Thumbs != TriState.Any || Groups != TriState.Any;
    }

    /// <summary>One pose as the filter sees it. <see cref="Tags"/> are the effective tags (pose ∪ group).</summary>
    public sealed class FacetItem
    {
        public int Index;
        public string RelPath = "";
        public string NameLower = "";
        public string[] Tags = new string[0];
        public bool HasThumb;
        public bool IsFavorite;
        public string? GroupId;
        public long LastUsedTicks, ModifiedTicks, CreatedTicks;
    }

    public sealed class FacetResult
    {
        /// <summary>Indices (<see cref="FacetItem.Index"/>) of matching poses, in sort order.</summary>
        public int[] Matches = new int[0];

        /// <summary>Tag → number of hits if that tag were (additionally) included; for included tags: their share of the hits.</summary>
        public Dictionary<string, int> CountIfToggled = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Groups with at least one matching member (the UI shows the whole group).</summary>
        public HashSet<string> GroupsVisible = new HashSet<string>(StringComparer.Ordinal);

        public string? RegexError;

        /// <summary>Hits of the "Untagged" chip if it were toggled on (its share when it is on).</summary>
        public int UntaggedCountIfToggled;

        internal ulong[] UniversalBits = new ulong[0];
        internal Dictionary<int, int> PositionOf = new Dictionary<int, int>();

        /// <summary>Matched only because it has no tag of a "fits anywhere" category.</summary>
        public bool IsUniversal(int itemIndex) =>
            PositionOf.TryGetValue(itemIndex, out int p) && (UniversalBits[p >> 6] & (1UL << (p & 63))) != 0;
    }

    /// <summary>Bitset facet index over the library (spec §6.2): OR inside a category, AND across categories,
    /// exclusions remove, "missing = fits anywhere" categories admit untagged poses. Built once per library/tag
    /// change; <see cref="Evaluate"/> is allocation-light and far below 10 ms for 10k poses.</summary>
    public sealed class FacetIndex
    {
        private readonly IReadOnlyList<FacetItem> _items;
        private readonly TagCategories _cats;
        private readonly int _words;
        private readonly Dictionary<string, ulong[]> _tagBits = new Dictionary<string, ulong[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ulong[]> _catHasAny = new Dictionary<string, ulong[]>(StringComparer.Ordinal);
        private readonly ulong[] _hasThumb, _inGroup, _untagged, _favorite;

        /// <summary>Number of favourite poses in the library.</summary>
        public int FavoriteCount { get; }
        private readonly Dictionary<SortMode, int[]> _order = new Dictionary<SortMode, int[]>();
        private string? _rxSource;
        private Regex? _rx;
        private string? _rxError;

        public IReadOnlyList<FacetItem> Items => _items;

        /// <summary>Every tag that occurs in the library (original casing of first occurrence).</summary>
        public IEnumerable<string> KnownTags => _tagBits.Keys;

        public FacetIndex(IReadOnlyList<FacetItem> items, TagCategories cats)
        {
            _items = items;
            _cats = cats;
            _words = (items.Count + 63) >> 6;
            _hasThumb = new ulong[_words];
            _inGroup = new ulong[_words];
            _untagged = new ulong[_words];
            _favorite = new ulong[_words];
            for (int p = 0; p < items.Count; p++)
            {
                var it = items[p];
                if (it.IsFavorite)
                {
                    Set(_favorite, p);
                    FavoriteCount++;
                }
                bool anyTag = false;
                foreach (var tg in it.Tags)
                    if (!string.IsNullOrEmpty(tg)) { anyTag = true; break; }
                if (!anyTag) Set(_untagged, p);
                if (it.HasThumb) Set(_hasThumb, p);
                if (!string.IsNullOrEmpty(it.GroupId)) Set(_inGroup, p);
                foreach (var tag in it.Tags)
                {
                    if (string.IsNullOrEmpty(tag)) continue;
                    if (!_tagBits.TryGetValue(tag, out var bits)) _tagBits[tag] = bits = new ulong[_words];
                    Set(bits, p);
                    string cat = cats.CategoryOf(tag);
                    if (!_catHasAny.TryGetValue(cat, out var any)) _catHasAny[cat] = any = new ulong[_words];
                    Set(any, p);
                }
            }
            var byName = Enumerable.Range(0, items.Count).OrderBy(p => items[p].NameLower, StringComparer.Ordinal).ThenBy(p => items[p].RelPath, StringComparer.OrdinalIgnoreCase).ToArray();
            _order[SortMode.Name] = byName;
            _order[SortMode.Modified] = Enumerable.Range(0, items.Count).OrderBy(p => items[p].ModifiedTicks).ThenBy(p => p).ToArray();
            _order[SortMode.Created] = Enumerable.Range(0, items.Count).OrderBy(p => items[p].CreatedTicks).ThenBy(p => p).ToArray();
            _order[SortMode.LastUsed] = Enumerable.Range(0, items.Count).OrderBy(p => items[p].LastUsedTicks).ThenBy(p => p).ToArray();
        }

        public FacetResult Evaluate(FilterState s)
        {
            var res = new FacetResult();
            int n = _items.Count;
            var baseMask = new ulong[_words];
            FillAll(baseMask, n);

            // non-tag filters
            if (s.Thumbs == TriState.Only) And(baseMask, _hasThumb);
            else if (s.Thumbs == TriState.Without) AndNot(baseMask, _hasThumb);
            if (s.FavoritesOnly) And(baseMask, _favorite);
            if (s.Groups == TriState.Only) And(baseMask, _inGroup);
            else if (s.Groups == TriState.Without) AndNot(baseMask, _inGroup);
            if (s.Folder != null) ApplyFolder(baseMask, s.Folder, s.FolderRecursive);
            if (!string.IsNullOrEmpty(s.Search)) ApplySearch(baseMask, s, res);

            // exclusions
            foreach (var t in s.Exclude)
                if (_tagBits.TryGetValue(t, out var eb)) AndNot(baseMask, eb);

            // per-category masks
            var byCat = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var t in s.Include)
            {
                string c = _cats.CategoryOf(t);
                if (!byCat.TryGetValue(c, out var l)) byCat[c] = l = new List<string>();
                l.Add(t);
            }
            var catMask = new Dictionary<string, ulong[]>(StringComparer.Ordinal);
            var catUniversal = new Dictionary<string, ulong[]>(StringComparer.Ordinal);
            foreach (var kv in byCat)
            {
                var m = new ulong[_words];
                foreach (var t in kv.Value)
                    if (_tagBits.TryGetValue(t, out var tb)) Or(m, tb);
                var cat = _cats.Get(kv.Key);
                if (cat != null && cat.MissingMeansAny && s.ShowUniversal.Contains(kv.Key))
                {
                    var uni = new ulong[_words];
                    FillAll(uni, n);
                    if (_catHasAny.TryGetValue(kv.Key, out var any)) AndNot(uni, any);
                    Or(m, uni);
                    catUniversal[kv.Key] = uni;
                }
                catMask[kv.Key] = m;
            }

            var match = (ulong[])baseMask.Clone();
            foreach (var m in catMask.Values) And(match, m);
            if (s.IncludeUntagged)
            {
                // general OR: untagged poses join whatever the tags matched (alone: only untagged poses)
                if (catMask.Count == 0) for (int i = 0; i < match.Length; i++) match[i] = 0;
                var un = (ulong[])baseMask.Clone();
                And(un, _untagged);
                Or(match, un);
            }
            {
                var tagOnly = (ulong[])baseMask.Clone();
                foreach (var m in catMask.Values) And(tagOnly, m);
                var un = (ulong[])baseMask.Clone();
                And(un, _untagged);
                if (s.IncludeUntagged) res.UntaggedCountIfToggled = PopAnd(match, _untagged);
                else
                {
                    if (catMask.Count == 0) for (int i = 0; i < tagOnly.Length; i++) tagOnly[i] = 0;
                    Or(tagOnly, un);
                    res.UntaggedCountIfToggled = PopAnd(tagOnly, tagOnly);
                }
            }

            // universal flag: matched through a "fits anywhere" category without its own tag
            var uniBits = new ulong[_words];
            foreach (var u in catUniversal.Values) Or(uniBits, u);
            And(uniBits, match);

            // counts per tag
            foreach (var kv in _tagBits)
            {
                string tag = kv.Key;
                if (s.Include.Contains(tag))
                {
                    res.CountIfToggled[tag] = PopAnd(match, kv.Value);
                    continue;
                }
                string c = _cats.CategoryOf(tag);
                var tmp = (ulong[])baseMask.Clone();
                foreach (var cm in catMask)
                    if (cm.Key != c) And(tmp, cm.Value);
                ulong[] mine;
                if (catMask.TryGetValue(c, out var existing))
                {
                    mine = (ulong[])existing.Clone();
                    Or(mine, kv.Value);
                }
                else
                {
                    mine = (ulong[])kv.Value.Clone();
                    var cat = _cats.Get(c);
                    if (cat != null && cat.MissingMeansAny && s.ShowUniversal.Contains(c))
                    {
                        var uni = new ulong[_words];
                        FillAll(uni, n);
                        if (_catHasAny.TryGetValue(c, out var any)) AndNot(uni, any);
                        Or(mine, uni);
                    }
                }
                res.CountIfToggled[tag] = PopAnd(tmp, mine);
            }

            // ordered output
            var order = _order[s.Sort];
            var list = new List<int>();
            if (s.Ascending)
            {
                for (int k = 0; k < order.Length; k++)
                    if (Has(match, order[k])) list.Add(order[k]);
            }
            else
            {
                for (int k = order.Length - 1; k >= 0; k--)
                    if (Has(match, order[k])) list.Add(order[k]);
            }
            res.Matches = new int[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                int p = list[k];
                res.Matches[k] = _items[p].Index;
                res.PositionOf[_items[p].Index] = p;
                if (!string.IsNullOrEmpty(_items[p].GroupId)) res.GroupsVisible.Add(_items[p].GroupId!);
            }
            res.UniversalBits = uniBits;
            return res;
        }

        private void ApplyFolder(ulong[] mask, string folder, bool recursive)
        {
            string f = folder.Replace('\\', '/').Trim('/');
            for (int p = 0; p < _items.Count; p++)
            {
                if (!Has(mask, p)) continue;
                string rel = _items[p].RelPath;
                int slash = rel.LastIndexOf('/');
                string dir = slash < 0 ? "" : rel.Substring(0, slash);
                bool ok = recursive
                    ? f.Length == 0 || dir.Equals(f, StringComparison.OrdinalIgnoreCase) || dir.StartsWith(f + "/", StringComparison.OrdinalIgnoreCase)
                    : dir.Equals(f, StringComparison.OrdinalIgnoreCase);
                if (!ok) Clear(mask, p);
            }
        }

        private void ApplySearch(ulong[] mask, FilterState s, FacetResult res)
        {
            if (s.Regex)
            {
                if (_rxSource != s.Search)
                {
                    _rxSource = s.Search;
                    try
                    {
                        _rx = new Regex(s.Search, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                        _rxError = null;
                    }
                    catch (ArgumentException ex)
                    {
                        _rx = null;
                        _rxError = "Regex: " + ex.Message;
                    }
                }
                if (_rx == null)
                {
                    res.RegexError = _rxError;
                    return;
                }
                for (int p = 0; p < _items.Count; p++)
                    if (Has(mask, p) && !_rx.IsMatch(_items[p].NameLower) && !_rx.IsMatch(_items[p].RelPath)) Clear(mask, p);
                return;
            }
            string q = s.Search.ToLowerInvariant();
            for (int p = 0; p < _items.Count; p++)
            {
                if (!Has(mask, p)) continue;
                var it = _items[p];
                if (it.NameLower.IndexOf(q, StringComparison.Ordinal) < 0 && it.RelPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    Clear(mask, p);
            }
        }

        private static void Set(ulong[] b, int p) => b[p >> 6] |= 1UL << (p & 63);
        private static void Clear(ulong[] b, int p) => b[p >> 6] &= ~(1UL << (p & 63));
        private static bool Has(ulong[] b, int p) => (b[p >> 6] & (1UL << (p & 63))) != 0;

        private static void FillAll(ulong[] b, int n)
        {
            for (int i = 0; i < b.Length; i++) b[i] = ulong.MaxValue;
            int rem = n & 63;
            if (rem != 0 && b.Length > 0) b[b.Length - 1] = (1UL << rem) - 1;
        }

        private static void And(ulong[] a, ulong[] b) { for (int i = 0; i < a.Length; i++) a[i] &= b[i]; }
        private static void AndNot(ulong[] a, ulong[] b) { for (int i = 0; i < a.Length; i++) a[i] &= ~b[i]; }
        private static void Or(ulong[] a, ulong[] b) { for (int i = 0; i < a.Length; i++) a[i] |= b[i]; }

        private static int PopAnd(ulong[] a, ulong[] b)
        {
            int c = 0;
            for (int i = 0; i < a.Length; i++) c += Pop(a[i] & b[i]);
            return c;
        }

        private static int Pop(ulong x)
        {
            x -= (x >> 1) & 0x5555555555555555UL;
            x = (x & 0x3333333333333333UL) + ((x >> 2) & 0x3333333333333333UL);
            x = (x + (x >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)((x * 0x0101010101010101UL) >> 56);
        }
    }
}
