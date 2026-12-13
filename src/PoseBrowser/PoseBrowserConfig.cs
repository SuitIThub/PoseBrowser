using BepInEx.Configuration;
using UnityEngine;

namespace HS2SandboxPlugin
{
    /// <summary>BepInEx ConfigurationManager entries for Pose Browser (mirrored in the in-game Options panel).</summary>
    internal static class PoseBrowserConfig
    {
        public const int OptionsJsonVersion = 17;

        /// <summary>Config section used for <see cref="KeyboardShortcut"/> entries (ConfigurationManager key picker).</summary>
        public const string KeyboardSection = "Pose Browser · Keyboard shortcuts";

        public static ConfigEntry<float>? UiScale;
        public static ConfigEntry<float>? CardColumnWidth;
        public static ConfigEntry<int>? ItemsPerPage;
        public static ConfigEntry<float>? AutoCaptureDelaySeconds;
        public static ConfigEntry<int>? ThumbnailResolution;

        /// <summary>Choices for <see cref="ThumbnailResolution"/> (long side of a Smart Capture image, px).</summary>
        public static readonly int[] ThumbnailResolutions = { 256, 384, 512, 768, 1024 };
        public const int DefaultThumbnailResolution = 512;

        /// <summary>Long side of Smart Capture thumbnails; falls back to the default for values off the list.</summary>
        public static int ThumbnailLongSide =>
            ThumbnailResolution is { } e && System.Array.IndexOf(ThumbnailResolutions, e.Value) >= 0 ? e.Value : DefaultThumbnailResolution;

        public static ConfigEntry<KeyboardShortcut>? HotkeyNextPose;
        public static ConfigEntry<KeyboardShortcut>? HotkeyPrevPose;
        public static ConfigEntry<KeyboardShortcut>? HotkeyNextBrowse;
        public static ConfigEntry<KeyboardShortcut>? HotkeyPrevBrowse;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleVisible;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleMinimize;
        public static ConfigEntry<int>? HistoryMaxEntries;
        public static ConfigEntry<bool>? FreezeAnimationSpeedOnApply;
        public static ConfigEntry<bool>? MinimizeIndependentPositions;
        public static ConfigEntry<float>? CompactHoverThumbnailWidth;
        public static ConfigEntry<KeyboardShortcut>? HotkeyUndo;
        public static ConfigEntry<KeyboardShortcut>? HotkeyRedo;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleUndockedStash;
        public static ConfigEntry<KeyboardShortcut>? HotkeyRandomPose;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleFavorite;
        public static ConfigEntry<KeyboardShortcut>? HotkeyCaptureCurrent;
        public static ConfigEntry<KeyboardShortcut>? HotkeyOpenCapture;
        public static ConfigEntry<KeyboardShortcut>? HotkeyFocusSearch;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleReview;
        public static ConfigEntry<KeyboardShortcut>? HotkeyApplySelected;
        public static ConfigEntry<KeyboardShortcut>? HotkeyMirrorPose;

