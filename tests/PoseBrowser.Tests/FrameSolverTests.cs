using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class FrameSolverTests
    {
        private const float Fov = 40f;

        private static List<Sphere> Line(V3 from, V3 to, int n, float r) =>
            Enumerable.Range(0, n).Select(i => new Sphere(from + (to - from) * (i / (float)(n - 1)), r)).ToList();

        /// <summary>Every sphere fully inside the four side planes of the frame (full fov, no margin).</summary>
        internal static void AssertInside(FrameResult f, IEnumerable<Sphere> spheres, float vFov)
        {
            foreach (var s in spheres)
                Assert.True(Inside(f, s, vFov), $"out: {s.C} r{s.R}");
        }

        /// <summary>Sphere fully inside the four side planes of the frame.</summary>
        internal static bool Inside(FrameResult f, Sphere s, float vFov)
        {
            V3 fw = f.Rotation.Rotate(V3.Forward), rt = f.Rotation.Rotate(V3.Right), up = f.Rotation.Rotate(V3.Up);
            float tv = (float)Math.Tan(vFov * Math.PI / 360.0);
            float th = tv * CaptureFormats.Aspect(f.Format);
            V3 d = s.C - f.Position;
            float x = V3.Dot(d, rt), y = V3.Dot(d, up), z = V3.Dot(d, fw);
            return (z * th - Math.Abs(x)) / Math.Sqrt(1 + th * th) >= s.R - 1e-3 &&
                   (z * tv - Math.Abs(y)) / Math.Sqrt(1 + tv * tv) >= s.R - 1e-3;
        }

        private static List<Sphere> Standing() => Line(new V3(0, 0, 0), new V3(0, 1.7f, 0), 18, 0.1f);

        [Fact]
        public void Fixed_format_is_used()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0.05f, -10, CaptureFormat.Landscape16x9);
            Assert.Equal(CaptureFormat.Landscape16x9, f.Format);
            AssertInside(f, s, Fov);
        }

        [Fact]
        public void Zoom_one_is_identity()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 15, Fov, 0.05f, -10);
            Assert.Same(f, FrameSolver.Zoom(f, new[] { s[s.Count - 1] }, 1f, 0.05f));
            Assert.Same(f, FrameSolver.Zoom(f, new Sphere[0], 3f, 0.05f));
        }

        [Fact]
        public void Zoom_keeps_head_and_drops_feet()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 15, Fov, 0.05f, -10);
            var head = s[s.Count - 1];
            var z = FrameSolver.Zoom(f, new[] { head }, 3f, 0.05f);
            Assert.True(Inside(z, head, z.VFov), "head left the frame");
            Assert.False(Inside(z, s[0], z.VFov), "feet still in the frame");
            Assert.Equal(f.Format, z.Format);
            Assert.Equal(f.Position, z.Position);
        }

        [Fact]
        public void Zoom_chest_grows_both_ways()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0.05f, -10);
            var chest = s[s.Count / 2];
            var z = FrameSolver.Zoom(f, new[] { chest }, 2.5f, 0.05f);
            Assert.True(Inside(z, chest, z.VFov), "chest left the frame");
            Assert.False(Inside(z, s[0], z.VFov), "feet still in");
            Assert.False(Inside(z, s[s.Count - 1], z.VFov), "head still in");
        }

        [Fact]
        public void Zoom_is_not_capped_at_edge()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 15, Fov, 0.05f, -10);
            var z = FrameSolver.Zoom(f, new[] { s[s.Count - 1] }, 3f, 0.05f);
            Assert.True(z.VFov <= f.VFov / 2.5f, $"zoom capped: {z.VFov} vs {f.VFov}");
        }

        [Fact]
        public void Zoom_is_limited_by_anchor_size()
        {
            var s = Standing();
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0.05f, -10);
            var big = new Sphere(new V3(0, 1.2f, 0), 0.4f);
            var z = FrameSolver.Zoom(f, new[] { big }, 4f, 0.05f);
            Assert.True(Inside(z, big, z.VFov), "anchor cut by a zoom past its size");
        }

        [Fact]
        public void Standing_picks_portrait()
        {
            var s = Line(new V3(0, 0, 0), new V3(0, 1.7f, 0), 18, 0.1f);
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0, -10);
            Assert.Equal(CaptureFormat.Portrait9x16, f.Format);
            AssertInside(f, s, Fov);
        }

        [Fact]
        public void Lying_picks_landscape()
        {
            var s = Line(new V3(-0.85f, 0.2f, 0), new V3(0.85f, 0.2f, 0), 18, 0.1f);
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0, -10);
            Assert.Equal(CaptureFormat.Landscape16x9, f.Format);
            AssertInside(f, s, Fov);
        }

        [Fact]
        public void Compact_picks_square()
        {
            var s = new List<Sphere>();
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                    s.Add(new Sphere(new V3(-0.4f + 0.2f * i, 0.5f + 0.2f * j, 0), 0.05f));
            var f = FrameSolver.Solve(s, 0, 0, Fov, 0, -10);
            Assert.Equal(CaptureFormat.Square, f.Format);
            AssertInside(f, s, Fov);
        }

        [Fact]
        public void Margin_shrinks_fill()
        {
            var s = Line(new V3(0, 0, 0), new V3(0, 1.7f, 0), 18, 0.1f);
            Assert.True(FrameSolver.Solve(s, 0, 0, Fov, 0.1f, -10).Distance > FrameSolver.Solve(s, 0, 0, Fov, 0f, -10).Distance);
        }

        [Fact]
        public void Subject_is_centred()
        {
            var s = Line(new V3(0.3f, 0.1f, 0.2f), new V3(1.1f, 1.4f, -0.3f), 12, 0.15f);
            var f = FrameSolver.Solve(s, 35, 20, Fov, 0.05f, -10);
            V3 rt = f.Rotation.Rotate(V3.Right), up = f.Rotation.Rotate(V3.Up);
            float minX = s.Min(q => V3.Dot(q.C - f.Position, rt) - q.R), maxX = s.Max(q => V3.Dot(q.C - f.Position, rt) + q.R);
            float minY = s.Min(q => V3.Dot(q.C - f.Position, up) - q.R), maxY = s.Max(q => V3.Dot(q.C - f.Position, up) + q.R);
            Assert.InRange((minX + maxX) / 2, -1e-3, 1e-3);
            Assert.InRange((minY + maxY) / 2, -1e-3, 1e-3);
        }

        [Fact]
        public void Camera_never_below_floor()
        {
            var s = Line(new V3(-0.85f, 0.1f, 0), new V3(0.85f, 0.1f, 0), 18, 0.1f);
            var f = FrameSolver.Solve(s, 0, -20, Fov, 0.05f, 0);
            Assert.True(f.Position.Y >= 0, "camera below floor: " + f.Position);
            Assert.True(f.PitchUsed > -20);
            AssertInside(f, s, Fov);
        }

        [Fact]
        public void Random_poses_fit_inside_frustum()
        {
            var rnd = new Random(1234);
            float F() => (float)rnd.NextDouble();
            for (int k = 0; k < 200; k++)
            {
                var s = Enumerable.Range(0, 25).Select(_ => new Sphere(new V3(F() * 2 - 1, F() * 2, F() * 2 - 1), 0.03f + F() * 0.3f)).ToList();
                float floor = s.Min(q => q.C.Y - q.R);
                var f = FrameSolver.Solve(s, F() * 360, F() * 45, 30 + F() * 30, F() * 0.2f, floor);
                AssertInside(f, s, f.VFov);
                Assert.True(f.Position.Y >= floor - 1e-3);
            }
        }
    }
}
