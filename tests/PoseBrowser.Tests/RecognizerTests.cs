using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class RecognizerTests
    {
        private static readonly TagDictionary Dict = TagDictionary.Load();

        private static PoseFeatures F(float hip, float tilt, float kneeFloor, float kneeBend, float hipBend, bool headBelow = false)
        {
            var v = new float[PoseFeatures.Count];
            v[PoseFeatures.HipHeight] = hip;
            v[PoseFeatures.TrunkTilt] = tilt;
            v[PoseFeatures.KneeFloorL] = v[PoseFeatures.KneeFloorR] = kneeFloor;
            v[PoseFeatures.KneeBendL] = v[PoseFeatures.KneeBendR] = kneeBend;
            v[PoseFeatures.HipBendL] = v[PoseFeatures.HipBendR] = hipBend;
            v[PoseFeatures.HeadBelowHip] = headBelow ? 1 : 0;
            return new PoseFeatures(v, new float[0]);
        }

        private static string[] Tags(PoseFeatures? f, string? anim = null, float min = 0.5f) =>
            Recognizers.Posture(f, anim, Dict).Where(s => s.Score >= min).Select(s => s.Tag).OrderBy(t => t).ToArray();

        [Fact]
        public void Standing_features_give_Standing_only() =>
            Assert.Equal(new[] { "Standing" }, Tags(F(hip: 0.92f, tilt: 5, kneeFloor: 0.45f, kneeBend: 5, hipBend: 5)));

        [Fact]
        public void Chair_sit_features_give_Sitting() =>
            Assert.Equal(new[] { "Sitting" }, Tags(F(hip: 0.45f, tilt: 10, kneeFloor: 0.45f, kneeBend: 90, hipBend: 90)));

        [Fact]
        public void Kneel_features_give_Kneeling() =>
            Assert.Equal(new[] { "Kneeling" }, Tags(F(hip: 0.55f, tilt: 10, kneeFloor: 0.02f, kneeBend: 90, hipBend: 5)));

        [Fact]
        public void Lying_features_give_Lying() =>
            Assert.Equal(new[] { "Lying" }, Tags(F(hip: 0.1f, tilt: 88, kneeFloor: 0.05f, kneeBend: 5, hipBend: 5)));

        [Fact]
        public void Borderline_gives_two_postures()
        {
            // seiza-like: knees on the floor, hips low on the heels → kneeling and sitting both plausible
            var t = Tags(F(hip: 0.2f, tilt: 10, kneeFloor: 0.02f, kneeBend: 150, hipBend: 60), min: 0.4f);
            Assert.Contains("Kneeling", t);
            Assert.Contains("Sitting", t);
        }

        [Fact]
        public void Scores_carry_reasons()
        {
            var s = Recognizers.Posture(F(0.92f, 5, 0.45f, 5, 5), null, Dict).First(x => x.Tag == "Standing");
            Assert.False(string.IsNullOrEmpty(s.Reason));
        }

        [Fact]
        public void Null_features_with_sit_anim_gives_Sitting_from_anim()
        {
            var s = Assert.Single(Recognizers.Posture(null, "椅子座り01", Dict));
            Assert.Equal("Sitting", s.Tag);
            Assert.Contains("base animation", s.Reason);
        }

        [Fact]
        public void Null_features_without_anim_gives_nothing() =>
            Assert.Empty(Recognizers.Posture(null, null, Dict));

        [Fact]
        public void Gender_maps_sex()
        {
            Assert.Equal("Male", Recognizers.Gender(0)!.Value.Tag);
            Assert.Equal("Female", Recognizers.Gender(1)!.Value.Tag);
            Assert.Null(Recognizers.Gender(-1));
            Assert.Equal(1f, Recognizers.Gender(1)!.Value.Score);
        }
    }
}