        public static void Register(ConfigFile cfg)
        {
            if (CardColumnWidth != null)
                return;

            UiScale = cfg.Bind(
                "Pose Browser",
                "UI scale",
                PoseBrowserScale.DefaultFactor,
                new ConfigDescription(
                    "Scales the entire Pose Browser UI (text, buttons, panels, cards). Useful on high-DPI / 4K displays where controls feel too small. Editable in Pose Browser → Options.",
                    new AcceptableValueRange<float>(PoseBrowserScale.MinFactor, PoseBrowserScale.MaxFactor)));

            CardColumnWidth = cfg.Bind(
                "Pose Browser",
                "Card column width (px)",
                140f,
                new ConfigDescription(
                    "Minimum width of each pose card column in the grid (full layout). Editable in Pose Browser → Options.",
                    new AcceptableValueRange<float>(80f, 400f)));

            ItemsPerPage = cfg.Bind(
                "Pose Browser",
                "Items per page (grid)",
                150,
                new ConfigDescription(
                    "Maximum poses per page in the thumbnail grid; 0 shows all. Editable in Pose Browser → Options.",
                    new AcceptableValueRange<int>(0, 5000)));

            AutoCaptureDelaySeconds = cfg.Bind(
                "Pose Browser",
                "Auto-capture delay (seconds)",
                1.5f,
                new ConfigDescription(
                    "Pause after applying each pose before taking a thumbnail during Auto-capture. Editable in Pose Browser → Options.",
                    new AcceptableValueRange<float>(0.5f, 30f)));

            ThumbnailResolution = cfg.Bind(
                "Pose Browser",
                "Thumbnail resolution (px)",
                DefaultThumbnailResolution,
                new ConfigDescription(
                    "Long side of the thumbnails Smart Capture saves. Larger images stay sharp on big screens and high UI scales but make each pose file bigger. " +
                    "Existing thumbnails keep their size until they are captured again. Editable in Pose Browser → Settings.",
                    new AcceptableValueList<int>(ThumbnailResolutions)));

            HistoryMaxEntries = cfg.Bind(
                "Pose Browser",
                "History entries per character",
                PoseBrowserHistory.DefaultMaxEntriesPerCharacter,
                new ConfigDescription(
                    "Maximum pose history snapshots kept per character; oldest entries are removed. Editable in Pose Browser → Options.",
                    new AcceptableValueRange<int>(10, 5000)));

            FreezeAnimationSpeedOnApply = cfg.Bind(
                "Pose Browser",
                "Freeze animation speed on apply",
                false,
                new ConfigDescription(
                    "When enabled, sets each affected character's animation speed to 0 after applying a pose from the browser or restoring a history entry. Editable in Pose Browser → Options."));

            MinimizeIndependentPositions = cfg.Bind(
                "Pose Browser",
                "Independent minimize chip position",
                false,
                new ConfigDescription(
                    "When enabled, the draggable PB chip and the main window each remember their own position across minimize/restore. Editable in Pose Browser → Options."));

            CompactHoverThumbnailWidth = cfg.Bind(
                "Pose Browser",
                "Compact hover thumbnail width (px)",
                200f,
                new ConfigDescription(
                    "Width of the thumbnail preview shown when hovering a pose in compact list view. Editable in Pose Browser → Options.",
                    new AcceptableValueRange<float>(80f, 600f)));

            const string hk =
                "Active while Pose Browser is open. Uses BepInEx KeyboardShortcut (main key + optional modifiers in Configuration Manager). " +
                "Leave unassigned (None) to disable. Browse keys match Folder ◀ / ▶ (root, folders depth-first, all poses, favorites).";

            HotkeyNextPose = cfg.Bind(
                KeyboardSection,
                "Next pose",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(hk));

            HotkeyPrevPose = cfg.Bind(
                KeyboardSection,
                "Previous pose",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(hk));

            HotkeyNextBrowse = cfg.Bind(
                KeyboardSection,
                "Next browse target (folder step)",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(hk));

            HotkeyPrevBrowse = cfg.Bind(
                KeyboardSection,
                "Previous browse target (folder step)",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(hk));

            const string windowHk =
                "Uses BepInEx KeyboardShortcut (main key + optional modifiers in Configuration Manager). " +
                "Leave unassigned (None) to disable.";

            HotkeyToggleVisible = cfg.Bind(
                KeyboardSection,
                "Toggle Pose Browser window",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Open or close the Pose Browser window (toolbar toggle stays in sync). " + windowHk));

            HotkeyToggleMinimize = cfg.Bind(
                KeyboardSection,
                "Toggle minimize (PB chip)",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "When the window is open: minimize to the draggable PB chip or restore from it. " + windowHk));

            HotkeyUndo = cfg.Bind(
                KeyboardSection,
                "Undo pose change",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Undo the last pose history step for Studio-selected characters. " + hk));

            HotkeyRedo = cfg.Bind(
                KeyboardSection,
                "Redo pose change",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Redo pose history for Studio-selected characters. " + hk));

            HotkeyToggleUndockedStash = cfg.Bind(
                KeyboardSection,
                "Toggle undocked pose stash",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Open or close the floating pose stash window (undocked). " + windowHk));
            ConfigEntry<KeyboardShortcut> Hk(string name, string what) =>
                cfg.Bind(KeyboardSection, name, new KeyboardShortcut(KeyCode.None), new ConfigDescription(what + " " + windowHk));
            HotkeyRandomPose = Hk("Random pose", "Apply a random pose from the current view.");
            HotkeyToggleFavorite = Hk("Toggle favourite", "Add or remove the current pose from the favourites.");
            HotkeyCaptureCurrent = Hk("Smart capture current pose", "Capture a new thumbnail of the current pose with Smart Capture.");
            HotkeyOpenCapture = Hk("Open smart capture", "Open the Smart Capture dialog for the selection or the current view.");
            HotkeyFocusSearch = Hk("Focus search", "Put the cursor into the search field.");
            HotkeyToggleReview = Hk("Toggle tag review", "Show or hide the tag-suggestion review.");
            HotkeyApplySelected = Hk("Apply selected poses", "Apply the selected pose(s) or group to the selected characters.");
            HotkeyMirrorPose = Hk("Mirror pose", "Mirror the pose of the selected characters (left and right swap).");
        }
    }
}
