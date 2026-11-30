namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Fields of an old <c>pose_browser_filter_presets.json</c> preset (engine-free mirror of
    /// <c>PoseBrowserFilterPreset</c>).</summary>
    public sealed class LegacyPreset
    {
        public string Name = "";
        public string Search = "";
        public bool Regex;
        public bool AndMode = true;

        /// <summary>0 = off, 1 = exclude, 2 = include only (old PoseDisplayFilterMode).</summary>
        public int GroupsMode;

        public int ThumbnailMode;
        public string[] Include = new string[0];
        public string[] Exclude = new string[0];
    }

    /// <summary>Old flat AND/OR presets → category model. Tags are kept as they are: the category model already ORs
    /// within a category and ANDs across categories, which is what OR-presets like "Sitting-Chair" meant.</summary>
    public static class PresetMigration
    {
        public static FilterState FromLegacy(LegacyPreset p)
        {
            var s = new FilterState { Search = p.Search ?? "", Regex = p.Regex, Groups = Mode(p.GroupsMode), Thumbs = Mode(p.ThumbnailMode) };
            foreach (var t in p.Include ?? new string[0])
                if (!string.IsNullOrEmpty(t)) s.Include.Add(t);
            foreach (var t in p.Exclude ?? new string[0])
                if (!string.IsNullOrEmpty(t)) s.Exclude.Add(t);
            return s;
        }

        private static TriState Mode(int legacy) => legacy == 1 ? TriState.Without : legacy == 2 ? TriState.Only : TriState.Any;
    }
}
