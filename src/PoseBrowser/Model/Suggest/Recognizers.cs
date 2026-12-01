using System;
using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Soft thresholds for the posture rules (ramps: value below Lo → 0, above Hi → 1). Calibrated on the user's
    /// tagged library with scripts/TagCalibration (plan Task 5).</summary>
    public sealed class PostureThresholds
    {
        // Calibrated 2026-12-01 with scripts/TagCalibration -sweep on the user's library (2,409 poses with a posture tag):
        // pre-selected precision Standing 98 %, Sitting 90 %, Lying 86 %, Kneeling 67 % (→ capped, never pre-selected).
        public float LyingTiltLo = 70, LyingTiltHi = 70.01f;
        public float UprightTiltLo = 55, UprightTiltHi = 65;
        public float StandHipLo = 0.4f, StandHipHi = 0.6f;
        public float StandKneeBendLo = 70, StandKneeBendHi = 100;
        public float KneelKneeFloorLo = 0.02f, KneelKneeFloorHi = 0.08f;
        public float KneelHipLo = 0.12f, KneelHipHi = 0.25f;
        public float SitHipLo = 0.7f, SitHipHi = 0.8f;
        public float SitHipBendLo = 10, SitHipBendHi = 60;
        public float AnimScore = 0.6f;
        /// <summary>Kneeling reached only 67 % precision: shown, never pre-selected (score stays below 0.75).</summary>
        public float KneelingMaxScore = 0.7f;
    }

    /// <summary>Stage-1 recognizers (spec §4.1): posture from skeleton features and base animation, gender from the header.</summary>
    public static class Recognizers
    {
        public static PostureThresholds Thresholds = new PostureThresholds();

        /// <summary>Whether gender suggestions are pre-selected (header agreement with the user's tags ≥ 90 %, Task 5).</summary>
        public static bool GenderPreselect = true;

        public static readonly string[] PostureTags = { "Standing", "Sitting", "Lying", "Kneeling" };

        private static float Ramp(float x, float lo, float hi) => x <= lo ? 0f : x >= hi ? 1f : (x - lo) / (hi - lo);

        public static IEnumerable<Scored> Posture(PoseFeatures? f, string? animName, TagDictionary dict)
        {
            var score = new Dictionary<string, (float s, List<string> why)>(StringComparer.OrdinalIgnoreCase);
            void Add(string tag, float s, string why)
            {
                if (s < 0.05f) return;
                if (score.TryGetValue(tag, out var cur))
                {
                    cur.why.Add(why);
                    score[tag] = (1f - (1f - cur.s) * (1f - s), cur.why);
                }
                else score[tag] = (s, new List<string> { why });
            }

            if (f != null && f.Values.Length >= PoseFeatures.Count)
            {
                var t = Thresholds;
                float hip = f[PoseFeatures.HipHeight], tilt = f[PoseFeatures.TrunkTilt];
                float kneeFloor = Math.Min(f[PoseFeatures.KneeFloorL], f[PoseFeatures.KneeFloorR]);
                float kneeBend = Math.Max(f[PoseFeatures.KneeBendL], f[PoseFeatures.KneeBendR]);
                float hipBend = Math.Max(f[PoseFeatures.HipBendL], f[PoseFeatures.HipBendR]);
                bool headBelow = f[PoseFeatures.HeadBelowHip] > 0.5f;
                float upright = 1f - Ramp(tilt, t.UprightTiltLo, t.UprightTiltHi);

                Add("Lying", Math.Max(Ramp(tilt, t.LyingTiltLo, t.LyingTiltHi), headBelow ? 0.9f : 0f), headBelow ? "head below hips" : "trunk horizontal");
                Add("Standing", upright * Ramp(hip, t.StandHipLo, t.StandHipHi) * (1f - Ramp(kneeBend, t.StandKneeBendLo, t.StandKneeBendHi)), "hips high, legs straight");
                Add("Kneeling", Math.Min(t.KneelingMaxScore, upright * (1f - Ramp(kneeFloor, t.KneelKneeFloorLo, t.KneelKneeFloorHi)) * Ramp(hip, t.KneelHipLo, t.KneelHipHi)), "knee on the floor");
                Add("Sitting", upright * (1f - Ramp(hip, t.SitHipLo, t.SitHipHi)) * Ramp(hipBend, t.SitHipBendLo, t.SitHipBendHi), "hips low, hips bent");
            }

            if (!string.IsNullOrEmpty(animName))
                foreach (var tok in Words.Tokenize(animName!, "", dict))
                    if (dict.TryTag(tok, out var tag) && PostureTags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                        Add(tag, Thresholds.AnimScore, "base animation: " + animName);

            return score.Select(kv => new Scored(kv.Key, kv.Value.s, string.Join(", ", kv.Value.why.Distinct().ToArray()))).ToList();
        }

        /// <summary>Studio sex (0 male, 1 female) → Male/Female; null when unknown.</summary>
        public static Scored? Gender(int sex) =>
            sex == 0 ? new Scored("Male", 1f, "saved as male") : sex == 1 ? new Scored("Female", 1f, "saved as female") : (Scored?)null;
    }
}
