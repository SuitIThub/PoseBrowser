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
        public static ConfigEntry<float>? SmartCaptureSideAngle;
        public static ConfigEntry<float>? SmartCapturePitch;
        public static ConfigEntry<float>? SmartCaptureMargin;
        public static ConfigEntry<bool>? SmartCaptureLoadMainItem;
        public static ConfigEntry<int>? SmartCaptureGeneration;
        public static ConfigEntry<bool>? SmartCaptureEyesToCamera;
        public static ConfigEntry<Model.Capture.CaptureAnchor>? SmartCaptureAnchor;
        public static ConfigEntry<string>? SmartCaptureFormat;
        public static ConfigEntry<float>? SmartCaptureZoom;
        public static ConfigEntry<bool>? CheckForUpdates;
        public static ConfigEntry<string>? SkippedPoseParts;

        /// <summary>Values of <see cref="SmartCaptureFormat"/>, in the order the dialogs show them.</summary>
        public static readonly string[] FormatNames = { "Auto", "16:9", "1:1", "9:16" };

        /// <summary>The fixed format of <see cref="SmartCaptureFormat"/>; null = Auto.</summary>
        public static Model.Capture.CaptureFormat? FixedFormat => FormatOf(SmartCaptureFormat?.Value);

        public static Model.Capture.CaptureFormat? FormatOf(string? name) =>
            name == "16:9" ? Model.Capture.CaptureFormat.Landscape16x9 :
            name == "1:1" ? Model.Capture.CaptureFormat.Square :
            name == "9:16" ? Model.Capture.CaptureFormat.Portrait9x16 : (Model.Capture.CaptureFormat?)null;

        public static void Register(ConfigFile cfg)
        {
            if (KitPreview != null) return;
            KitPreview = cfg.Bind(Section, "Debug: show kit preview", false,
                "Shows a window with every UI widget in the three styles (for checking the look). Off for normal use.");
            CheckForUpdates = cfg.Bind(Section, "Check for updates", true,
                "Once per Studio start, ask GitHub (api.github.com) whether a newer Pose Browser release exists; if so, an update chip appears in the header.");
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
            SkippedPoseParts = cfg.Bind("Pose Browser Next / Pose parts", "Parts not loaded", "",
                "FK/IK parts that applying a pose leaves as they are, comma separated, e.g. \"FK:Chest, IK:Left arm\". " +
                "FK: Body, Neck, Chest, Right hand, Left hand, Hair, Skirt. IK: Body, Right arm, Left arm, Right leg, Left leg. " +
                "Editable in Pose Browser → Settings.");
            const string sc = "Pose Browser Next / Smart capture";
            SmartCaptureSideAngle = cfg.Bind(sc, "Side angle", 30f,
                new ConfigDescription("Degrees the automatic camera turns away from straight-on to the anchor (positive: the side that shows the face, negative: the other side, 180: from behind).",
                    new AcceptableValueRange<float>(-180f, 180f)));
            SmartCapturePitch = cfg.Bind(sc, "Look from above", 15f,
                new ConfigDescription("Degrees the automatic camera looks down at the character (negative: from below).", new AcceptableValueRange<float>(-90f, 90f)));
            SmartCaptureMargin = cfg.Bind(sc, "Margin", 0.05f,
                new ConfigDescription("Free border around the character, as a share of the image.", new AcceptableValueRange<float>(0f, 0.2f)));
            SmartCaptureAnchor = cfg.Bind(sc, "Anchor", Model.Capture.CaptureAnchor.Head,
                "Body part the camera turns to, and that stays in the image when zooming in.");
            SmartCaptureFormat = cfg.Bind(sc, "Format", "Auto",
                new ConfigDescription("Image format: Auto picks the one the character fills most.", new AcceptableValueList<string>(FormatNames)));
            SmartCaptureZoom = cfg.Bind(sc, "Zoom", 1f,
                new ConfigDescription("1 = the whole character; more zooms in around the anchor.", new AcceptableValueRange<float>(1f, 4f)));
            SmartCaptureLoadMainItem = cfg.Bind(sc, "Load main item", true,
                "Single poses: load the pose's main item (e.g. a chair) for its thumbnail, then remove it again.");
            SmartCaptureEyesToCamera = cfg.Bind(sc, "Eyes look at the camera", true,
                "Characters look into the capture camera (eyes only; the head stays as the pose has it).");
            SmartCaptureGeneration = cfg.Bind(sc, "Mark generation (internal)", 1,
                "Thumbnails carry the generation they were captured in; only the current one counts as 'already auto-captured'. " +
                "'Reset auto-capture marks' in the settings raises it.");
            SkeletonDump = cfg.Bind(Section, "Debug: skeleton dump", false,
                "Developer tool: Ctrl+Shift+P dumps the selected character's skeleton for tag suggestions. Off for normal use.");
        }
    }
}
