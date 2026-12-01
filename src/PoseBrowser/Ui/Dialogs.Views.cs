using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>The larger dialogs behind the "⋯" menu (spec §5/§9): save pose, import, tag categories, place-tag
    /// cleanup, file repair, settings, help.</summary>
    internal sealed partial class Dialogs
    {
        private float _viewH = 200f;

        private void ScrollBody(Rect body, string id, Func<float, float, float> draw)
        {
            float scroll = VirtualScroll.Begin(body, id, _viewH);
            float w = VirtualScroll.ContentWidth(body, _viewH);
            float y;
            try { y = draw(w, -scroll); }
            finally { VirtualScroll.End(); }
            _viewH = y + scroll + Kit.S(6);
        }

        private bool CloseButton(Rect body) =>
            Widgets.Button(new Rect(body.xMax - Kit.S(96), body.yMax - Kit.T.RowH, Kit.S(96), Kit.T.RowH), "Close");

        private static GUIStyle Wrap(bool small = true) => Kit.Style(small ? Kit.T.FontSizeSmall : Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true);

        // ---------------------------------------------------------------- save pose

        public void ShowSavePose()
        {
            if (C.SelectedChars.Count == 0)
            {
                C.Message("Select the character whose pose you want to save.");
                return;
            }
            string folder = C.FolderFull(C.Filters.Current.Folder);
            string where = C.Filters.Current.Folder is { Length: > 0 } f ? f : "the library root";
            Prompt("Save new pose into " + where, "", "Pose name", name => C.SaveNewPose(name, folder));
        }

        // ---------------------------------------------------------------- import

        private string _importDest = "";

        public void ShowImport()
        {
            string? path = NativeFileDialog.OpenFile("Import pose ZIP", "ZIP archives (*.zip)\0*.zip\0All files (*.*)\0*.*\0", C.PoseRoot);
            if (string.IsNullOrEmpty(path) || !C.BeginImport(path!)) return;
            _importDest = C.FolderFull(C.Filters.Current.Folder);
            _viewH = 200f;
            OpenCustom("Import " + Path.GetFileName(path), 460, 560, DrawImport);
        }

        private float DrawImport(Rect body)
        {
            var imp = C.Import;
            if (imp == null) return -1;
            float rowH = Kit.T.RowH;
            Rect list = new Rect(body.x, body.y, body.width, body.height - rowH * 2 - Kit.S(18));
            ScrollBody(list, "pb_import", (w, y) =>
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), imp.Result.Entries.Count + " poses" + (imp.Result.Groups.Count > 0 ? " · " + imp.Result.Groups.Count + " groups" : "") + (imp.IsTree ? " · folder tree" : ""), dim: true, small: true);
                y += Kit.S(22);
                foreach (var e in imp.Result.Entries)
                {
                    bool on = imp.Checked.Contains(e.Id);
                    string label = e.DisplayName + (e.Tags.Length > 0 ? "  ·  " + string.Join(", ", e.Tags) : "") + (imp.IsTree ? "  (" + e.RelPath + ")" : "");
                    bool nv = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), Kit.Fit(label, Kit.Body, w - Kit.S(24)), on);
                    if (nv != on)
                    {
                        if (nv) imp.Checked.Add(e.Id);
                        else imp.Checked.Remove(e.Id);
                    }
                    y += Kit.S(22);
                }
                return y;
            });
            float y2 = list.yMax + Kit.S(6);
            string rel = C.FolderRelOf(_importDest);
            Widgets.Label(new Rect(body.x, y2, body.width - Kit.S(110), rowH), "Into: " + (rel.Length == 0 ? "library root" : rel) + (imp.IsTree ? " (new sub folder)" : ""), small: true);
            if (Widgets.Button(new Rect(body.xMax - Kit.S(104), y2, Kit.S(104), rowH), "Change…", "folder"))
            {
                string title = _title;
                PickFolder("Import into", d =>
                {
                    _importDest = d;
                    OpenCustom(title, 460, 560, DrawImport);
                });
                return 0;
            }
            float bw = Kit.S(110);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            if (Widgets.Button(new Rect(ok.x - Kit.S(102), ok.y, Kit.S(96), rowH), "Cancel"))
            {
                C.CancelImport();
                return -1;
            }
            if (Widgets.Button(ok, "Import " + imp.Checked.Count, "download", ButtonKind.Primary, imp.Checked.Count > 0))
            {
                C.CommitImport(_importDest);
                _w.FilterView.InvalidateFolders();
                return -1;
            }
            return 0;
        }

        // ---------------------------------------------------------------- tag categories

        public void ShowCategories()
        {
            _viewH = 200f;
            OpenCustom("Tag categories", 460, 600, DrawCategories);
        }

        private float DrawCategories(Rect body)
        {
            float rowH = Kit.T.RowH;
            Rect list = new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(10));
            var cats = C.Categories;
            ScrollBody(list, "pb_cats", (w, y) =>
            {
                Gfx.Text(new Rect(0, y, w, Kit.S(44)), "Tags of one category are OR-ed, categories are AND-ed. Optional “fits anywhere”: a pose without any tag of that category then matches all of them. Right-click a tag to move it.", Wrap(), Kit.TextDim);
                y += Kit.S(48);
                var allTags = C.AllKnownTags().ToList();
                for (int ci = 0; ci < cats.Categories.Count; ci++)
                {
                    var cat = cats.Categories[ci];
                    string id = cat.Id;
                    bool other = id == TagCategories.OtherId;
                    int index = ci;
                    Rect head = new Rect(0, y, w, rowH);
                    Gfx.Rect(head, Kit.CardBg, Kit.T.RadiusChip);
                    Gfx.Text(new Rect(Kit.S(8), y, w - Kit.S(110), rowH), cat.Name, Kit.Style(Kit.T.FontSize, true), Kit.Text);
                    float bx = w - Kit.S(4);
                    if (!other)
                    {
                        bx -= Kit.S(22);
                        if (Widgets.IconButton(new Rect(bx, y + Kit.S(1), Kit.S(22), Kit.S(22)), "trash-2", "Remove category (its tags go to Other)"))
                            Confirm("Remove category", "Remove \"" + cat.Name + "\"? Its tags move to Other.", "Remove", () => { cats.Remove(id); C.SaveCategories(); ShowCategories(); });
                        bx -= Kit.S(22);
                        if (Widgets.IconButton(new Rect(bx, y + Kit.S(1), Kit.S(22), Kit.S(22)), "arrow-down", "Move down", enabled: ci < cats.Categories.Count - 2)) { cats.Move(id, index + 1); C.SaveCategories(); }
                        bx -= Kit.S(22);
                        if (Widgets.IconButton(new Rect(bx, y + Kit.S(1), Kit.S(22), Kit.S(22)), "arrow-up", "Move up", enabled: ci > 0)) { cats.Move(id, index - 1); C.SaveCategories(); }
                    }
                    bx -= Kit.S(22);
                    if (Widgets.IconButton(new Rect(bx, y + Kit.S(1), Kit.S(22), Kit.S(22)), "pencil", "Rename"))
                        Prompt("Rename category", cat.Name, "Name", n => { cats.Rename(id, n); C.SaveCategories(); ShowCategories(); });
                    y += rowH + Kit.S(4);
                    if (!other)
                    {
                        bool any = Widgets.Toggle(new Rect(Kit.S(8), y, w - Kit.S(8), Kit.S(20)), "Missing tag = fits anywhere", cat.MissingMeansAny);
                        if (any != cat.MissingMeansAny) { cats.SetMissingMeansAny(id, any); C.SaveCategories(); }
                        y += Kit.S(24);
                    }
                    var tags = allTags.Where(t => cats.CategoryOf(t) == id).ToList();
                    float x = Kit.S(8);
                    foreach (var t in tags)
                    {
                        float cw = Widgets.ChipWidth(t, null);
                        if (x + cw > w) { x = Kit.S(8); y += Kit.S(26); }
                        Rect cr = new Rect(x, y, cw, Kit.S(22));
                        string tag = t;
                        if (Widgets.Chip(cr, t, null, ChipState.Neutral, "Right-click: move to another category") == ChipClick.Right)
                            Menus.Open("pb_cat_move", new Vector2(cr.x, cr.yMax), cats.Categories.Where(c => c.Id != id)
                                .Select(c => new MenuItem("Move to " + c.Name, "move", () => { cats.Assign(tag, c.Id); C.SaveCategories(); })).ToList());
                        x += cw + Kit.S(4);
                    }
                    y += (tags.Count > 0 ? Kit.S(26) : 0) + Kit.S(10);
                }
                return y;
            });
            if (Widgets.Button(new Rect(body.x, body.yMax - rowH, Kit.S(150), rowH), "Add category", "plus"))
                Prompt("New category", "", "Name", n => { C.Categories.Add(n); C.SaveCategories(); ShowCategories(); });
            return CloseButton(body) ? -1 : 0;
        }

        // ---------------------------------------------------------------- place-tag cleanup

        private List<PoseGridItem> _cleanup = new List<PoseGridItem>();
        private string[] _placeTags = new string[0];

        public void ShowPlaceCleanup()
        {
            _placeTags = C.Categories.TagsIn("place").ToArray();
            var seats = new[] { "Bed", "Chair", "Sofa" }.Where(t => _placeTags.Contains(t, StringComparer.OrdinalIgnoreCase)).ToArray();
            // a pose tagged with every seat/bed tag at once is "fits anywhere" in disguise
            _cleanup = seats.Length < 2 ? new List<PoseGridItem>() : C.Items.Where(i => seats.All(t => i.Tags.Contains(t))).ToList();
            _viewH = 200f;
            OpenCustom("Clean up place tags", 440, 440, DrawCleanup);
        }

        private float DrawCleanup(Rect body)
        {
            float rowH = Kit.T.RowH;
            var list = _cleanup;
            Gfx.Text(new Rect(body.x, body.y, body.width, Kit.S(60)),
                "Poses tagged Bed, Chair and Sofa at the same time really mean “fits anywhere”. With the place rule (no place tag = fits anywhere) these tags can go. This removes all place tags from the poses below; the poses stay.",
                Wrap(), Kit.TextDim);
            Rect view = new Rect(body.x, body.y + Kit.S(66), body.width, body.height - Kit.S(66) - rowH - Kit.S(10));
            ScrollBody(view, "pb_cleanup", (w, y) =>
            {
                if (list.Count == 0)
                {
                    Widgets.Label(new Rect(0, y, w, Kit.S(20)), "Nothing to clean up.", dim: true);
                    return y + Kit.S(24);
                }
                foreach (var it in list.Take(400))
                {
                    Widgets.Label(new Rect(0, y, w, Kit.S(18)), it.DisplayName + "  ·  " + string.Join(", ", it.Tags.Where(t => _placeTags.Contains(t, StringComparer.OrdinalIgnoreCase)).ToArray()), small: true);
                    y += Kit.S(20);
                }
                if (list.Count > 400) Widgets.Label(new Rect(0, y, w, Kit.S(18)), "…and " + (list.Count - 400) + " more", dim: true, small: true);
                return y + Kit.S(20);
            });
            float bw = Kit.S(150);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            if (Widgets.Button(new Rect(ok.x - Kit.S(102), ok.y, Kit.S(96), rowH), "Cancel")) return -1;
            if (Widgets.Button(ok, "Clean up " + list.Count, "wand-sparkles", ButtonKind.Primary, list.Count > 0))
            {
                foreach (var t in _placeTags) C.SetTag(list, t, add: false);
                C.Message("Removed place tags from " + list.Count + " pose(s).");
                return -1;
            }
            return 0;
        }

        // ---------------------------------------------------------------- repair

        private readonly PoseFileRepair.RepairProgress _repairProgress = new PoseFileRepair.RepairProgress();
        private readonly PoseFileRepair.RepairResult _repairResult = new PoseFileRepair.RepairResult();
        private Coroutine? _repairRoutine;
        private string _repairMessage = "";

        public void ShowRepair() => OpenCustom("Repair pose files", 420, 240, DrawRepair);

        private float DrawRepair(Rect body)
        {
            float rowH = Kit.T.RowH;
            Gfx.Text(new Rect(body.x, body.y, body.width, Kit.S(48)), "Scans every pose file for broken layouts (wrong extension, duplicated previews…) and rebuilds them. Originals are backed up.", Wrap(), Kit.TextDim);
            float y = body.y + Kit.S(54);
            var p = _repairProgress;
            if (_repairRoutine != null)
            {
                float f = p.TotalFiles > 0 ? p.FilesScanned / (float)p.TotalFiles : 0f;
                Rect bar = new Rect(body.x, y, body.width, Kit.S(10));
                Gfx.Rect(bar, Kit.FieldBg, Kit.S(5));
                Gfx.Rect(new Rect(bar.x, bar.y, bar.width * f, bar.height), Kit.Accent, Kit.S(5));
                Widgets.Label(new Rect(body.x, y + Kit.S(14), body.width, Kit.S(18)), p.FilesScanned + " / " + p.TotalFiles + " · repaired " + p.Repaired, dim: true, small: true);
            }
            else if (_repairMessage.Length > 0)
                Widgets.Label(new Rect(body.x, y, body.width, Kit.S(18)), _repairMessage, small: true);
            if (Widgets.Button(new Rect(body.x, body.yMax - rowH, Kit.S(140), rowH), "Start repair", "wrench", ButtonKind.Primary, _repairRoutine == null))
                _repairRoutine = _w.StartCoroutine(RepairRoutine());
            return CloseButton(body) ? -1 : 0;
        }

        private System.Collections.IEnumerator RepairRoutine()
        {
            yield return PoseFileRepair.RepairLibraryCoroutine(C.PoseRoot, C._dataService, C._tagDb, C._groupDb, _repairProgress, _repairResult);
            _repairRoutine = null;
            var r = _repairResult;
            _repairMessage = $"Scanned {r.FilesScanned}: {r.Repaired} repaired, {r.Broken} broken, {r.Failed} failed, {r.AlreadyOk} OK.";
            if (r.Repaired + r.Broken + r.Failed > 0) C.StartScan();
        }

        // ---------------------------------------------------------------- settings

        private static readonly string[] PresetNames = { "Graphite", "Glass", "Gallery" };
        private Color _accentEdit;
        private string _heelzOff = "", _heelzOn = "";

        public void ShowSettings()
        {
            ColorUtility.TryParseHtmlString("#" + C.Options.AccentHex, out _accentEdit);
#if HS2 || AI
            _heelzOff = HeelzControlService.HeelsOffTagsEntry?.Value ?? "";
            _heelzOn = HeelzControlService.HeelsOnTagsEntry?.Value ?? "";
#endif
            _viewH = 400f;
            OpenCustom("Settings", 440, 640, DrawSettings);
        }

