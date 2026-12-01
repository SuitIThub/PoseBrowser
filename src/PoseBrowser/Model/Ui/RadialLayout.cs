using System;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Ui
{
    /// <summary>Engine-free geometry for the minimized logo and its radial menu (screen space, y down).</summary>
    public static class RadialLayout
    {
        public readonly struct P
        {
            public readonly float X, Y;
            public P(float x, float y) { X = x; Y = y; }
        }

        /// <summary>Offsets of <paramref name="count"/> buttons on a circle, clockwise from <paramref name="startDeg"/>
        /// (-90 = top).</summary>
        public static P[] Positions(int count, float radius, float startDeg)
        {
            var r = new P[Math.Max(0, count)];
            for (int i = 0; i < r.Length; i++)
            {
                double a = (startDeg + 360.0 * i / r.Length) * Math.PI / 180.0;
                r[i] = new P((float)(Math.Cos(a) * radius), (float)(Math.Sin(a) * radius));
            }
            return r;
        }

        /// <summary>Top-left of a w×h rect moved fully onto a screen of sw×sh.</summary>
        public static P ClampToScreen(float x, float y, float w, float h, float sw, float sh) =>
            new P(Math.Max(0f, Math.Min(x, sw - w)), Math.Max(0f, Math.Min(y, sh - h)));

        /// <summary>True when a press moved far enough to count as dragging the logo (not a click).</summary>
        public static bool IsDrag(float dx, float dy, float threshold) => dx * dx + dy * dy >= threshold * threshold;

        /// <summary>Centre for the ring: the logo centre, pushed inward so that every button (radius + half button
        /// size) stays on screen.</summary>
        public static P RingCentre(float cx, float cy, float radius, float halfButton, float sw, float sh)
        {
            float m = radius + halfButton;
            return new P(Math.Max(m, Math.Min(cx, sw - m)), Math.Max(m, Math.Min(cy, sh - m)));
        }
    }
}
