using System;
using HS2SandboxPlugin.PoseBrowserNext.Model.Ui;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class RadialLayoutTests
    {
        [Fact]
        public void Eight_positions_evenly_on_the_circle_starting_at_top()
        {
            var p = RadialLayout.Positions(8, 100f, -90f);
            Assert.Equal(8, p.Length);
            Assert.InRange(p[0].X, -1e-3, 1e-3); Assert.InRange(p[0].Y, -100.001, -99.999); // top (screen y down)
            Assert.InRange(p[2].X, 99.999, 100.001); Assert.InRange(p[2].Y, -1e-3, 1e-3);   // right
            for (int i = 0; i < 8; i++) Assert.InRange(Math.Sqrt(p[i].X * p[i].X + p[i].Y * p[i].Y), 99.999, 100.001);
        }

        [Fact]
        public void Clamp_keeps_rect_on_screen()
        {
            var r = RadialLayout.ClampToScreen(-50, 900, 64, 64, 800, 600);
            Assert.Equal(0f, r.X); Assert.Equal(536f, r.Y);
            var s = RadialLayout.ClampToScreen(100, 100, 64, 64, 800, 600);
            Assert.Equal(100f, s.X); Assert.Equal(100f, s.Y);
        }

        [Fact]
        public void Drag_only_beyond_threshold()
        {
            Assert.False(RadialLayout.IsDrag(2, 3, 4f));
            Assert.True(RadialLayout.IsDrag(3, 3, 4f));
        }

        [Fact]
        public void Menu_radius_shrinks_items_inward_near_screen_edge()
        {
            // logo near the right edge: the ring centre is pushed inward so every button stays on screen
            var c = RadialLayout.RingCentre(790, 300, 100f, 20f, 800, 600);
            Assert.True(c.X <= 800 - 120 + 1e-3);
            Assert.Equal(300f, c.Y);
        }
    }
}