#if HS2 || AI
        private float DrawSmartCaptureSettings(float w, float y, float rowH)
        {
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SMART CAPTURE");
            y += Kit.S(22);
            float lw = Kit.S(170);
            if (PoseBrowserNextConfig.SmartCaptureSideAngle is { } sa)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Side angle: " + Mathf.RoundToInt(sa.Value) + "°", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), sa.Value, 0f, 90f) / 5f) * 5f;
                if (Mathf.Abs(nv - sa.Value) > 0.01f) sa.Value = nv;
                y += rowH + Kit.S(4);
            }
            if (PoseBrowserNextConfig.SmartCapturePitch is { } pa)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Look from above: " + Mathf.RoundToInt(pa.Value) + "°", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), pa.Value, 0f, 45f) / 5f) * 5f;
                if (Mathf.Abs(nv - pa.Value) > 0.01f) pa.Value = nv;
                y += rowH + Kit.S(4);
            }
            if (PoseBrowserNextConfig.SmartCaptureMargin is { } ma)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Margin: " + Mathf.RoundToInt(ma.Value * 100) + " %", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), ma.Value, 0f, 0.2f) * 100f) / 100f;
                if (Mathf.Abs(nv - ma.Value) > 0.001f) ma.Value = nv;
                y += rowH + Kit.S(4);
            }
            if (PoseBrowserNextConfig.SmartCaptureLoadMainItem is { } li)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Load the pose's main item (single poses)", li.Value);
                if (v != li.Value) li.Value = v;
                y += Kit.S(24);
            }
            if (PoseBrowserNextConfig.SmartCaptureGeneration is { } gen &&
                Widgets.Button(new Rect(0, y, Kit.S(220), rowH), "Reset auto-capture marks", "refresh-cw", ButtonKind.Ghost,
                    tooltip: "Every pose counts as not auto-captured again (no file is changed)"))
                Confirm("Reset auto-capture marks", "Treat all automatically captured thumbnails as not captured?", "Reset", () =>
                {
                    gen.Value = gen.Value + 1;
                    ShowSettings();
                });
            return y + rowH + Kit.S(8);
        }
