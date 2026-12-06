using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class ViewDirectionTests
    {
        private static FigureView Fig(V3 at, V3 headFwd, float weight = 1f) =>
            new FigureView { Head = at + new V3(0, 1.5f, 0), HeadForward = headFwd, Pelvis = at + new V3(0, 0.9f, 0), Weight = weight };

        /// <summary>Direction from the subject to the camera (opposite of the camera's view direction).</summary>
        private static V3 ToCamera(ViewChoice v) => Q.FromEuler(new V3(0, v.YawDeg, 0)).Rotate(V3.Forward) * -1f;

        private static float YawDelta(float a, float b)
        {
            float d = (a - b) % 360f;
            if (d > 180) d -= 360;
            if (d < -180) d += 360;
            return Math.Abs(d);
        }

        [Fact]
        public void Single_figure_faces_camera()
        {
            var v = ViewDirection.Choose(new List<FigureView> { Fig(V3.Zero, new V3(0, 0, 1)) }, 0, 0, 15);
            Assert.InRange(YawDelta(v.YawDeg, 180), 0, 1e-3);
            Assert.False(v.Steep);
            Assert.Equal(15, v.PitchDeg, 3);
        }

        [Fact]
        public void Side_angle_applied()
        {
            var v = ViewDirection.Choose(new List<FigureView> { Fig(V3.Zero, new V3(0, 0, 1)) }, 0, 30, 15);
            Assert.InRange(YawDelta(v.YawDeg, 180), 30 - 1e-3, 30 + 1e-3);
        }

        [Fact]
        public void Negative_side_angle_goes_to_other_side()
        {
            var figs = new List<FigureView> { Fig(V3.Zero, new V3(0, 0, 1)) };
            var plus = ViewDirection.Choose(figs, 0, 30, 15);
            var minus = ViewDirection.Choose(figs, 0, -30, 15);
            Assert.InRange(YawDelta(minus.YawDeg, 180), 30 - 1e-3, 30 + 1e-3);
            Assert.InRange(YawDelta(plus.YawDeg, minus.YawDeg), 60 - 1e-3, 60 + 1e-3);
        }

        [Fact]
        public void Negative_side_angle_in_facing_pair_turns_away_from_focus_face()
        {
            var figs = new List<FigureView> { Fig(new V3(-0.4f, 0, 0), new V3(1, 0, 0)), Fig(new V3(0.4f, 0, 0), new V3(-1, 0, 0)) };
            var plus = ViewDirection.Choose(figs, 0, 30, 15);
            var minus = ViewDirection.Choose(figs, 0, -30, 15);
            V3 facing = new V3(1, 0, 0);
            Assert.True(V3.Dot(ToCamera(minus), facing) < V3.Dot(ToCamera(plus), facing) - 0.1f,
                $"-30 should show less of the focus face: +{ToCamera(plus)} -{ToCamera(minus)}");
        }

        [Fact]
        public void Side_180_is_from_behind()
        {
            var v = ViewDirection.Choose(new List<FigureView> { Fig(V3.Zero, new V3(0, 0, 1)) }, 0, 180, 15);
            Assert.True(ToCamera(v).Z < -0.99f, "camera should be behind (-Z): " + ToCamera(v));
            Assert.False(float.IsNaN(v.YawDeg));
        }

        [Fact]
        public void Pitch_is_clamped()
        {
            var prone = new FigureView { HeadForward = new V3(0, -1, 0.05f), Pelvis = new V3(0, 0.2f, 0), Head = new V3(0, 0.2f, 0.7f), Weight = 1 };
            Assert.InRange(ViewDirection.Choose(new List<FigureView> { prone }, 0, 0, 80).PitchDeg, -89f, 89f);
            Assert.InRange(ViewDirection.Choose(new List<FigureView> { Fig(V3.Zero, new V3(0, 0, 1)) }, 0, 0, -90).PitchDeg, -89f, 89f);
        }

        [Fact]
        public void Back_turned_figure_still_frontal()
        {
            var v = ViewDirection.Choose(new List<FigureView> { Fig(V3.Zero, new V3(0, 0, -1)) }, 0, 0, 15);
            Assert.True(ToCamera(v).Z < -0.99f, "camera should be on -Z: " + ToCamera(v));
        }

        [Fact]
        public void Prone_uses_pelvis_to_head_and_steeper_pitch()
        {
            var f = new FigureView { HeadForward = new V3(0, -1, 0.05f), Pelvis = new V3(0, 0.2f, 0), Head = new V3(0, 0.2f, 0.7f), Weight = 1 };
            var v = ViewDirection.Choose(new List<FigureView> { f }, 0, 0, 15);
            Assert.True(ToCamera(v).Z > 0.99f, "camera should be on the head side (+Z): " + ToCamera(v));
            Assert.True(v.Steep);
            Assert.Equal(40, v.PitchDeg, 3);
        }

        [Fact]
        public void Facing_pair_gives_side_view()
        {
            var figs = new List<FigureView> { Fig(new V3(-0.4f, 0, 0), new V3(1, 0, 0)), Fig(new V3(0.4f, 0, 0), new V3(-1, 0, 0)) };
            var v = ViewDirection.Choose(figs, 0, 0, 15);
            float yawToCam = (float)(Math.Atan2(ToCamera(v).X, ToCamera(v).Z) * 180 / Math.PI);
            Assert.True(YawDelta(yawToCam, 0) <= 15 || YawDelta(yawToCam, 180) <= 15, "expected a ±Z side view, got " + yawToCam);
        }

        [Fact]
        public void Side_angle_keeps_focus_face_visible_in_facing_pair()
        {
            var figs = new List<FigureView> { Fig(new V3(-0.4f, 0, 0), new V3(1, 0, 0)), Fig(new V3(0.4f, 0, 0), new V3(-1, 0, 0)) };
            for (int focus = 0; focus < 2; focus++)
            {
                var v = ViewDirection.Choose(figs, focus, 30, 15);
                V3 facing = focus == 0 ? new V3(1, 0, 0) : new V3(-1, 0, 0);
                Assert.True(V3.Dot(ToCamera(v), facing) >= -1e-3, $"focus {focus} seen from behind: {ToCamera(v)}");
            }
        }

        [Fact]
        public void Upright_looking_down_is_seen_from_the_front()
        {
            var f = new FigureView
            {
                Head = new V3(0, 1.2f, 0), Pelvis = new V3(0.05f, 0.6f, 0),
                HeadForward = new V3(0.3f, -0.95f, 0).Normalized, HeadUp = new V3(0.95f, 0.3f, 0).Normalized, Weight = 1
            };
            var v = ViewDirection.Choose(new List<FigureView> { f }, 0, 0, 15);
            Assert.True(ToCamera(v).X > 0.9f, "camera should be in front (+X): " + ToCamera(v));
        }

        [Fact]
        public void Upright_looking_up_is_seen_from_the_front()
        {
            var f = new FigureView
            {
                Head = new V3(0, 1.5f, 0), Pelvis = new V3(0, 0.9f, 0.02f),
                HeadForward = new V3(0, 0.95f, 0.3f).Normalized, HeadUp = new V3(0, 0.3f, -0.95f).Normalized, Weight = 1
            };
            var v = ViewDirection.Choose(new List<FigureView> { f }, 0, 0, 15);
            Assert.True(ToCamera(v).Z > 0.9f, "camera should be in front (+Z): " + ToCamera(v));
        }

        [Fact]
        public void Focus_face_always_visible()
        {
            var figs = new List<FigureView>
            {
                Fig(new V3(-0.5f, 0, 0), new V3(0, 0, -1)),
                Fig(new V3(0.5f, 0, 0), new V3(0, 0, -1)),
                Fig(new V3(0, 0, 0.5f), new V3(0, 0, 1)),
            };
            var v = ViewDirection.Choose(figs, 2, 0, 15);
            Assert.True(V3.Dot(ToCamera(v), new V3(0, 0, 1)) >= -1e-3, "focus face hidden: " + ToCamera(v));
        }
    }
}
