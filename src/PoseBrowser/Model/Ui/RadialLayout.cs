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

        /// <summary>Absolute button centres around the logo centre (cx,cy). A full circle when it fits on screen; at an
        /// edge a half circle facing inward, in a corner a quarter circle facing the diagonal — with a radius large enough
        /// for all buttons. Never under the logo, never off screen.</summary>
        public static P[] Ring(float cx, float cy, float logoSize, int count, float radius, float btn, float sw, float sh)
        {
            float half = btn * 0.5f;
            float r0 = Math.Max(radius, logoSize * 0.5f + half + 2f);
            var full = new P[count];
            var rel = Positions(count, r0, -90f);
            bool fits = true;
            for (int i = 0; i < count; i++)
            {
                full[i] = new P(cx + rel[i].X, cy + rel[i].Y);
                fits &= OnScreen(full[i], half, sw, sh);
            }
            if (fits || count < 2) return full;

            float margin = r0 + half;
            int dx = cx < margin ? 1 : cx > sw - margin ? -1 : 0;
            int dy = cy < margin ? 1 : cy > sh - margin ? -1 : 0;
            if (dx == 0 && dy == 0) { dx = cx < sw / 2 ? 1 : -1; }
            double centreDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double span = dx != 0 && dy != 0 ? 90.0 : 180.0;
            float r = (float)Math.Max(r0, (count - 1) * btn * 1.12 / (span * Math.PI / 180.0));
            var arc = new P[count];
            for (int i = 0; i < count; i++)
            {
                double a = (centreDeg - span / 2 + span * i / (count - 1)) * Math.PI / 180.0;
                var p = new P(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
                arc[i] = new P(Math.Max(half, Math.Min(p.X, sw - half)), Math.Max(half, Math.Min(p.Y, sh - half)));
            }
            return arc;
        }

        private static bool OnScreen(P p, float half, float sw, float sh) =>
            p.X >= half && p.X <= sw - half && p.Y >= half && p.Y <= sh - half;

        /// <summary>Centre for the ring: the logo centre, pushed inward so that every button (radius + half button
        /// size) stays on screen.</summary>
        public static P RingCentre(float cx, float cy, float radius, float halfButton, float sw, float sh)
        {
            float m = radius + halfButton;
            return new P(Math.Max(m, Math.Min(cx, sw - m)), Math.Max(m, Math.Min(cy, sh - m)));
        }
    }
}
