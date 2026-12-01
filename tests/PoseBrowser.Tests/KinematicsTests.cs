using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class KinematicsTests
    {
        // sample_hs2_*.tsv (dumped in game): kind, key, name, rx|px, ry|py, rz|pz (FK euler or IK changeAmount.pos), wx, wy, wz (root frame)
        private sealed class Sample
        {
            public readonly Dictionary<string, (int key, V3 val, V3 world)> Fk = new Dictionary<string, (int, V3, V3)>();
            public readonly Dictionary<string, (int key, V3 val, V3 world)> Ik = new Dictionary<string, (int, V3, V3)>();
        }

        private static Sample Load(string sex)
        {
            var s = new Sample();
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "sample_hs2_" + sex + ".tsv");
            foreach (var line in File.ReadAllLines(path))
            {
                if (line.StartsWith("#")) continue;
                var c = line.Split('\t');
                float F(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
                var row = (int.Parse(c[1]), new V3(F(3), F(4), F(5)), new V3(F(6), F(7), F(8)));
                row.Item1 = c[0] == "fk" ? Skeleton.FkFileKey(row.Item1) : row.Item1;
                (c[0] == "fk" ? s.Fk : s.Ik)[c[2]] = row;
            }
            int ik0 = s.Ik.Count > 0 ? s.Ik.Values.Min(v => v.key) : 0;
            foreach (var k in s.Ik.Keys.ToList()) s.Ik[k] = (s.Ik[k].key - ik0, s.Ik[k].val, s.Ik[k].world);
            return s;
        }

        [Fact]
        public void Fk_solve_matches_50_real_poses_from_game()
        {
            // probe_hs2_female.tsv (in game, Ctrl+Shift+O): pose data as stored in the files + resulting bone positions
            var sk = Skeleton.ForSex(1)!;
            var poses = new Dictionary<string, (PoseData d, Dictionary<string, V3> w)>();
            foreach (var line in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "probe_hs2_female.tsv")))
            {
                if (line.StartsWith("#")) continue;
                var c = line.Split('	');
                if (!poses.TryGetValue(c[0], out var p)) poses[c[0]] = p = (new PoseData(), new Dictionary<string, V3>());
                float F(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
                if (c[1] == "fk") p.d.FK[int.Parse(c[2])] = new ChangeAmountData { Rot = new V3(F(3), F(4), F(5)) };
                else if (c[1] == "w") p.w[c[2]] = new V3(F(3), F(4), F(5));
            }
            Assert.True(poses.Count >= 40);
            foreach (var kv in poses)
            {
                var (d, w) = kv.Value;
                var mine = sk.SolveFk(d);
                float scale = (w["cf_J_LegLow01_L"] - w["cf_J_LegUp00_L"]).Length / (mine["cf_J_LegLow01_L"] - mine["cf_J_LegUp00_L"]).Length;
                float leg = (w["cf_J_Foot01_L"] - w["cf_J_LegLow01_L"]).Length + (w["cf_J_LegLow01_L"] - w["cf_J_LegUp00_L"]).Length;
                foreach (var b in w.Keys)
                {
                    float e = ((mine[b] - mine["cf_J_Hips"]) * scale - (w[b] - w["cf_J_Hips"])).Length / leg;
                    Assert.True(e < 0.06f, $"{kv.Key} {b}: error {e:0.00} leg lengths");
                }
            }
        }

        private static PoseData FkPose(Sample s, Action<Dictionary<string, V3>>? tweak = null)
        {
            var rots = s.Fk.ToDictionary(kv => kv.Key, kv => kv.Value.val);
            tweak?.Invoke(rots);
            var d = new PoseData { EnableFK = true };
            d.ActiveFK[3] = true; // body
            foreach (var kv in s.Fk.Where(k => k.Value.key >= 0)) d.FK[kv.Value.key] = new ChangeAmountData { Rot = rots[kv.Key], Scale = new V3(1, 1, 1) };
            return d;
        }

        private static PoseData IkPose(Sample s, Action<Dictionary<string, V3>>? tweak = null)
        {
            var pos = s.Ik.ToDictionary(kv => kv.Key, kv => kv.Value.val);
            tweak?.Invoke(pos);
            var d = new PoseData { EnableIK = true };
            for (int i = 0; i < 5; i++) d.ActiveIK[i] = true;
            foreach (var kv in s.Ik) d.IK[kv.Value.key] = new ChangeAmountData { Pos = pos[kv.Key], Scale = new V3(1, 1, 1) };
            return d;
        }

        private static bool Near(V3 a, V3 b, float tol) => Math.Abs(a.X - b.X) < tol && Math.Abs(a.Y - b.Y) < tol && Math.Abs(a.Z - b.Z) < tol;

        [Fact]
        public void Euler_order_matches_unity()
        {
            Assert.True(Near(Q.FromEuler(new V3(90, 0, 0)).Rotate(new V3(0, 0, 1)), new V3(0, -1, 0), 1e-4f));
            Assert.True(Near(Q.FromEuler(new V3(0, 90, 0)).Rotate(new V3(0, 0, 1)), new V3(1, 0, 0), 1e-4f));
            // Unity applies Z, then X, then Y
            Assert.True(Near(Q.FromEuler(new V3(90, 90, 0)).Rotate(new V3(0, 0, 1)), new V3(0, -1, 0), 1e-4f));
            Assert.True(Near(Q.FromEuler(new V3(0, 90, 90)).Rotate(new V3(1, 0, 0)), new V3(0, 1, 0), 1e-4f));
            Assert.True(Near(Q.FromEuler(new V3(90, 0, 90)).Rotate(new V3(1, 0, 0)), new V3(0, 0, 1), 1e-4f));
        }

        [Theory]
        [InlineData("female")]
        [InlineData("male")]
        public void Fk_solve_matches_game_positions(string sex)
        {
            var s = Load(sex);
            var sk = Skeleton.ForSex(sex == "female" ? 1 : 0)!;
            Assert.NotNull(sk);
            var world = sk.SolveFk(FkPose(s));
            V3 hips = world["cf_J_Hips"], gHips = s.Fk["cf_J_Hips"].world;
            // the game applies a uniform body scale below the hips; take it from one segment
            float scale = (s.Fk["cf_J_LegLow01_L"].world - s.Fk["cf_J_LegUp00_L"].world).Length / (world["cf_J_LegLow01_L"] - world["cf_J_LegUp00_L"]).Length;
            foreach (var bone in new[] { "cf_J_LegUp00_L", "cf_J_LegLow01_R", "cf_J_Foot01_L", "cf_J_Neck", "cf_J_Head", "cf_J_ArmLow01_L", "cf_J_Hand_R" })
            {
                V3 mine = (world[bone] - hips) * scale, game = s.Fk[bone].world - gHips;
                Assert.True(Near(mine, game, 0.05f), $"{bone}: {mine} vs {game}");
            }
        }

        [Fact]
        public void Rest_sample_is_standing()
        {
            var f = PoseFeatures.Compute(FkPose(Load("female")), 1)!;
            Assert.InRange(f[PoseFeatures.HipHeight], 0.85f, 1.1f);
            Assert.InRange(f[PoseFeatures.TrunkTilt], 0f, 15f);
            Assert.InRange(f[PoseFeatures.KneeBendL], 0f, 20f);
            Assert.InRange(f[PoseFeatures.HipBendL], 0f, 25f);
            Assert.Equal(0f, f[PoseFeatures.HeadBelowHip]);
            Assert.Equal(36, f.Fingerprint.Length);
        }

        [Fact]
        public void Synthetic_sit()
        {
            var f = PoseFeatures.Compute(FkPose(Load("female"), r =>
            {
                r["cf_J_LegUp00_L"] = r["cf_J_LegUp00_R"] = new V3(-90, 0, 0);
                r["cf_J_LegLow01_L"] = r["cf_J_LegLow01_R"] = new V3(90, 0, 0);
            }), 1)!;
            Assert.InRange(f[PoseFeatures.HipHeight], 0f, 0.6f);
            Assert.InRange(f[PoseFeatures.KneeBendL], 80f, 100f);
            Assert.InRange(f[PoseFeatures.HipBendR], 75f, 105f);
            Assert.InRange(f[PoseFeatures.TrunkTilt], 0f, 15f);
        }

        [Fact]
        public void Synthetic_lying()
        {
            var f = PoseFeatures.Compute(FkPose(Load("male"), r => r["cf_J_Hips"] = new V3(-90, 0, 0)), 0)!;
            Assert.True(f[PoseFeatures.TrunkTilt] > 70, "tilt " + f[PoseFeatures.TrunkTilt]);
        }

        [Fact]
        public void Synthetic_kneel()
        {
            var f = PoseFeatures.Compute(FkPose(Load("female"), r =>
            {
                r["cf_J_LegLow01_L"] = r["cf_J_LegLow01_R"] = new V3(90, 0, 0); // shins back and horizontal, thighs down
            }), 1)!;
            Assert.InRange(f[PoseFeatures.KneeFloorL], -0.05f, 0.08f);
            Assert.InRange(f[PoseFeatures.HipHeight], 0.35f, 0.65f);
        }

        [Fact]
        public void Fingerprint_is_yaw_invariant()
        {
            var s = Load("female");
            var a = PoseFeatures.Compute(FkPose(s, r => r["cf_J_LegUp00_L"] = new V3(-40, 0, 0)), 1)!;
            var b = PoseFeatures.Compute(FkPose(s, r => { r["cf_J_LegUp00_L"] = new V3(-40, 0, 0); r["cf_J_Hips"] = new V3(0, 120, 0); }), 1)!;
            float d = (float)Math.Sqrt(a.Fingerprint.Zip(b.Fingerprint, (x, y) => (x - y) * (x - y)).Sum());
            Assert.True(d < 1e-3f, "distance " + d);
        }

        [Fact]
        public void Ik_standing_sample_is_standing()
        {
            var f = PoseFeatures.Compute(IkPose(Load("female")), 1)!;
            Assert.InRange(f[PoseFeatures.HipHeight], 0.85f, 1.15f);
            Assert.InRange(f[PoseFeatures.TrunkTilt], 0f, 15f);
            Assert.Equal(36, f.Fingerprint.Length);
        }

        [Fact]
        public void Ik_sit_is_low_and_bent()
        {
            var f = PoseFeatures.Compute(IkPose(Load("male"), p =>
            {
                float y0 = p["f_t_leg_L(work)"].Y;
                foreach (var side in new[] { "L", "R" })
                {
                    var th = p["f_t_thigh_" + side + "(work)"];
                    p["f_t_thigh_" + side + "(work)"] = new V3(th.X, y0 + 0.4f, th.Z);
                    p["f_t_knee_" + side + "(work)"] = new V3(th.X, y0 + 0.42f, th.Z + 0.4f);
                    p["f_t_leg_" + side + "(work)"] = new V3(th.X, y0, th.Z + 0.42f);
                }
                p["f_t_hips(work)"] = new V3(0, y0 + 0.45f, 0);
                foreach (var k in p.Keys.Where(k => k.Contains("shoulder") || k.Contains("elbo") || k.Contains("arm")).ToList())
                    p[k] = new V3(p[k].X, p[k].Y - 0.6f, p[k].Z);
            }), 0)!;
            Assert.InRange(f[PoseFeatures.HipHeight], 0f, 0.6f);
            Assert.InRange(f[PoseFeatures.HipBendL], 60f, 110f);
        }

        [Fact]
        public void No_usable_data_gives_null()
        {
            Assert.Null(PoseFeatures.Compute(new PoseData(), 1));
            var bodyOff = FkPose(Load("female"));
            bodyOff.ActiveFK[3] = false; // FK only on hands etc.: body values are not the pose
            Assert.Null(PoseFeatures.Compute(bodyOff, 1));
            Assert.Null(PoseFeatures.Compute(FkPose(Load("female")), -1));
        }
    }
}
