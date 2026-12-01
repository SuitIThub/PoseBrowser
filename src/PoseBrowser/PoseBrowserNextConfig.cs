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
        public static ConfigEntry<bool>? SuggestionsEnabled;
        public static ConfigEntry<float>? SuggestionsMinScore;
        public static ConfigEntry<bool>? TranslateNames;
        public static ConfigEntry<bool>? ShowTranslatedNames;

        public static void Register(ConfigFile cfg)
        {
            if (KitPreview != null) return;
            KitPreview = cfg.Bind(Section, "Debug: show kit preview", false,
                "Shows a window with every UI widget in the three styles (for checking the look). Off for normal use.");
            NgwPoseButtonRedirect = cfg.Bind(Section, "NGW pose button opens PoseBrowser", true,
                "When NextGen Workspace is installed, its Poses button in the side bar opens this Pose Browser instead of Global Search.");
            SuggestionsEnabled = cfg.Bind("Pose Browser Next / Suggestions", "Enabled", true,
                "Suggest tags for poses and groups (posture, gender, words in names, similar tagged poses). Nothing is tagged without a click.");
            SuggestionsMinScore = cfg.Bind("Pose Browser Next / Suggestions", "Min score", 0.55f,
                new ConfigDescription("Suggestions below this certainty are hidden.", new AcceptableValueRange<float>(0.3f, 0.9f)));
            TranslateNames = cfg.Bind("Pose Browser Next / Translation", "Translate CJK names (XUnity AutoTranslator)", true,
                "Japanese/Chinese pose and folder names are translated through XUnity AutoTranslator (online, like its game texts) and cached.");
            ShowTranslatedNames = cfg.Bind("Pose Browser Next / Translation", "Show translated names", true,
                "Show the English translation instead of the original name (the original stays in the tooltip and inspector).");
            SkeletonDump = cfg.Bind(Section, "Debug: skeleton dump", false,
                "Developer tool: Ctrl+Shift+P dumps the selected character's skeleton for tag suggestions. Off for normal use.");
        }
    }
}
