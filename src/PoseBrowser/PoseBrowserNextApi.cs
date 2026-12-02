using HS2SandboxPlugin.PoseBrowserNext.Ui;

namespace HS2SandboxPlugin.PoseBrowserNext
{
    /// <summary>Visibility control for the PoseBrowser Next window (used by the plugin entry, hotkeys and the
    /// NGW pose-button redirect). Routed through <see cref="SandboxGUI"/> so the toolbar toggle stays in sync.</summary>
    public static class PoseBrowserNextApi
    {
        internal static PoseBrowserNextWindow? Window;
        internal static SandboxGUI? Gui;

        public static bool IsAvailable => Window != null && Gui != null;

        public static bool IsVisible => Gui != null && Gui.IsPoseBrowserVisible;

        public static void SetVisible(bool visible) => Gui?.SetPoseBrowserVisible(visible);

        public static void ToggleVisible() => SetVisible(!IsVisible);

        internal static readonly System.Collections.Generic.List<(string Label, string Icon, System.Action Action)> AddonMenuItems =
            new System.Collections.Generic.List<(string, string, System.Action)>();

        /// <summary>Lets another plugin put an entry into the Pose Browser's main menu (shown above "Settings…").
        /// <paramref name="icon"/> is a name from the browser's icon set (unknown names show no icon).</summary>
        public static void RegisterMenuItem(string label, string icon, System.Action action)
        {
            if (string.IsNullOrEmpty(label) || action == null) return;
            AddonMenuItems.RemoveAll(m => m.Label == label);
            AddonMenuItems.Add((label, icon ?? "", action));
        }
    }
}
