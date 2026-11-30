using BepInEx.Configuration;

namespace HS2SandboxPlugin.PoseBrowserNext
{
    /// <summary>BepInEx config entries added by PoseBrowser Next (section "Pose Browser Next").</summary>
    internal static class PoseBrowserNextConfig
    {
        public const string Section = "Pose Browser Next";

        public static ConfigEntry<bool>? KitPreview;

        public static void Register(ConfigFile cfg)
        {
            if (KitPreview != null) return;
            KitPreview = cfg.Bind(Section, "Debug: show kit preview", false,
                "Shows a window with every UI widget in the three styles (for checking the look). Off for normal use.");
        }
    }
}