#endif

        private float DrawSettings(Rect body)
        {
            float rowH = Kit.T.RowH;
            Rect view = new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(10));
            var o = C.Options;
            ScrollBody(view, "pb_settings", (w, y) =>
            {
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "LOOK");
                y += Kit.S(22);
                int p = Widgets.Tabs(new Rect(0, y, w, rowH), PresetNames, o.Preset);
                if (p != o.Preset) { o.Preset = p; C.SaveOptions(); }
                y += rowH + Kit.S(8);
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Accent colour", dim: true, small: true);
                y += Kit.S(20);
                float pw = Mathf.Min(w, Kit.S(280));
                if (ColorPicker.Draw(new Rect(0, y, pw, 0), "accent", ref _accentEdit))
                {
                    o.AccentHex = ColorUtility.ToHtmlStringRGB(_accentEdit);
                    C.SaveOptions();
                }
                y += ColorPicker.HeightFor(pw) + Kit.S(8);
                Widgets.Label(new Rect(0, y, Kit.S(120), rowH), "UI scale " + o.UiScale.ToString("0.00"), small: true);
                float sc = Widgets.Slider(new Rect(Kit.S(124), y, w - Kit.S(124), rowH), o.UiScale, 0.75f, 2f);
                float snapped = Mathf.Round(sc * 20f) / 20f;
                if (!Mathf.Approximately(snapped, o.UiScale))
                {
                    o.UiScale = snapped;
                    C.SaveOptions();
                }
                y += rowH + Kit.S(10);

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "APPLYING POSES");
                y += Kit.S(22);
                if (PoseBrowserConfig.FreezeAnimationSpeedOnApply is { } fr)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Stop the animation (speed 0) when a pose is applied", fr.Value);
                    if (v != fr.Value) fr.Value = v;
                    y += Kit.S(24);
                }
                if (PoseBrowserConfig.HistoryMaxEntries is { } hm)
                {
                    Widgets.Label(new Rect(0, y, Kit.S(170), rowH), "History per character: " + hm.Value, small: true);
                    int nv = Mathf.RoundToInt(Widgets.Slider(new Rect(Kit.S(174), y, w - Kit.S(174), rowH), hm.Value, 20, 1000) / 10f) * 10;
                    if (nv != hm.Value) hm.Value = nv;
                    y += rowH + Kit.S(4);
                }
                if (PoseBrowserConfig.AutoCaptureDelaySeconds is { } ad)
                {
                    Widgets.Label(new Rect(0, y, Kit.S(170), rowH), "Auto-capture delay: " + ad.Value.ToString("0.0") + " s", small: true);
                    float nv = Mathf.Round(Widgets.Slider(new Rect(Kit.S(174), y, w - Kit.S(174), rowH), ad.Value, 0.1f, 5f) * 10f) / 10f;
                    if (Mathf.Abs(nv - ad.Value) > 0.01f) ad.Value = nv;
                    y += rowH + Kit.S(8);
                }

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "INTEGRATION");
                y += Kit.S(22);
                if (PoseBrowserNextConfig.NgwPoseButtonRedirect is { } ngw)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "NextGen Workspace's Poses button opens this browser", ngw.Value,
                        tooltip: "Needs NextGen Workspace (and Global Search, which provides that button)");
                    if (v != ngw.Value) ngw.Value = v;
                    y += Kit.S(24);
                }
                if (PePoseCompatService.IsPeDetected && PePoseCompatService.IncludeBreastButtInPoses is { } pe)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Save " + PePoseCompatService.PluginDisplayName + " breast/butt physics into poses", pe.Value);
                    if (v != pe.Value) pe.Value = v;
                    y += Kit.S(24);
                }
