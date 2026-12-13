using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class PosePartsTests
    {
        [Fact]
        public void Parse_and_format_round_trip()
        {
            PoseParts.Parse("FK:Chest, IK:Left arm", out int fk, out int ik);
            Assert.Equal(PoseParts.Breast, fk);
            Assert.Equal(PoseParts.LeftArm, ik);
            Assert.Equal("FK:Chest, IK:Left arm", PoseParts.Format(fk, ik));
        }

        [Fact]
        public void Parse_ignores_case_spaces_and_unknown_tokens()
        {
            PoseParts.Parse(" fk : right HAND ;ik:body| nonsense ,, FK:Skirt", out int fk, out int ik);
            Assert.Equal(PoseParts.RightHand | PoseParts.Skirt, fk);
            Assert.Equal(PoseParts.Body, ik);
        }

        [Fact]
        public void Empty_means_everything_loads()
        {
            PoseParts.Parse("", out int fk, out int ik);
            Assert.Equal(0, fk);
            Assert.Equal(0, ik);
            PoseParts.Parse(null, out fk, out ik);
            Assert.Equal(0, fk | ik);
            Assert.Equal("", PoseParts.Format(0, 0));
            Assert.Null(PoseParts.Summary(0, 0));
        }

        [Fact]
        public void Fk_body_and_ik_body_are_separate()
        {
            PoseParts.Parse("IK:Body", out int fk, out int ik);
            Assert.Equal(0, fk);
            Assert.Equal(PoseParts.Body, ik);
        }

        [Fact]
        public void Skip_uses_studio_bit_test()
        {
            // an arm bone carries Body | RightArm in Studio; skipping FK Body skips it
            Assert.True(PoseParts.IsSkipped(PoseParts.Body | PoseParts.RightArm, PoseParts.Body));
            Assert.False(PoseParts.IsSkipped(PoseParts.Breast, PoseParts.Body));
        }

        [Theory]
        [InlineData("cf_J_Hand_L", "cf_J_Hand_R")]
        [InlineData("cf_J_ArmUp00_R", "cf_J_ArmUp00_L")]
        [InlineData("f_t_arm_L(work)", "f_t_arm_R(work)")]
        [InlineData("cf_J_Mune00_t_L_00", "cf_J_Mune00_t_R_00")]
        [InlineData("cf_j_thumb01.L", "cf_j_thumb01.R")]
        public void Twin_names(string name, string twin) => Assert.Equal(twin, PoseMirror.TwinName(name));

        [Theory]
        [InlineData("cf_J_Neck")]
        [InlineData("cf_J_Hips")]
        [InlineData("cf_J_LegLow01")]   // L not after '_'
        [InlineData("cf_J_Lip")]        // _L followed by a letter
        [InlineData("")]
        public void Centre_bones_have_no_twin(string name) => Assert.Null(PoseMirror.TwinName(name));

        [Fact]
        public void Plan_swaps_sides_and_mirrors_centre()
        {
            var bones = new Dictionary<int, string>
            {
                { 1, "cf_J_Hips" }, { 2, "cf_J_Hand_L" }, { 3, "cf_J_Hand_R" }, { 4, "cf_J_Foot_L" }, // foot has no twin
            };
            var plan = PoseMirror.Plan(bones).ToDictionary(p => p.Key, p => p.Value);
            Assert.Equal(1, plan[1]);
            Assert.Equal(3, plan[2]);
            Assert.Equal(2, plan[3]);
            Assert.False(plan.ContainsKey(4));
        }

        [Fact]
        public void Mirrored_rotation_is_the_reflection_of_the_original()
        {
            var rnd = new System.Random(7);
            var probes = new[] { new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1), new V3(0.3f, -0.7f, 0.2f) };
            for (int n = 0; n < 200; n++)
            {
                var e = new V3((float)rnd.NextDouble() * 720 - 360, (float)rnd.NextDouble() * 720 - 360, (float)rnd.NextDouble() * 720 - 360);
                var q = Q.FromEuler(e);
                var qm = Q.FromEuler(PoseMirror.MirrorRotation(e));
                foreach (var v in probes)
                {
                    // R'(v) = M R(M v) with M = reflection across the YZ plane
                    var expected = PoseMirror.MirrorPosition(q.Rotate(PoseMirror.MirrorPosition(v)));
                    var got = qm.Rotate(v);
                    Assert.InRange((got - expected).Length, 0, 1e-3);
                }
            }
        }

        [Fact]
        public void Mirroring_twice_gives_the_original()
        {
            var e = new V3(10, 20, 30);
            var back = PoseMirror.MirrorRotation(PoseMirror.MirrorRotation(e));
            Assert.Equal(10, back.X, 3);
            Assert.Equal(20, back.Y, 3);
            Assert.Equal(30, back.Z, 3);
            var p = new V3(1, 2, 3);
            Assert.Equal(p, PoseMirror.MirrorPosition(PoseMirror.MirrorPosition(p)));
        }

        [Fact]
        public void Mirrored_angles_are_wrapped()
        {
            var m = PoseMirror.MirrorRotation(new V3(-10, 30, 0));
            Assert.Equal(350, m.X, 3);
            Assert.Equal(330, m.Y, 3);
            Assert.Equal(0, m.Z, 3);
        }
    }
}
