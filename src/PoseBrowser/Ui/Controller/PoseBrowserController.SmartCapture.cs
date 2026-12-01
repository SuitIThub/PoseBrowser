using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Studio;
using UnityEngine;
#if HS2 || AI
using HS2SandboxPlugin.PoseBrowserNext.Integration.Capture;
#endif

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Result of a smart-capture run (shown after it ends).</summary>
    internal sealed class SmartSummary
    {
        public int Captured, Failed, Skipped;
        public bool Cancelled;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>Smart capture (spec 2026-12-01-smart-capture): plans what the gallery shows against the selected
    /// characters, then captures every chosen entry automatically — framing, view direction and format computed from
    /// the measured character — and puts the scene back afterwards.</summary>
    internal sealed partial class PoseBrowserController
    {
        public CapturePlan? SmartPlan { get; private set; }
        public bool SmartCaptureActive { get; private set; }
        public bool SmartCapturePaused { get; private set; }
        public string SmartProgressText { get; private set; } = "";
        public Texture2D? SmartLastImage { get; private set; }
        public SmartSummary? LastSmartSummary { get; set; }

#if HS2 || AI
        public bool SmartCaptureAvailable => true;
#else
        public bool SmartCaptureAvailable => false;
#endif

        public static int SmartGeneration => PoseBrowserNextConfig.SmartCaptureGeneration?.Value ?? 1;

        private bool _smartCancel;
        /// <summary>While a smart-capture run is active, library notifications are collected and sent once at the end
        /// (each one reorders Items and rebuilds the view).</summary>
        private List<string>? _deferRemoved, _deferChanged;

        private void NotifyLibrary(string oldPath, string newPath)
        {
            bool moved = !string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);
            if (_deferChanged != null)
            {
                if (moved) _deferRemoved!.Add(oldPath);
                _deferChanged.Add(newPath);
                return;
            }
            if (moved) Library.NotifyMoved(oldPath, newPath);
            else Library.NotifyChanged(newPath);
        }

        private void FlushDeferredLibraryNotes()
        {
            var removed = _deferRemoved;
            var changed = _deferChanged;
            _deferRemoved = _deferChanged = null;
            if (changed != null && removed != null && (changed.Count > 0 || removed.Count > 0))
                Library.NotifyBatch(removed, changed);
        }
        private float _smartSelCheckAt;
        private int _smartSelHash;
        private object? _smartPlanResult;
        private int _smartPlanView = -1, _smartPlanSel, _smartPlanGen, _smartPlanEntries;
        private readonly Dictionary<string, (long Ticks, int Gen)> _groupImageGen = new Dictionary<string, (long, int)>(StringComparer.Ordinal);

        /// <summary>Called from <see cref="Tick"/>: keeps <see cref="SmartPlan"/> current without per-frame work.</summary>
        private void SmartCaptureTick(float now)
        {
#if HS2 || AI
            if (SmartCaptureActive) return;
            if (now >= _smartSelCheckAt)
            {
                _smartSelCheckAt = now + 0.5f;
                _smartSelHash = SelectionHash();
            }
            if (!ReferenceEquals(_smartPlanResult, Result) || _smartPlanView != ViewVersion || _smartPlanSel != _smartSelHash ||
                _smartPlanGen != SmartGeneration || _smartPlanEntries != Entries.Count)
            {
                _smartPlanResult = Result;
                _smartPlanView = ViewVersion;
                _smartPlanSel = _smartSelHash;
                _smartPlanGen = SmartGeneration;
                _smartPlanEntries = Entries.Count;
                SmartPlan = BuildSmartPlan();
                SmartTooltip = BuildSmartTooltip();
                int n = SmartImageCount = SmartPlan.Images();
                SmartButtonLabel = n > 0 ? "Capture (" + n.ToString("N0") + ")" : "Capture";
            }
#endif
        }

        /// <summary>Button texts, rebuilt only with the plan (no per-frame strings).</summary>
        public string SmartTooltip { get; private set; } = "";
        public string SmartButtonLabel { get; private set; } = "Capture";
        public int SmartImageCount { get; private set; }

        private string BuildSmartTooltip()
        {
            var plan = SmartPlan;
            if (plan == null || plan.Skipped.Count == 0) return "Capture thumbnails for everything in view automatically";
            var lines = plan.Skipped.Take(8).Select(s => s.Name + ": " + s.Reason).ToList();
            if (plan.Skipped.Count > 8) lines.Add("… and " + (plan.Skipped.Count - 8) + " more");
            return "Skipped with the selected characters:\n" + string.Join("\n", lines);
        }

        public void PauseSmartCapture(bool paused) => SmartCapturePaused = paused;

        public void CancelSmartCapture() => _smartCancel = true;

#if HS2 || AI
        private int SelectionHash()
        {
            int h = 17;
            foreach (var c in _dataService.GetSelectedCharacters())
                h = h * 31 + (c?.objectInfo?.dicKey ?? 0);
            return h;
        }

        private int GroupImageGen(string groupId)
        {
            string path = GroupThumbPath(groupId);
            try
            {
                if (!File.Exists(path)) return 0;
                long t = File.GetLastWriteTimeUtc(path).Ticks;
                if (_groupImageGen.TryGetValue(groupId, out var c) && c.Ticks == t) return c.Gen;
                int g;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) g = CaptureMarker.Read(fs);
                _groupImageGen[groupId] = (t, g);
                return g;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private CapturePlan BuildSmartPlan()
        {
            var chars = _dataService.GetSelectedCharacters().Where(c => c != null).ToList();
            var poses = new List<CapturePoseIn>(Items.Count);
            for (int i = 0; i < Items.Count; i++)
                poses.Add(new CapturePoseIn
                {
                    Index = i,
                    Name = DisplayNameOf(i),
                    IsPng = Items[i].IsPng,
                    CaptureGen = i < Entries.Count ? Entries[i].CaptureGen : 0,
                    GroupId = Items[i].GroupId
                });
            var groups = new List<CaptureGroupIn>();
            foreach (var g in _groupDb.GroupsById.Values)
                groups.Add(new CaptureGroupIn { Id = g.Id, Name = g.Name ?? "", Members = GroupMembers(g.Id).ToArray(), ImageGen = GroupImageGen(g.Id) });
            var singleByGender = new Dictionary<string, string?>(StringComparer.Ordinal);
            return CapturePlanner.Plan(Result.Matches, poses, groups, SmartGeneration, idx => AssignReason(idx, chars, singleByGender));
        }

        /// <param name="singleCache">A single pose's answer depends only on its Male/Female tag: cached per rebuild.</param>
        private string? AssignReason(IReadOnlyList<int> idx, List<OCIChar> chars, Dictionary<string, string?> singleCache)
        {
            if (idx.Count == 1)
            {
                string label = PoseBrowserCharacterApply.GenderLabel(Items[idx[0]]);
                if (singleCache.TryGetValue(label, out var cached)) return cached;
                string? r = chars.Count == 0 ? "no character selected"
                    : PoseBrowserCharacterApply.TryAssignSubset(_characterConfig, new[] { Items[idx[0]] }, chars, out _) ? null
                    : "no matching character (" + label + ")";
                singleCache[label] = r;
                return r;
            }
            var items = idx.Select(i => Items[i]).ToList();
            if (items.Count > 1)
            {
                if (chars.Count < items.Count) return $"needs {items.Count} characters ({chars.Count} selected)";
                return PoseBrowserCharacterApply.TryAssignSubset(_characterConfig, items, chars, out _)
                    ? null : "characters don't match the group's Male/Female tags";
            }
            if (chars.Count == 0) return "no character selected";
            return PoseBrowserCharacterApply.TryAssignSubset(_characterConfig, items, chars, out _)
                ? null : "no matching character (" + PoseBrowserCharacterApply.GenderLabel(items[0]) + ")";
        }

        private string DisplayNameOf(int i) => Items[i].DisplayName ?? Path.GetFileNameWithoutExtension(Items[i].FilePath);

        // ---------------------------------------------------------------- run

        public void StartSmartCapture(ISet<CaptureClass> chosen, bool loadMainItem)
        {
            if (SmartCaptureActive || _thumbCapture.IsActive) { Message("A capture is already running."); return; }
            _characterConfig.ReloadFromDisk();
            var plan = BuildSmartPlan();
            // resolve to item references now: saving a thumbnail reorders the library, so indices go stale mid-run
            var jobs = plan.Chosen(chosen).Select(j => new SmartJob
            {
                Job = j,
                Items = j.Members.Select(i => Items[i]).ToList(),
                Names = j.Members.Select(DisplayNameOf).ToList(),
                Name = j.IsGroup ? GroupName(j.GroupId) : DisplayNameOf(j.PoseIndex)
            }).ToList();
            if (jobs.Count == 0) { Message("Nothing to capture."); return; }
            var cam = Camera.main;
            if (cam == null) { Message("No camera found.", warn: true); return; }
            SmartCaptureActive = true;
            SmartCapturePaused = false;
            _smartCancel = false;
            Host.StartCoroutine(SmartRun(jobs, plan.Skipped.Count, loadMainItem));
        }

        private sealed class SmartJob
        {
            public CaptureJob Job = null!;
            public List<PoseGridItem> Items = null!;
            public List<string> Names = null!;
            public string Name = "";
        }

        private IEnumerator SmartRun(List<SmartJob> jobs, int skipped, bool loadMainItem)
        {
            var summary = new SmartSummary { Skipped = skipped };
            var selected = _dataService.GetSelectedCharacters().Where(c => c != null).ToList();
            var sceneChars = Studio.Studio.Instance.dicObjectCtrl.Values.OfType<OCIChar>().ToList();
            SceneSnapshot? snap = null;
            int total = jobs.Sum(j => j.Job.ImageCount), done = 0;
            CharacterMeasure.ClearCache();
            _deferRemoved = new List<string>();
            _deferChanged = new List<string>();
            try
            {
                snap = SceneSnapshot.Take(sceneChars, selected, Path.Combine(ConfigDir, "pb_smartcapture_tmp"), _dataService);
                snap.DeleteSpawned = CleanupCaptureItems;
                int gen = SmartGeneration;
                int groupNo = 0, groupCount = jobs.Count(j => j.Job.IsGroup);
                foreach (var sj in jobs)
                {
                    if (_smartCancel) break;
                    var job = sj.Job;
                    if (job.IsGroup) groupNo++;
                    var items = sj.Items;
                    if (!PoseBrowserCharacterApply.TryAssignSubset(_characterConfig, items, selected, out var pairs) || pairs == null)
                    {
                        Fail(summary, sj, "assignment failed");
                        done += job.ImageCount;
                        continue;
                    }
                    var jobChars = pairs.Select(p => p.Character).ToList();
                    string? err = null;
                    try
                    {
                        foreach (var c in sceneChars) SceneSnapshot.SetVisible(c, jobChars.Contains(c));
                        foreach (var c in jobChars) snap.SetMono(c, false);
                        if (job.IsGroup)
                        {
                            int applied = ApplyGroupForCapture(job.GroupId!, items, jobChars);
                            if (applied != items.Count) err = "only " + applied + " of " + items.Count + " poses could be applied";
                        }
                        else if (!_dataService.ApplyPose(items[0], jobChars[0])) err = "the pose could not be applied";
                    }
                    catch (Exception ex) { err = ex.Message; }
                    if (err != null)
                    {
                        Fail(summary, sj, err);
                        done += job.ImageCount;
                        continue;
                    }

                    if (!job.IsGroup)
                    {
                        SmartProgressText = Progress(done, total, sj.Name, 0, 0);
                        yield return null;
                        Sphere? extra = loadMainItem ? SpawnMainItem(items[0], jobChars[0]) : null;
                        IEnumerator wait = SmartWait();
                        while (wait.MoveNext()) yield return wait.Current;
                        if (_smartCancel) break;
                        yield return new WaitForEndOfFrame();
                        if (Shoot(jobChars, 0, extra, gen, out var png, summary, sj.Name))
                            CommitSmart(items[0], png!, summary);
                        CleanupCaptureItems();
                        done++;
                        continue;
                    }

                    // group: group image, then one image per member with the others mono-coloured
                    string gName = sj.Name;
                    for (int shot = -1; shot < jobChars.Count && !_smartCancel; shot++)
                    {
                        SmartProgressText = Progress(done, total, shot < 0 ? gName : gName + " · " + sj.Names[shot], groupNo, groupCount);
                        for (int k = 0; k < jobChars.Count; k++) snap.SetMono(jobChars[k], shot >= 0 && k != shot);
                        yield return null;
                        IEnumerator wait = SmartWait();
                        while (wait.MoveNext()) yield return wait.Current;
                        if (_smartCancel) break;
                        yield return new WaitForEndOfFrame();
                        if (Shoot(jobChars, Math.Max(0, shot), null, gen, out var png, summary, shot < 0 ? gName : sj.Names[shot]))
                        {
                            if (shot < 0) WriteGroupImage(job.GroupId!, png!, summary);
                            else CommitSmart(items[shot], png!, summary);
                        }
                        done++;
                    }
                    foreach (var c in jobChars) snap.SetMono(c, false);
                }
            }
            finally
            {
                summary.Cancelled = _smartCancel;
                try { CleanupCaptureItems(); } catch (Exception) { }
                snap?.Restore(_dataService);
                CharacterMeasure.ClearCache();
                FlushDeferredLibraryNotes();
                SmartCaptureActive = false;
                SmartCapturePaused = false;
                SmartProgressText = "";
                LastSmartSummary = summary;
                ViewVersion++;
                RefreshMetadata();
                Message($"Smart capture{(summary.Cancelled ? " cancelled" : " finished")}: {summary.Captured} captured · {summary.Failed} failed · {summary.Skipped} skipped.",
                    warn: summary.Failed > 0);
            }
        }

        private IEnumerator SmartWait()
        {
            float delay = PoseBrowserConfig.AutoCaptureDelaySeconds?.Value ?? 2f;
            delay = Mathf.Clamp(delay, 0.2f, 30f);
            float t = 0;
            while ((t < delay || SmartCapturePaused) && !_smartCancel)
            {
                if (!SmartCapturePaused) t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static string Progress(int done, int total, string name, int groupNo, int groupCount) =>
            $"Image {Math.Min(done + 1, total)}/{total}" + (groupCount > 0 && groupNo > 0 ? $" · group {groupNo}/{groupCount}" : "") + " · " + name;

        private string GroupName(string? id) => id != null ? _groupDb.TryGetGroup(id)?.Name ?? id : "group";

        private void Fail(SmartSummary s, SmartJob job, string why)
        {
            s.Failed += job.Job.ImageCount;
            string name = job.Name;
            s.Lines.Add(name + ": " + why);
            SandboxServices.Log.LogWarning("SmartCapture: " + name + ": " + why);
        }

        /// <summary>Same as applying a group to exactly these characters (poses, heels rules, saved layout), without
        /// history, last-used or messages.</summary>
        private int ApplyGroupForCapture(string groupId, List<PoseGridItem> items, List<OCIChar> chars)
        {
            int applied = PoseBrowserCharacterApply.ApplyPosesToSelectedCharacters(_dataService, _characterConfig, items, chars);
            HeelzControlService.ApplyTagRulesForMultiApply(chars, items);
            var group = _groupDb.TryGetGroup(groupId);
            bool rel = Options.ApplyRelPositions;
            if (rel && group != null && (group.MemberRelativeOffsets.Count > 0 || group.MemberRelativeRotations.Count > 0))
                PoseBrowserCharacterApply.ApplyGroupRelativePositions(group, _characterConfig, items, chars, PoseRoot,
                    Options.ApplyRelHeights && rel, Options.ApplyRelScales && rel);
            return applied;
        }

        private Sphere? SpawnMainItem(PoseGridItem pose, OCIChar oci)
        {
            try
            {
                if (!_itemDb.TryGetMainItem(pose, out var rec) || rec == null) return null;
                var opt = new PoseItemLoadOptions { LoadPosition = true, LoadRotation = true, LoadScale = true, ForceFreePlacement = false };
                PoseBrowserItemService.TryApplyRecordToCharacter(rec, oci, true, true, opt, out OCIItem? spawned, out _);
                if (spawned == null) return null;
                _captureSpawned.Add(spawned);
                return CharacterMeasure.ItemSphere(spawned.objectItem);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("SmartCapture: main item: " + ex.Message);
                return null;
            }
        }

        private bool Shoot(List<OCIChar> chars, int focus, Sphere? extra, int gen, out byte[]? png, SmartSummary summary, string name)
        {
            png = null;
            try
            {
                var cam = Camera.main;
                if (cam == null) throw new InvalidOperationException("no camera");
                var spheres = new List<Sphere>();
                var views = new List<FigureView>();
                for (int i = 0; i < chars.Count; i++)
                {
                    spheres.AddRange(CharacterMeasure.Spheres(chars[i]));
                    views.Add(CharacterMeasure.View(chars[i], 1f));
                }
                if (extra != null) spheres.Add(extra.Value);
                float floor = spheres.Min(s => s.C.Y - s.R);
                var view = ViewDirection.Choose(views, focus,
                    PoseBrowserNextConfig.SmartCaptureSideAngle?.Value ?? 30f, PoseBrowserNextConfig.SmartCapturePitch?.Value ?? 15f);
                var frame = FrameSolver.Solve(spheres, view.YawDeg, view.PitchDeg, cam.fieldOfView,
                    PoseBrowserNextConfig.SmartCaptureMargin?.Value ?? 0.05f, floor);
                png = CameraShot.Render(cam, frame, gen);
                return true;
            }
            catch (Exception ex)
            {
                summary.Failed++;
                summary.Lines.Add(name + ": " + ex.Message);
                SandboxServices.Log.LogWarning("SmartCapture: " + name + ": " + ex);
                return false;
            }
        }

        private void CommitSmart(PoseGridItem item, byte[] png, SmartSummary summary)
        {
            try
            {
                CommitThumbnail(item, png);
                summary.Captured++;
                ShowLast(png);
            }
            catch (Exception ex)
            {
                summary.Failed++;
                summary.Lines.Add(item.DisplayName + ": " + ex.Message);
                SandboxServices.Log.LogWarning("SmartCapture: save " + item.FilePath + ": " + ex.Message);
            }
        }

        private void WriteGroupImage(string groupId, byte[] png, SmartSummary summary)
        {
            try
            {
                Directory.CreateDirectory(GroupThumbDir);
                File.WriteAllBytes(GroupThumbPath(groupId), png);
                _thumbs?.InvalidateGroup(groupId);
                _groupImageGen.Remove(groupId);
                summary.Captured++;
                ShowLast(png);
            }
            catch (Exception ex)
            {
                summary.Failed++;
                summary.Lines.Add(GroupName(groupId) + ": " + ex.Message);
            }
        }

        private void ShowLast(byte[] png)
        {
            if (SmartLastImage == null) SmartLastImage = new Texture2D(2, 2, TextureFormat.RGB24, false);
            SmartLastImage.LoadImage(png);
        }
#else
        public void StartSmartCapture(ISet<CaptureClass> chosen, bool loadMainItem) => Message("Smart capture is available in HS2 and AI only.");
#endif
    }
}