#if HS2 || AI
                if (HeelzControlService.IsHeelzDetected)
                {
                    Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Heelz: tags that switch heels off / on (comma-separated)", dim: true, small: true);
                    y += Kit.S(20);
                    _heelzOff = Widgets.TextField(new Rect(0, y, w, rowH), "pb_heelz_off", _heelzOff, "Off tags");
                    y += rowH + Kit.S(4);
                    _heelzOn = Widgets.TextField(new Rect(0, y, w, rowH), "pb_heelz_on", _heelzOn, "On tags");
                    y += rowH + Kit.S(4);
                    if (Widgets.Button(new Rect(0, y, Kit.S(160), rowH), "Apply Heelz rules"))
                    {
                        HeelzControlService.SetHeelsOffTags(new HashSet<string>(_heelzOff.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0), StringComparer.OrdinalIgnoreCase));
                        HeelzControlService.SetHeelsOnTags(new HashSet<string>(_heelzOn.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0), StringComparer.OrdinalIgnoreCase));
                    }
                    if (Widgets.Button(new Rect(Kit.S(166), y, Kit.S(150), rowH), "Heelz Control…", null, ButtonKind.Ghost) && PoseBrowserNextApi.Gui is { } gui)
                        gui.SetHeelzControlVisible(!gui.IsHeelzControlVisible);
                    y += rowH + Kit.S(8);
                }
