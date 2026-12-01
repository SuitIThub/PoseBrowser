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

        public static FrameResult Solve(IReadOnlyList<Sphere> s, float yawDeg, float pitchDeg, float vFovDeg, float margin, float floorY)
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
            FrameResult r = SolveAt(s, yawDeg, pitch, vFovDeg, margin);
            while (r.Position.Y < minCamY && pitch < MaxPitch)
            {
                pitch = Math.Min(MaxPitch, pitch + PitchStep);
                r = SolveAt(s, yawDeg, pitch, vFovDeg, margin);
            }
            return r;
        }

        private static FrameResult SolveAt(IReadOnlyList<Sphere> s, float yaw, float pitch, float vFov, float margin)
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
            foreach (var f in CaptureFormats.All)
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
    }
}
