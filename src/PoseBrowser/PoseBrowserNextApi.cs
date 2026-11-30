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
    }
}