#endif
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "TAG SUGGESTIONS");
                y += Kit.S(22);
                if (PoseBrowserNextConfig.SuggestionsEnabled is { } se)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Suggest tags (posture, gender, names, similar poses)", se.Value);
                    if (v != se.Value) se.Value = v;
                    y += Kit.S(24);
                }
                if (PoseBrowserNextConfig.SuggestionsMinScore is { } ms)
                {
                    Widgets.Label(new Rect(0, y, Kit.S(170), rowH), "Minimum certainty: " + Mathf.RoundToInt(ms.Value * 100) + " %", small: true);
                    float nv = Mathf.Round(Widgets.Slider(new Rect(Kit.S(174), y, w - Kit.S(174), rowH), ms.Value, 0.3f, 0.9f) * 20f) / 20f;
                    if (Mathf.Abs(nv - ms.Value) > 0.001f) ms.Value = nv;
                    y += rowH + Kit.S(4);
                }
                if (Widgets.Button(new Rect(0, y, Kit.S(220), rowH), "Reset rejected suggestions", "refresh-cw", ButtonKind.Ghost,
                        tooltip: "Suggestions you unchecked or right-clicked away come back"))
                    Confirm("Reset rejected suggestions", "Show all suggestions you rejected again?", "Reset", () => { C.ResetRejections(); ShowSettings(); });
                y += rowH + Kit.S(8);
                if (PoseBrowserNextConfig.TranslateNames is { } tn)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Translate Japanese/Chinese names (XUnity AutoTranslator)", tn.Value,
                        tooltip: StudioAutoTranslation.IsAvailable ? "Uses XUnity AutoTranslator's online translation; results are cached" : "XUnity AutoTranslator is not installed");
                    if (v != tn.Value) tn.Value = v;
                    y += Kit.S(24);
                }
                if (PoseBrowserNextConfig.ShowTranslatedNames is { } sn)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Show translated names", sn.Value);
                    if (v != sn.Value) sn.Value = v;
                    y += Kit.S(28);
                }
