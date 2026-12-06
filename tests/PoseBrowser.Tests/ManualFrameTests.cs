using System;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class ManualFrameTests
    {
        private const float SW = 1920, SH = 1080, Wide = 16f / 9f;

        [Fact]
        public void AutoFormat_tall_is_portrait() => Assert.Equal(CaptureFormat.Portrait9x16, ManualFrame.AutoFormat(200, 600));

        [Fact]
        public void AutoFormat_wide_is_landscape() => Assert.Equal(CaptureFormat.Landscape16x9, ManualFrame.AutoFormat(600, 200));

        [Fact]
        public void AutoFormat_square_is_square() => Assert.Equal(CaptureFormat.Square, ManualFrame.AutoFormat(300, 310));

        [Fact]
        public void Fit_contains_content_and_keeps_ratio()
        {
            var content = new Box(800, 200, 200, 600);
            var r = ManualFrame.Fit(content, 9f / 16f, 0.05f, SW, SH);
            Assert.Equal(9f / 16f, r.W / r.H, 3);
            Assert.True(r.X <= content.X + 1e-3 && r.Y <= content.Y + 1e-3, "left/top cut");
            Assert.True(r.X + r.W >= content.X + content.W - 1e-3 && r.Y + r.H >= content.Y + content.H - 1e-3, "right/bottom cut");
            Assert.Equal(content.CX, r.CX, 2);
        }

        [Fact]
        public void DragCorner_keeps_opposite_corner_and_ratio()
        {
            var r = new Box(500, 300, 400, 225);
            var d = ManualFrame.DragCorner(r, 2, 1100, 500, Wide, 40, SW, SH); // bottom-right dragged
            Assert.Equal(500, d.X, 2);
            Assert.Equal(300, d.Y, 2);
            Assert.Equal(Wide, d.W / d.H, 3);
            Assert.Equal(600, d.W, 2); // the larger of the two axes wins (600 wide vs 200 high)
        }

        [Fact]
        public void DragCorner_top_left_keeps_bottom_right()
        {
            var r = new Box(500, 300, 400, 225);
            var d = ManualFrame.DragCorner(r, 0, 400, 200, Wide, 40, SW, SH);
            Assert.Equal(900, d.X + d.W, 2);
            Assert.Equal(525, d.Y + d.H, 2);
            Assert.Equal(Wide, d.W / d.H, 3);
        }

        [Fact]
        public void DragCorner_past_opposite_corner_gives_min_size()
        {
            var r = new Box(500, 300, 400, 225);
            var d = ManualFrame.DragCorner(r, 2, 300, 100, Wide, 40, SW, SH);
            Assert.Equal(40, d.H, 2);
            Assert.Equal(500, d.X, 2);
            Assert.Equal(300, d.Y, 2);
        }

        [Fact]
        public void DragCorner_stays_on_screen()
        {
            var r = new Box(1500, 800, 160, 90);
            var d = ManualFrame.DragCorner(r, 2, 5000, 5000, Wide, 40, SW, SH);
            Assert.True(d.X + d.W <= SW + 1e-2 && d.Y + d.H <= SH + 1e-2, $"off screen: {d.X},{d.Y} {d.W}x{d.H}");
            Assert.Equal(Wide, d.W / d.H, 3);
        }

        [Fact]
        public void Clamp_oversize_shrinks_into_screen()
        {
            var c = ManualFrame.Clamp(new Box(-100, -50, 3000, 3000), 1f, SW, SH);
            Assert.True(c.X >= 0 && c.Y >= 0 && c.X + c.W <= SW + 1e-2 && c.Y + c.H <= SH + 1e-2);
            Assert.Equal(1f, c.W / c.H, 3);
        }

        [Fact]
        public void Move_stays_on_screen()
        {
            var m = ManualFrame.Move(new Box(100, 100, 400, 225), -500, 2000, SW, SH);
            Assert.Equal(0, m.X, 2);
            Assert.Equal(SH - 225, m.Y, 2);
        }

        [Fact]
        public void WithAspect_keeps_centre()
        {
            var r = ManualFrame.WithAspect(new Box(500, 300, 400, 225), 1f, SW, SH);
            Assert.Equal(700, r.CX, 2);
            Assert.Equal(412.5f, r.CY, 2);
            Assert.Equal(1f, r.W / r.H, 3);
        }

        [Fact]
        public void ToFrame_full_screen_rect_equals_camera()
        {
            var rot = Q.FromEuler(new V3(10, 40, 0));
            var f = ManualFrame.ToFrame(new V3(1, 2, 3), rot, 40, SW, SH, new Box(0, 0, SW, SH), CaptureFormat.Landscape16x9);
            Assert.Equal(40, f.VFov, 2);
            V3 a = f.Rotation.Rotate(V3.Forward), b = rot.Rotate(V3.Forward);
            Assert.True(V3.Dot(a, b) > 0.9999f, "aim changed");
            Assert.Equal(new V3(1, 2, 3), f.Position);
        }

        [Fact]
        public void ToFrame_top_rect_looks_up()
        {
            var rot = Q.FromEuler(new V3(0, 0, 0));
            var f = ManualFrame.ToFrame(V3.Zero, rot, 40, SW, SH, new Box(SW / 2 - 100, 0, 200, 200), CaptureFormat.Square);
            Assert.True(f.Rotation.Rotate(V3.Forward).Y > 0.1f, "top of the screen should aim up");
            Assert.True(f.VFov < 10f);
        }
    }
}
