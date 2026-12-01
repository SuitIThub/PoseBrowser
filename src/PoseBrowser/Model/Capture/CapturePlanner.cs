using System;
using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>The three start-dialog classes (spec §4.2).</summary>
    public enum CaptureClass { NoImage, OldImage, AutoCaptured }

    public sealed class CapturePoseIn
    {
        public int Index;
        public string Name = "";
        public bool IsPng;
        public int CaptureGen;
        public string? GroupId;
    }

    public sealed class CaptureGroupIn
    {
        public string Id = "";
        public string Name = "";
        public int[] Members = new int[0];
        /// <summary>Mark generation of the group card image (0 = no image or no mark).</summary>
        public int ImageGen;
    }

    public sealed class CaptureJob
    {
        public bool IsGroup;
        public int PoseIndex = -1;
        public string? GroupId;
        public int[] Members = new int[0];
        public CaptureClass Class;
        public int ImageCount;
    }

    public sealed class CaptureSkip
    {
        public string Name = "";
        public string Reason = "";
    }

    public sealed class CapturePlan
    {
        public List<CaptureJob> Jobs = new List<CaptureJob>();
        public List<CaptureSkip> Skipped = new List<CaptureSkip>();

        public int Images(CaptureClass c) => Jobs.Where(j => j.Class == c).Sum(j => j.ImageCount);
        public int Images(ISet<CaptureClass> chosen) => Jobs.Where(j => chosen.Contains(j.Class)).Sum(j => j.ImageCount);
        public int Images() => Jobs.Sum(j => j.ImageCount);
        public IEnumerable<CaptureJob> Chosen(ISet<CaptureClass> chosen) => Jobs.Where(j => chosen.Contains(j.Class));
    }

    /// <summary>Spec §4.1: what the gallery shows → capture jobs (single poses, whole groups) and skip reasons.</summary>
    public static class CapturePlanner
    {
        /// <param name="assign">null when these pose indices can be put on the selected characters, else the reason.</param>
        /// <param name="expandGroups">Groups that become whole group jobs (null = every group); members of other groups are
        /// captured as single poses.</param>
        public static CapturePlan Plan(IReadOnlyList<int> viewPoses, IReadOnlyList<CapturePoseIn> poses, IReadOnlyList<CaptureGroupIn> groups,
            int currentGen, Func<IReadOnlyList<int>, string?> assign, ISet<string>? expandGroups = null)
        {
            var plan = new CapturePlan();
            var byIndex = new Dictionary<int, CapturePoseIn>();
            foreach (var p in poses) byIndex[p.Index] = p;
            var byId = new Dictionary<string, CaptureGroupIn>(StringComparer.Ordinal);
            foreach (var g in groups) byId[g.Id] = g;
            var doneGroups = new HashSet<string>(StringComparer.Ordinal);

            foreach (int idx in viewPoses)
            {
                if (!byIndex.TryGetValue(idx, out var pose)) continue;
                if (pose.GroupId != null && byId.TryGetValue(pose.GroupId, out var group) && group.Members.Length > 0 &&
                    (expandGroups == null || expandGroups.Contains(group.Id)))
                {
                    if (!doneGroups.Add(group.Id)) continue;
                    string? why = assign(group.Members);
                    if (why != null)
                    {
                        plan.Skipped.Add(new CaptureSkip { Name = group.Name, Reason = why });
                        continue;
                    }
                    plan.Jobs.Add(new CaptureJob
                    {
                        IsGroup = true,
                        GroupId = group.Id,
                        Members = group.Members.ToArray(),
                        Class = GroupClass(group, byIndex, currentGen),
                        ImageCount = group.Members.Length + 1
                    });
                    continue;
                }
                string? reason = assign(new[] { idx });
                if (reason != null)
                {
                    plan.Skipped.Add(new CaptureSkip { Name = pose.Name, Reason = reason });
                    continue;
                }
                plan.Jobs.Add(new CaptureJob { PoseIndex = idx, Members = new[] { idx }, Class = PoseClass(pose, currentGen), ImageCount = 1 });
            }
            return plan;
        }

        public static CaptureClass PoseClass(CapturePoseIn p, int currentGen) =>
            !p.IsPng ? CaptureClass.NoImage : CaptureMarker.IsValid(p.CaptureGen, currentGen) ? CaptureClass.AutoCaptured : CaptureClass.OldImage;

        private static CaptureClass GroupClass(CaptureGroupIn g, Dictionary<int, CapturePoseIn> byIndex, int currentGen)
        {
            bool allAuto = CaptureMarker.IsValid(g.ImageGen, currentGen), allDat = g.ImageGen == 0;
            foreach (int m in g.Members)
            {
                if (!byIndex.TryGetValue(m, out var p)) { allAuto = false; continue; }
                var c = PoseClass(p, currentGen);
                if (c != CaptureClass.AutoCaptured) allAuto = false;
                if (c != CaptureClass.NoImage) allDat = false;
            }
            return allAuto ? CaptureClass.AutoCaptured : allDat ? CaptureClass.NoImage : CaptureClass.OldImage;
        }
    }
}
