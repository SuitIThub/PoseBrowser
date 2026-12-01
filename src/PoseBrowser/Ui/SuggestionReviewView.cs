using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Tag-by-tag review of suggestions (spec §7.1): one tag at a time, its poses/groups as a thumbnail grid,
    /// all pre-selected ones checked; a click toggles a tile; Apply tags the checked ones and remembers the others as
    /// rejected. Scope = the current filter result. Replaces the gallery while open.</summary>
    internal sealed class SuggestionReviewView
    {
        private const string ScrollId = "pb_review";
        private readonly PoseBrowserNextWindow _w;

        // scope + bucket cache (rebuilt when suggestions, the view or the chosen bucket change)
        private int _builtSugVersion = -1, _builtViewVersion = -1;
        private readonly List<TagBucket> _buckets = new List<TagBucket>();
        private readonly List<List<Suggestion>> _scoped = new List<List<Suggestion>>();
        private string? _tag;
        private int _bucketIndex;

        private readonly List<GalleryTile> _tiles = new List<GalleryTile>();
        private GalleryLayout? _layout;
        private float _layoutW = -1, _layoutH = -1;
        private int _layoutFor = -1;
        private readonly HashSet<Suggestion> _unchecked = new HashSet<Suggestion>();
        private readonly HashSet<Suggestion> _checked = new HashSet<Suggestion>();
        private readonly List<string> _wanted = new List<string>();
        private string _headText = "", _reasonText = "";
        private int _headFor = -1;
        private static readonly IReadOnlyList<GalleryTile> NoMembers = new List<GalleryTile>();

        public SuggestionReviewView(PoseBrowserNextWindow w) => _w = w;

        private PoseBrowserController C => _w.C;

        public int BucketCount
        {
            get
            {
                EnsureBuckets();
                return _buckets.Count;
            }
        }

        public void Draw(Rect r)
        {
            EnsureBuckets();
            float rowH = Kit.T.RowH;
            Rect head = new Rect(r.x, r.y, r.width, rowH);
            Rect reason = new Rect(r.x, r.y + rowH + Kit.S(4), r.width, Kit.S(18));
            Rect view = new Rect(r.x, reason.yMax + Kit.S(6), r.width, r.yMax - reason.yMax - Kit.S(6));

            if (Widgets.IconButton(new Rect(head.x, head.y, rowH, rowH), "x", "Close suggestions"))
            {
                _w.ReviewMode = false;
                return;
            }
            if (_buckets.Count == 0)
            {
                Widgets.Label(new Rect(head.x + rowH + Kit.S(8), head.y, head.width - rowH, rowH), "Tag suggestions", dim: true);
                bool busy = C.SuggestionsBusy || C.Suggestions == null;
                Widgets.Empty(view, busy ? "refresh-cw" : "sparkles",
                    !C.SuggestionsEnabled ? "Suggestions are turned off in the settings." :
                    busy ? "Looking for tag suggestions…" : "No suggestions for the poses in this view.");
                return;
            }
            _bucketIndex = Mathf.Clamp(_bucketIndex, 0, _buckets.Count - 1);
            var bucket = _buckets[_bucketIndex];
            var items = _scoped[_bucketIndex];
            if (!string.Equals(_tag, bucket.Tag, StringComparison.OrdinalIgnoreCase)) SelectBucket(_bucketIndex);

            // header: [x] ‹ Tag [New] · n  › [all tags ▾]          [Apply (k)]
            float x = head.x + rowH + Kit.S(6);
            if (Widgets.IconButton(new Rect(x, head.y, rowH, rowH), "chevron-left", "Previous tag", enabled: _bucketIndex > 0)) SelectBucket(_bucketIndex - 1);
            x += rowH + Kit.S(2);
            int selCount = items.Count(IsChecked);
            float applyW = Kit.S(130);
            Rect apply = new Rect(head.xMax - applyW, head.y, applyW, rowH);
            Rect next = new Rect(apply.x - rowH - Kit.S(10), head.y, rowH, rowH);
            Rect pick = new Rect(next.x - rowH - Kit.S(2), head.y, rowH, rowH);
            if (_headFor != (_bucketIndex * 397 ^ items.Count * 31 ^ selCount))
            {
                _headFor = _bucketIndex * 397 ^ items.Count * 31 ^ selCount;
                _headText = bucket.Tag + (bucket.IsNewTag ? "  · new tag" : "") + "  ·  " + items.Count + (items.Count == 1 ? " suggestion" : " suggestions");
                _reasonText = items.Count > 0 ? "Why: " + string.Join(" · ", items[0].Reasons) + "   —   click a tile to uncheck it" : "";
            }
            Gfx.Text(new Rect(x, head.y, pick.x - x - Kit.S(6), rowH), Kit.Fit(_headText, Kit.Title, pick.x - x - Kit.S(6)), Kit.Title, bucket.IsNewTag ? Kit.Accent : Kit.Text);
            if (Widgets.IconButton(pick, "tags", "All suggested tags"))
                Menus.Toggle("pb_review_tags", new Vector2(pick.x, pick.yMax + Kit.S(4)), _buckets.Select((b, i) =>
                    new MenuItem(b.Tag + (b.IsNewTag ? " (new)" : "") + " · " + _scoped[i].Count, b.IsNewTag ? "sparkles" : "tag", () => SelectBucket(i))).ToList());
            if (Widgets.IconButton(next, "chevron-right", "Next tag", enabled: _bucketIndex < _buckets.Count - 1)) SelectBucket(_bucketIndex + 1);
            if (Widgets.Button(apply, selCount > 0 ? "Apply (" + selCount + ")" : "Not this tag", selCount > 0 ? "check" : "x",
                    selCount > 0 ? ButtonKind.Primary : ButtonKind.Normal, enabled: items.Count > 0,
                    tooltip: selCount > 0 ? "Tag the checked ones; the unchecked ones are not suggested again" : "None checked: reject this tag for all of them"))
                Apply(bucket, items);

            Widgets.Label(reason, _reasonText, dim: true, small: true);

            DrawGrid(view, items);
        }

        private bool IsChecked(Suggestion s) => s.Preselected ? !_unchecked.Contains(s) : _checked.Contains(s);

        private void Toggle(Suggestion s)
        {
            if (s.Preselected)
            {
                if (!_unchecked.Remove(s)) _unchecked.Add(s);
            }
            else if (!_checked.Remove(s)) _checked.Add(s);
            _headFor = -1;
        }

        private void SelectBucket(int i)
        {
            if (i < 0 || i >= _buckets.Count) return;
            _bucketIndex = i;
            _tag = _buckets[i].Tag;
            _unchecked.Clear();
            _checked.Clear();
            _layoutFor = -1;
            _headFor = -1;
            VirtualScroll.Set(ScrollId, 0);
        }

        private void Apply(TagBucket bucket, List<Suggestion> items)
        {
            var accept = items.Where(IsChecked).ToList();
            var reject = items.Where(s => !IsChecked(s)).ToList();
            int keep = _bucketIndex;
            void Done()
            {
                _tag = null; // the bucket disappears; stay at the same position → next tag
                _bucketIndex = keep;
                _builtSugVersion = -1;
            }
            if (bucket.IsNewTag && accept.Count > 0)
                _w.Dialogs.ShowNewTag(bucket.Tag, bucket.Category, (name, cat) =>
                {
                    C.AcceptSuggestions(accept, reject, name, cat);
                    Done();
                });
            else
            {
                C.AcceptSuggestions(accept, reject);
                Done();
            }
        }

        // ---------------------------------------------------------------- buckets in scope

        private void EnsureBuckets()
        {
            if (_builtSugVersion == C.SuggestionVersion && _builtViewVersion == C.ViewVersion) return;
            _builtSugVersion = C.SuggestionVersion;
            _builtViewVersion = C.ViewVersion;
            _buckets.Clear();
            _scoped.Clear();
            var set = C.Suggestions;
            if (set == null) return;
            var poses = new HashSet<int>(C.Result.Matches);
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (int i in C.Result.Matches)
                if (C.Items[i].GroupId is string g) groups.Add(g);
            foreach (var b in set.ByTag)
            {
                var inScope = b.Items.Where(s => s.Target == SuggestTarget.Pose ? poses.Contains(s.PoseIndex) : s.GroupId != null && groups.Contains(s.GroupId)).ToList();
                if (inScope.Count == 0) continue;
                _buckets.Add(b);
                _scoped.Add(inScope);
            }
            int found = _tag == null ? -1 : _buckets.FindIndex(b => string.Equals(b.Tag, _tag, StringComparison.OrdinalIgnoreCase));
            if (found >= 0) _bucketIndex = found;
            else
            {
                _bucketIndex = Mathf.Clamp(_bucketIndex, 0, Math.Max(0, _buckets.Count - 1));
                _tag = null;
            }
            _layoutFor = -1;
        }

        // ---------------------------------------------------------------- grid

        private void DrawGrid(Rect view, List<Suggestion> items)
        {
            float contentW = VirtualScroll.ContentWidth(view, _layout?.TotalHeight ?? view.height + 1);
            float rowH = Kit.S(C.Options.RowHeight);
            int key = _bucketIndex * 7919 + items.Count;
            if (_layout == null || _layoutFor != key || Mathf.Abs(_layoutW - contentW) > 0.5f || !Mathf.Approximately(_layoutH, rowH))
            {
                _tiles.Clear();
                for (int i = 0; i < items.Count; i++) _tiles.Add(new GalleryTile(i, Aspect(items[i]), false));
                _layout = JustifiedRows.Build(_tiles, contentW, rowH, Kit.T.Gap, new int[0], _ => NoMembers);
                _layoutFor = key;
                _layoutW = contentW;
                _layoutH = rowH;
            }
            var layout = _layout;
            float scroll = VirtualScroll.Begin(view, ScrollId, layout.TotalHeight);
            try
            {
                var (first, last) = layout.VisibleRows(scroll, view.height, 1);
                RequestThumbs(layout, items, scroll, view.height);
                for (int ri = first; ri <= last && ri >= 0; ri++)
                {
                    var row = layout.Rows[ri];
                    for (int k = row.Start; k < row.Start + row.Count; k++)
                    {
                        var t = layout.Tiles[k];
                        if (t.Key < 0 || t.Key >= items.Count) continue;
                        DrawTile(new Rect(t.Rect.X, t.Rect.Y - scroll, t.Rect.W, t.Rect.H), items[t.Key]);
                    }
                }
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private float Aspect(Suggestion s)
        {
            if (s.Target == SuggestTarget.Group) return 1.33f;
            var e = C.Entries[s.PoseIndex];
            return e.IsPng && e.ThumbWidth > 0 && e.ThumbHeight > 0 ? e.Aspect : 1f;
        }

        private void RequestThumbs(GalleryLayout layout, List<Suggestion> items, float scroll, float viewH)
        {
            if (Event.current.type != EventType.Repaint) return;
            _wanted.Clear();
            var (first, last) = layout.VisibleRows(scroll, viewH * 3f, 0);
            for (int ri = first; ri <= last && ri >= 0; ri++)
            {
                var row = layout.Rows[ri];
                for (int k = row.Start; k < row.Start + row.Count; k++)
                {
                    int i = layout.Tiles[k].Key;
                    if (i < 0 || i >= items.Count) continue;
                    var s = items[i];
                    if (s.Target == SuggestTarget.Group) _wanted.Add(ThumbnailCache.GroupKey(s.GroupId!));
                    else if (C.Entries[s.PoseIndex].IsPng) _wanted.Add(C.Items[s.PoseIndex].FilePath);
                }
            }
            _w.Thumbs.Request(_wanted);
        }

        private void DrawTile(Rect r, Suggestion s)
        {
            bool on = IsChecked(s);
            bool hover = Kit.Hover(r);
            var t = Kit.T;
            string name;
            if (s.Target == SuggestTarget.Group) name = C.Group(s.GroupId!)?.Name ?? "Group";
            else name = C.DisplayNameOf(C.Items[s.PoseIndex]);
            if (Event.current.type == EventType.Repaint)
            {
                float a = on ? 1f : 0.35f;
                Gfx.Rect(r, (hover ? Kit.CardHover : Kit.CardBg) * new Color(1, 1, 1, a), t.RadiusCard);
                Texture2D? tex = s.Target == SuggestTarget.Group ? _w.Thumbs.GetGroup(s.GroupId!) :
                    C.Entries[s.PoseIndex].IsPng ? _w.Thumbs.Get(C.Items[s.PoseIndex].FilePath) : null;
                if (tex != null) Gfx.Texture(r, tex, t.RadiusCard, new Color(1, 1, 1, a));
                else
                {
                    Gfx.Rect(r, Kit.Placeholder * new Color(1, 1, 1, a), t.RadiusCard);
                    float ps = Mathf.Min(Kit.S(26), r.height * 0.32f);
                    Icons.Draw(new Rect(r.center.x - ps * 0.5f, r.center.y - ps * 0.6f, ps, ps), s.Target == SuggestTarget.Group ? "users" : "user", Kit.TextDim * new Color(1, 1, 1, 0.5f));
                }
                Rect band = new Rect(r.x, r.yMax - Kit.S(20), r.width, Kit.S(20));
                Gfx.Rect(band, new Color(0, 0, 0, 0.55f), Mathf.Min(t.RadiusCard, Kit.S(3)));
                Gfx.Text(new Rect(band.x + Kit.S(6), band.y, band.width - Kit.S(12), band.height), Kit.Fit(name, Kit.Small, band.width - Kit.S(12)), Kit.Small, new Color(1, 1, 1, 0.92f * (on ? 1f : 0.6f)));
                float b = Kit.S(20);
                Rect box = new Rect(r.x + Kit.S(6), r.y + Kit.S(6), b, b);
                Gfx.Rect(box, on ? Kit.Accent : new Color(0, 0, 0, 0.6f), Kit.S(5));
                Icons.Draw(Kit.Sq(box, b * 0.75f), on ? "check" : "x", on ? Kit.AccentText : new Color(1, 1, 1, 0.8f));
                if (s.Target == SuggestTarget.Group)
                    Icons.Draw(new Rect(r.xMax - Kit.S(24), r.y + Kit.S(6), Kit.S(18), Kit.S(18)), "layers", Kit.Accent);
                if (on) Gfx.Outline(r, Kit.Accent, t.RadiusCard, Kit.S(2));
            }
            if (hover)
                Tooltip.Set(r, name + "\n" + Mathf.RoundToInt(s.Score * 100) + "% · " + string.Join(" · ", s.Reasons) + (s.Target == SuggestTarget.Group ? "\n(group tag)" : ""));
            if (Widgets.Clicked(r)) Toggle(s);
        }
    }
}
