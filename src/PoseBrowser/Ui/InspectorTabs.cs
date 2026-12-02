using System;
using System.Collections.Generic;
using System.Linq;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>History tab (stash on top, automatic history below), Items and Chars tabs, and the floating stash.</summary>
    internal sealed partial class Inspector
    {
        private bool _floatingStash;
        private readonly Dictionary<int, bool> _itemChecks = new Dictionary<int, bool>();
        private readonly Dictionary<int, string?> _itemWarnings = new Dictionary<int, string?>();
        private string? _itemsFor;
        private readonly PoseItemLoadOptions _loadOptions = new PoseItemLoadOptions();

        // compact two-line labels per history entry (entries never change once created)
        private readonly Dictionary<PoseBrowserHistoryEntry, (string title, string sub)> _historyLabels = new Dictionary<PoseBrowserHistoryEntry, (string, string)>();

        private (string title, string sub) HistoryLabel(PoseBrowserHistoryEntry e)
        {
            if (_historyLabels.TryGetValue(e, out var l)) return l;
            if (_historyLabels.Count > 4000) _historyLabels.Clear();
            DateTime t = e.TimestampUtc.ToLocalTime();
            string when = t.Date == DateTime.Today ? t.ToString("HH:mm:ss") : t.ToString("dd.MM. HH:mm");
            string title = !string.IsNullOrEmpty(e.ToPoseLabel) ? e.ToPoseLabel : !string.IsNullOrEmpty(e.FromPoseLabel) ? e.FromPoseLabel : "Snapshot";
            string sub = when;
            if (!string.IsNullOrEmpty(e.FromPoseLabel) && !string.IsNullOrEmpty(e.ToPoseLabel) && e.FromPoseLabel != e.ToPoseLabel) sub += "  ·  from " + e.FromPoseLabel;
            if (e.Snapshot.HasPosition || e.Snapshot.HasRotation) sub += "  ·  with position";
            l = (title, sub);
            _historyLabels[e] = l;
            return l;
        }

        // ================================================================ history

        private float DrawHistory(float w, float y)
        {
            float rowH = Kit.T.RowH;
            float half = (w - Kit.S(6)) * 0.5f;
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "HISTORY");
            y += Kit.S(22);
            if (Widgets.Button(new Rect(0, y, half, rowH), "Undo", "undo-2", ButtonKind.Normal, C.CanUndo)) C.Undo();
            if (Widgets.Button(new Rect(half + Kit.S(6), y, half, rowH), "Redo", "redo-2", ButtonKind.Normal, C.CanRedo)) C.Redo();
            y += rowH + Kit.S(8);
            Widgets.Label(new Rect(0, y, w, Kit.S(16)), "Clicking an entry restores:", dim: true, small: true);
            y += Kit.S(18);
            float third = (w - Kit.S(8)) / 3f;
            C.HistoryRestorePose = Widgets.Toggle(new Rect(0, y, third, Kit.S(20)), "Pose", C.HistoryRestorePose);
            C.HistoryRestorePosition = Widgets.Toggle(new Rect(third + Kit.S(4), y, third, Kit.S(20)), "Position", C.HistoryRestorePosition);
            C.HistoryRestoreRotation = Widgets.Toggle(new Rect(2 * (third + Kit.S(4)), y, third, Kit.S(20)), "Rotation", C.HistoryRestoreRotation);
            y += Kit.S(28);
            if (C.SelectedChars.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Select characters in Studio to see their history.", dim: true, small: true);
                return y + Kit.S(22);
            }
            var timelines = C.History.GetTimelinesForSelected(C.SelectedChars);
            if (timelines.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "No history yet for the selected characters.", dim: true, small: true);
                return y + Kit.S(22);
            }
            foreach (var tl in timelines)
            {
                OCIChar? oci = C.SelectedChars.FirstOrDefault(c => PoseDataService.TryGetDicKey(c, out int k) && k == tl.DicKey);
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), (tl.DisplayName ?? "Character").ToUpperInvariant());
                y += Kit.S(22);
                for (int i = tl.Entries.Count - 1; i >= 0; i--)
                {
                    var entry = tl.Entries[i];
                    bool current = i == tl.CursorIndex;
                    float rh = Kit.S(36);
                    if (y + rh < 0 || y > _viewHeight)
                    {
                        // off screen: keep layout, skip drawing (timelines can hold hundreds of entries)
                        y += rh + Kit.S(2);
                        continue;
                    }
                    Rect row = new Rect(0, y, w, rh);
                    bool hover = Kit.Hover(row);
                    var (title, sub) = HistoryLabel(entry);
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (current) Gfx.Rect(row, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.T.RadiusChip);
                        else if (hover) Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                        Icons.Draw(new Rect(Kit.S(6), y + (rh - Kit.S(14)) * 0.5f, Kit.S(14), Kit.S(14)), current ? "play" : "history", current ? Kit.Accent : Kit.TextDim);
                        float tx = Kit.S(26), tw = w - Kit.S(56);
                        Gfx.Text(new Rect(tx, y + Kit.S(2), tw, Kit.S(18)), Kit.Fit(title, Kit.Body, tw), Kit.Style(Kit.T.FontSize, current), current ? Kit.Text : Kit.Text * new Color(1, 1, 1, 0.9f));
                        Gfx.Text(new Rect(tx, y + Kit.S(19), tw, Kit.S(15)), Kit.Fit(sub, Kit.Small, tw), Kit.Small, Kit.TextDim);
                    }
                    if (hover) Tooltip.Set(row, entry.GetDisplayBody() + (current ? "\n(current state)" : "\nClick: restore this state"));
                    Rect star = new Rect(w - Kit.S(26), y + (rh - Kit.S(22)) * 0.5f, Kit.S(22), Kit.S(22));
                    if (hover && Widgets.IconButton(star, "star", "Keep this state in the stash"))
                        C.StashHistoryEntry(tl.DisplayName ?? "Character", tl.DicKey, entry);
                    else if (oci != null && Widgets.Clicked(row)) C.JumpHistory(oci, i);
                    y += rh + Kit.S(2);
                }
                y += Kit.S(6);
            }
            return y;
        }

        // ================================================================ stash

        public bool FloatingStashOpen => _floatingStash;

        public void ToggleFloatingStash()
        {
            _floatingStash = !_floatingStash;
            C.Options.StashFloating = _floatingStash;
            C.SaveOptions();
        }

        private float DrawStash(float w, float y, bool floating)
        {
            float rowH = Kit.T.RowH;
            if (!floating)
            {
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "STASH");
                y += Kit.S(22);
            }
            if (Widgets.Button(new Rect(0, y, w - (floating ? 0 : rowH + Kit.S(4)), rowH), "Stash selected character", "clipboard", ButtonKind.Primary, C.SelectedChars.Count == 1,
                    C.SelectedChars.Count == 1 ? "Keep this character's FK/IK pose in the stash" : "Select exactly one character"))
                C.StashSelected();
            if (!floating && Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), "panel-right", "Open the stash as its own window"))
                ToggleFloatingStash();
            y += rowH + Kit.S(6);
            bool auto = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Remove an entry after applying it", C.Stash.AutoDeleteAfterApply);
            if (auto != C.Stash.AutoDeleteAfterApply)
            {
                C.Stash.AutoDeleteAfterApply = auto;
                C.Stash.SaveToDiskIfDirty();
            }
            y += Kit.S(26);
            var entries = C.Stash.GetEntriesNewestFirst().ToList();
            if (entries.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "The stash is empty.", dim: true, small: true);
                return y + Kit.S(22);
            }
            foreach (var e in entries)
            {
                Rect row = new Rect(0, y, w, Kit.S(26));
                Rect del = new Rect(w - Kit.S(24), y + Kit.S(2), Kit.S(22), Kit.S(22));
                bool hover = Kit.Hover(row);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(row, hover ? Kit.CardHover : Kit.CardBg, Kit.T.RadiusChip);
                    Icons.Draw(new Rect(Kit.S(6), y + Kit.S(6), Kit.S(14), Kit.S(14)), "user", Kit.TextDim);
                    Gfx.Text(new Rect(Kit.S(26), y, w - Kit.S(54), row.height), Kit.Fit(e.ListLabel, Kit.Small, w - Kit.S(54)), Kit.Small, Kit.Text);
                }
                var entry = e;
                if (Widgets.IconButton(del, "x", "Remove from the stash")) C.RemoveStash(entry.Id);
                else if (Widgets.Clicked(row)) C.ApplyStash(entry);
                if (hover) Tooltip.Set(row, "Click: apply to the selected characters");
                y += Kit.S(30);
            }
            if (Widgets.Button(new Rect(0, y + Kit.S(4), w, rowH), "Clear the stash…", "trash-2", ButtonKind.Ghost))
                _w.Dialogs.Confirm("Clear stash", "Remove all " + entries.Count + " stash entries?", "Clear", C.ClearStash);
            return y + rowH + Kit.S(8);
        }

        private Rect _stashRect;
        private bool _stashRectInit;

        public void DrawFloatingStash()
        {
            var o = C.Options;
            if (!_stashRectInit)
            {
                _stashRect = new Rect(o.StashX, o.StashY, o.StashW, o.StashH);
                _stashRectInit = true;
            }
            _stashRect = GUI.Window(SandboxImguiWindowIds.PoseBrowser.StashUndocked, _stashRect, id =>
            {
                Menus.CurrentWindow = SandboxImguiWindowIds.PoseBrowser.StashUndocked;
                Rect all = new Rect(0, 0, _stashRect.width, _stashRect.height);
                Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, Kit.T.PanelAlpha), Kit.T.RadiusWindow);
                Gfx.Outline(all, Kit.Border, Kit.T.RadiusWindow, Mathf.Max(1f, Kit.S(1)));
                Gfx.Text(new Rect(Kit.S(12), 0, all.width - Kit.S(40), Kit.S(30)), "Pose stash", Kit.Title, Kit.Text);
                if (Widgets.IconButton(new Rect(all.width - Kit.S(30), Kit.S(4), Kit.S(22), Kit.S(22)), "x", "Close")) ToggleFloatingStash();
                Rect view = new Rect(Kit.S(10), Kit.S(34), all.width - Kit.S(20), all.height - Kit.S(44));
                float ch = _contentH.TryGetValue(99, out var h) ? h : view.height;
                float scroll = VirtualScroll.Begin(view, "pb_stash_float", ch);
                float y;
                try { y = DrawStash(VirtualScroll.ContentWidth(view, ch), -scroll, floating: true); }
                finally { VirtualScroll.End(); }
                _contentH[99] = y + scroll + Kit.S(8);
                Menus.DrawActive(all);
                Tooltip.DrawActive(all);
                GUI.DragWindow(new Rect(0, 0, all.width, Kit.S(30)));
            }, GUIContent.none, GUIStyle.none);
            KKAPI.Utilities.IMGUIUtils.EatInputInRect(_stashRect);
            if (Event.current.type == EventType.MouseUp && (o.StashX != _stashRect.x || o.StashY != _stashRect.y))
            {
                o.StashX = _stashRect.x;
                o.StashY = _stashRect.y;
                C.SaveOptions();
            }
        }

        // ================================================================ items

        private float DrawItems(float w, float y)
        {
            float rowH = Kit.T.RowH;
            var sel = C.SelectedItems();
            if (sel.Count != 1)
            {
                Gfx.Text(new Rect(0, y, w, Kit.S(60)), "Select exactly one pose to see or add the workspace items that belong to it.", Kit.Style(Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
                return y + Kit.S(64);
            }
            var pose = sel[0];
            if (_itemsFor != pose.FilePath)
            {
                _itemsFor = pose.FilePath;
                _itemChecks.Clear();
                _itemWarnings.Clear();
            }
            Gfx.Text(new Rect(0, y, w, Kit.S(22)), Kit.Fit(C.DisplayNameOf(pose), Kit.Title, w), Kit.Title, Kit.Text);
            y += Kit.S(26);
            bool oneChar = C.SelectedChars.Count == 1;
            if (Widgets.Button(new Rect(0, y, w, rowH), "Add selected workspace item(s)", "plus", ButtonKind.Normal, oneChar,
                    oneChar ? "Select the character and the item(s) in the Studio workspace" : "Select exactly one character (and the items)"))
                C.AddSelectedWorkspaceItems(pose);
            y += rowH + Kit.S(8);
            var records = C.ItemDb.GetItems(pose);
            if (records.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "No items stored for this pose.", dim: true, small: true);
                return y + Kit.S(22);
            }
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "LOAD WITH");
            y += Kit.S(22);
            float half = (w - Kit.S(6)) * 0.5f;
            _loadOptions.LoadPosition = Widgets.Toggle(new Rect(0, y, half, Kit.S(20)), "Position", _loadOptions.LoadPosition);
            _loadOptions.LoadRotation = Widgets.Toggle(new Rect(half + Kit.S(6), y, half, Kit.S(20)), "Rotation", _loadOptions.LoadRotation);
            y += Kit.S(22);
            _loadOptions.LoadScale = Widgets.Toggle(new Rect(0, y, half, Kit.S(20)), "Scale", _loadOptions.LoadScale);
            _loadOptions.ForceFreePlacement = Widgets.Toggle(new Rect(half + Kit.S(6), y, half, Kit.S(20)), "As free item", _loadOptions.ForceFreePlacement,
                tooltip: "Don't attach to the body part; keep the world position");
            y += Kit.S(28);
            for (int i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                int idx = i;
                bool on = !_itemChecks.TryGetValue(i, out bool v) || v;
                Rect row = new Rect(0, y, w, Kit.S(26));
                if (Event.current.type == EventType.Repaint) Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                bool non = Widgets.Toggle(new Rect(Kit.S(6), y, Kit.S(20), row.height), "", on);
                if (non != on) _itemChecks[i] = non;
                Rect name = new Rect(Kit.S(28), y, w - Kit.S(28) - Kit.S(76), row.height);
                string label = (rec.IsMain ? "★ " : "") + (string.IsNullOrEmpty(rec.DisplayName) ? "Item " + (i + 1) : rec.DisplayName);
                if (Widgets.Button(name, label, null, ButtonKind.Ghost, tooltip: "Load this item"))
                    C.LoadItems(pose, new[] { idx }, _loadOptions, null, _itemWarnings);
                if (Widgets.IconButton(new Rect(w - Kit.S(72), y + Kit.S(2), Kit.S(22), Kit.S(22)), "star", rec.IsMain ? "Main item (loaded during thumbnail capture)" : "Make this the main item", rec.IsMain))
                    C.ItemDb.TrySetMainItemAt(pose, idx, !rec.IsMain);
                if (Widgets.IconButton(new Rect(w - Kit.S(48), y + Kit.S(2), Kit.S(22), Kit.S(22)), "pencil", "Rename"))
                    _w.Dialogs.Prompt("Rename item", rec.DisplayName, "Name", n => C.ItemDb.TrySetItemDisplayNameAt(pose, idx, n));
                if (Widgets.IconButton(new Rect(w - Kit.S(24), y + Kit.S(2), Kit.S(22), Kit.S(22)), "x", "Remove from this pose"))
                {
                    C.ItemDb.RemoveItemAt(pose, idx);
                    _itemChecks.Clear();
                }
                y += Kit.S(28);
                if (_itemWarnings.TryGetValue(i, out var warn) && !string.IsNullOrEmpty(warn))
                {
                    Gfx.Text(new Rect(Kit.S(28), y - Kit.S(2), w - Kit.S(28), Kit.S(16)), Kit.Fit("⚠ " + warn, Kit.Small, w - Kit.S(28)), Kit.Small, new Color(1f, 0.7f, 0.3f, 1f));
                    y += Kit.S(16);
                }
            }
            y += Kit.S(4);
            if (Widgets.Button(new Rect(0, y, half, rowH), "Load checked", "download", ButtonKind.Primary, oneChar))
                C.LoadItems(pose, Enumerable.Range(0, records.Count).Where(i => !_itemChecks.TryGetValue(i, out bool v) || v), _loadOptions, null, _itemWarnings);
            if (Widgets.Button(new Rect(half + Kit.S(6), y, half, rowH), "Load all", "download", ButtonKind.Normal, oneChar))
                C.LoadItems(pose, Enumerable.Range(0, records.Count), _loadOptions, null, _itemWarnings);
            return y + rowH + Kit.S(8);
        }

        // ================================================================ chars

        private float DrawChars(float w, float y)
        {
            float rowH = Kit.T.RowH;
            var cfg = C._characterConfig;
            Gfx.Text(new Rect(0, y, w, Kit.S(54)), "Order used when several poses are applied at once: Male-tagged poses go to the first free male slot, Female-tagged to the first free female slot, untagged poses alternate.",
                Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            y += Kit.S(58);
            if (Widgets.Button(new Rect(0, y, w, rowH), "Load characters from the scene", "refresh-cw"))
            {
                cfg.LoadFromScene(StudioCharacterSelection.GetSceneCharacters());
                cfg.SaveToDisk();
            }
            y += rowH + Kit.S(8);
            var slots = cfg.Priority;
            if (slots.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "No characters in the list yet.", dim: true, small: true);
                return y + Kit.S(22);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int idx = i;
                Rect row = new Rect(0, y, w, Kit.S(26));
                bool inScene = s.TryResolveInScene(out _);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                    Gfx.Text(new Rect(Kit.S(8), y, Kit.S(18), row.height), (i + 1).ToString(), Kit.Small, Kit.TextDim);
                    Gfx.Text(new Rect(Kit.S(26), y, w - Kit.S(26) - Kit.S(122), row.height), Kit.Fit(s.DisplayName, Kit.Body, w - Kit.S(148)), Kit.Body, inScene ? Kit.Text : Kit.TextDim);
                }
                float bx = w - Kit.S(120);
                if (Widgets.Button(new Rect(bx, y + Kit.S(2), Kit.S(26), Kit.S(22)), s.IsFemale ? "F" : "M", null, ButtonKind.Ghost, tooltip: "Switch male/female slot"))
                {
                    cfg.ToggleSlotGender(idx);
                    cfg.SaveToDisk();
                }
                if (Widgets.IconButton(new Rect(bx + Kit.S(28), y + Kit.S(2), Kit.S(22), Kit.S(22)), "arrow-up", "Earlier", enabled: i > 0)) { cfg.MoveSlot(idx, -1); cfg.SaveToDisk(); }
                if (Widgets.IconButton(new Rect(bx + Kit.S(52), y + Kit.S(2), Kit.S(22), Kit.S(22)), "arrow-down", "Later", enabled: i < slots.Count - 1)) { cfg.MoveSlot(idx, 1); cfg.SaveToDisk(); }
                if (Widgets.IconButton(new Rect(bx + Kit.S(78), y + Kit.S(2), Kit.S(22), Kit.S(22)), "x", "Remove")) { cfg.RemoveSlot(idx); cfg.SaveToDisk(); }
                y += Kit.S(28);
            }
            if (Widgets.Button(new Rect(0, y + Kit.S(4), w, rowH), "Remove characters not in the scene", "trash-2", ButtonKind.Ghost))
            {
                cfg.RemoveSlotsNotInScene();
                cfg.SaveToDisk();
            }
            return y + rowH + Kit.S(8);
        }
    }
}
