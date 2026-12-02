using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Filter presets, stored in the existing <c>pose_browser_filter_presets.json</c> (legacy format kept:
    /// search, regex, include/exclude tags, groups/thumbnail mode; the category model needs nothing else).</summary>
    internal sealed partial class PoseBrowserController
    {
        private List<PoseBrowserFilterPreset>? _presets;

        public IReadOnlyList<PoseBrowserFilterPreset> Presets
        {
            get
            {
                if (_presets == null)
                {
                    _presets = PoseBrowserFilterPresets.TryLoad(PoseBrowserFilterPresets.GetDefaultPath(), out var p) ? p : new List<PoseBrowserFilterPreset>();
                }
                return _presets;
            }
        }

        public void ApplyPreset(PoseBrowserFilterPreset p)
        {
            var s = PresetMigration.FromLegacy(ToLegacy(p));
            var cur = Filters.Current;
            cur.Search = s.Search;
            cur.Regex = s.Regex;
            cur.Include = s.Include;
            cur.Exclude = s.Exclude;
            cur.Groups = s.Groups;
            cur.Thumbs = s.Thumbs;
            FilterChanged();
        }

        public bool PresetMatchesCurrent(PoseBrowserFilterPreset p)
        {
            var cur = Filters.Current;
            return string.Equals(p.searchText ?? "", cur.Search, StringComparison.Ordinal) && p.searchUseRegex == cur.Regex &&
                   SameSet(p.includeTags, cur.Include) && SameSet(p.excludeTags, cur.Exclude) &&
                   Mode(p.tagFilterGroupsMode) == cur.Groups && Mode(p.tagFilterThumbnailMode) == cur.Thumbs;
        }

        public void SavePresetFromCurrent(string name, PoseBrowserFilterPreset? overwrite = null)
        {
            var cur = Filters.Current;
            var p = overwrite ?? new PoseBrowserFilterPreset();
            p.name = string.IsNullOrEmpty(name?.Trim()) ? (overwrite?.name ?? "Preset") : name!.Trim();
            p.searchText = cur.Search;
            p.searchUseRegex = cur.Regex;
            p.tagFilterAndMode = true;
            p.includeTags = cur.Include.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray();
            p.excludeTags = cur.Exclude.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray();
            p.tagFilterGroupsMode = Legacy(cur.Groups);
            p.tagFilterThumbnailMode = Legacy(cur.Thumbs);
            var list = (List<PoseBrowserFilterPreset>)Presets;
            if (overwrite == null) list.Add(p);
            PoseBrowserFilterPresets.Save(PoseBrowserFilterPresets.GetDefaultPath(), list);
        }

        /// <summary>Changes only the name (the preset's filter stays as it was).</summary>
        public void RenamePreset(PoseBrowserFilterPreset p, string name)
        {
            if (string.IsNullOrEmpty(name?.Trim())) return;
            p.name = name!.Trim();
            PoseBrowserFilterPresets.Save(PoseBrowserFilterPresets.GetDefaultPath(), (List<PoseBrowserFilterPreset>)Presets);
        }

        public void DeletePreset(PoseBrowserFilterPreset p)
        {
            var list = (List<PoseBrowserFilterPreset>)Presets;
            list.Remove(p);
            PoseBrowserFilterPresets.Save(PoseBrowserFilterPresets.GetDefaultPath(), list);
        }

        private static LegacyPreset ToLegacy(PoseBrowserFilterPreset p) => new LegacyPreset
        {
            Name = p.name ?? "",
            Search = p.searchText ?? "",
            Regex = p.searchUseRegex,
            AndMode = p.tagFilterAndMode,
            GroupsMode = p.tagFilterGroupsMode,
            ThumbnailMode = p.tagFilterThumbnailMode,
            Include = p.includeTags ?? new string[0],
            Exclude = p.excludeTags ?? new string[0]
        };

        private static TriState Mode(int legacy) => legacy == 1 ? TriState.Without : legacy == 2 ? TriState.Only : TriState.Any;
        private static int Legacy(TriState t) => t == TriState.Without ? 1 : t == TriState.Only ? 2 : 0;

        private static bool SameSet(string[]? a, HashSet<string> b)
        {
            if (a == null) return b.Count == 0;
            if (a.Length != b.Count) return false;
            foreach (var t in a)
                if (!b.Contains(t)) return false;
            return true;
        }

        public void ClearFilters()
        {
            var cur = Filters.Current;
            cur.Search = "";
            cur.IncludeUntagged = false;
            cur.Include.Clear();
            cur.Exclude.Clear();
            cur.Thumbs = TriState.Any;
            cur.Groups = TriState.Any;
            cur.FavoritesOnly = false;
            FilterChanged();
        }
    }
}
