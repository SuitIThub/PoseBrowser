using BepInEx.Configuration;

namespace HS2SandboxPlugin.PoseBrowserNext
{
    /// <summary>BepInEx config entries added by PoseBrowser Next (section "Pose Browser Next").</summary>
    internal static class PoseBrowserNextConfig
    {
        public const string Section = "Pose Browser Next";

        public static ConfigEntry<bool>? KitPreview;
        public static ConfigEntry<bool>? NgwPoseButtonRedirect;
        public static ConfigEntry<bool>? SkeletonDump;

        public static void Register(ConfigFile cfg)
        {
            if (KitPreview != null) return;
            KitPreview = cfg.Bind(Section, "Debug: show kit preview", false,
                "Shows a window with every UI widget in the three styles (for checking the look). Off for normal use.");
            NgwPoseButtonRedirect = cfg.Bind(Section, "NGW pose button opens PoseBrowser", true,
                "When NextGen Workspace is installed, its Poses button in the side bar opens this Pose Browser instead of Global Search.");
            SkeletonDump = cfg.Bind(Section, "Debug: skeleton dump", false,
                "Developer tool: Ctrl+Shift+P dumps the selected character's skeleton for tag suggestions. Off for normal use.");
        }
    }
}
