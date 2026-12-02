namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Right-column tab indices (plugins-tab spec §1). Layout 2 merged Stash into History and added Plugins.</summary>
    public static class InspectorTabs
    {
        public const int Selection = 0, History = 1, Items = 2, Chars = 3, Plugins = 4;
        public const int Layout = 2;
        public static readonly string[] Names = { "Selection", "History", "Items", "Chars", "Plugins" };

        /// <summary>Tab index saved by layout 1 (Selection, History, Stash, Items, Chars) → layout 2.</summary>
        public static int Migrate(int oldTab) => oldTab switch
        {
            1 => History,
            2 => History,
            3 => Items,
            4 => Chars,
            _ => Selection
        };
    }
}
