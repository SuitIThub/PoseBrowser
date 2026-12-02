using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    public enum FilterFollowMode
    {
        /// <summary>Clicking a character in Studio switches to its filter.</summary>
        Automatic,

        /// <summary>Only the character tabs in the window switch filters.</summary>
        Manual
    }

    /// <summary>Per-character filter states (spec §6.3). Live states are keyed by Studio dicKey for the session;
    /// they are also remembered by character name (persisted) so the same character gets its last filter in
    /// another scene. Without an active character, <see cref="Shared"/> is used.</summary>
    public sealed class CharacterFilters
    {
        public FilterFollowMode Mode = FilterFollowMode.Automatic;
        public FilterState Shared = new FilterState();

        private readonly Dictionary<int, FilterState> _live = new Dictionary<int, FilterState>();
        private readonly Dictionary<int, string> _liveNames = new Dictionary<int, string>();
        private readonly Dictionary<string, FilterState> _byName = new Dictionary<string, FilterState>(StringComparer.Ordinal);

        public int? ActiveKey { get; private set; }

        public IEnumerable<int> LiveKeys => _live.Keys.OrderBy(k => k);

        public FilterState Current => ActiveKey.HasValue && _live.TryGetValue(ActiveKey.Value, out var s) ? s : Shared;

        public FilterState Get(int dicKey, string name)
        {
            if (_live.TryGetValue(dicKey, out var s)) return s;
            s = !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out var remembered) ? remembered.Clone() : Shared.Clone();
            _live[dicKey] = s;
            _liveNames[dicKey] = name ?? "";
            if (!string.IsNullOrEmpty(name)) _byName[name!] = s;
            return s;
        }

        public void Set(int dicKey, string name, FilterState s)
        {
            _live[dicKey] = s;
            _liveNames[dicKey] = name ?? "";
            if (!string.IsNullOrEmpty(name)) _byName[name!] = s;
        }

        public void Activate(int dicKey, string name)
        {
            Get(dicKey, name);
            ActiveKey = dicKey;
        }

        public void Deactivate() => ActiveKey = null;

        public string NameOf(int dicKey) => _liveNames.TryGetValue(dicKey, out var n) ? n : "";

        /// <summary>Drops live states of characters that no longer exist, or whose dicKey now belongs to a different
        /// character (Studio reuses keys after a scene load). Name memory is kept.</summary>
        public void PruneTo(IEnumerable<(int key, string name)> existing)
        {
            var now = new Dictionary<int, string>();
            foreach (var (k, n) in existing) now[k] = n ?? "";
            foreach (int k in _live.Keys.ToList())
            {
                bool gone = !now.TryGetValue(k, out var name) || !string.Equals(name, NameOf(k), StringComparison.Ordinal);
                if (!gone) continue;
                _live.Remove(k);
                _liveNames.Remove(k);
                if (ActiveKey == k) ActiveKey = null;
            }
            if (ActiveKey.HasValue && !now.ContainsKey(ActiveKey.Value)) ActiveKey = null;
        }

        /// <summary>Scene load: session keys are meaningless now; remembered-by-name filters stay.</summary>
        public void ClearLive()
        {
            _live.Clear();
            _liveNames.Clear();
            ActiveKey = null;
        }

        /// <summary>A folder was renamed: every filter pointing into it follows.</summary>
        public void RemapFolder(string oldRel, string newRel)
        {
            string o = oldRel.Trim('/'), n = newRel.Trim('/');
            void Fix(FilterState s)
            {
                if (s.Folder == null) return;
                if (string.Equals(s.Folder, o, StringComparison.OrdinalIgnoreCase)) s.Folder = n;
                else if (s.Folder.StartsWith(o + "/", StringComparison.OrdinalIgnoreCase)) s.Folder = n + s.Folder.Substring(o.Length);
            }
            Fix(Shared);
            foreach (var s in _live.Values) Fix(s);
            foreach (var s in _byName.Values) Fix(s);
        }

        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"mode\":").Append(MiniJson.Quote(Mode.ToString()));
            sb.Append(",\"shared\":").Append(FilterStateJson.Write(Shared));
            sb.Append(",\"byName\":{");
            bool first = true;
            foreach (var kv in _byName.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(MiniJson.Quote(kv.Key)).Append(':').Append(FilterStateJson.Write(kv.Value));
            }
            sb.Append("}}");
            return sb.ToString();
        }

        public static CharacterFilters FromJson(string json)
        {
            var cf = new CharacterFilters();
            if (!MiniJson.TryParse(json, out var root) || !(root is Dictionary<string, object?> o)) return cf;
            if (Enum.TryParse(MiniJson.GetString(o, "mode", "Automatic"), out FilterFollowMode m)) cf.Mode = m;
            if (MiniJson.Obj(o.TryGetValue("shared", out var sh) ? sh : null) is Dictionary<string, object?> so) cf.Shared = FilterStateJson.From(so);
            if (o.TryGetValue("byName", out var bn) && bn is Dictionary<string, object?> names)
                foreach (var kv in names)
                    if (kv.Value is Dictionary<string, object?> fo) cf._byName[kv.Key] = FilterStateJson.From(fo);
            return cf;
        }
    }

    /// <summary>JSON form of <see cref="FilterState"/> (also used for presets).</summary>
    public static class FilterStateJson
    {
        public static string Write(FilterState s)
        {
            var sb = new StringBuilder();
            sb.Append("{\"search\":").Append(MiniJson.Quote(s.Search));
            sb.Append(",\"regex\":").Append(s.Regex ? "true" : "false");
            sb.Append(",\"untagged\":").Append(s.IncludeUntagged ? "true" : "false");
            sb.Append(",\"include\":").Append(Arr(s.Include));
            sb.Append(",\"exclude\":").Append(Arr(s.Exclude));
            sb.Append(",\"showUniversal\":").Append(Arr(s.ShowUniversal));
            sb.Append(",\"folder\":").Append(MiniJson.Quote(s.Folder));
            sb.Append(",\"recursive\":").Append(s.FolderRecursive ? "true" : "false");
            sb.Append(",\"thumbs\":").Append(MiniJson.Quote(s.Thumbs.ToString()));
            sb.Append(",\"groups\":").Append(MiniJson.Quote(s.Groups.ToString()));
            sb.Append(",\"favorites\":").Append(s.FavoritesOnly ? "true" : "false");
            sb.Append(",\"sort\":").Append(MiniJson.Quote(s.Sort.ToString()));
            sb.Append(",\"ascending\":").Append(s.Ascending ? "true" : "false");
            sb.Append('}');
            return sb.ToString();
        }

        public static FilterState Parse(string json) =>
            MiniJson.TryParse(json, out var v) && v is Dictionary<string, object?> o ? From(o) : new FilterState();

        public static FilterState From(Dictionary<string, object?> o)
        {
            var s = new FilterState
            {
                Search = MiniJson.GetString(o, "search", "") ?? "",
                Regex = MiniJson.GetBool(o, "regex"),
                IncludeUntagged = MiniJson.GetBool(o, "untagged"),
                Folder = MiniJson.GetString(o, "folder"),
                FolderRecursive = MiniJson.GetBool(o, "recursive", true),
                FavoritesOnly = MiniJson.GetBool(o, "favorites"),
                Ascending = MiniJson.GetBool(o, "ascending", true)
            };
            Fill(s.Include, MiniJson.GetList(o, "include"));
            Fill(s.Exclude, MiniJson.GetList(o, "exclude"));
            if (o.ContainsKey("showUniversal"))
            {
                s.ShowUniversal.Clear();
                Fill(s.ShowUniversal, MiniJson.GetList(o, "showUniversal"));
            }
            if (Enum.TryParse(MiniJson.GetString(o, "thumbs", "Any"), out TriState t)) s.Thumbs = t;
            if (Enum.TryParse(MiniJson.GetString(o, "groups", "Any"), out TriState g)) s.Groups = g;
            if (Enum.TryParse(MiniJson.GetString(o, "sort", "Name"), out SortMode m)) s.Sort = m;
            return s;
        }

        private static void Fill(HashSet<string> set, List<object?> list)
        {
            foreach (var v in list)
                if (v is string str && str.Length > 0) set.Add(str);
        }

        private static string Arr(IEnumerable<string> items) =>
            "[" + string.Join(",", items.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Select(MiniJson.Quote).ToArray()) + "]";
    }
}
