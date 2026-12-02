using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Left column (spec §6.1–6.3): search, presets, follow mode, tag categories as chips with hit counts,
    /// image/group/sort controls and the folder tree. Scrolls as a whole.</summary>
    internal sealed class FilterColumn
    {
        private const string ScrollId = "pb_filter_scroll";
        private readonly PoseBrowserNextWindow _w;
        private float _contentH = 400f;
        private readonly HashSet<string> _expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _collapsedCats = new HashSet<string>(StringComparer.Ordinal) { TagCategories.OtherId };
        private FacetIndex? _tagsFor;
        private int _tagsForCatVersion = -1;
        private readonly Dictionary<string, List<string>> _tagsByCat = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly List<float> _widths = new List<float>();
        private static readonly string[] ThumbNames = { "Any", "With image", "No image" };
        private static readonly string[] FollowNames = { "Auto", "Manual" };
        private readonly List<Box> _flow = new List<Box>();
        private string _followFor = "\u0001", _followLabel = "";
        private static readonly string[] GroupNames = { "Any", "Groups", "No groups" };
        private static readonly string[] SortNames = { "Name", "Used", "Changed", "Created" };
        private static readonly SortMode[] SortModes = { SortMode.Name, SortMode.LastUsed, SortMode.Modified, SortMode.Created };

        public FilterColumn(PoseBrowserNextWindow w) => _w = w;

        private PoseBrowserController C => _w.C;

        public void InvalidateFolders() => _rootNode = null;

        public void Draw(Rect r)
        {
            var s = C.Filters.Current;
            float rowH = Kit.T.RowH, gap = Kit.S(8);

            Rect search = new Rect(r.x, r.y, r.width - rowH - Kit.S(4), rowH);
            string next = Widgets.TextField(search, "pb_search", s.Search, "Search name or path…", "search");
            if (next != s.Search)
            {
                s.Search = next;
                C.FilterChanged();
            }
            if (Widgets.IconButton(new Rect(search.xMax + Kit.S(4), r.y, rowH, rowH), "regex", "Regular expression", s.Regex))
            {
                s.Regex = !s.Regex;
                C.FilterChanged();
            }
            float top = r.y + rowH + Kit.S(4);
            if (C.Result.RegexError != null)
            {
                Gfx.Text(new Rect(r.x, top, r.width, Kit.S(16)), Kit.Fit(C.Result.RegexError, Kit.Small, r.width), Kit.Small, Kit.Danger);
                top += Kit.S(18);
            }

            Rect view = new Rect(r.x, top + Kit.S(2), r.width, r.yMax - top - Kit.S(2));
            float scroll = VirtualScroll.Begin(view, ScrollId, _contentH);
            float w = VirtualScroll.ContentWidth(view, _contentH);
            float y = -scroll;
            try
            {
                y = DrawFollow(w, y, s);
                y = DrawPresets(w, y + gap);
                y = DrawCategories(w, y + gap, s);
                y = DrawModes(w, y + gap, s);
                y = DrawFolders(w, y + gap, s);
            }
            finally
            {
                VirtualScroll.End();
            }
            _contentH = y + scroll + Kit.S(8);
        }

        private float DrawFollow(float w, float y, FilterState s)
        {
            float rowH = Kit.S(22);
            string who = C.Filters.ActiveKey.HasValue ? C.Filters.NameOf(C.Filters.ActiveKey.Value) : "";
            if (!ReferenceEquals(who, _followFor))
            {
                _followFor = who;
                _followLabel = "Filter of " + (string.IsNullOrEmpty(who) ? "everyone" : who);
            }
            Widgets.Label(new Rect(0, y, w - Kit.S(110), rowH), _followLabel, dim: true, small: true);
            Rect tabs = new Rect(w - Kit.S(106), y, Kit.S(106), rowH);
            int cur = C.Filters.Mode == FilterFollowMode.Automatic ? 0 : 1;
            int mode = Widgets.Tabs(tabs, FollowNames, cur);
            if (mode != cur) C.SetFollowMode(mode == 0 ? FilterFollowMode.Automatic : FilterFollowMode.Manual);
            if (Kit.Hover(tabs)) Tooltip.Set(tabs, "Auto: clicking a character in Studio switches to its filter. Manual: only the tabs at the top switch.");
            y += rowH + Kit.S(4);
            if (s.HasContentFilters)
            {
                if (Widgets.Button(new Rect(0, y, w, Kit.S(22)), "Clear filters", "circle-x", ButtonKind.Ghost)) C.ClearFilters();
                y += Kit.S(26);
            }
            return y;
        }

        private float DrawPresets(float w, float y)
        {
            float rowH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w - rowH - Kit.S(4), Kit.S(18)), "PRESETS");
            if (Widgets.IconButton(new Rect(w - rowH, y - Kit.S(2), rowH, rowH), "plus", "Save the current filter as a preset"))
                _w.Dialogs.Prompt("Save filter preset", "", "Name", name => C.SavePresetFromCurrent(name));
            y += Kit.S(22);
            var presets = C.Presets;
            if (presets.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(16)), "No presets yet.", dim: true, small: true);
                return y + Kit.S(18);
            }
            _widths.Clear();
            foreach (var p in presets) _widths.Add(Widgets.ChipWidth(p.name, null));
            FlowWrap.Layout(_widths, w, rowH, Kit.S(4), _flow, out float h);
            var rects = _flow;
            for (int i = 0; i < presets.Count; i++)
            {
                var p = presets[i];
                var rr = new Rect(rects[i].X, y + rects[i].Y, rects[i].W, rects[i].H);
                string? tip = null;
                if (Kit.Hover(rr))
                {
                    // built only while hovered (no per-event string work)
                    string tags = string.Join(", ", (p.includeTags ?? new string[0]).Concat((p.excludeTags ?? new string[0]).Select(t => "not " + t)).ToArray());
                    tip = tags.Length > 0 ? tags + "  ·  right-click for options" : "Right-click for options";
                }
                var click = Widgets.Chip(rr, p.name, null, C.PresetMatchesCurrent(p) ? ChipState.Include : ChipState.Neutral, tip);
                if (click == ChipClick.Left) C.ApplyPreset(p);
                else if (click == ChipClick.Right)
                {
                    var pp = p;
                    Menus.Open("pb_preset", new Vector2(rr.x, rr.yMax), new List<MenuItem>
                    {
                        new MenuItem("Update with current filter", "refresh-cw", () => C.SavePresetFromCurrent(pp.name, pp)),
                        new MenuItem("Rename…", "pencil", () => _w.Dialogs.Prompt("Rename preset", pp.name, "Name", n => C.RenamePreset(pp, n))),
                        MenuItem.Sep(),
                        new MenuItem("Delete preset", "trash-2", () => C.DeletePreset(pp), danger: true)
                    });
                }
            }
            return y + h + Kit.S(2);
        }

        private void RebuildTagLists()
        {
            if (ReferenceEquals(_tagsFor, C.Index) && _tagsForCatVersion == C.Categories.Version) return;
            _tagsFor = C.Index;
            _tagsForCatVersion = C.Categories.Version;
            _tagsByCat.Clear();
            foreach (var tag in C.AllKnownTags())
            {
                string cat = C.Categories.CategoryOf(tag);
                if (!_tagsByCat.TryGetValue(cat, out var l)) _tagsByCat[cat] = l = new List<string>();
                l.Add(tag);
            }
        }

        private float DrawCategories(float w, float y, FilterState s)
        {
            RebuildTagLists();
            float chipH = Kit.S(22);
            if (C.SuggestionsEnabled)
            {
                int sn = C.Suggestions?.All.Count ?? 0;
                string label = sn > 0 ? "Suggestions (" + sn.ToString("N0") + ")" : C.SuggestionsBusy ? "Suggestions…" : "Suggestions";
                if (Widgets.Button(new Rect(0, y, w, Kit.T.RowH), label, "sparkles", _w.ReviewMode ? ButtonKind.Primary : ButtonKind.Normal,
                        tooltip: "Review suggested tags, one tag at a time (for the poses in the current view)"))
                    _w.SetReviewMode(!_w.ReviewMode);
                y += Kit.T.RowH + Kit.S(8);
            }
            if (C.SmartCaptureAvailable)
            {
                bool any = C.SmartImageCount > 0;
                float hb = Kit.T.RowH;
                if (Widgets.Button(new Rect(0, y, w - hb - Kit.S(4), Kit.T.RowH), C.SmartButtonLabel, "camera", ButtonKind.Normal, enabled: any && !C.SmartCaptureActive,
                        tooltip: C.SmartTooltip))
                    _w.Dialogs.ShowSmartCaptureStart();
                if (Widgets.IconButton(new Rect(w - hb, y, hb, hb), "circle-help", "How Smart Capture works"))
                    _w.OpenHelp(Model.Help.HelpTopics.Capture);
                y += Kit.T.RowH + Kit.S(8);
            }
            {
                int n = C.Result.UntaggedCountIfToggled;
                float cw = Widgets.ChipWidth("Untagged", n);
                var st = s.IncludeUntagged ? ChipState.Include : n == 0 ? ChipState.Disabled : ChipState.Neutral;
                if (Widgets.Chip(new Rect(0, y, cw, chipH), "Untagged", n, st, "Also show poses that have no tags at all (OR)") == ChipClick.Left)
                {
                    s.IncludeUntagged = !s.IncludeUntagged;
                    C.FilterChanged();
                }
                y += chipH + Kit.S(8);
            }
            foreach (var cat in C.Categories.Categories)
            {
                if (!_tagsByCat.TryGetValue(cat.Id, out var tags) || tags.Count == 0) continue;
                bool open = !_collapsedCats.Contains(cat.Id);
                Rect head = new Rect(0, y, w, Kit.S(18));
                Icons.Draw(new Rect(0, y + Kit.S(3), Kit.S(12), Kit.S(12)), open ? "chevron-down" : "chevron-right", Kit.TextDim);
                int active = 0;
                foreach (var t in tags)
                    if (s.Include.Contains(t) || s.Exclude.Contains(t)) active++;
                Widgets.Section(new Rect(Kit.S(16), y, w - Kit.S(16) - Kit.S(24), Kit.S(18)), cat.Name.ToUpperInvariant() + (active > 0 ? "  · " + active : ""));
                bool all = s.IsCategoryFullyIncluded(tags);
                Rect allR = new Rect(w - Kit.S(20), y - Kit.S(1), Kit.S(20), Kit.S(20));
                if (Widgets.IconButton(allR, all ? "square-check" : "square", all ? "Clear this category" : "Any " + cat.Name.ToLowerInvariant() + " tag (selects all of them as OR)", all))
                {
                    s.SetCategory(C.Categories, tags, include: !all);
                    C.FilterChanged();
                }
                else if (Widgets.Clicked(head))
                {
                    if (open) _collapsedCats.Add(cat.Id);
                    else _collapsedCats.Remove(cat.Id);
                }
                y += Kit.S(22);
                if (!open) continue;
                _widths.Clear();
                foreach (var t in tags) _widths.Add(Widgets.ChipWidth(t, Count(t)));
                FlowWrap.Layout(_widths, w, chipH, Kit.S(4), _flow, out float h);
                var rects = _flow;
                for (int i = 0; i < tags.Count; i++)
                {
                    string tag = tags[i];
                    int count = Count(tag);
                    var state = s.Include.Contains(tag) ? ChipState.Include : s.Exclude.Contains(tag) ? ChipState.Exclude : count == 0 ? ChipState.Disabled : ChipState.Neutral;
                    var rr = new Rect(rects[i].X, y + rects[i].Y, rects[i].W, rects[i].H);
                    var click = Widgets.Chip(rr, tag, count, state, state == ChipState.Exclude ? "Excluded · right-click again to clear" : "Click: must have · right-click: must not have");
                    if (click == ChipClick.Left)
                    {
                        if (!s.Include.Remove(tag)) { s.Include.Add(tag); s.Exclude.Remove(tag); }
                        C.FilterChanged();
                    }
                    else if (click == ChipClick.Right)
                    {
                        if (!s.Exclude.Remove(tag)) { s.Exclude.Add(tag); s.Include.Remove(tag); }
                        C.FilterChanged();
                    }
                }
                y += h + Kit.S(4);
                if (cat.MissingMeansAny)
                {
                    bool show = s.ShowUniversal.Contains(cat.Id);
                    string what = cat.Name.ToLowerInvariant();
                    bool nv = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Include “fits anywhere”", show, tooltip: "Poses without any " + what + " tag fit every " + what + " and are shown with a ∞ mark.");
                    if (nv != show)
                    {
                        if (nv) s.ShowUniversal.Add(cat.Id);
                        else s.ShowUniversal.Remove(cat.Id);
                        C.FilterChanged();
                    }
                    y += Kit.S(22);
                }
                y += Kit.S(4);
            }
            return y;
        }

        private int Count(string tag) => C.Result.CountIfToggled.TryGetValue(tag, out int n) ? n : 0;

        private float DrawModes(float w, float y, FilterState s)
        {
            float rowH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SHOW");
            y += Kit.S(22);
            int th = Widgets.Tabs(new Rect(0, y, w, rowH), ThumbNames, (int)s.Thumbs);
            if (th != (int)s.Thumbs) { s.Thumbs = (TriState)th; C.FilterChanged(); }
            y += rowH + Kit.S(4);
            int gr = Widgets.Tabs(new Rect(0, y, w, rowH), GroupNames, (int)s.Groups);
            if (gr != (int)s.Groups) { s.Groups = (TriState)gr; C.FilterChanged(); }
            y += rowH + Kit.S(4);
            int favs = C.Index?.FavoriteCount ?? 0;
            bool fo = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Favourites only (" + favs + ")", s.FavoritesOnly,
                tooltip: "Only poses you marked with the star (inspector, radial menu or hotkey)");
            if (fo != s.FavoritesOnly) { s.FavoritesOnly = fo; C.FilterChanged(); }
            y += Kit.S(24) + Kit.S(4);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SORT");
            y += Kit.S(22);
            int cur = Array.IndexOf(SortModes, s.Sort);
            int ns = Widgets.Tabs(new Rect(0, y, w - rowH - Kit.S(4), rowH), SortNames, cur);
            if (ns != cur)
            {
                s.Sort = SortModes[ns];
                s.Ascending = s.Sort == SortMode.Name;
                C.FilterChanged();
            }
            if (Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), s.Ascending ? "arrow-up" : "arrow-down", s.Ascending ? "Ascending" : "Descending"))
            {
                s.Ascending = !s.Ascending;
                C.FilterChanged();
            }
            return y + rowH + Kit.S(4);
        }

        // ---------------------------------------------------------------- folders
        // Folder rows are cached (path, rel, name, children) and only rebuilt when the library changes or a folder
        // operation runs — no periodic disk enumeration, no closures per row.

        private sealed class FolderNode
        {
            public string Full = "", Rel = "", Name = "";
            public List<FolderNode> Children = new List<FolderNode>();
        }

        private FolderNode? _rootNode;
        private int _folderLibVersion = -1;

        private FolderNode Root()
        {
            if (_rootNode != null && _folderLibVersion == C.Library.Version) return _rootNode;
            _folderLibVersion = C.Library.Version;
            _rootNode = Build(C.PoseRoot, 0);
            return _rootNode;
        }

        private FolderNode Build(string full, int depth)
        {
            var n = new FolderNode { Full = full, Rel = C.FolderRelOf(full), Name = Path.GetFileName(full) };
            if (depth < 16)
                foreach (var sub in PoseBrowserController.SubfoldersOf(full)) n.Children.Add(Build(sub, depth + 1));
            return n;
        }

        private enum RowClick
        {
            None,
            Select,
            Toggle,
            Menu
        }

        private float DrawFolders(float w, float y, FilterState s)
        {
            float rowH = Kit.S(22);
            Widgets.Section(new Rect(0, y, w - rowH - Kit.S(4), Kit.S(18)), "FOLDERS");
            if (Widgets.IconButton(new Rect(w - rowH, y - Kit.S(2), rowH, rowH), "folder-plus", "New folder in the selected folder"))
            {
                string parent = C.FolderFull(s.Folder);
                _w.Dialogs.Prompt("New folder", "", "Folder name", n => { if (C.CreateFolder(parent, n, out _)) InvalidateFolders(); });
            }
            y += Kit.S(22);
            if (FolderRow(w, y, "All poses", "layers", 0, s.Folder == null, false, false) == RowClick.Select) { s.Folder = null; s.FolderRecursive = true; C.FilterChanged(); }
            y += rowH + Kit.S(1);
            if (FolderRow(w, y, "Root only", "folder", 0, s.Folder == "" && !s.FolderRecursive, false, false) == RowClick.Select) { s.Folder = ""; s.FolderRecursive = false; C.FilterChanged(); }
            y += rowH + Kit.S(1);
            foreach (var child in Root().Children) y = FolderTree(w, y, child, 1, s);
            if (!string.IsNullOrEmpty(s.Folder))
            {
                bool rec = Widgets.Toggle(new Rect(0, y + Kit.S(2), w, Kit.S(20)), "Include subfolders", s.FolderRecursive);
                if (rec != s.FolderRecursive) { s.FolderRecursive = rec; C.FilterChanged(); }
                y += Kit.S(24);
            }
            return y;
        }

        private float FolderTree(float w, float y, FolderNode n, int depth, FilterState s)
        {
            float rowH = Kit.S(22);
            bool selected = !string.IsNullOrEmpty(s.Folder) && string.Equals(s.Folder, n.Rel, StringComparison.OrdinalIgnoreCase);
            bool open = _expanded.Contains(n.Full);
            switch (FolderRow(w, y, C.DisplayFolderName(n.Name), open ? "folder-open" : "folder", depth, selected, n.Children.Count > 0, open))
            {
                case RowClick.Select:
                    s.Folder = n.Rel;
                    s.FolderRecursive = false;
                    C.FilterChanged();
                    break;
                case RowClick.Toggle:
                    if (!_expanded.Remove(n.Full)) _expanded.Add(n.Full);
                    break;
                case RowClick.Menu:
                    FolderMenu(n.Full, new Vector2(Kit.S(12) * depth + Kit.S(20), y + rowH));
                    break;
            }
            y += rowH + Kit.S(1);
            if (open)
                foreach (var c in n.Children) y = FolderTree(w, y, c, depth + 1, s);
            return y;
        }

        private RowClick FolderRow(float w, float y, string label, string icon, int depth, bool selected, bool hasChildren, bool open)
        {
            float rowH = Kit.S(22);
            Rect row = new Rect(0, y, w, rowH);
            float indent = Kit.S(12) * depth;
            if (Event.current.type == EventType.Repaint)
            {
                if (selected) Gfx.Rect(row, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.T.RadiusChip);
                else if (Kit.Hover(row)) Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                if (hasChildren) Icons.Draw(new Rect(indent, y + Kit.S(5), Kit.S(12), Kit.S(12)), open ? "chevron-down" : "chevron-right", Kit.TextDim);
                Icons.Draw(new Rect(indent + Kit.S(14), y + Kit.S(4), Kit.S(14), Kit.S(14)), icon, selected ? Kit.Accent : Kit.TextDim);
                Gfx.Text(new Rect(indent + Kit.S(32), y, w - indent - Kit.S(34), rowH), Kit.Fit(label, Kit.Body, w - indent - Kit.S(34)), Kit.Body, Kit.Text);
            }
            // fixed number of control ids per row (stable across events)
            bool chev = Widgets.Clicked(new Rect(indent, y, Kit.S(14), rowH));
            bool menu = Widgets.Clicked(row, 1);
            bool click = Widgets.Clicked(row);
            if (chev && hasChildren) return RowClick.Toggle;
            if (menu && depth > 0) return RowClick.Menu;
            if (click || chev) return RowClick.Select;
            return RowClick.None;
        }

        private void FolderMenu(string full, Vector2 at)
        {
            string name = Path.GetFileName(full);
            Menus.Open("pb_folder", at, new List<MenuItem>
            {
                new MenuItem("New folder inside…", "folder-plus", () => _w.Dialogs.Prompt("New folder in " + name, "", "Folder name", n => { if (C.CreateFolder(full, n, out _)) InvalidateFolders(); })),
                new MenuItem("Rename…", "pencil", () => _w.Dialogs.Prompt("Rename folder", name, "Folder name", n =>
                {
                    string oldRel = C.FolderRelOf(full);
                    if (!C.RenameFolder(full, n, out string? newFull) || newFull == null) return;
                    InvalidateFolders();
                    C.Filters.RemapFolder(oldRel, C.FolderRelOf(newFull));
                    C.FilterChanged();
                })),
                new MenuItem("Export folder (ZIP)…", "upload", () => _w.Dialogs.ExportBranch(full)),
                MenuItem.Sep(),
                new MenuItem("Delete (empty only)", "trash-2", () => { if (C.DeleteEmptyFolder(full)) InvalidateFolders(); }, danger: true)
            });
        }
    }
}
