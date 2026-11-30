using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using Xunit;

namespace PoseBrowser.Tests
{
    public class JustifiedRowsTests
    {
        private static List<GalleryTile> Tiles(params float[] aspects) =>
            aspects.Select((a, i) => new GalleryTile(i, a, false)).ToList();

        private static readonly IReadOnlyList<GalleryTile> NoMembers = new List<GalleryTile>();

        private static GalleryLayout Build(List<GalleryTile> t, float width, float h = 100, float gap = 4, IReadOnlyCollection<int>? expanded = null) =>
            JustifiedRows.Build(t, width, h, gap, expanded ?? new int[0], _ => NoMembers);

        [Fact]
        public void Rows_fill_width_exactly()
        {
            var l = Build(Tiles(1, 1, 1.5f, 0.75f, 1, 1, 1, 2, 1, 1), 500);
            foreach (var row in l.Rows.Take(l.Rows.Count - 1))
            {
                float sum = 0;
                for (int i = row.Start; i < row.Start + row.Count; i++) sum += l.Tiles[i].Rect.W;
                sum += (row.Count - 1) * 4;
                Assert.InRange(sum, 499.5f, 500.5f);
            }
        }

        [Fact]
        public void Row_heights_close_to_target()
        {
            var l = Build(Tiles(1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1), 450);
            foreach (var row in l.Rows.Take(l.Rows.Count - 1))
                Assert.InRange(row.Height, 70f, 130f);
        }

        [Fact]
        public void Last_row_not_stretched()
        {
            // at 450 px a row closes after 5 squares (~87 px); the remaining 2 do not fill a row
            var l = Build(Tiles(1, 1, 1, 1, 1, 1, 1), 450);
            var last = l.Rows.Last();
            Assert.True(l.Rows.Count > 1);
            Assert.Equal(100f, last.Height);
        }

        [Fact]
        public void Bad_aspect_treated_as_square()
        {
            var l = Build(Tiles(0, float.NaN, -3), 1000);
            Assert.All(l.Tiles, t => Assert.Equal(t.Rect.H, t.Rect.W, 3));
        }

        [Fact]
        public void Extreme_aspect_clamped()
        {
            var l = Build(Tiles(10f), 2000);
            var t = l.Tiles[0];
            Assert.Equal(4f, t.Rect.W / t.Rect.H, 3);
        }

        [Fact]
        public void Expanded_group_inserts_rows_after_its_row()
        {
            var tiles = new List<GalleryTile> { new GalleryTile(0, 1, false), new GalleryTile(100, 1, true), new GalleryTile(2, 1, false) };
            var members = new List<GalleryTile> { new GalleryTile(50, 1, false), new GalleryTile(51, 0.75f, false) };
            var l = JustifiedRows.Build(tiles, 1000, 100, 4, new[] { 100 }, k => k == 100 ? members : NoMembers);
            Assert.Equal(2, l.Rows.Count);
            Assert.False(l.Rows[0].IsExpansion);
            Assert.True(l.Rows[1].IsExpansion);
            Assert.True(l.Rows[1].Y > l.Rows[0].Y + l.Rows[0].Height - 0.01f);
            Assert.Contains(l.Tiles, t => t.Key == 51 && t.ExpandedOf == 100);
            Assert.True(l.TryGetRect(51, out _));
        }

        [Fact]
        public void VisibleRows_returns_only_intersecting_plus_buffer()
        {
            var l = Build(Tiles(Enumerable.Repeat(1f, 100).ToArray()), 420, 100, 4);
            var (first, last) = l.VisibleRows(1000, 300, 0);
            Assert.True(first > 0);
            foreach (int i in Enumerable.Range(first, last - first + 1))
            {
                var r = l.Rows[i];
                Assert.True(r.Y + r.Height >= 1000 && r.Y <= 1300);
            }
            var (f2, l2) = l.VisibleRows(1000, 300, 1);
            Assert.Equal(first - 1, f2);
            Assert.Equal(last + 1, l2);
        }

        [Fact]
        public void Width_smaller_than_tile_still_progresses()
        {
            var l = Build(Tiles(1, 1, 1), 10);
            Assert.Equal(3, l.Rows.Count);
            Assert.All(l.Tiles, t => Assert.True(t.Rect.W > 0));
        }

        [Fact]
        public void Empty_input_gives_empty_layout()
        {
            var l = Build(new List<GalleryTile>(), 500);
            Assert.Empty(l.Rows);
            Assert.Equal(0f, l.TotalHeight);
            Assert.Equal((0, -1), l.VisibleRows(0, 100, 1));
        }
    }
}
