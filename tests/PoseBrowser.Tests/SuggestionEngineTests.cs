using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class SuggestionEngineTests : IDisposable
    {
        private readonly string _file = Path.Combine(Path.GetTempPath(), "pbsug-" + Guid.NewGuid().ToString("N") + ".tsv");

        public void Dispose()
        {
            try { File.Delete(_file); } catch { }
        }

        private static PoseFeatures Stand() => Feat(0.92f, 5, 0.45f, 5, 5);
        private static PoseFeatures Sit() => Feat(0.45f, 10, 0.45f, 90, 90);

        private static PoseFeatures Feat(float hip, float tilt, float kneeFloor, float kneeBend, float hipBend, float[]? fp = null)
        {
            var v = new float[PoseFeatures.Count];
            v[PoseFeatures.HipHeight] = hip;
            v[PoseFeatures.TrunkTilt] = tilt;
            v[PoseFeatures.KneeFloorL] = v[PoseFeatures.KneeFloorR] = kneeFloor;
            v[PoseFeatures.KneeBendL] = v[PoseFeatures.KneeBendR] = kneeBend;
            v[PoseFeatures.HipBendL] = v[PoseFeatures.HipBendR] = hipBend;
            return new PoseFeatures(v, fp ?? new float[] { 0, 0, 0 });
        }

        private static PoseIn P(int i, string rel, PoseFeatures? f = null, int sex = 1, string[]? tags = null, string? group = null) =>
            new PoseIn { Index = i, Rel = rel, Name = "", Sex = sex, F = f, OwnTags = tags ?? new string[0], GroupId = group };

        private SuggestionSet Run(List<PoseIn> poses, List<GroupIn>? groups = null, SuggestionStore? store = null) =>
            SuggestionEngine.Run(new SuggestInput { Poses = poses, Groups = groups ?? new List<GroupIn>(), Translate = _ => null, Generation = 1 },
                store ?? new SuggestionStore(_file), TagDictionary.Load());

        private static IEnumerable<string> TagsFor(SuggestionSet s, int pose) =>
            s.All.Where(x => x.Target == SuggestTarget.Pose && x.PoseIndex == pose).Select(x => x.Tag);

        [Fact]
        public void Cold_start_suggests_posture_gender_and_words()
        {
            var poses = new List<PoseIn> { P(0, "Yoga/a.png", Stand(), sex: 1), P(1, "Chairs/sofa_b.png", Sit(), sex: 0) };
            var s = Run(poses);
            Assert.Contains("Standing", TagsFor(s, 0));
            Assert.Contains("Female", TagsFor(s, 0));
            Assert.Contains("Yoga", TagsFor(s, 0));
            Assert.Contains("Sitting", TagsFor(s, 1));
            Assert.Contains("Male", TagsFor(s, 1));
            Assert.Contains("Sofa", TagsFor(s, 1));
            Assert.All(s.All, x => Assert.True(x.IsNewTag));
            var bucket = s.ByTag.First(b => b.Tag == "Standing");
            Assert.True(bucket.IsNewTag);
            Assert.Equal("posture", bucket.Items[0].NewTagCategory);
        }

        [Fact]
        public void Owned_tag_not_suggested()
        {
            var s = Run(new List<PoseIn> { P(0, "a.png", Stand(), tags: new[] { "standing" }) });
            Assert.DoesNotContain("Standing", TagsFor(s, 0), StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void Effective_group_tag_not_suggested_to_member()
        {
            var poses = new List<PoseIn> { P(0, "c/f.png", Stand(), 1, group: "g"), P(1, "c/m.png", Stand(), 0, group: "g") };
            var groups = new List<GroupIn> { new GroupIn { Id = "g", Name = "Pair", Members = new[] { 0, 1 }, Tags = new[] { "Standing" } } };
            var s = Run(poses, groups);
            Assert.DoesNotContain("Standing", TagsFor(s, 0));
            Assert.DoesNotContain("Standing", TagsFor(s, 1));
            Assert.DoesNotContain(s.All, x => x.Target == SuggestTarget.Group && x.Tag == "Standing");
        }

        [Fact]
        public void Majority_member_tag_lifts_to_group()
        {
            var poses = new List<PoseIn> { P(0, "c/f.png", Sit(), 1, group: "g"), P(1, "c/m.png", Sit(), 0, group: "g") };
            var groups = new List<GroupIn> { new GroupIn { Id = "g", Name = "Pair", Members = new[] { 0, 1 }, Tags = new string[0] } };
            var s = Run(poses, groups);
            var g = Assert.Single(s.All, x => x.Target == SuggestTarget.Group && x.Tag == "Sitting");
            Assert.Equal("g", g.GroupId);
            Assert.DoesNotContain("Sitting", TagsFor(s, 0)); // covered by the group suggestion
        }

        [Fact]
        public void Half_of_members_does_not_lift_to_group()
        {
            var poses = new List<PoseIn> { P(0, "c/f.png", Sit(), 1, group: "g"), P(1, "c/m.png", Stand(), 0, group: "g") };
            var groups = new List<GroupIn> { new GroupIn { Id = "g", Name = "Pair", Members = new[] { 0, 1 }, Tags = new string[0] } };
            var s = Run(poses, groups);
            Assert.DoesNotContain(s.All, x => x.Target == SuggestTarget.Group);
            Assert.Contains("Sitting", TagsFor(s, 0));
            Assert.Contains("Standing", TagsFor(s, 1));
        }

        [Fact]
        public void Gender_never_on_group()
        {
            var poses = new List<PoseIn> { P(0, "c/f1.png", Stand(), 1, group: "g"), P(1, "c/f2.png", Stand(), 1, group: "g"), P(2, "c/m.png", Stand(), 0, group: "g") };
            var groups = new List<GroupIn> { new GroupIn { Id = "g", Name = "Trio", Members = new[] { 0, 1, 2 }, Tags = new string[0] } };
            var s = Run(poses, groups);
            Assert.DoesNotContain(s.All, x => x.Target == SuggestTarget.Group && (x.Tag == "Male" || x.Tag == "Female"));
            Assert.Contains("Female", TagsFor(s, 0));
            Assert.Contains("Male", TagsFor(s, 2));
        }

        [Fact]
        public void Rejected_pair_not_suggested_again()
        {
            var store = new SuggestionStore(_file);
            store.Reject(SuggestTarget.Pose, "a.png", "Standing");
            var s = Run(new List<PoseIn> { P(0, "a.png", Stand()) }, store: store);
            Assert.DoesNotContain("Standing", TagsFor(s, 0));
        }

        [Fact]
        public void Store_roundtrip_and_remap_folder()
        {
            var a = new SuggestionStore(_file);
            a.Reject(SuggestTarget.Pose, "Old/x.png", "Sitting");
            a.Reject(SuggestTarget.Group, "gid", "Hug");
            a.RemapFolder("Old", "New");
            a.Save();
            var b = new SuggestionStore(_file);
            b.Load();
            Assert.True(b.IsRejected(SuggestTarget.Pose, "New/x.png", "sitting"));
            Assert.False(b.IsRejected(SuggestTarget.Pose, "Old/x.png", "Sitting"));
            Assert.True(b.IsRejected(SuggestTarget.Group, "gid", "Hug"));
            b.RemapPose("New/x.png", "y.png");
            Assert.True(b.IsRejected(SuggestTarget.Pose, "y.png", "Sitting"));
            b.Clear();
            Assert.Equal(0, b.Count);
        }

        [Fact]
        public void Multiple_postures_allowed()
        {
            var seiza = Feat(0.2f, 10, 0.02f, 150, 60);
            var s = SuggestionEngine.Run(new SuggestInput { Poses = new List<PoseIn> { P(0, "a.png", seiza) }, Groups = new List<GroupIn>(), Translate = _ => null },
                new SuggestionStore(_file), TagDictionary.Load(), minScore: 0.4f);
            Assert.Contains("Kneeling", TagsFor(s, 0));
            Assert.Contains("Sitting", TagsFor(s, 0));
        }

        [Fact]
        public void Knn_learns_from_tagged_neighbours()
        {
            var poses = new List<PoseIn>();
            for (int i = 0; i < 9; i++) poses.Add(P(i, $"x/{i}.png", Feat(0.92f, 5, 0.45f, 5, 5, new[] { 0.01f * i, 0, 0 }), tags: new[] { "Hug" }));
            poses.Add(P(9, "y/q.png", Feat(0.92f, 5, 0.45f, 5, 5, new[] { 0.02f, 0, 0 })));
            var s = Run(poses);
            var hug = Assert.Single(s.All, x => x.PoseIndex == 9 && x.Tag == "Hug");
            Assert.Contains(hug.Reasons, r => r.Contains("tagged Hug"));
            Assert.False(hug.IsNewTag);
        }

        [Fact]
        public void Preselection_rules()
        {
            var s = Run(new List<PoseIn> { P(0, "a.png", Stand(), sex: 1) });
            Assert.True(s.All.Single(x => x.Tag == "Standing").Preselected);
            bool keep = Recognizers.GenderPreselect;
            try
            {
                Recognizers.GenderPreselect = false;
                var s2 = Run(new List<PoseIn> { P(0, "a.png", Stand(), sex: 1) });
                Assert.False(s2.All.Single(x => x.Tag == "Female").Preselected);
            }
            finally { Recognizers.GenderPreselect = keep; }
        }

        [Fact]
        public void Invalidate_discards_running_pass()
        {
            var runner = new SuggestionRunner(new SuggestionStore(_file), TagDictionary.Load());
            var poses = Enumerable.Range(0, 3000).Select(i => P(i, $"f{i % 7}/p{i}.png", Stand())).ToList();
            runner.Request(new SuggestInput { Poses = poses, Groups = new List<GroupIn>(), Translate = _ => null });
            runner.Invalidate(); // tags/library changed while the pass runs
            for (int i = 0; i < 300 && runner.Busy; i++) Thread.Sleep(10);
            Assert.False(runner.Busy);
            Assert.Null(runner.Poll());
        }

        [Fact]
        public void Stale_generation_discarded()
        {
            var runner = new SuggestionRunner(new SuggestionStore(_file), TagDictionary.Load());
            var input1 = new SuggestInput { Poses = new List<PoseIn> { P(0, "a.png", Stand()) }, Groups = new List<GroupIn>(), Translate = _ => null };
            var input2 = new SuggestInput { Poses = new List<PoseIn> { P(0, "a.png", Sit()) }, Groups = new List<GroupIn>(), Translate = _ => null };
            int g1 = runner.Request(input1);
            int g2 = runner.Request(input2);
            Assert.True(g2 > g1);
            SuggestionSet? got = null;
            for (int i = 0; i < 200 && got == null; i++)
            {
                got = runner.Poll();
                if (got == null) Thread.Sleep(10);
            }
            Assert.NotNull(got);
            Assert.Equal(g2, got!.Generation);
            Assert.Contains(got.All, x => x.Tag == "Sitting");
            Assert.Null(runner.Poll()); // taken once
        }
    }
}
