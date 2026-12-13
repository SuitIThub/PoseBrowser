using System;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>UI state and apply options of PoseBrowser Next (<c>pose_browser_next_options.json</c>).
    /// Hotkeys and general options stay in the BepInEx config.</summary>
    public sealed class NextOptions
    {
        public int Preset;
        public string AccentHex = "E0A040";
        public float UiScale = 1f;
        public float RowHeight = 170f;
        public float LeftW = 230f, RightW = 290f;
        public bool LeftCollapsed, RightCollapsed;
        public float X = 160f, Y = 90f, W = 1100f, H = 760f;
        public int InspectorTab;
        public bool ApplyRelPositions = true, ApplyRelHeights = true, ApplyRelScales;
        /// <summary>A group without saved layout puts characters back to their own arrangement (see ArrangementMemory).</summary>
        public bool ApplyRelReturn = true;
        public bool StashFloating;
        public float StashX = 200f, StashY = 200f, StashW = 280f, StashH = 380f;
        public bool FolderSectionOpen = true;
        public bool Minimized;
        public float LogoX = -1f, LogoY = -1f;

        public string ToJson()
        {
            var sb = new StringBuilder("{");
            void N(string k, double v) => sb.Append(MiniJson.Quote(k)).Append(':').Append(MiniJson.Num(v)).Append(',');
            void B(string k, bool v) => sb.Append(MiniJson.Quote(k)).Append(':').Append(v ? "true" : "false").Append(',');
            sb.Append("\"version\":1,");
            N("preset", Preset);
            sb.Append("\"accent\":").Append(MiniJson.Quote(AccentHex)).Append(',');
            N("uiScale", UiScale);
            N("rowHeight", RowHeight);
            N("leftW", LeftW);
            N("rightW", RightW);
            B("leftCollapsed", LeftCollapsed);
            B("rightCollapsed", RightCollapsed);
            N("x", X);
            N("y", Y);
            N("w", W);
            N("h", H);
            N("inspectorTab", InspectorTab);
            N("tabLayout", InspectorTabs.Layout);
            B("applyRelPositions", ApplyRelPositions);
            B("applyRelHeights", ApplyRelHeights);
            B("applyRelScales", ApplyRelScales);
            B("applyRelReturn", ApplyRelReturn);
            B("stashFloating", StashFloating);
            N("stashX", StashX);
            N("stashY", StashY);
            N("stashW", StashW);
            N("stashH", StashH);
            B("folderSectionOpen", FolderSectionOpen);
            B("minimized", Minimized);
            N("logoX", LogoX);
            N("logoY", LogoY);
            sb.Length--;
            return sb.Append('}').ToString();
        }

        public static NextOptions FromJson(string json)
        {
            var o = new NextOptions();
            if (!MiniJson.TryParse(json, out var root) || !(MiniJson.Obj(root) is { } d)) return o;
            float F(string k, float def) => (float)MiniJson.GetNum(d, k, def);
            o.Preset = (int)MiniJson.GetNum(d, "preset", 0);
            if (o.Preset < 0 || o.Preset > 2) o.Preset = 0;
            string? acc = MiniJson.GetString(d, "accent");
            if (acc != null && acc.Length == 6) o.AccentHex = acc;
            o.UiScale = Clamp(F("uiScale", o.UiScale), 0.5f, 3f);
            o.RowHeight = Clamp(F("rowHeight", o.RowHeight), 60f, 480f);
            o.LeftW = Clamp(F("leftW", o.LeftW), 140f, 800f);
            o.RightW = Clamp(F("rightW", o.RightW), 180f, 900f);
            o.LeftCollapsed = MiniJson.GetBool(d, "leftCollapsed");
            o.RightCollapsed = MiniJson.GetBool(d, "rightCollapsed");
            o.X = F("x", o.X);
            o.Y = F("y", o.Y);
            o.W = Clamp(F("w", o.W), 300f, 10000f);
            o.H = Clamp(F("h", o.H), 240f, 10000f);
            o.InspectorTab = Math.Max(0, (int)MiniJson.GetNum(d, "inspectorTab", 0));
            if ((int)MiniJson.GetNum(d, "tabLayout", 1) < InspectorTabs.Layout) o.InspectorTab = InspectorTabs.Migrate(o.InspectorTab);
            if (o.InspectorTab >= InspectorTabs.Names.Length) o.InspectorTab = InspectorTabs.Selection;
            o.ApplyRelPositions = MiniJson.GetBool(d, "applyRelPositions", true);
            o.ApplyRelHeights = MiniJson.GetBool(d, "applyRelHeights", true);
            o.ApplyRelScales = MiniJson.GetBool(d, "applyRelScales");
            o.ApplyRelReturn = MiniJson.GetBool(d, "applyRelReturn", true);
            o.StashFloating = MiniJson.GetBool(d, "stashFloating");
            o.StashX = F("stashX", o.StashX);
            o.StashY = F("stashY", o.StashY);
            o.StashW = Clamp(F("stashW", o.StashW), 200f, 2000f);
            o.StashH = Clamp(F("stashH", o.StashH), 200f, 3000f);
            o.FolderSectionOpen = MiniJson.GetBool(d, "folderSectionOpen", true);
            o.Minimized = MiniJson.GetBool(d, "minimized");
            o.LogoX = F("logoX", -1f);
            o.LogoY = F("logoY", -1f);
            return o;
        }

        private static float Clamp(float v, float min, float max) => float.IsNaN(v) ? min : v < min ? min : v > max ? max : v;
    }
}
