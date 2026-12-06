using System;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>A screen rectangle in pixels (GUI space: y down).</summary>
    public readonly struct Box
    {
        public readonly float X, Y, W, H;

        public Box(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public float CX => X + W / 2f;
        public float CY => Y + H / 2f;
    }

    /// <summary>Geometry of the manual capture frame (spec v3): a rectangle of a fixed ratio on the screen that the user
    /// resizes at its corners, moves at its border, or that follows the character (auto-scale / auto ratio).</summary>
    public static class ManualFrame
    {
        /// <summary>The format whose smallest rectangle around a <paramref name="w"/>×<paramref name="h"/> area is the
        /// smallest (the same rule as <see cref="FrameSolver"/>).</summary>
        public static CaptureFormat AutoFormat(float w, float h)
        {
            CaptureFormat best = CaptureFormat.Square;
            float bestArea = float.MaxValue;
            foreach (var f in CaptureFormats.All)
            {
                float a = CaptureFormats.Aspect(f);
                float fw = Math.Max(w, h * a), area = fw * fw / a;
                if (area < bestArea - 1e-3f)
                {
                    bestArea = area;
                    best = f;
                }
            }
            return best;
        }

        /// <summary>Smallest rectangle of <paramref name="aspect"/> around <paramref name="content"/> with a free border of
        /// <paramref name="pad"/> (share of the frame per side), centred on it and kept on the screen.</summary>
        public static Box Fit(Box content, float aspect, float pad, float screenW, float screenH)
        {
            float p = Math.Max(0f, Math.Min(0.45f, pad));
            float h = Math.Max(content.H, content.W / aspect) / (1f - 2f * p);
            float w = h * aspect;
            return Clamp(new Box(content.CX - w / 2f, content.CY - h / 2f, w, h), aspect, screenW, screenH);
        }

        /// <summary>Corner <paramref name="corner"/> (0 top-left, 1 top-right, 2 bottom-right, 3 bottom-left) dragged to
        /// the pointer: the opposite corner stays, the ratio stays, the larger of the two pointer axes sets the size,
        /// never smaller than <paramref name="minH"/> and never past the screen.</summary>
        public static Box DragCorner(Box r, int corner, float px, float py, float aspect, float minH, float screenW, float screenH)
        {
            int sx = corner == 1 || corner == 2 ? 1 : -1, sy = corner == 2 || corner == 3 ? 1 : -1;
            float ox = sx > 0 ? r.X : r.X + r.W, oy = sy > 0 ? r.Y : r.Y + r.H;
            float w = Math.Max(0f, (px - ox) * sx), hh = Math.Max(0f, (py - oy) * sy);
            float h = Math.Max(minH, Math.Max(hh, w / aspect));
            float availW = sx > 0 ? screenW - ox : ox, availH = sy > 0 ? screenH - oy : oy;
            h = Math.Max(Math.Min(minH, Math.Min(availH, availW / aspect)), Math.Min(h, Math.Min(availH, availW / aspect)));
            float nw = h * aspect;
            return new Box(sx > 0 ? ox : ox - nw, sy > 0 ? oy : oy - h, nw, h);
        }

        public static Box Move(Box r, float dx, float dy, float screenW, float screenH) =>
            new Box(Math.Max(0f, Math.Min(screenW - r.W, r.X + dx)), Math.Max(0f, Math.Min(screenH - r.H, r.Y + dy)), r.W, r.H);

        /// <summary>Another ratio: centre and area stay.</summary>
        public static Box WithAspect(Box r, float aspect, float screenW, float screenH)
        {
            float h = (float)Math.Sqrt(Math.Max(1f, r.W * r.H) / aspect), w = h * aspect;
            return Clamp(new Box(r.CX - w / 2f, r.CY - h / 2f, w, h), aspect, screenW, screenH);
        }

        /// <summary>Shrinks (centre kept, ratio <paramref name="aspect"/>) to fit the screen, then moves it onto it.</summary>
        public static Box Clamp(Box r, float aspect, float screenW, float screenH)
        {
            float h = Math.Min(r.H, Math.Min(screenH, screenW / aspect)), w = h * aspect;
            var c = new Box(r.CX - w / 2f, r.CY - h / 2f, w, h);
            return Move(c, 0, 0, screenW, screenH);
        }

        /// <summary>The rectangle as a shot of the live camera (see <see cref="FrameSolver.Aim"/>).</summary>
        public static FrameResult ToFrame(V3 camPos, Q camRot, float vFovDeg, float screenW, float screenH, Box r, CaptureFormat f)
        {
            float cu = (r.CX - screenW / 2f) / (screenW / 2f), cv = (screenH / 2f - r.CY) / (screenH / 2f);
            return FrameSolver.Aim(camPos, camRot, vFovDeg, screenW / screenH, cu, cv, r.H / screenH, f);
        }
    }
}
