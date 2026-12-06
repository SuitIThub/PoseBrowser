using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>A measured body part: centre + radius (world units).</summary>
    public readonly struct Sphere
    {
        public readonly V3 C;
        public readonly float R;

        public Sphere(V3 c, float r)
        {
            C = c;
            R = r;
        }
    }

    public enum CaptureFormat { Landscape16x9, Square, Portrait9x16 }

    public static class CaptureFormats
    {
        public static readonly CaptureFormat[] All = { CaptureFormat.Landscape16x9, CaptureFormat.Square, CaptureFormat.Portrait9x16 };

        /// <summary>Width / height.</summary>
        public static float Aspect(CaptureFormat f) =>
            f == CaptureFormat.Landscape16x9 ? 16f / 9f : f == CaptureFormat.Portrait9x16 ? 9f / 16f : 1f;

        /// <summary>Output size with the long side <paramref name="longSide"/> (16:9 at 256 → 456×256).</summary>
        public static void Size(CaptureFormat f, int longSide, out int w, out int h)
        {
            float a = Aspect(f);
            if (a >= 1f) { w = (int)Math.Round(longSide * a); h = longSide; }
            else { w = longSide; h = (int)Math.Round(longSide / a); }
        }
    }

    public sealed class FrameResult
    {
        public V3 Position;
        public Q Rotation;
        public float PitchUsed;
        public float VFov;
        public CaptureFormat Format;
        public float Distance;
    }

    /// <summary>Spec §5: places the camera so that every sphere lies inside the view (with margin), the subject is
    /// centred, the format (16:9 / 1:1 / 9:16) is the one the subject fills most, and the camera stays above the floor.
    /// Unity conventions: Y up, rotation = Euler(pitch, yaw, 0), the camera looks along rotation·forward, positive
    /// pitch looks down.</summary>
    public static class FrameSolver
    {
        private const float PitchStep = 5f, MaxPitch = 80f, FloorClearance = 0.1f;

        /// <param name="format">Forces this format; null = the one the subject fills most.</param>
        public static FrameResult Solve(IReadOnlyList<Sphere> s, float yawDeg, float pitchDeg, float vFovDeg, float margin, float floorY,
            CaptureFormat? format = null)
        {
            if (s == null || s.Count == 0) throw new ArgumentException("no spheres", nameof(s));
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var q in s)
            {
                minY = Math.Min(minY, q.C.Y - q.R);
                maxY = Math.Max(maxY, q.C.Y + q.R);
            }
            float minCamY = floorY + FloorClearance * (maxY - minY);

            float pitch = pitchDeg;
            FrameResult r = SolveAt(s, yawDeg, pitch, vFovDeg, margin, format);
            while (r.Position.Y < minCamY && pitch < MaxPitch)
            {
                pitch = Math.Min(MaxPitch, pitch + PitchStep);
                r = SolveAt(s, yawDeg, pitch, vFovDeg, margin, format);
            }
            return r;
        }

        private static FrameResult SolveAt(IReadOnlyList<Sphere> s, float yaw, float pitch, float vFov, float margin, CaptureFormat? format)
        {
            Q rot = Q.FromEuler(new V3(pitch, yaw, 0));
            V3 fw = rot.Rotate(V3.Forward), rt = rot.Rotate(V3.Right), up = rot.Rotate(V3.Up);

            int n = s.Count;
            var xs = new float[n];
            var ys = new float[n];
            var zs = new float[n];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, zSum = 0;
            for (int i = 0; i < n; i++)
            {
                xs[i] = V3.Dot(s[i].C, rt);
                ys[i] = V3.Dot(s[i].C, up);
                zs[i] = V3.Dot(s[i].C, fw);
                minX = Math.Min(minX, xs[i] - s[i].R);
                maxX = Math.Max(maxX, xs[i] + s[i].R);
                minY = Math.Min(minY, ys[i] - s[i].R);
                maxY = Math.Max(maxY, ys[i] + s[i].R);
                zSum += zs[i];
            }
            float cx = (minX + maxX) / 2, cy = (minY + maxY) / 2, cz = zSum / n;
            V3 target = rt * cx + up * cy + fw * cz;

            float m = Math.Max(0f, Math.Min(0.45f, margin));
            float tanHalf = (float)Math.Tan(vFov * Math.PI / 360.0) * (1f - 2f * m);

            CaptureFormat best = CaptureFormat.Square;
            float bestD = 0, bestArea = float.MaxValue;
            foreach (var f in format != null ? new[] { format.Value } : CaptureFormats.All)
            {
                float a = CaptureFormats.Aspect(f);
                float tv = tanHalf, th = tanHalf * a;
                float kv = (float)Math.Sqrt(1 + tv * tv), kh = (float)Math.Sqrt(1 + th * th);
                float d = 0;
                for (int i = 0; i < n; i++)
                {
                    float dz = zs[i] - cz;
                    d = Math.Max(d, (Math.Abs(xs[i] - cx) + s[i].R * kh) / th - dz);
                    d = Math.Max(d, (Math.Abs(ys[i] - cy) + s[i].R * kv) / tv - dz);
                }
                float area = d * d * a;
                if (area < bestArea - 1e-6f)
                {
                    bestArea = area;
                    best = f;
                    bestD = d;
                }
            }

            return new FrameResult
            {
                Position = target - fw * bestD,
                Rotation = rot,
                PitchUsed = pitch,
                VFov = vFov,
                Format = best,
                Distance = bestD
            };
                }

        /// <summary>Zoom (spec v3): the frame is narrowed around the image point of the anchor spheres — the anchor is
        /// the fixed point of the scaling, not the new centre — so a head at the top stays at the top and the body grows
        /// out of the bottom. The anchor stays fully inside (with margin); when it would be cut, the cut-out shifts, and
        /// it never gets smaller than the anchor. The camera keeps its position: the cut-out is rendered as a camera
        /// aimed at its centre with a narrower field of view (see <see cref="Aim"/>).</summary>
        /// <param name="zoom">1 = <paramref name="f"/> unchanged.</param>
        public static FrameResult Zoom(FrameResult f, IReadOnlyList<Sphere> anchor, float zoom, float margin)
        {
            if (zoom <= 1.0001f || anchor == null || anchor.Count == 0) return f;
            V3 fw = f.Rotation.Rotate(V3.Forward), rt = f.Rotation.Rotate(V3.Right), up = f.Rotation.Rotate(V3.Up);
            float aspect = CaptureFormats.Aspect(f.Format);
            float tv = (float)Math.Tan(f.VFov * Math.PI / 360.0), th = tv * aspect;
            float kh = (float)Math.Sqrt(1 + th * th), kv = (float)Math.Sqrt(1 + tv * tv);
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var a in anchor)
            {
                V3 d = a.C - f.Position;
                float z = V3.Dot(d, fw);
                if (z <= 1e-4f) continue;
                float u = V3.Dot(d, rt) / (z * th), v = V3.Dot(d, up) / (z * tv);
                float ru = a.R * kh / (z * th), rv = a.R * kv / (z * tv);
                u0 = Math.Min(u0, u - ru); u1 = Math.Max(u1, u + ru);
                v0 = Math.Min(v0, v - rv); v1 = Math.Max(v1, v + rv);
            }
            if (u0 > u1) return f;
            float m = Math.Max(0f, Math.Min(0.45f, margin));
            float sMin = Math.Max(u1 - u0, v1 - v0) / (2f * (1f - 2f * m));
            float half = Math.Min(1f, Math.Max(1f / zoom, sMin));
            if (half >= 0.9999f) return f;
            float cu = Place((u0 + u1) / 2f, u0, u1, half, m), cv = Place((v0 + v1) / 2f, v0, v1, half, m);
            return Aim(f.Position, f.Rotation, f.VFov, aspect, cu, cv, half, f.Format, f.Distance);
        }

        /// <summary>Centre of a cut-out of half size <paramref name="half"/> scaled about pivot <paramref name="p"/>,
        /// shifted so [lo, hi] (padded) stays inside, then kept inside the full frame where the anchor allows.</summary>
        private static float Place(float p, float lo, float hi, float half, float m)
        {
            float pad = 2f * half * m;
            float c = Math.Max(-(1f - half), Math.Min(1f - half, p * (1f - half)));
            // the anchor wins over the frame edge; half >= sMin guarantees hi + pad - half <= lo - pad + half
            return Math.Max(hi + pad - half, Math.Min(lo - pad + half, c));
        }

        /// <summary>A cut-out of the view of a camera at <paramref name="pos"/>/<paramref name="rot"/> as a camera of its
        /// own: same position, aimed at the cut-out's centre (no roll), field of view of the cut-out's height.</summary>
        /// <param name="aspectFull">Width/height of the full view.</param>
        /// <param name="cu">Centre, −1…1 of the full view's half width (right positive).</param>
        /// <param name="cv">Centre, −1…1 of the full view's half height (up positive).</param>
        /// <param name="halfV">Half height of the cut-out as a share of the full view's half height (1 = full).</param>
        public static FrameResult Aim(V3 pos, Q rot, float vFovDeg, float aspectFull, float cu, float cv, float halfV, CaptureFormat format,
            float distance = 0f)
        {
            V3 fw = rot.Rotate(V3.Forward), rt = rot.Rotate(V3.Right), up = rot.Rotate(V3.Up);
            float tv = (float)Math.Tan(vFovDeg * Math.PI / 360.0), th = tv * aspectFull;
            V3 dir = fw + rt * (cu * th) + up * (cv * tv);
            float len = dir.Length;
            V3 n = dir * (1f / len);
            float yaw = (float)(Math.Atan2(n.X, n.Z) * 180.0 / Math.PI);
            float pitch = (float)(-Math.Asin(Math.Max(-1f, Math.Min(1f, n.Y))) * 180.0 / Math.PI);
            float vFov = (float)(2.0 * Math.Atan(halfV * tv / len) * 180.0 / Math.PI);
            return new FrameResult
            {
                Position = pos,
                Rotation = Q.FromEuler(new V3(pitch, yaw, 0)),
                PitchUsed = pitch,
                VFov = vFov,
                Format = format,
                Distance = distance
            };
        }
    }
}
