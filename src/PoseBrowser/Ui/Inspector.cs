using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Right column (spec §5, plugins-tab spec §1): tabs Selection · History (with the stash) · Items · Chars · Plugins. The selection tab adapts
    /// to one pose, several poses or a group; actions live here instead of a button bar.</summary>
    internal sealed partial class Inspector
    {
        private static readonly string[] TabNames = Model.InspectorTabs.Names;
        private static readonly string[] ScrollIds = { "pb_insp_0", "pb_insp_1", "pb_insp_2", "pb_insp_3", "pb_insp_4" };
        private readonly List<Box> _flow = new List<Box>();
        private readonly PoseBrowserNextWindow _w;
        private readonly Dictionary<int, float> _contentH = new Dictionary<int, float>();
        private readonly Dictionary<string, string> _tagInputs = new Dictionary<string, string>();
        private float _viewHeight = 1000f;
        private readonly List<float> _widths = new List<float>();
        private readonly List<string> _tagScratch = new List<string>();

        public Inspector(PoseBrowserNextWindow w)
        {
            _w = w;
            _floatingStash = w.C.Options.StashFloating;
        }

        private PoseBrowserController C => _w.C;

        public void ShowSelection()
        {
            int t = C.Options.InspectorTab;
            if (t == Model.InspectorTabs.Items && C.SelectedPoses.Count == 1) return; // stay on Items for the new pose
            if (t == Model.InspectorTabs.Plugins) return; // keep the Heelz rows in view while trying poses
            C.Options.InspectorTab = Model.InspectorTabs.Selection;
        }

        public void Draw(Rect r)
        {
            float rowH = Kit.T.RowH;
            int tab = Mathf.Clamp(C.Options.InspectorTab, 0, TabNames.Length - 1);
            int nt = Widgets.Tabs(new Rect(r.x, r.y, r.width, rowH), TabNames, tab);
            if (nt != tab)
            {
                C.Options.InspectorTab = nt;
                C.SaveOptions();
            }
            Rect view = new Rect(r.x, r.y + rowH + Kit.S(8), r.width, r.height - rowH - Kit.S(8));
            string id = ScrollIds[nt];
            float ch = _contentH.TryGetValue(nt, out var h) ? h : view.height;
            float scroll = VirtualScroll.Begin(view, id, ch);
            _viewHeight = view.height;
            float w = VirtualScroll.ContentWidth(view, ch);
            float y = -scroll;
            try
            {
                switch (nt)
                {
                    case Model.InspectorTabs.Selection: y = DrawSelection(w, y); break;
                    case Model.InspectorTabs.History: y = DrawHistory(w, DrawStash(w, y, floating: false) + Kit.S(6)); break;
                    case Model.InspectorTabs.Items: y = DrawItems(w, y); break;
                    case Model.InspectorTabs.Chars: y = DrawChars(w, y); break;
                    default: y = DrawPlugins(w, y); break;
                }
            }
            finally
            {
                VirtualScroll.End();
            }
            _contentH[nt] = y + scroll + Kit.S(8);
        }

        // ================================================================ selection

        private float DrawSelection(float w, float y)
        {
            if (C.SelectedGroups.Count == 1 && C.SelectedPoses.Count == 0 && C.Group(C.SelectedGroups.First()) is { } g)
                return DrawGroup(w, y, g);
            var sel = C.SelectedItems();
            if (sel.Count == 1) return DrawSingle(w, y, sel[0]);
            if (sel.Count > 1) return DrawMulti(w, y, sel);
            return DrawNothing(w, y);
        }

        private float DrawNothing(float w, float y)
        {
            Gfx.Text(new Rect(0, y, w, Kit.S(80)),
                "Click a pose to apply it to the characters selected in Studio.\nCtrl/Shift-click or the check box selects several; group cards open with the arrow.",
                Kit.Style(Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            y += Kit.S(84);
            y = Characters(w, y);
            if (C.SelectedGroups.Count > 1)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(20)), C.SelectedGroups.Count + " groups selected", dim: true);
                y += Kit.S(24);
                var ids = C.SelectedGroups.ToList();
                y = TagEditor(w, y, ids.SelectMany(id => C.Group(id)?.Tags ?? new HashSet<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    t => ids.All(id => C.Group(id)?.Tags.Contains(t) == true), (t, add) => C.SetGroupTag(ids, t, add));
                if (Widgets.Button(new Rect(0, y, w, Kit.T.RowH), "Move groups to folder…", "move"))
                    _w.Dialogs.PickFolder("Move groups to", dest => C.MoveGroups(ids, dest, copy: false));
                y += Kit.T.RowH + Kit.S(4);
                if (Widgets.Button(new Rect(0, y, w, Kit.T.RowH), "Copy groups to folder…", "copy"))
                    _w.Dialogs.PickFolder("Copy groups to", dest => C.MoveGroups(ids, dest, copy: true));
                y += Kit.T.RowH + Kit.S(4);
            }
            return y;
        }

        /// <summary>Who the next apply goes to.</summary>
        private float Characters(float w, float y)
        {
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "CHARACTERS IN STUDIO");
            y += Kit.S(22);
            if (C.SelectedChars.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "None selected", dim: true, small: true);
                return y + Kit.S(22);
            }
            foreach (var oci in C.SelectedChars.Take(6))
            {
                Icons.Draw(new Rect(0, y + Kit.S(2), Kit.S(14), Kit.S(14)), "user", Kit.TextDim);
                Widgets.Label(new Rect(Kit.S(20), y, w - Kit.S(20), Kit.S(18)), StudioCharacterSelection.GetDisplayName(oci), small: true);
                y += Kit.S(20);
            }
            if (C.SelectedChars.Count > 6)
            {
                Widgets.Label(new Rect(Kit.S(20), y, w, Kit.S(18)), "+" + (C.SelectedChars.Count - 6) + " more", dim: true, small: true);
                y += Kit.S(20);
            }
            return y + Kit.S(4);
        }

        /// <summary>Smart Capture for these poses: the start dialog, already limited to the selection (HS2/AI);
        /// the old manual frame on KK/KKS.</summary>
        private void CaptureSelection(List<PoseGridItem> items)
        {
            if (!C.SmartCaptureAvailable) { C.CaptureThumbnails(items); return; }
            var idx = items.Select(it => C.IndexOfPath(it.FilePath)).Where(i => i >= 0).ToList();
            foreach (var g in C.SelectedGroups)
                foreach (int m in C.GroupMembers(g))
                    if (!idx.Contains(m)) idx.Add(m);
            _w.Dialogs.ShowSmartCaptureStart(idx, new HashSet<string>(C.SelectedGroups, StringComparer.Ordinal));
        }

        private float Preview(float w, float y, Texture2D? tex, float aspect, bool isGroup)
        {
            if (tex != null && tex.width > 2 && tex.height > 2) aspect = tex.width / (float)tex.height; // real format (groups were fixed 3:2)
            float h = Mathf.Min(w / Mathf.Max(0.25f, aspect), Kit.S(280));
            float iw = h * aspect;
            Rect r = new Rect((w - Mathf.Min(iw, w)) * 0.5f, y, Mathf.Min(iw, w), h);
            if (tex != null) Gfx.Texture(r, tex, Kit.T.RadiusCard, Color.white);
            else
            {
                Gfx.Rect(r, Kit.Placeholder, Kit.T.RadiusCard);
                float s = Kit.S(32);
                Icons.Draw(new Rect(r.center.x - s * 0.5f, r.center.y - s * 0.5f, s, s), isGroup ? "users" : "image", Kit.TextDim * new Color(1, 1, 1, 0.5f));
            }
            return y + h + Kit.S(8);
        }

        private float DrawSingle(float w, float y, PoseGridItem item)
        {
            int idx = C.IndexOfPath(item.FilePath);
            var entry = idx >= 0 ? C.Entries[idx] : null;
            float rowH = Kit.T.RowH;
            y = Preview(w, y, item.IsPng ? _w.Thumbs.Get(item.FilePath) : null, entry != null && entry.IsPng && entry.ThumbWidth > 0 ? entry.Aspect : 1f, false);

            // name + favourite + rename
            Gfx.Text(new Rect(0, y, w - Kit.S(52), Kit.S(22)), Kit.Fit(C.DisplayNameOf(item), Kit.Title, w - Kit.S(52)), Kit.Title, Kit.Text);
            if (Widgets.IconButton(new Rect(w - Kit.S(48), y, Kit.S(22), Kit.S(22)), "star", item.IsFavorite ? "Remove from favourites" : "Add to favourites", item.IsFavorite))
                C.ToggleFavorite(new[] { item });
            if (Widgets.IconButton(new Rect(w - Kit.S(24), y, Kit.S(22), Kit.S(22)), "pencil", "Rename"))
                _w.Dialogs.Prompt("Rename pose", item.DisplayName, "Name", n => C.Rename(item, n, renameFile: false));
            y += Kit.S(24);
            string rel = entry?.RelPath ?? item.FilePath;
            Widgets.Label(new Rect(0, y, w, Kit.S(16)), rel, dim: true, small: true);
            y += Kit.S(18);
            if (!string.IsNullOrEmpty(item.GroupId) && C.Group(item.GroupId!) is { } g)
            {
                Rect gr = new Rect(0, y, w, Kit.S(18));
                Icons.Draw(new Rect(0, y + Kit.S(2), Kit.S(14), Kit.S(14)), "layers", Kit.Accent);
                Widgets.Label(new Rect(Kit.S(18), y, w - Kit.S(18), Kit.S(18)), "In group " + g.Name, small: true);
                if (Widgets.Clicked(gr))
                {
                    C.SelectedPoses.Clear();
                    C.SelectedGroups.Clear();
                    C.SelectedGroups.Add(g.Id);
                }
                y += Kit.S(20);
            }
            y += Kit.S(6);

            if (Widgets.Button(new Rect(0, y, w, rowH + Kit.S(4)), "Apply to selected characters", "play", ButtonKind.Primary, C.SelectedChars.Count > 0, C.SelectedChars.Count == 0 ? "Select a character in Studio first" : null))
                C.ApplyPose(item);
            y += rowH + Kit.S(10);

            y = TagEditor(w, y, item.Tags.ToList(), t => true, (t, add) => C.SetTag(new[] { item }, t, add));
            if (idx >= 0) y = SuggestedChips(w, y, C.SuggestionsFor(idx));

            var actions = new List<(string label, string icon, Action run, string? tip)>
            {
                ("Update", "save", () => UpdateMenu(item), "Overwrite this pose with the first selected character"),
                ("Image", "camera", () => CaptureSelection(new List<PoseGridItem> { item }), "Capture a new thumbnail (Smart Capture)"),
                ("Items", "package", () => { C.Options.InspectorTab = Model.InspectorTabs.Items; }, "Workspace items linked to this pose"),
            };
            y = ActionButtons(w, y, actions);
            y = MoreButton(w, y, new List<MenuItem>
            {
                new MenuItem("Move to folder…", "move", () => _w.Dialogs.PickFolder("Move pose to", d => C.Move(new[] { item }, d))),
                new MenuItem("Copy to folder…", "copy", () => _w.Dialogs.PickFolder("Copy pose to", d => C.Copy(new[] { item }, d))),
                new MenuItem("Duplicate", "copy", () => C.Duplicate(new[] { item })),
                new MenuItem("Rename file to match the name", "pencil", () => C.Rename(item, item.DisplayName, renameFile: true)),
                new MenuItem("Copy path", "clipboard", () => { GUIUtility.systemCopyBuffer = rel; C.Message("Copied " + rel); }),
                new MenuItem("Export (ZIP)…", "upload", () => _w.Dialogs.ExportPoses(new List<PoseGridItem> { item })),
                new MenuItem("Remove from group", "ungroup", () => C.RemoveFromGroup(new[] { item }), !string.IsNullOrEmpty(item.GroupId)),
                MenuItem.Sep(),
                new MenuItem("Delete…", "trash-2", () => _w.Dialogs.Confirm("Delete pose", "Delete \"" + item.DisplayName + "\"? A copy goes to !_AutoBackup first.", "Delete", () => C.Delete(new[] { item })), danger: true)
            });
            return y;
        }

        private void UpdateMenu(PoseGridItem item)
        {
            Vector2 at = Event.current.mousePosition;
            Menus.Open("pb_update", at, new List<MenuItem>
            {
                new MenuItem("Update pose, keep image", "save", () => C.UpdatePose(item, newThumb: false)),
                new MenuItem("Update pose and capture a new image", "camera", () => C.UpdatePose(item, newThumb: true))
            });
        }

        private float DrawMulti(float w, float y, List<PoseGridItem> sel)
        {
            float rowH = Kit.T.RowH;
            Gfx.Text(new Rect(0, y, w, Kit.S(24)), sel.Count + " poses selected", Kit.Title, Kit.Text);
            y += Kit.S(28);
            y = Characters(w, y);
            if (Widgets.Button(new Rect(0, y, w, rowH + Kit.S(4)), "Apply to characters", "users", ButtonKind.Primary, C.SelectedChars.Count > 0,
                    "Distributes the poses over the selected characters using the Chars lists and the Male/Female tags"))
                C.ApplyPosesToCharacters(sel);
            y += rowH + Kit.S(10);
            y = TagEditor(w, y, sel.SelectMany(s => s.Tags).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList(),
                t => sel.All(s => s.Tags.Contains(t)), (t, add) => C.SetTag(sel, t, add));
            y = SuggestedForMany(w, y);
            bool canGroup = sel.Count(s => string.IsNullOrEmpty(s.GroupId)) >= 2;
            var actions = new List<(string, string, Action, string?)>
            {
                ("Group", "group", () => _w.Dialogs.Prompt("Group poses", C.SuggestGroupName(sel), "Group name", n => C.CreateGroup(sel, n)), canGroup ? "Make these poses one group card" : "Needs two or more ungrouped poses"),
                ("Images", "camera", () => CaptureSelection(sel), "Capture thumbnails of the selected poses (Smart Capture)"),
                ("Favourite", "star", () => C.ToggleFavorite(sel), null),
            };
            y = ActionButtons(w, y, actions);
            y = MoreButton(w, y, new List<MenuItem>
            {
                new MenuItem("Move to folder…", "move", () => _w.Dialogs.PickFolder("Move " + sel.Count + " poses to", d => C.Move(sel, d))),
                new MenuItem("Copy to folder…", "copy", () => _w.Dialogs.PickFolder("Copy " + sel.Count + " poses to", d => C.Copy(sel, d))),
                new MenuItem("Duplicate", "copy", () => C.Duplicate(sel)),
                new MenuItem("Export (ZIP)…", "upload", () => _w.Dialogs.ExportPoses(sel)),
                new MenuItem("Remove from groups", "ungroup", () => C.RemoveFromGroup(sel), sel.Any(s => !string.IsNullOrEmpty(s.GroupId))),
                MenuItem.Sep(),
                new MenuItem("Delete " + sel.Count + " poses…", "trash-2", () => _w.Dialogs.Confirm("Delete poses", "Delete " + sel.Count + " pose files? Each is copied to !_AutoBackup first.", "Delete", () => C.Delete(sel)), danger: true)
            });
            return y;
        }

        private float DrawGroup(float w, float y, PoseGroup g)
        {
            float rowH = Kit.T.RowH;
            var members = C.GroupMemberItems(g.Id);
            y = Preview(w, y, _w.Thumbs.GetGroup(g.Id), 1.5f, true);
            Gfx.Text(new Rect(0, y, w - Kit.S(26), Kit.S(22)), Kit.Fit(g.Name, Kit.Title, w - Kit.S(26)), Kit.Title, Kit.Text);
            if (Widgets.IconButton(new Rect(w - Kit.S(24), y, Kit.S(22), Kit.S(22)), "pencil", "Rename group"))
                _w.Dialogs.Prompt("Rename group", g.Name, "Name", n => C.RenameGroup(g.Id, n));
            y += Kit.S(24);
            Widgets.Label(new Rect(0, y, w, Kit.S(16)), members.Count + " poses · " + string.Join(", ", members.Select(m => C.DisplayNameOf(m)).Take(4).ToArray()), dim: true, small: true);
            y += Kit.S(22);
            y = Characters(w, y);
            if (Widgets.Button(new Rect(0, y, w, rowH + Kit.S(4)), "Apply group to characters", "users", ButtonKind.Primary, C.SelectedChars.Count > 0))
                C.ApplyGroup(g.Id);
            y += rowH + Kit.S(10);

            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "LAYOUT");
            y += Kit.S(22);
            var o = C.Options;
            bool np = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Restore saved positions", o.ApplyRelPositions);
            y += Kit.S(22);
            bool nh = Widgets.Toggle(new Rect(Kit.S(16), y, w - Kit.S(16), Kit.S(20)), "Adjust for body height", o.ApplyRelHeights, o.ApplyRelPositions);
            y += Kit.S(22);
            bool ns = Widgets.Toggle(new Rect(Kit.S(16), y, w - Kit.S(16), Kit.S(20)), "Adjust for object scale", o.ApplyRelScales, o.ApplyRelPositions);
            y += Kit.S(22);
            bool nr = Widgets.Toggle(new Rect(Kit.S(16), y, w - Kit.S(16), Kit.S(20)), "No layout: back to own arrangement", o.ApplyRelReturn, o.ApplyRelPositions,
                "A group without saved positions puts the characters back where they stood before a group layout moved them " +
                "(characters you moved yourself since stay where they are)");
            y += Kit.S(24);
            if (np != o.ApplyRelPositions || nh != o.ApplyRelHeights || ns != o.ApplyRelScales || nr != o.ApplyRelReturn)
            {
                o.ApplyRelPositions = np;
                o.ApplyRelHeights = nh;
                o.ApplyRelScales = ns;
                o.ApplyRelReturn = nr;
                C.SaveOptions();
            }
            bool canSave = C.CanSaveGroupPositions(g, out string? why);
            float half = (w - Kit.S(6)) * 0.5f;
            if (Widgets.Button(new Rect(0, y, half, rowH), "Save positions", "save", ButtonKind.Normal, canSave, canSave ? "Store how the characters stand relative to the first pose" : why))
                C.SaveGroupPositions(g);
            if (Widgets.Button(new Rect(half + Kit.S(6), y, half, rowH), "Clear", "x", ButtonKind.Ghost, C.GroupHasLayout(g), "Forget the saved positions"))
                _w.Dialogs.Confirm("Clear positions", "Forget the saved positions of \"" + g.Name + "\"?", "Clear", () => C.ClearGroupPositions(g.Id));
            y += rowH + Kit.S(10);

            y = TagEditor(w, y, g.Tags.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList(), t => true, (t, add) => C.SetGroupTag(new[] { g.Id }, t, add), "GROUP TAGS");
            y = SuggestedChips(w, y, C.SuggestionsForGroup(g.Id));
            bool canCap = C.CanCaptureGroup(g, out string? capWhy);
            var actions = C.SmartCaptureAvailable
                ? new List<(string, string, Action, string?)>
                {
                    ("Capture", "camera", () => _w.Dialogs.ShowSmartCaptureStart(C.GroupMembers(g.Id), new HashSet<string> { g.Id }), "Smart Capture: the group card image plus one image per member"),
                }
                : new List<(string, string, Action, string?)>
                {
                    ("Card image", "camera", () => C.CaptureGroupImage(g), "Apply the group and capture the image shown on the group card"),
                    ("Pose images", "images", () => { if (canCap) C.CaptureMemberThumbnails(g); else C.Message("Cannot capture — " + capWhy); }, canCap ? "One thumbnail per pose; the other characters are shown in plain colour" : capWhy),
                };
            y = ActionButtons(w, y, actions);
            y = MoreButton(w, y, new List<MenuItem>
            {
                new MenuItem("Move group to folder…", "move", () => _w.Dialogs.PickFolder("Move group to", d => C.MoveGroups(new[] { g.Id }, d, copy: false))),
                new MenuItem("Copy group to folder…", "copy", () => _w.Dialogs.PickFolder("Copy group to", d => C.MoveGroups(new[] { g.Id }, d, copy: true))),
                new MenuItem("Export group (ZIP)…", "upload", () => _w.Dialogs.ExportPoses(members)),
                new MenuItem("Select its poses", "square-check", () => { C.SelectedGroups.Clear(); C.SelectedPoses.Clear(); foreach (int i in C.GroupMembers(g.Id)) C.SelectedPoses.Add(i); }),
                MenuItem.Sep(),
                new MenuItem("Ungroup…", "ungroup", () => _w.Dialogs.Confirm("Ungroup", "Dissolve \"" + g.Name + "\"? The pose files stay.", "Ungroup", () => C.Ungroup(g.Id)), danger: true)
            });
            return y;
        }

        // ---------------------------------------------------------------- suggestions (spec §7.2)

        private readonly List<string> _sugLabels = new List<string>();
        private int _manyFor = -1, _manySel;
        private List<KeyValuePair<string, List<Model.Suggest.Suggestion>>> _manyCommon = new List<KeyValuePair<string, List<Model.Suggest.Suggestion>>>();
        private List<string> _manyTips = new List<string>(), _manyLabels = new List<string>();

        /// <summary>Suggested tags of one pose/group: left-click adds, right-click rejects (never suggested again).</summary>
        private float SuggestedChips(float w, float y, IReadOnlyList<Model.Suggest.Suggestion> list)
        {
            if (list.Count == 0) return y;
            float chipH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SUGGESTED");
            y += Kit.S(22);
            _widths.Clear();
            _sugLabels.Clear();
            foreach (var s in list)
            {
                string label = s.Tag + " +";
                _sugLabels.Add(label);
                _widths.Add(Widgets.ChipWidth(label, null));
            }
            FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float h);
            Model.Suggest.Suggestion? accept = null, reject = null;
            for (int i = 0; i < list.Count && i < _flow.Count; i++)
            {
                var s = list[i];
                var rr = new Rect(_flow[i].X, y + _flow[i].Y, _flow[i].W, _flow[i].H);
                var click = Widgets.Chip(rr, _sugLabels[i], null, s.Preselected ? ChipState.Include : ChipState.Neutral,
                    s.UiTip ??= Mathf.RoundToInt(s.Score * 100) + "% · " + string.Join(" · ", s.Reasons) + (s.IsNewTag ? "\n(new tag)" : "") + "\nClick: add · right-click: not this one");
                if (click == ChipClick.Left) accept = s;
                if (click == ChipClick.Right) reject = s;
            }
            if (accept != null) AcceptOne(new[] { accept });
            if (reject != null) C.RejectSuggestion(reject);
            return y + h + Kit.S(8);
        }

        /// <summary>Multi-selection: tags suggested for more than half of the selected poses.</summary>
        private float SuggestedForMany(float w, float y)
        {
            if (C.Suggestions == null || !C.SuggestionsEnabled || C.SelectedPoses.Count < 2) return y;
            int selHash = C.SelectedPoses.Count;
            foreach (int i in C.SelectedPoses) selHash = selHash * 31 + i;
            if (_manyFor != C.SuggestionVersion || _manySel != selHash)
            {
                _manyFor = C.SuggestionVersion;
                _manySel = selHash;
                var byTag = new Dictionary<string, List<Model.Suggest.Suggestion>>(StringComparer.OrdinalIgnoreCase);
                foreach (int i in C.SelectedPoses)
                    foreach (var s in C.SuggestionsFor(i))
                    {
                        if (!byTag.TryGetValue(s.Tag, out var l)) byTag[s.Tag] = l = new List<Model.Suggest.Suggestion>();
                        l.Add(s);
                    }
                _manyCommon = byTag.Where(kv => kv.Value.Count * 2 > C.SelectedPoses.Count).OrderByDescending(kv => kv.Value.Count).ToList();
                _manyTips = _manyCommon.Select(kv => "Suggested for " + kv.Value.Count + " of " + C.SelectedPoses.Count + " — click to add it to those").ToList();
                _manyLabels = _manyCommon.Select(kv => kv.Key + " +").ToList();
            }
            var common = _manyCommon;
            if (common.Count == 0) return y;
            float chipH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SUGGESTED");
            y += Kit.S(22);
            _widths.Clear();
            for (int i = 0; i < common.Count; i++) _widths.Add(Widgets.ChipWidth(_manyLabels[i], common[i].Value.Count));
            FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float h);
            List<Model.Suggest.Suggestion>? accept = null;
            for (int i = 0; i < common.Count && i < _flow.Count; i++)
            {
                var rr = new Rect(_flow[i].X, y + _flow[i].Y, _flow[i].W, _flow[i].H);
                if (Widgets.Chip(rr, _manyLabels[i], common[i].Value.Count, ChipState.Neutral, _manyTips[i]) == ChipClick.Left)
                    accept = common[i].Value;
            }
            if (accept != null) AcceptOne(accept);
            return y + h + Kit.S(8);
        }

        private void AcceptOne(IList<Model.Suggest.Suggestion> list)
        {
            var first = list[0];
            if (first.IsNewTag) _w.Dialogs.ShowNewTag(first.Tag, first.NewTagCategory, (name, cat) => C.AcceptSuggestions(list, new Model.Suggest.Suggestion[0], name, cat));
            else C.AcceptSuggestions(list, new Model.Suggest.Suggestion[0]);
        }

        // ---------------------------------------------------------------- shared pieces

        /// <summary>Tag chips (click = remove / add to all) and an add field with suggestions.</summary>
        private float TagEditor(float w, float y, List<string> tags, Func<string, bool> onAll, Action<string, bool> set, string title = "TAGS", string fieldId = "pb_tag_add")
        {
            string _tagInput = _tagInputs.TryGetValue(fieldId, out var ti) ? ti : "";
            try { return TagEditorBody(w, y, tags, onAll, set, title, fieldId, ref _tagInput); }
            finally { _tagInputs[fieldId] = _tagInput; }
        }

        private float TagEditorBody(float w, float y, List<string> tags, Func<string, bool> onAll, Action<string, bool> set, string title, string fieldId, ref string _tagInput)
        {
            float chipH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), title);
            y += Kit.S(22);
            if (tags.Count > 0)
            {
                _widths.Clear();
                foreach (var t in tags) _widths.Add(Widgets.ChipWidth(t + " ×", null));
                FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float h);
                    var rects = _flow;
                for (int i = 0; i < tags.Count; i++)
                {
                    string t = tags[i];
                    bool all = onAll(t);
                    var rr = new Rect(rects[i].X, y + rects[i].Y, rects[i].W, rects[i].H);
                    var click = Widgets.Chip(rr, all ? t + " ×" : t + " +", null, all ? ChipState.Include : ChipState.Neutral, all ? "Click to remove" : "Only on some — click to add to all");
                    if (click == ChipClick.Left) set(t, !all);
                }
                y += h + Kit.S(6);
            }
            Rect field = new Rect(0, y, w, Kit.T.RowH);
            Event e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == fieldId;
            _tagInput = Widgets.TextField(field, fieldId, _tagInput, "Add tag…", "tag");
            y += Kit.T.RowH + Kit.S(4);
            if (enter && _tagInput.Trim().Length > 0)
            {
                set(_tagInput.Trim(), true);
                _tagInput = "";
                e.Use();
            }
            if (_tagInput.Trim().Length > 0)
            {
                string q = _tagInput.Trim();
                _tagScratch.Clear();
                foreach (var t in C.AllKnownTags())
                {
                    if (t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 && !tags.Contains(t, StringComparer.OrdinalIgnoreCase)) _tagScratch.Add(t);
                    if (_tagScratch.Count >= 12) break;
                }
                if (_tagScratch.Count > 0)
                {
                    _widths.Clear();
                    foreach (var t in _tagScratch) _widths.Add(Widgets.ChipWidth(t, null));
                    FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float h);
                    var rects = _flow;
                    for (int i = 0; i < _tagScratch.Count; i++)
                    {
                        var rr = new Rect(rects[i].X, y + rects[i].Y, rects[i].W, rects[i].H);
                        if (Widgets.Chip(rr, _tagScratch[i], null, ChipState.Neutral, "Add") == ChipClick.Left)
                        {
                            set(_tagScratch[i], true);
                            _tagInput = "";
                            GUI.FocusControl(null);
                        }
                    }
                    y += h + Kit.S(4);
                }
            }
            // reserved for Project 2 (tag suggestions)
            return y + Kit.S(8);
        }

        private float ActionButtons(float w, float y, List<(string label, string icon, Action run, string? tip)> actions)
        {
            float rowH = Kit.T.RowH;
            _widths.Clear();
            foreach (var a in actions) _widths.Add(Mathf.Max(Kit.S(86), Kit.TextWidth(a.label, Kit.Body) + Kit.S(40)));
            // spread buttons evenly per line
            FlowWrap.Layout(_widths, w, rowH, Kit.S(6), _flow, out float h);
            var rects = _flow;
            for (int i = 0; i < actions.Count; i++)
            {
                var b = rects[i];
                float lineW = 0;
                int count = 0;
                for (int k = 0; k < rects.Count; k++)
                    if (Mathf.Approximately(rects[k].Y, b.Y)) { lineW += rects[k].W; count++; }
                float extra = count > 0 ? (w - lineW - (count - 1) * Kit.S(6)) / count : 0;
                int pos = 0;
                for (int k = 0; k < i; k++)
                    if (Mathf.Approximately(rects[k].Y, b.Y)) pos++;
                float x = b.X + pos * extra;
                if (Widgets.Button(new Rect(x, y + b.Y, b.W + extra, rowH), actions[i].label, actions[i].icon, ButtonKind.Normal, tooltip: actions[i].tip))
                    actions[i].run();
            }
            return y + h + Kit.S(6);
        }

        private float MoreButton(float w, float y, List<MenuItem> items)
        {
            Rect r = new Rect(0, y, w, Kit.T.RowH);
            if (Widgets.Button(r, "More actions", "ellipsis", ButtonKind.Ghost))
                Menus.Open("pb_insp_more", new Vector2(r.x, r.yMax), items);
            return y + Kit.T.RowH + Kit.S(6);
        }
    }
}
