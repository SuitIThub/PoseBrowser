using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Justified gallery (spec §6.4): real aspect ratios, group cards that expand into their members,
    /// virtualised drawing (only visible rows), budgeted thumbnails.</summary>
    internal sealed class GalleryView
    {
        private const string ScrollId = "pb_gallery";
        private readonly PoseBrowserNextWindow _w;

        // tile model (rebuilt only when the result, width, zoom or expansion change)
        private readonly List<GalleryTile> _tiles = new List<GalleryTile>();
        private readonly List<string> _groupIds = new List<string>();
        private readonly Dictionary<string, int> _groupKey = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, List<GalleryTile>> _members = new Dictionary<int, List<GalleryTile>>();
        private readonly HashSet<string> _expanded = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<int> _matched = new HashSet<int>();
        private GalleryLayout? _layout;
        private int _builtVersion = -1;
        private float _builtWidth = -1f, _builtRowH = -1f;
        private int _builtExpandHash;
        private readonly List<int> _displayOrder = new List<int>();
        private readonly List<string> _wanted = new List<string>();
        private readonly Dictionary<string, float> _groupAspect = new Dictionary<string, float>(StringComparer.Ordinal);

        private int _lastClickKey = int.MinValue;
        private float _lastClickTime;
        private float _saveZoomAt = -1f;
        private int _barN = -1, _barSel = -1, _barGSel = -1;
        private string _barText = "";
        private int _expandVersion;

        public GalleryView(PoseBrowserNextWindow w) => _w = w;

        private PoseBrowserController C => _w.C;

        public void Invalidate() => _builtVersion = -1;

        private static int GroupTileKey(int ordinal) => -1 - ordinal;

        public void Draw(Rect r)
        {
            var changedGroups = C.TakeGroupImageChanges();
            if (changedGroups != null)
                foreach (var gid in changedGroups) ForgetGroupImage(gid);
            float barH = Kit.T.RowH;
            Rect bar = new Rect(r.x, r.y, r.width, barH);
            Rect view = new Rect(r.x, r.y + barH + Kit.S(6), r.width, r.height - barH - Kit.S(6));
            DrawBar(bar);
            HandleZoom(view);

            if (C.Items.Count == 0)
            {
                Widgets.Empty(view, C.Library.Scanning ? "refresh-cw" : "folder-open",
                    C.Library.Scanning ? "Reading the pose library…" : "No poses found in UserData/studio/pose.");
                return;
            }
            if (C.Result.Matches.Length == 0)
            {
                Widgets.Empty(view, "filter", C.Filters.Current.HasContentFilters ? "No pose matches these filters." : "No poses in this folder.");
                if (C.Filters.Current.HasContentFilters &&
                    Widgets.Button(new Rect(view.center.x - Kit.S(70), view.center.y + Kit.S(44), Kit.S(140), Kit.T.RowH), "Clear filters", "circle-x"))
                    C.ClearFilters();
                return;
            }

            float contentW = VirtualScroll.ContentWidth(view, _layout?.TotalHeight ?? view.height + 1);
            EnsureLayout(contentW);
            var layout = _layout!;
            float scroll = VirtualScroll.Begin(view, ScrollId, layout.TotalHeight);
            try
            {
                var (first, last) = layout.VisibleRows(scroll, view.height, 1);
                RequestThumbs(layout, scroll, view.height);
                for (int ri = first; ri <= last && ri >= 0; ri++)
                {
                    var row = layout.Rows[ri];
                    if (row.IsExpansion && Event.current.type == EventType.Repaint)
                        Gfx.Rect(new Rect(-Kit.S(4), row.Y - scroll - Kit.S(3), contentW + Kit.S(8), row.Height + Kit.S(6)), Kit.Accent * new Color(1, 1, 1, 0.08f), Kit.T.RadiusPanel);
                    for (int k = row.Start; k < row.Start + row.Count; k++)
                    {
                        var t = layout.Tiles[k];
                        Rect tr = new Rect(t.Rect.X, t.Rect.Y - scroll, t.Rect.W, t.Rect.H);
                        if (t.IsGroup) DrawGroupTile(tr, t.Key);
                        else DrawPoseTile(tr, t.Key, t.ExpandedOf >= 0 && !_matched.Contains(t.Key));
                    }
                }
            }
            finally
            {
                VirtualScroll.End();
            }
            if (_saveZoomAt > 0 && Time.realtimeSinceStartup > _saveZoomAt)
            {
                _saveZoomAt = -1f;
                C.SaveOptions();
            }
        }

        private void DrawBar(Rect r)
        {
            int n = C.Result.Matches.Length;
            int sel = C.SelectedPoses.Count, gsel = C.SelectedGroups.Count;
            if (n != _barN || sel != _barSel || gsel != _barGSel)
            {
                _barN = n; _barSel = sel; _barGSel = gsel;
                _barText = n.ToString("N0") + (n == 1 ? " pose" : " poses");
                if (sel > 0) _barText += " · " + sel + " selected";
                if (gsel > 0) _barText += " · " + gsel + (gsel == 1 ? " group" : " groups");
            }
            float s = r.height;
            Rect zin = new Rect(r.xMax - s, r.y, s, s);
            Rect slider = new Rect(zin.x - Kit.S(90), r.y, Kit.S(86), s);
            Rect zout = new Rect(slider.x - s - Kit.S(2), r.y, s, s);
            var o = C.Options;
            if (Widgets.IconButton(zout, "zoom-out", "Smaller")) SetZoom(o.RowHeight - 30);
            float nv = Widgets.Slider(slider, o.RowHeight, 60, 400);
            if (!Mathf.Approximately(nv, o.RowHeight)) SetZoom(nv);
            if (Widgets.IconButton(zin, "zoom-in", "Larger")) SetZoom(o.RowHeight + 30);
            Rect nextR = new Rect(zout.x - s - Kit.S(10), r.y, s, s);
            Rect prevR = new Rect(nextR.x - s - Kit.S(2), r.y, s, s);
            if (Widgets.IconButton(prevR, "chevron-left", "Previous pose (applies it)")) Step(-1);
            if (Widgets.IconButton(nextR, "chevron-right", "Next pose (applies it)")) Step(1);
            Rect noneR = new Rect(prevR.x - s - Kit.S(10), r.y, s, s);
            Rect invR = new Rect(noneR.x - s - Kit.S(2), r.y, s, s);
            Rect allR = new Rect(invR.x - s - Kit.S(2), r.y, s, s);
            if (Widgets.IconButton(allR, "check-check", "Select all shown poses and groups")) SelectAllShown();
            if (Widgets.IconButton(invR, "flip-horizontal-2", "Invert the selection (of what is shown)")) InvertSelection();
            if (Widgets.IconButton(noneR, "square-dashed", "Select none", enabled: sel + gsel > 0)) SelectNone();
            Rect saveR = new Rect(allR.x - s - Kit.S(10), r.y, s, s);
            if (Widgets.IconButton(saveR, "save", "Save the selected character's pose as a new pose in this folder"))
                _w.Dialogs.ShowSavePose();
            Widgets.Label(new Rect(r.x, r.y, Mathf.Max(0f, saveR.x - Kit.S(8) - r.x), r.height), _barText, dim: true);
        }

        // ---------------------------------------------------------------- mass selection (shown single poses + group cards)

        private IEnumerable<int> ShownPoses()
        {
            EnsureTilesCurrent();
            return _tiles.Where(t => !t.IsGroup).Select(t => t.Key);
        }

        private void EnsureTilesCurrent()
        {
            if (_builtVersion != C.ViewVersion) { RebuildTiles(); _builtVersion = C.ViewVersion; _layout = null; }
        }

        internal void SelectAllShown()
        {
            var (p, g) = Model.SelectionOps.All(ShownPoses(), _groupIds);
            ApplySelection(p, g);
        }

        internal void InvertSelection()
        {
            var (p, g) = Model.SelectionOps.Invert(ShownPoses(), _groupIds, C.SelectedPoses, C.SelectedGroups);
            ApplySelection(p, g);
        }

        internal void SelectNone() => ApplySelection(new HashSet<int>(), new HashSet<string>());

        private void ApplySelection(HashSet<int> poses, HashSet<string> groups)
        {
            C.SelectedPoses.Clear();
            C.SelectedPoses.UnionWith(poses);
            C.SelectedGroups.Clear();
            C.SelectedGroups.UnionWith(groups);
            C.AnchorPose = poses.Count == 1 ? poses.First() : -1;
            _w.InspectorView.ShowSelection();
        }

        private void HandleZoom(Rect view)
        {
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && e.control && view.Contains(e.mousePosition) && !Menus.BlocksPointer())
            {
                SetZoom(C.Options.RowHeight - e.delta.y * 8f);
                e.Use();
            }
        }

        private void SetZoom(float h)
        {
            C.Options.RowHeight = Mathf.Clamp(h, 60, 400);
            _saveZoomAt = Time.realtimeSinceStartup + 1f;
        }

        // ---------------------------------------------------------------- model

        private void EnsureLayout(float width)
        {
            float rowH = Kit.S(C.Options.RowHeight);
            int expandHash = _expandVersion;
            if (_layout != null && _builtVersion == C.ViewVersion && Mathf.Abs(_builtWidth - width) < 0.5f && Mathf.Approximately(_builtRowH, rowH) && _builtExpandHash == expandHash) return;
            if (_builtVersion != C.ViewVersion) RebuildTiles();
            _builtVersion = C.ViewVersion;
            _builtWidth = width;
            _builtRowH = rowH;
            _builtExpandHash = expandHash;
            var expandedKeys = _expanded.Where(_groupKey.ContainsKey).Select(g => _groupKey[g]).ToList();
            _layout = JustifiedRows.Build(_tiles, width, rowH, Kit.T.Gap, expandedKeys, k => _members.TryGetValue(k, out var m) ? m : new List<GalleryTile>());
            _displayOrder.Clear();
            foreach (var t in _layout.Tiles)
                if (!t.IsGroup) _displayOrder.Add(t.Key);
        }

        private void RebuildTiles()
        {
            _tiles.Clear();
            _groupIds.Clear();
            _groupKey.Clear();
            _members.Clear();
            _matched.Clear();
            foreach (int i in C.Result.Matches) _matched.Add(i);
            foreach (int i in C.Result.Matches)
            {
                var item = C.Items[i];
                string? gid = item.GroupId;
                if (!string.IsNullOrEmpty(gid) && C.Group(gid!) != null)
                {
                    if (_groupKey.ContainsKey(gid!)) continue;
                    int key = GroupTileKey(_groupIds.Count);
                    _groupKey[gid!] = key;
                    _groupIds.Add(gid!);
                    var members = C.GroupMembers(gid!);
                    _members[key] = members.Select(m => new GalleryTile(m, PoseAspect(m), false, key)).ToList();
                    _tiles.Add(new GalleryTile(key, GroupAspect(gid!, members.Count), true));
                    continue;
                }
                _tiles.Add(new GalleryTile(i, PoseAspect(i), false));
            }
            if (_expanded.RemoveWhere(g => !_groupKey.ContainsKey(g)) > 0) _expandVersion++;
        }

        private float PoseAspect(int i)
        {
            var e = C.Entries[i];
            return e.IsPng && e.ThumbWidth > 0 && e.ThumbHeight > 0 ? e.Aspect : 1f;
        }

        private float GroupAspect(string gid, int memberCount)
        {
            if (_groupAspect.TryGetValue(gid, out float a)) return a;
            a = memberCount >= 3 ? 1.6f : 1.33f;
            string p = PoseBrowserController.GroupThumbPath(gid);
            if (File.Exists(p))
            {
                try
                {
                    using var fs = File.OpenRead(p);
                    var b = new byte[24];
                    if (fs.Read(b, 0, 24) == 24)
                    {
                        int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                        int h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                        if (w > 0 && h > 0) a = w / (float)h;
                    }
                }
                catch (Exception) { }
            }
            _groupAspect[gid] = a;
            return a;
        }

        public void ForgetGroupImage(string gid)
        {
            _groupAspect.Remove(gid);
            Invalidate();
        }

        private void RequestThumbs(GalleryLayout layout, float scroll, float viewH)
        {
            if (Event.current.type != EventType.Repaint) return;
            _wanted.Clear();
            var (first, last) = layout.VisibleRows(scroll, viewH * 3f, 0);
            for (int ri = first; ri <= last && ri >= 0; ri++)
            {
                var row = layout.Rows[ri];
                for (int k = row.Start; k < row.Start + row.Count; k++)
                {
                    var t = layout.Tiles[k];
                    if (t.IsGroup)
                    {
                        int ord = -1 - t.Key;
                        if (ord >= 0 && ord < _groupIds.Count) _wanted.Add(ThumbnailCache.GroupKey(_groupIds[ord]));
                    }
                    else if (C.Entries[t.Key].IsPng) _wanted.Add(C.Items[t.Key].FilePath);
                }
            }
            _w.Thumbs.Request(_wanted);
        }

        // ---------------------------------------------------------------- tiles

        private void DrawPoseTile(Rect r, int i, bool dimmed)
        {
            var item = C.Items[i];
            bool selected = C.SelectedPoses.Contains(i);
            bool hover = Kit.Hover(r);
            var t = Kit.T;
            if (Event.current.type == EventType.Repaint)
            {
                float a = dimmed ? 0.45f : 1f;
                Rect img = t.CaptionOverlay ? r : new Rect(r.x, r.y, r.width, Mathf.Max(0, r.height - Kit.S(20)));
                Gfx.Rect(r, (hover ? Kit.CardHover : Kit.CardBg) * new Color(1, 1, 1, a), t.RadiusCard);
                var tex = item.IsPng ? _w.Thumbs.Get(item.FilePath) : null;
                if (tex != null) Gfx.Texture(img, tex, t.RadiusCard, new Color(1, 1, 1, a));
                else Placeholder(img, item.IsPng && !_w.Thumbs.Failed(item.FilePath));
                Caption(r, C.DisplayNameOf(item), a);
                float b = Kit.S(18);
                if (C.Result.IsUniversal(i))
                {
                    Rect u = new Rect(r.x + Kit.S(5), r.y + Kit.S(5), b + Kit.S(4), b);
                    Gfx.Rect(u, new Color(0, 0, 0, 0.55f), Kit.S(9));
                    Gfx.Text(u, "∞", Kit.Style(t.FontSize, true, TextAnchor.MiddleCenter), Kit.Accent);
                }
                if (item.IsFavorite) Icons.Draw(new Rect(r.xMax - b - Kit.S(5), r.y + Kit.S(5), b, b), "star", Kit.Accent);
                if (selected) Selection(r);
                if (hover || selected) CheckBox(r, selected);
            }
            if (hover)
                Tooltip.Set(r, C.DisplayNameOf(item) + (C.OriginalNameIfTranslated(item) is string orig ? "\n" + orig : "") + (item.Tags.Count > 0 ? "\n" + string.Join(" · ", item.Tags.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()) : "") + (dimmed ? "\n(does not match the filter)" : ""));
            HandlePoseInput(r, i);
        }

        private void DrawGroupTile(Rect r, int key)
        {
            int ord = -1 - key;
            if (ord < 0 || ord >= _groupIds.Count) return;
            string gid = _groupIds[ord];
            var g = C.Group(gid);
            if (g == null) return;
            bool selected = C.SelectedGroups.Contains(gid);
            bool expanded = _expanded.Contains(gid);
            bool hover = Kit.Hover(r);
            var t = Kit.T;
            int count = _members.TryGetValue(key, out var m) ? m.Count : 0;
            Rect chevron = new Rect(r.xMax - Kit.S(30), r.yMax - Kit.S(30), Kit.S(26), Kit.S(26));
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(r, hover ? Kit.CardHover : Kit.CardBg, t.RadiusCard);
                Rect img = t.CaptionOverlay ? r : new Rect(r.x, r.y, r.width, Mathf.Max(0, r.height - Kit.S(20)));
                var tex = _w.Thumbs.GetGroup(gid);
                if (tex != null) Gfx.Texture(img, tex, t.RadiusCard, Color.white);
                else GroupPlaceholder(img, key);
                Caption(r, g.Name, 1f);
                // badge
                string badge = count.ToString();
                float bw = Kit.TextWidth(badge, Kit.Small) + Kit.S(28);
                Rect br = new Rect(r.xMax - bw - Kit.S(5), r.y + Kit.S(5), bw, Kit.S(20));
                Gfx.Rect(br, Kit.Accent, Kit.S(10));
                Icons.Draw(new Rect(br.x + Kit.S(5), br.y + Kit.S(3), Kit.S(14), Kit.S(14)), "layers", Kit.AccentText);
                Gfx.Text(new Rect(br.x + Kit.S(21), br.y, bw - Kit.S(24), br.height), badge, Kit.Style(t.FontSizeSmall, true), Kit.AccentText);
                if (C.Group(gid) is { } gg && C.GroupHasLayout(gg))
                    Icons.Draw(new Rect(r.x + Kit.S(6), r.y + Kit.S(6), Kit.S(16), Kit.S(16)), "users", Kit.Text * new Color(1, 1, 1, 0.85f));
                Gfx.Outline(r, Kit.Accent * new Color(1, 1, 1, expanded ? 0.9f : 0.35f), t.RadiusCard, Mathf.Max(1f, Kit.S(expanded ? 2 : 1)));
                if (selected) Selection(r);
                Gfx.Rect(chevron, new Color(0, 0, 0, 0.55f), Kit.S(13));
                Icons.Draw(Kit.Sq(chevron, Kit.S(16)), expanded ? "chevron-up" : "chevron-down", Color.white);
            }
            if (hover) Tooltip.Set(r, g.Name + " · " + count + " poses" + (g.Tags.Count > 0 ? "\n" + string.Join(" · ", g.Tags.ToArray()) : "") + "\nClick: select · double-click: apply to the characters · arrow: show poses");
            if (Widgets.Clicked(chevron))
            {
                if (!_expanded.Remove(gid)) _expanded.Add(gid);
                _expandVersion++;
                return;
            }
            if (Widgets.Clicked(r, 1))
            {
                C.ApplyGroup(gid);
                return;
            }
            if (Widgets.Clicked(r))
            {
                bool dbl = _lastClickKey == key && Time.realtimeSinceStartup - _lastClickTime < 0.35f;
                _lastClickKey = key;
                _lastClickTime = Time.realtimeSinceStartup;
                if (Event.current.control)
                {
                    if (!C.SelectedGroups.Remove(gid)) C.SelectedGroups.Add(gid);
                }
                else
                {
                    C.SelectedPoses.Clear();
                    C.SelectedGroups.Clear();
                    C.SelectedGroups.Add(gid);
                }
                _w.InspectorView.ShowSelection();
                if (dbl) C.ApplyGroup(gid);
            }
        }

        private void HandlePoseInput(Rect r, int i)
        {
            float b = Kit.S(18);
            Rect check = new Rect(r.x + Kit.S(5), r.yMax - b - Kit.S(5) - (Kit.T.CaptionOverlay ? Kit.S(18) : Kit.S(20)), b, b);
            if (Widgets.Clicked(check))
            {
                Toggle(i);
                return;
            }
            if (Widgets.Clicked(r, 1))
            {
                C.ApplyPose(C.Items[i]);
                return;
            }
            if (!Widgets.Clicked(r)) return;
            Event e = Event.current;
            if (e.control)
            {
                Toggle(i);
            }
            else if (e.shift && C.AnchorPose >= 0)
            {
                int a = _displayOrder.IndexOf(C.AnchorPose), z = _displayOrder.IndexOf(i);
                if (a >= 0 && z >= 0)
                    for (int k = Math.Min(a, z); k <= Math.Max(a, z); k++) C.SelectedPoses.Add(_displayOrder[k]);
            }
            else
            {
                C.SelectedPoses.Clear();
                C.SelectedGroups.Clear();
                C.SelectedPoses.Add(i);
                C.AnchorPose = i;
                C.ApplyPose(C.Items[i]);
            }
            _w.InspectorView.ShowSelection();
        }

        private void Toggle(int i)
        {
            C.SelectedGroups.Clear();
            if (!C.SelectedPoses.Remove(i)) C.SelectedPoses.Add(i);
            C.AnchorPose = i;
            _w.InspectorView.ShowSelection();
        }

        /// <summary>Next/previous pose in display order (hotkeys, gallery bar, radial menu); <paramref name="apply"/> puts it
        /// on the selected characters, otherwise it is only selected.</summary>
        public void Step(int delta, bool apply = true)
        {
            RefreshOrderIfStale();
            if (_displayOrder.Count == 0) return;
            int at = C.AnchorPose >= 0 ? _displayOrder.IndexOf(C.AnchorPose) : -1;
            int next = at < 0 ? (delta > 0 ? 0 : _displayOrder.Count - 1) : Mathf.Clamp(at + delta, 0, _displayOrder.Count - 1);
            GoTo(_displayOrder[next], apply);
        }

        private readonly System.Random _random = new System.Random();

        /// <summary>A random pose of the current view (never the current one twice in a row), applied.</summary>
        public void StepRandom()
        {
            RefreshOrderIfStale();
            if (_displayOrder.Count == 0) return;
            int i = _displayOrder[_random.Next(_displayOrder.Count)];
            if (_displayOrder.Count > 1)
                while (i == C.AnchorPose) i = _displayOrder[_random.Next(_displayOrder.Count)];
            GoTo(i, true);
        }

        /// <summary>The order is built while drawing; while minimized (or after a library change) rebuild it first so the
        /// indices still point at the right poses.</summary>
        private void RefreshOrderIfStale()
        {
            if (_layout != null && _builtVersion == C.ViewVersion) return;
            EnsureLayout(_builtWidth > 0 ? _builtWidth : Kit.S(800));
        }

        private void GoTo(int i, bool apply)
        {
            C.SelectedPoses.Clear();
            C.SelectedGroups.Clear();
            C.SelectedPoses.Add(i);
            C.AnchorPose = i;
            _w.InspectorView.ShowSelection();
            if (apply) C.ApplyPose(C.Items[i]);
            if (_layout != null && _layout.TryGetRect(i, out var rect))
            {
                float y = VirtualScroll.Get(ScrollId);
                if (rect.Y < y) VirtualScroll.Set(ScrollId, rect.Y - Kit.S(8));
                else if (rect.YMax > y + _builtRowH * 3) VirtualScroll.Set(ScrollId, rect.YMax - _builtRowH * 3);
            }
        }

        // ---------------------------------------------------------------- pieces

        private void Placeholder(Rect r, bool loading)
        {
            Gfx.Rect(r, Kit.Placeholder, Kit.T.RadiusCard);
            float s = Mathf.Min(Kit.S(28), r.height * 0.35f);
            Icons.Draw(new Rect(r.center.x - s * 0.5f, r.center.y - s * 0.6f, s, s), loading ? "image" : "user", Kit.TextDim * new Color(1, 1, 1, loading ? 0.35f : 0.5f));
        }

        private void GroupPlaceholder(Rect r, int key)
        {
            Gfx.Rect(r, Kit.Placeholder, Kit.T.RadiusCard);
            int n = _members.TryGetValue(key, out var m) ? Math.Min(3, m.Count) : 2;
            float s = Mathf.Min(Kit.S(26), r.height * 0.32f);
            float total = n * s + (n - 1) * Kit.S(4);
            for (int k = 0; k < n; k++)
                Icons.Draw(new Rect(r.center.x - total * 0.5f + k * (s + Kit.S(4)), r.center.y - s * 0.6f, s, s), "user", Kit.TextDim * new Color(1, 1, 1, 0.5f));
        }

        private void Caption(Rect r, string name, float alpha)
        {
            var t = Kit.T;
            GUIStyle st = Kit.Small;
            if (t.CaptionOverlay)
            {
                Rect band = new Rect(r.x, r.yMax - Kit.S(20), r.width, Kit.S(20));
                Gfx.Rect(band, new Color(0, 0, 0, 0.55f * alpha), Mathf.Min(t.RadiusCard, Kit.S(3)));
                Gfx.Text(new Rect(band.x + Kit.S(6), band.y, band.width - Kit.S(12), band.height), Kit.Fit(name, st, band.width - Kit.S(12)), st, new Color(1, 1, 1, 0.92f * alpha));
            }
            else
            {
                Rect line = new Rect(r.x + Kit.S(6), r.yMax - Kit.S(20), r.width - Kit.S(12), Kit.S(20));
                Gfx.Text(line, Kit.Fit(name, st, line.width), st, Kit.Text * new Color(1, 1, 1, alpha));
            }
        }

        private void Selection(Rect r)
        {
            var t = Kit.T;
            if (t.SelectionGlow) Gfx.Outline(new Rect(r.x - Kit.S(3), r.y - Kit.S(3), r.width + Kit.S(6), r.height + Kit.S(6)), Kit.Accent * new Color(1, 1, 1, 0.35f), t.RadiusCard + Kit.S(3), Kit.S(3));
            Gfx.Outline(r, Kit.Accent, t.RadiusCard, Kit.S(2));
        }

        private void CheckBox(Rect r, bool on)
        {
            float b = Kit.S(18);
            Rect box = new Rect(r.x + Kit.S(5), r.yMax - b - Kit.S(5) - (Kit.T.CaptionOverlay ? Kit.S(18) : Kit.S(20)), b, b);
            Gfx.Rect(box, on ? Kit.Accent : new Color(0, 0, 0, 0.55f), Kit.S(4));
            if (on) Icons.Draw(Kit.Sq(box, b * 0.8f), "check", Kit.AccentText);
            else Gfx.Outline(box, new Color(1, 1, 1, 0.7f), Kit.S(4), Mathf.Max(1f, Kit.S(1)));
        }
    }
}
