using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class NextOptionsTests
    {
        [Fact]
        public void Roundtrip_keeps_values()
        {
            var o = new NextOptions { Preset = 2, AccentHex = "33AAFF", UiScale = 1.25f, RowHeight = 210, LeftW = 240, RightW = 300, LeftCollapsed = true, X = 10, Y = 20, W = 900, H = 700, InspectorTab = 3, ApplyRelPositions = false, ApplyRelHeights = false, ApplyRelScales = true, StashFloating = true };
            var b = NextOptions.FromJson(o.ToJson());
            Assert.Equal(2, b.Preset);
            Assert.Equal("33AAFF", b.AccentHex);
            Assert.Equal(1.25f, b.UiScale, 3);
            Assert.Equal(210f, b.RowHeight, 3);
            Assert.True(b.LeftCollapsed);
            Assert.False(b.RightCollapsed);
            Assert.Equal(3, b.InspectorTab);
            Assert.False(b.ApplyRelPositions);
            Assert.True(b.ApplyRelScales);
            Assert.True(b.StashFloating);
            Assert.Equal(900f, b.W, 3);
        }

        [Fact]
        public void Garbage_gives_defaults()
        {
            var b = NextOptions.FromJson("nope");
            Assert.Equal(0, b.Preset);
            Assert.True(b.ApplyRelPositions);
            Assert.True(b.RowHeight > 0);
        }

        [Fact]
        public void Values_are_clamped()
        {
            var b = NextOptions.FromJson("{\"uiScale\":99,\"rowHeight\":5,\"preset\":7}");
            Assert.InRange(b.UiScale, 0.5f, 3f);
            Assert.InRange(b.RowHeight, 60f, 480f);
            Assert.Equal(0, b.Preset);
        }
    }
}
