using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>Body part the camera is turned to and that stays in the image when zooming (spec v3).</summary>
    public enum CaptureAnchor { Head, Chest, Hips }

    /// <summary>One character as the view chooser sees it (world space). <see cref="HeadForward"/>/<see cref="HeadUp"/>
    /// are the axes of the anchor bone (the head by default).</summary>
    public sealed class FigureView
    {
        public V3 Head, HeadForward, Pelvis;
        /// <summary>Head bone up axis (crown direction); used when the face points steeply up or down.</summary>
        public V3 HeadUp;
        public float Weight = 1f;
    }

    public readonly struct ViewChoice
    {
        /// <summary>Yaw of the camera's view direction (Unity Euler Y).</summary>
        public readonly float YawDeg;
        public readonly float PitchDeg;
        /// <summary>The focus face points steeply up/down (prone/supine): body axis used, camera steeper.</summary>
        public readonly bool Steep;

        public ViewChoice(float yaw, float pitch, bool steep)
        {
            YawDeg = yaw;
            PitchDeg = pitch;
            Steep = steep;
        }
    }

    /// <summary>Spec §5: the camera comes from the side the faces look to — as many faces as possible visible, the
    /// focus figure's face always. Prone/supine faces fall back to the pelvis→head direction with a steeper pitch.</summary>
    public static class ViewDirection
    {
        private const float MinHorizontal = 0.35f, SteepExtraPitch = 25f, FocusWeight = 3f, Visible = -1e-3f, MaxPitch = 89f;

        public static ViewChoice Choose(IReadOnlyList<FigureView> figs, int focus, float sideAngleDeg, float basePitchDeg)
        {
            if (figs == null || figs.Count == 0) throw new ArgumentException("no figures", nameof(figs));
            if (focus < 0 || focus >= figs.Count) focus = 0;

            var facing = new V3[figs.Count];
            bool focusSteep = false;
            for (int i = 0; i < figs.Count; i++)
            {
                var f = figs[i];
                var h = new V3(f.HeadForward.X, 0, f.HeadForward.Z);
                bool steep = h.Length < MinHorizontal;
                if (steep)
                {
                    // lying (body roughly horizontal): look along pelvis→head; upright but looking steeply down/up:
                    // the crown tilts toward the face when looking down and away from it when looking up
                    var body = f.Head - f.Pelvis;
                    var flat = new V3(body.X, 0, body.Z);
                    if (flat.Length >= 0.5f * body.Length) h = flat;
                    else
                    {
                        var up = new V3(f.HeadUp.X, 0, f.HeadUp.Z) * (f.HeadForward.Y <= 0 ? 1f : -1f);
                        h = up.Length > 0.05f ? up : flat;
                    }
                }
                facing[i] = h.Normalized;
                if (i == focus) focusSteep = steep;
            }

            // candidates: every 15° plus each figure's exact facing (so a single figure is framed exactly)
            var cands = new List<float>();
            for (int a = 0; a < 360; a += 15) cands.Add(a);
            foreach (var f in facing)
                if (f.Length > 0.5f) cands.Add(YawOf(f));

            float focusYaw = facing[focus].Length > 0.5f ? YawOf(facing[focus]) : 0f;
            float bestYaw = focusYaw, bestScore = float.MinValue, bestTie = float.MaxValue;
            foreach (float psi in cands)
            {
                V3 toCam = Dir(psi);
                if (facing[focus].Length > 0.5f && V3.Dot(facing[focus], toCam) < Visible) continue;
                float score = 0;
                for (int i = 0; i < figs.Count; i++)
                {
                    float d = V3.Dot(facing[i], toCam);
                    if (d < Visible) continue;
                    float w = (figs[i].Weight > 0 ? figs[i].Weight : 1f) * (i == focus ? FocusWeight : 1f);
                    score += w * (1f + 0.25f * Math.Max(0f, d));
                }
                float tie = Delta(psi, focusYaw);
                if (score > bestScore + 1e-4f || (Math.Abs(score - bestScore) <= 1e-4f && tie < bestTie))
                {
                    bestScore = score;
                    bestTie = tie;
                    bestYaw = psi;
                }
            }

            // a positive side offset goes to the side that keeps the focus face turned to the camera, a negative one
            // to the other side (full range −180…180: 180 = from behind)
            float side = Math.Max(-180f, Math.Min(180f, sideAngleDeg)), abs = Math.Abs(side);
            float pref = 1f;
            if (facing[focus].Length > 0.5f && V3.Dot(facing[focus], Dir(bestYaw - abs)) > V3.Dot(facing[focus], Dir(bestYaw + abs)) + 1e-4f)
                pref = -1f;
            float viewYaw = Norm(bestYaw + pref * side + 180f);
            float pitch = Math.Max(-MaxPitch, Math.Min(MaxPitch, basePitchDeg + (focusSteep ? SteepExtraPitch : 0f)));
            return new ViewChoice(viewYaw, pitch, focusSteep);
        }

        private static V3 Dir(float yawDeg)
        {
            double r = yawDeg * Math.PI / 180.0;
            return new V3((float)Math.Sin(r), 0, (float)Math.Cos(r));
        }

        private static float YawOf(V3 v) => Norm((float)(Math.Atan2(v.X, v.Z) * 180.0 / Math.PI));

        private static float Norm(float a)
        {
            a %= 360f;
            return a < 0 ? a + 360f : a;
        }

        private static float Delta(float a, float b)
        {
            float d = Math.Abs(Norm(a) - Norm(b));
            return d > 180f ? 360f - d : d;
        }
    }
}