#if HS2 || AI
                y = DrawSmartCaptureSettings(w, y, rowH);
#endif

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "HOTKEYS");
                y += Kit.S(22);
                Gfx.Text(new Rect(0, y, w, Kit.S(34)), "Assign them in Configuration Manager → Pose Browser · Keyboard shortcuts.", Wrap(), Kit.TextDim);
                return y + Kit.S(38);
            });
            return CloseButton(body) ? -1 : 0;
        }

        // ---------------------------------------------------------------- help

        public void ShowHelp()
        {
            if (PoseBrowserWikiRegistration.IsWikiInstalled)
            {
                PoseBrowserWikiRegistration.TryOpenWikiPage("Pose Browser", "Pose Browser");
                return;
            }
            OpenCustom("Pose Browser", 440, 380, DrawHelp);
        }

        private float DrawHelp(Rect body)
        {
            Gfx.Text(new Rect(body.x, body.y, body.width, body.height - Kit.T.RowH - Kit.S(10)),
                "• Click a pose: apply it to the characters selected in Studio. Right-click: apply without selecting.\n" +
                "• Ctrl/Shift-click or the check box: select several, then use the inspector on the right.\n" +
                "• Group cards: click to select, double-click to apply to the characters, arrow to show the poses.\n" +
                "• Filters: click a tag = must have, right-click = must not have. Tags of one category are OR-ed, categories AND-ed.\n" +
                "• Tick a category's box to accept any tag of it (e.g. any place). Several tags of one category = OR.\n" +
                "• Every character keeps its own filter (Auto follows the Studio selection).\n" +
                "• Ctrl + mouse wheel over the gallery: thumbnail size.",
                Wrap(small: false), Kit.Text);
            return CloseButton(body) ? -1 : 0;
        }
    }
}
