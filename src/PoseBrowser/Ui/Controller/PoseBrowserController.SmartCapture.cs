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
        private int _smartPlanView = -1, _smartPlanSel, _smartPlanGen, _smartPlanEntries, _smartPlanSelection;
        private readonly Dictionary<string, (long Ticks, int Gen)> _groupImageGen = new Dictionary<string, (long, int)>(StringComparer.Ordinal);

        /// <summary>Called from <see cref="Tick"/>: keeps <see cref="SmartPlan"/> current without per-frame work.</summary>
        private void SmartCaptureTick(float now)
        {
#if HS2 || AI
            SmartPreviewTick(now);
            if (SmartCaptureActive || _preview != null) return;
            if (now >= _smartSelCheckAt)
            {
                _smartSelCheckAt = now + 0.5f;
                _smartSelHash = SelectionHash();
            }
            int selKey = SelectedPoses.Count * 397 + SelectedGroups.Count;
            foreach (int i in SelectedPoses) selKey = selKey * 31 + i;
            foreach (var g in SelectedGroups) selKey = selKey * 31 + g.GetHashCode();
            if (!ReferenceEquals(_smartPlanResult, Result) || _smartPlanView != ViewVersion || _smartPlanSel != _smartSelHash ||
                _smartPlanGen != SmartGeneration || _smartPlanEntries != Entries.Count || _smartPlanSelection != selKey)
            {
                _smartPlanSelection = selKey;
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
            if (plan == null || plan.Skipped.Count == 0) return "Smart Capture for the selected poses — or everything in view when nothing is selected";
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

        /// <summary>Plan for the selection of the current view, or the whole view when nothing in it is selected.</summary>
        private CapturePlan BuildSmartPlan() =>
            BuildSmartPlan(CaptureScope.Resolve(Result.Matches, SelectedPoses, SelectedGroups, g => GroupMembers(g)));

        private CapturePlan BuildSmartPlan(IReadOnlyList<int> viewPoses, ISet<string>? expandGroups = null)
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
            return CapturePlanner.Plan(viewPoses, poses, groups, SmartGeneration, idx => AssignReason(idx, chars, singleByGender), expandGroups);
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

        private sealed class SmartJob
        {
            public CaptureJob Job = null!;
            public List<PoseGridItem> Items = null!;
            public List<string> Names = null!;
            public string Name = "";
            /// <summary>Number of shots: 1 for a pose; group image + one per member for a group.</summary>
            public int Shots => Job.IsGroup ? Items.Count + 1 : 1;
            /// <summary>Shot index → focus member (-1 = group image).</summary>
            public int MemberOf(int shot) => Job.IsGroup ? shot - 1 : 0;
            public bool IsGroupImage(int shot) => Job.IsGroup && shot == 0;
            public string ShotName(int shot) => Job.IsGroup ? (shot == 0 ? Name : Name + " · " + Names[shot - 1]) : Name;
        }

        /// <summary>Result of one shot: the image or why it failed.</summary>
        private sealed class ShotResult
        {
            public byte[]? Png;
            public string? Error;
        }

        private List<SmartJob> ResolveJobs(ISet<CaptureClass> chosen, out int skipped, IReadOnlyList<int>? only = null, ISet<string>? expand = null)
        {
            _characterConfig.ReloadFromDisk();
            var plan = only != null ? BuildSmartPlan(only, expand) : BuildSmartPlan();
            skipped = plan.Skipped.Count;
            // resolve to item references now: saving a thumbnail reorders the library, so indices go stale mid-run
            return plan.Chosen(chosen).Select(j => new SmartJob
            {
                Job = j,
                Items = j.Members.Select(i => Items[i]).ToList(),
                Names = j.Members.Select(DisplayNameOf).ToList(),
                Name = j.IsGroup ? GroupName(j.GroupId) : DisplayNameOf(j.PoseIndex)
            }).ToList();
        }

        private static List<OCIChar> SceneCharacters() => Studio.Studio.Instance.dicObjectCtrl.Values.OfType<OCIChar>().ToList();

        private SceneSnapshot TakeSnapshot(List<OCIChar> selected)
        {
            var snap = SceneSnapshot.Take(SceneCharacters(), selected, Path.Combine(ConfigDir, "pb_smartcapture_tmp"), _dataService);
            snap.DeleteSpawned = CleanupCaptureItems;
            return snap;
        }

        private static readonly HashSet<CaptureClass> AllClasses =
            new HashSet<CaptureClass> { CaptureClass.NoImage, CaptureClass.OldImage, CaptureClass.AutoCaptured };

        /// <summary>Captures exactly these poses (all classes) without the dialog: Save new pose, Update + image, the
        /// radial menu and its hotkey.</summary>
        private static readonly HashSet<string> NoGroups = new HashSet<string>();

        /// <summary>Exactly these poses, each on its own (no group expansion), all classes — <paramref name="context"/>
        /// prefixes the message when nothing can be captured (e.g. "Saved").</summary>
        public void StartSmartCaptureFor(IReadOnlyList<int> poses, string? context = null)
        {
            if (poses.Count == 0) return;
            string pre = context != null ? context + "; image not captured — " : "";
            if (SmartCaptureActive || _thumbCapture.IsActive) { Message(pre + "a capture is already running.", warn: context != null); return; }
            StartSmartCapture(AllClasses, PoseBrowserNextConfig.SmartCaptureLoadMainItem?.Value ?? true, poses, NoGroups, pre);
        }

        // ---- scope of the start dialog (set by the dialog; null = selection of the view, see BuildSmartPlan)
        private IReadOnlyList<int>? _scopeOnly;
        private ISet<string>? _scopeExpand;
        private CapturePlan? _scopePlan;

        /// <summary>The dialog captures exactly <paramref name="only"/> (null = selection of the view or the whole view);
        /// <paramref name="expand"/> = groups captured as a whole.</summary>
        public void SetCaptureScope(IReadOnlyList<int>? only, ISet<string>? expand)
        {
            _scopeOnly = only;
            _scopeExpand = expand;
            _scopePlan = only != null ? BuildSmartPlan(only, expand) : null;
        }

        /// <summary>The plan the start dialog shows.</summary>
        public CapturePlan? DialogPlan => _scopePlan ?? SmartPlan;

        public void StartSmartCapture(ISet<CaptureClass> chosen, bool loadMainItem)
        {
            var only = _scopeOnly;
            var expand = _scopeExpand;
            SetCaptureScope(null, null);
            StartSmartCapture(chosen, loadMainItem, only, expand, "");
        }

        private void StartSmartCapture(ISet<CaptureClass> chosen, bool loadMainItem, IReadOnlyList<int>? only, ISet<string>? expand, string pre)
        {
            if (SmartCaptureActive || _thumbCapture.IsActive || ManualCaptureActive) { Message(pre + "A capture is already running."); return; }
            var jobs = ResolveJobs(chosen, out int skipped, only, expand);
            if (jobs.Count == 0 && only != null)
            {
                var why = BuildSmartPlan(only, expand).Skipped.FirstOrDefault();
                Message(pre + (why != null ? "cannot capture " + why.Name + ": " + why.Reason : "nothing to capture."), warn: why != null || pre.Length > 0);
                EndSmartPreview(true);
                return;
            }
            if (jobs.Count == 0) { EndSmartPreview(true); Message("Nothing to capture."); return; }
            if (Camera.main == null) { EndSmartPreview(true); Message("No camera found.", warn: true); return; }
            // a preview hands over its snapshot: the run must restore the scene from before the preview
            var snap = _preview?.Snap;
            var selected = _preview?.Selected;
            EndSmartPreview(false);
            SmartCaptureActive = true;
            SmartCapturePaused = false;
            _smartCancel = false;
            Host.StartCoroutine(SmartRun(jobs, skipped, loadMainItem, snap, selected));
        }

        /// <summary>Applies a job: only its characters visible, poses on them. Null on success, else the reason.</summary>
        private string? SetupJob(SmartJob sj, List<OCIChar> selected, SceneSnapshot snap, out List<OCIChar> jobChars)
        {
            jobChars = new List<OCIChar>();
            if (!PoseBrowserCharacterApply.TryAssignSubset(_characterConfig, sj.Items, selected, out var pairs) || pairs == null)
                return "assignment failed";
            jobChars = pairs.Select(p => p.Character).ToList();
            try
            {
                foreach (var c in SceneCharacters()) SceneSnapshot.SetVisible(c, jobChars.Contains(c));
                foreach (var c in jobChars) snap.SetMono(c, false);
                if (sj.Job.IsGroup)
                {
                    int applied = ApplyGroupForCapture(sj.Job.GroupId!, sj.Items, jobChars);
                    if (applied != sj.Items.Count) return "only " + applied + " of " + sj.Items.Count + " poses could be applied";
                }
                else if (!_dataService.ApplyPose(sj.Items[0], jobChars[0])) return "the pose could not be applied";
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>Member shots: everyone but the focus member see-through.</summary>
        private static void SetupShot(SmartJob sj, int shot, List<OCIChar> jobChars, SceneSnapshot snap)
        {
            int member = sj.MemberOf(shot);
            for (int k = 0; k < jobChars.Count; k++) snap.SetMono(jobChars[k], sj.Job.IsGroup && member >= 0 && k != member);
        }

        private IEnumerator SmartRun(List<SmartJob> jobs, int skipped, bool loadMainItem, SceneSnapshot? snap, List<OCIChar>? selected)
        {
            var summary = new SmartSummary { Skipped = skipped };
            selected ??= _dataService.GetSelectedCharacters().Where(c => c != null).ToList();
            int total = jobs.Sum(j => j.Job.ImageCount), done = 0;
            CharacterMeasure.ClearCache();
            _deferRemoved = new List<string>();
            _deferChanged = new List<string>();
            try
            {
                snap ??= TakeSnapshot(selected);
                CleanupCaptureItems(); // a main item the preview loaded must not show up in the first shots
                int gen = SmartGeneration;
                int groupNo = 0, groupCount = jobs.Count(j => j.Job.IsGroup);
                foreach (var sj in jobs)
                {
                    if (_smartCancel) break;
                    if (sj.Job.IsGroup) groupNo++;
                    string? err = SetupJob(sj, selected, snap, out var jobChars);
                    if (err != null)
                    {
                        Fail(summary, sj, err);
                        done += sj.Job.ImageCount;
                        continue;
                    }
                    for (int shot = 0; shot < sj.Shots && !_smartCancel; shot++)
                    {
                        string name = sj.ShotName(shot);
                        SmartProgressText = Progress(done, total, name, sj.Job.IsGroup ? groupNo : 0, groupCount);
                        try { SetupShot(sj, shot, jobChars, snap); }
                        catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: mono: " + ex.Message); }
                        yield return null;
                        Sphere? extra = !sj.Job.IsGroup && loadMainItem ? SpawnMainItem(sj.Items[0], jobChars[0]) : null;
                        IEnumerator wait = SmartWait();
                        while (wait.MoveNext()) yield return wait.Current;
                        if (_smartCancel) break;
                        var res = new ShotResult();
                        IEnumerator shoot = ShotRoutine(jobChars, Math.Max(0, sj.MemberOf(shot)), sj.IsGroupImage(shot), extra, gen, PoseBrowserConfig.ThumbnailLongSide, res, snap);
                        while (shoot.MoveNext()) yield return shoot.Current;
                        if (res.Png != null)
                        {
                            if (sj.Job.IsGroup && shot == 0) WriteGroupImage(sj.Job.GroupId!, res.Png, summary);
                            else CommitSmart(sj.Items[Math.Max(0, sj.MemberOf(shot))], res.Png, summary);
                        }
                        else if (!_smartCancel)
                        {
                            summary.Failed++;
                            summary.Lines.Add(name + ": " + res.Error);
                            SandboxServices.Log.LogWarning("SmartCapture: " + name + ": " + res.Error);
                        }
                        if (!sj.Job.IsGroup) CleanupCaptureItems();
                        done++;
                    }
                    foreach (var c in jobChars)
                    {
                        try { snap.SetMono(c, false); }
                        catch (Exception) { }
                    }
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
                _smartCancel = false;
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

        private static bool EyesToCamera => PoseBrowserNextConfig.SmartCaptureEyesToCamera?.Value ?? true;

        /// <summary>Measure → frame → (eyes to the capture camera, let them settle) → render. Used by run and preview.</summary>
        private IEnumerator ShotRoutine(List<OCIChar> chars, int focus, bool groupImage, Sphere? extra, int gen, int longSide, ShotResult res, SceneSnapshot snap)
        {
            yield return new WaitForEndOfFrame();
            FrameResult? frame = null;
            try { frame = ComputeFrame(chars, focus, extra, groupImage); }
            catch (Exception ex) { res.Error = ex.Message; }
            if (frame == null) yield break;
            if (EyesToCamera)
            {
                var camPos = new Vector3(frame.Position.X, frame.Position.Y, frame.Position.Z);
                foreach (var c in chars)
                {
                    try { EyeTarget.LookAt(c, camPos); }
                    catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: eyes: " + ex.Message); }
                }
                float t = 0;
                while (t < 0.35f && !_smartCancel)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (_smartCancel) yield break; // cancelled while the eyes settled: no image
                yield return new WaitForEndOfFrame();
            }
            else
            {
                // the character's own eye setting (a preview may have left the eyes aimed somewhere)
                foreach (var c in chars)
                {
                    try { snap.RestoreEyesOf(c); }
                    catch (Exception) { }
                }
            }
            try
            {
                var cam = Camera.main;
                if (cam == null) throw new InvalidOperationException("no camera");
                res.Png = CameraShot.Render(cam, frame, gen, longSide);
            }
            catch (Exception ex) { res.Error = ex.Message; }
        }

        /// <param name="groupImage">The whole group: zoom keeps every character's anchor in the image.</param>
        private static FrameResult ComputeFrame(List<OCIChar> chars, int focus, Sphere? extra, bool groupImage)
        {
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("no camera");
            var anchor = PoseBrowserNextConfig.SmartCaptureAnchor?.Value ?? CaptureAnchor.Head;
            var spheres = new List<Sphere>();
            var views = new List<FigureView>();
            var anchors = new List<Sphere>();
            for (int i = 0; i < chars.Count; i++)
            {
                spheres.AddRange(CharacterMeasure.Spheres(chars[i]));
                views.Add(CharacterMeasure.View(chars[i], 1f, anchor));
                if (groupImage || i == focus)
                    if (CharacterMeasure.AnchorSphere(chars[i], anchor) is { } a) anchors.Add(a);
            }
            if (extra != null) spheres.Add(extra.Value);
            float floor = spheres.Min(s => s.C.Y - s.R);
            float margin = PoseBrowserNextConfig.SmartCaptureMargin?.Value ?? 0.05f;
            var view = ViewDirection.Choose(views, focus,
                PoseBrowserNextConfig.SmartCaptureSideAngle?.Value ?? 30f, PoseBrowserNextConfig.SmartCapturePitch?.Value ?? 15f);
            var frame = FrameSolver.Solve(spheres, view.YawDeg, view.PitchDeg, cam.fieldOfView, margin, floor, PoseBrowserNextConfig.FixedFormat);
            return FrameSolver.Zoom(frame, anchors, PoseBrowserNextConfig.SmartCaptureZoom?.Value ?? 1f, margin);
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
        private readonly Model.ArrangementMemory _captureArrangement = new Model.ArrangementMemory();

        private int ApplyGroupForCapture(string groupId, List<PoseGridItem> items, List<OCIChar> chars)
        {
            int applied = PoseBrowserCharacterApply.ApplyPosesToSelectedCharacters(_dataService, _characterConfig, items, chars);
            HeelzControlService.ApplyTagRulesForMultiApply(chars, items);
            var group = _groupDb.TryGetGroup(groupId);
            bool rel = Options.ApplyRelPositions;
            // own memory: the capture session moves characters too, and a group without layout must not be shot
            // where the previous captured group put them (the scene is restored afterwards anyway)
            if (rel && group != null && GroupHasLayout(group))
                PoseBrowserCharacterApply.ApplyGroupRelativePositions(group, _characterConfig, items, chars, PoseRoot,
                    Options.ApplyRelHeights, Options.ApplyRelScales, Options.ApplyRelReturn ? _captureArrangement : null);
            else if (rel && group != null && Options.ApplyRelReturn)
                PoseBrowserCharacterApply.ReturnToOwnArrangement(_captureArrangement, chars);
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

        // ---------------------------------------------------------------- preview (start dialog)

        private sealed class PreviewState
        {
            public SceneSnapshot Snap = null!;
            public List<OCIChar> Selected = null!;
            public List<SmartJob> Jobs = new List<SmartJob>();
            public int Job, Shot;
            public int AppliedJob = -1;
            public List<OCIChar> JobChars = new List<OCIChar>();
            public bool LoadMainItem;
            public Sphere? Extra;
            public int Token;
            public float DueAt = -1f;
            public Coroutine? Routine;
        }

        private PreviewState? _preview;
        private int _previewHeartbeat;

        public bool SmartPreviewActive => _preview != null;
        public bool SmartPreviewBusy { get; private set; }
        public Texture2D? SmartPreviewImage { get; private set; }
        public string SmartPreviewCaption { get; private set; } = "";

        /// <summary>Called by the start dialog every frame it is drawn; a preview without its dialog is ended.</summary>
        public void SmartPreviewHeartbeat() => _previewHeartbeat = Time.frameCount;

        /// <summary>Opens the preview: takes the scene snapshot the run will later restore.</summary>
        public void BeginSmartPreview(ISet<CaptureClass> chosen, bool loadMainItem)
        {
            if (SmartCaptureActive || _thumbCapture.IsActive) return;
            if (_preview == null)
            {
                var selected = _dataService.GetSelectedCharacters().Where(c => c != null).ToList();
                CharacterMeasure.ClearCache();
                _preview = new PreviewState { Selected = selected, Snap = TakeSnapshot(selected) };
            }
            _preview.Jobs = ResolveJobs(chosen, out _, _scopeOnly, _scopeExpand);
            _preview.LoadMainItem = loadMainItem;
            _preview.Job = Math.Min(_preview.Job, Math.Max(0, _preview.Jobs.Count - 1));
            _preview.Shot = 0;
            _preview.AppliedJob = -1;
            _previewHeartbeat = Time.frameCount;
            SmartPreviewDirty(0f);
        }

        /// <summary>Next/previous shot (groups: group image, then members), across jobs.</summary>
        public void SmartPreviewStep(int delta)
        {
            var p = _preview;
            if (p == null || p.Jobs.Count == 0) return;
            int shot = p.Shot + delta, job = p.Job;
            while (shot >= p.Jobs[job].Shots) { shot -= p.Jobs[job].Shots; job = (job + 1) % p.Jobs.Count; }
            while (shot < 0) { job = (job - 1 + p.Jobs.Count) % p.Jobs.Count; shot += p.Jobs[job].Shots; }
            p.Job = job;
            p.Shot = shot;
            SmartPreviewDirty(0f);
        }

        /// <summary>Re-render the preview after <paramref name="delay"/> s (sliders call this while dragging).</summary>
        public void SmartPreviewDirty(float delay = 0.25f)
        {
            if (_preview == null) return;
            _preview.DueAt = Time.realtimeSinceStartup + delay;
        }

        /// <summary>Closes the preview; <paramref name="restore"/> puts the scene back (Cancel), false hands the snapshot to a run.</summary>
        public void EndSmartPreview(bool restore)
        {
            var p = _preview;
            if (p == null) return;
            if (_manual != null && _manual.P == p) EndManualCapture();
            _preview = null;
            p.Token++;
            if (p.Routine != null)
            {
                // stop at once: a render half-way would otherwise go on changing the scene after the restore
                try { Host.StopCoroutine(p.Routine); }
                catch (Exception) { }
                p.Routine = null;
            }
            SmartPreviewBusy = false;
            SmartPreviewCaption = "";
            if (restore)
            {
                try { CleanupCaptureItems(); } catch (Exception) { }
                p.Snap.Restore(_dataService);
                CharacterMeasure.ClearCache();
            }
        }

        private void SmartPreviewTick(float now)
        {
            var p = _preview;
            if (p == null) return;
            if (ManualCaptureActive) { ManualTick(now); return; } // the dialog is hidden underneath the manual capture
            if (Time.frameCount - _previewHeartbeat > 30) { EndSmartPreview(true); return; } // dialog gone
            if (p.DueAt < 0 || now < p.DueAt || SmartPreviewBusy) return;
            p.DueAt = -1f;
            p.Routine = Host.StartCoroutine(PreviewRender(p, ++p.Token));
        }

        /// <summary>„Capture this“: takes the shot of the preview with the current settings (marked as auto-captured),
        /// keeps the dialog open and moves the preview to the next shot.</summary>
        public void CapturePreviewShot()
        {
            var p = _preview;
            if (p == null || SmartPreviewBusy || p.Jobs.Count == 0) return;
            p.DueAt = -1f;
            p.Routine = Host.StartCoroutine(PreviewRender(p, ++p.Token, commit: true));
        }

        /// <param name="commit">Save the shot (full size, marked) and step to the next one.</param>
        private IEnumerator PreviewRender(PreviewState p, int token, bool commit = false)
        {
            if (p.Jobs.Count == 0) { SmartPreviewCaption = "Nothing to capture"; yield break; }
            SmartPreviewBusy = true;
            try
            {
                var sj = p.Jobs[p.Job];
                if (p.AppliedJob != p.Job)
                {
                    try { CleanupCaptureItems(); } catch (Exception) { }
                    p.Extra = null;
                    string? err = SetupJob(sj, p.Selected, p.Snap, out var chars);
                    p.JobChars = chars;
                    p.AppliedJob = p.Job;
                    if (err != null) { SmartPreviewCaption = sj.Name + ": " + err; yield break; }
                    yield return null;
                    if (!sj.Job.IsGroup && p.LoadMainItem) p.Extra = SpawnMainItem(sj.Items[0], p.JobChars[0]);
                    float t = 0;
                    while (t < 0.6f) { t += Time.unscaledDeltaTime; yield return null; }
                    if (_preview != p || p.Token != token) yield break;
                }
                SetupShot(sj, p.Shot, p.JobChars, p.Snap);
                yield return null;
                var res = new ShotResult();
                IEnumerator shoot = ShotRoutine(p.JobChars, Math.Max(0, sj.MemberOf(p.Shot)), sj.IsGroupImage(p.Shot), p.Extra,
                    commit ? SmartGeneration : 0, commit ? PoseBrowserConfig.ThumbnailLongSide : 512, res, p.Snap);
                while (shoot.MoveNext()) yield return shoot.Current;
                if (_preview != p || p.Token != token) yield break;
                if (commit && res.Png != null)
                {
                    var summary = new SmartSummary();
                    if (sj.IsGroupImage(p.Shot)) WriteGroupImage(sj.Job.GroupId!, res.Png, summary);
                    else CommitSmart(sj.Items[Math.Max(0, sj.MemberOf(p.Shot))], res.Png, summary);
                    if (summary.Failed > 0) Message("Not saved: " + string.Join("; ", summary.Lines), warn: true);
                    else Message("Captured: " + sj.ShotName(p.Shot));
                }
                if (res.Png != null)
                {
                    if (SmartPreviewImage == null) SmartPreviewImage = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    SmartPreviewImage.LoadImage(res.Png);
                }
                int index = p.Jobs.Take(p.Job).Sum(j => j.Shots) + p.Shot + 1, all = p.Jobs.Sum(j => j.Shots);
                SmartPreviewCaption = res.Png != null
                    ? $"{index}/{all} · {sj.ShotName(p.Shot)}"
                    : sj.ShotName(p.Shot) + ": " + res.Error;
                if (commit && res.Png != null) SmartPreviewStep(1);
                else if (commit) Message("Not captured: " + sj.ShotName(p.Shot) + ": " + res.Error, warn: true);
            }
            finally
            {
                if (_preview == p && p.Token == token) SmartPreviewBusy = false;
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
                GroupImageChanged(groupId);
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
        public void StartSmartCaptureFor(IReadOnlyList<int> poses, string? context = null) => Message("Smart capture is available in HS2 and AI only.");
        public void SetCaptureScope(IReadOnlyList<int>? only, ISet<string>? expand) { }
        public CapturePlan? DialogPlan => SmartPlan;
        public bool SmartPreviewActive => false;
        public bool SmartPreviewBusy => false;
        public Texture2D? SmartPreviewImage => null;
        public string SmartPreviewCaption => "";
        public void SmartPreviewHeartbeat() { }
        public void BeginSmartPreview(ISet<CaptureClass> chosen, bool loadMainItem) { }
        public void SmartPreviewStep(int delta) { }
        public void SmartPreviewDirty(float delay = 0.25f) { }
        public void EndSmartPreview(bool restore) { }
        public void CapturePreviewShot() { }
#endif
    }
}
