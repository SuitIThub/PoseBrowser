using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using Xunit;

namespace PoseBrowser.Tests
{
    public class LayoutTests
    {
        [Fact]
        public void CutLeft_never_negative()
        {
            var r = new Box(0, 0, 30, 10);
            var cut = RectCut.CutLeft(ref r, 50);
            Assert.Equal(30f, cut.W);
            Assert.Equal(0f, r.W);
            Assert.Equal(30f, r.X);
        }

        [Fact]
        public void CutTop_and_CutRight_take_from_edges()
        {
            var r = new Box(10, 20, 100, 50);
            var top = RectCut.CutTop(ref r, 15);
            var right = RectCut.CutRight(ref r, 25);
            Assert.Equal(new Box(10, 20, 100, 15).ToString(), top.ToString());
            Assert.Equal(new Box(85, 35, 25, 35).ToString(), right.ToString());
            Assert.Equal(new Box(10, 35, 75, 35).ToString(), r.ToString());
        }

        [Fact]
        public void Inset_never_negative()
        {
            var r = RectCut.Inset(new Box(0, 0, 10, 10), 8);
            Assert.Equal(0f, r.W);
            Assert.Equal(0f, r.H);
        }

        [Fact]
        public void Overflow_keeps_all_when_fitting()
        {
            var res = OverflowRow.Fit(new[] { new OverflowItem("A", 50, 0), new OverflowItem("B", 50, 1) }, 200, 4, 30);
            Assert.Equal(new[] { 0, 1 }, res.Visible);
            Assert.Empty(res.Overflow);
        }

        [Fact]
        public void Overflow_drops_lowest_priority_first_and_reserves_menu()
        {
            var items = new[] { new OverflowItem("A", 100, 0), new OverflowItem("B", 100, 2), new OverflowItem("C", 100, 1) };
            var res = OverflowRow.Fit(items, 250, 0, 30);
            Assert.Equal(new[] { 0, 2 }, res.Visible);
            Assert.Equal(new[] { 1 }, res.Overflow);
        }

        [Fact]
        public void Overflow_tiny_width_moves_everything_but_menu()
        {
            var items = new[] { new OverflowItem("A", 100, 0), new OverflowItem("B", 100, 1) };
            var res = OverflowRow.Fit(items, 20, 4, 30);
            Assert.Empty(res.Visible);
            Assert.Equal(new[] { 0, 1 }, res.Overflow);
        }

        [Fact]
        public void FlowWrap_wraps_and_reports_height()
        {
            var rects = FlowWrap.Layout(new List<float> { 60, 60, 60 }, 130, 20, 4, out float h);
            Assert.Equal(44f, h);
            Assert.Equal(0f, rects[0].Y);
            Assert.Equal(64f, rects[1].X);
            Assert.Equal(24f, rects[2].Y);
            Assert.Equal(0f, rects[2].X);
        }

        [Fact]
        public void FlowWrap_wide_item_gets_own_clamped_line()
        {
            var rects = FlowWrap.Layout(new List<float> { 40, 500, 40 }, 130, 20, 4, out float h);
            Assert.Equal(130f, rects[1].W);
            Assert.Equal(24f, rects[1].Y);
            Assert.Equal(48f, rects[2].Y);
            Assert.Equal(68f, h);
        }

        [Fact]
        public void FlowWrap_empty_has_zero_height()
        {
            var rects = FlowWrap.Layout(new List<float>(), 130, 20, 4, out float h);
            Assert.Empty(rects);
            Assert.Equal(0f, h);
        }
    }
}
