using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class CapturePlannerTests
    {
        private static CapturePoseIn P(int i, bool png = true, int gen = 0, string? group = null) =>
            new CapturePoseIn { Index = i, Name = "p" + i, IsPng = png, CaptureGen = gen, GroupId = group };

        private static CapturePlan Plan(int[] view, List<CapturePoseIn> poses, List<CaptureGroupIn>? groups = null, int gen = 1,
            System.Func<IReadOnlyList<int>, string?>? assign = null) =>
            CapturePlanner.Plan(view, poses, groups ?? new List<CaptureGroupIn>(), gen, assign ?? (_ => null));

        [Fact]
        public void Singles_classified()
        {
            var poses = new List<CapturePoseIn> { P(0, png: false), P(1), P(2, gen: 2), P(3, gen: 1) };
            var plan = Plan(new[] { 0, 1, 2, 3 }, poses, gen: 2);
            Assert.Equal(new[] { CaptureClass.NoImage, CaptureClass.OldImage, CaptureClass.AutoCaptured, CaptureClass.OldImage },
                plan.Jobs.Select(j => j.Class).ToArray());
            Assert.All(plan.Jobs, j => Assert.Equal(1, j.ImageCount));
        }

        [Fact]
        public void Group_with_one_visible_member_is_planned_whole()
        {
            var poses = new List<CapturePoseIn> { P(0, group: "g"), P(1, group: "g"), P(2, group: "g"), P(3) };
            var groups = new List<CaptureGroupIn> { new CaptureGroupIn { Id = "g", Name = "Trio", Members = new[] { 0, 1, 2 } } };
            var plan = Plan(new[] { 3, 1 }, poses, groups);
            Assert.Equal(2, plan.Jobs.Count);
            var g = plan.Jobs[1];
            Assert.True(g.IsGroup);
            Assert.Equal("g", g.GroupId);
            Assert.Equal(new[] { 0, 1, 2 }, g.Members);
            Assert.Equal(4, g.ImageCount);
            Assert.DoesNotContain(plan.Jobs, j => !j.IsGroup && j.PoseIndex != 3);
        }

        [Fact]
        public void Group_auto_only_when_image_and_all_members_marked()
        {
            var poses = new List<CapturePoseIn> { P(0, gen: 1, group: "g"), P(1, gen: 1, group: "g"), P(2, gen: 1, group: "h"), P(3, gen: 0, group: "h") };
            var groups = new List<CaptureGroupIn>
            {
                new CaptureGroupIn { Id = "g", Name = "G", Members = new[] { 0, 1 }, ImageGen = 1 },
                new CaptureGroupIn { Id = "h", Name = "H", Members = new[] { 2, 3 }, ImageGen = 1 },
            };
            var plan = Plan(new[] { 0, 2 }, poses, groups);
            Assert.Equal(CaptureClass.AutoCaptured, plan.Jobs[0].Class);
            Assert.Equal(CaptureClass.OldImage, plan.Jobs[1].Class);

            groups[0].ImageGen = 0;
            Assert.Equal(CaptureClass.OldImage, Plan(new[] { 0 }, poses, groups).Jobs[0].Class);
        }

        [Fact]
        public void Group_without_any_image_is_NoImage()
        {
            var poses = new List<CapturePoseIn> { P(0, png: false, group: "g"), P(1, png: false, group: "g") };
            var groups = new List<CaptureGroupIn> { new CaptureGroupIn { Id = "g", Name = "G", Members = new[] { 0, 1 } } };
            Assert.Equal(CaptureClass.NoImage, Plan(new[] { 0 }, poses, groups).Jobs[0].Class);
        }

        [Fact]
        public void Extra_characters_allowed_for_group()
        {
            var poses = new List<CapturePoseIn> { P(0, group: "g"), P(1, group: "g") };
            var groups = new List<CaptureGroupIn> { new CaptureGroupIn { Id = "g", Name = "Pair", Members = new[] { 0, 1 } } };
            var asked = new List<int[]>();
            var plan = Plan(new[] { 0, 1 }, poses, groups, assign: l => { asked.Add(l.ToArray()); return null; });
            Assert.Single(plan.Jobs);
            Assert.Equal(new[] { 0, 1 }, Assert.Single(asked));
        }

        [Fact]
        public void Single_pose_skip_reason_from_assigner()
        {
            var plan = Plan(new[] { 0 }, new List<CapturePoseIn> { P(0) }, assign: _ => "no matching character (Male)");
            Assert.Empty(plan.Jobs);
            var s = Assert.Single(plan.Skipped);
            Assert.Equal("p0", s.Name);
            Assert.Equal("no matching character (Male)", s.Reason);
        }

        [Fact]
        public void Skipped_group_members_not_planned_as_singles()
        {
            var poses = new List<CapturePoseIn> { P(0, group: "g"), P(1, group: "g") };
            var groups = new List<CaptureGroupIn> { new CaptureGroupIn { Id = "g", Name = "Pair", Members = new[] { 0, 1 } } };
            var plan = Plan(new[] { 0, 1 }, poses, groups, assign: l => l.Count == 2 ? "needs 2 characters (1 selected)" : null);
            Assert.Empty(plan.Jobs);
            var s = Assert.Single(plan.Skipped);
            Assert.Equal("Pair", s.Name);
        }

        [Fact]
        public void Group_member_stays_single_when_its_group_is_not_expanded()
        {
            var poses = new List<CapturePoseIn> { P(0, group: "g"), P(1, group: "g"), P(2, group: "h"), P(3, group: "h") };
            var groups = new List<CaptureGroupIn>
            {
                new CaptureGroupIn { Id = "g", Name = "G", Members = new[] { 0, 1 } },
                new CaptureGroupIn { Id = "h", Name = "H", Members = new[] { 2, 3 } },
            };
            var plan = CapturePlanner.Plan(new[] { 0, 2 }, poses, groups, 1, _ => null, expandGroups: new HashSet<string> { "h" });
            Assert.Equal(2, plan.Jobs.Count);
            Assert.False(plan.Jobs[0].IsGroup);
            Assert.Equal(0, plan.Jobs[0].PoseIndex);
            Assert.Equal(1, plan.Jobs[0].ImageCount);
            Assert.True(plan.Jobs[1].IsGroup);
            Assert.Equal("h", plan.Jobs[1].GroupId);
        }

        [Fact]
        public void Images_counts_by_chosen_classes()
        {
            var poses = new List<CapturePoseIn> { P(0, png: false), P(1), P(2, gen: 1), P(3, group: "g"), P(4, group: "g") };
            var groups = new List<CaptureGroupIn> { new CaptureGroupIn { Id = "g", Name = "Pair", Members = new[] { 3, 4 } } };
            var plan = Plan(new[] { 0, 1, 2, 3 }, poses, groups);
            var chosen = new HashSet<CaptureClass> { CaptureClass.NoImage, CaptureClass.OldImage };
            Assert.Equal(1 + 1 + 3, plan.Images(chosen));
            Assert.Equal(1, plan.Images(CaptureClass.AutoCaptured));
            Assert.Equal(3, plan.Chosen(chosen).Count());
        }
    }
}
