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

        [Theory]
        [InlineData(0f, 0f)]      // top-left corner
        [InlineData(744f, 0f)]    // top-right corner
        [InlineData(744f, 544f)]  // bottom-right corner
        [InlineData(0f, 300f)]    // left edge
        [InlineData(372f, 544f)]  // bottom edge
        [InlineData(372f, 272f)]  // middle
        public void Ring_never_covers_the_logo_and_stays_on_screen(float lx, float ly)
        {
            const float logo = 56f, btn = 36f;
            var c = RadialLayout.Ring(lx + logo / 2, ly + logo / 2, logo, 8, 68f, btn, 800f, 600f);
            Assert.Equal(8, c.Length);
            for (int i = 0; i < c.Length; i++)
            {
                float dx = c[i].X - (lx + logo / 2), dy = c[i].Y - (ly + logo / 2);
                Assert.True(Math.Sqrt(dx * dx + dy * dy) >= logo / 2 + btn / 2 - 1e-3, $"button {i} overlaps the logo");
                Assert.InRange(c[i].X, btn / 2 - 1e-3, 800 - btn / 2 + 1e-3);
                Assert.InRange(c[i].Y, btn / 2 - 1e-3, 600 - btn / 2 + 1e-3);
                for (int k = 0; k < i; k++)
                {
                    float ex = c[i].X - c[k].X, ey = c[i].Y - c[k].Y;
                    Assert.True(Math.Sqrt(ex * ex + ey * ey) >= btn - 1e-3, $"buttons {k} and {i} overlap");
                }
            }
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
