using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BepInEx;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>State and operations of PoseBrowser Next. The window only draws and forwards input; everything
    /// that changes poses, files or databases goes through here. Logic is ported from the legacy window partials and
    /// reuses the existing services (PoseDataService, tag/group/item databases, history, stash, apply helpers).</summary>
    internal sealed partial class PoseBrowserController
    {
        public static string ConfigDir => Path.Combine(Paths.ConfigPath, "com.hs2.sandbox");

        // --- services (names as in the legacy window, so ported code reads the same) ---
        internal readonly PoseDataService _dataService;
        internal readonly PoseTagDatabase _tagDb;
        internal readonly PoseGroupDatabase _groupDb;
        internal readonly PoseItemDatabase _itemDb;
        internal readonly StudioCharacterPriorityList _characterConfig = new StudioCharacterPriorityList();
        internal readonly PoseBrowserHistory _poseHistory = new PoseBrowserHistory();
        internal readonly PoseBrowserStash _poseStash = new PoseBrowserStash();
        internal readonly PoseThumbnailCapture _thumbCapture = new PoseThumbnailCapture();

        public readonly LibraryIndex Library;
        public TagCategories Categories { get; private set; }
        public CharacterFilters Filters { get; private set; }
        public NextOptions Options { get; private set; }
        public MonoBehaviour Host { get; }

        // --- library view ---
        /// <summary>All poses; index = FacetItem.Index.</summary>
        public readonly List<PoseGridItem> Items = new List<PoseGridItem>();
        public readonly List<PoseEntry> Entries = new List<PoseEntry>();
        private readonly Dictionary<string, int> _indexByPath = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public FacetIndex Index { get; private set; }
        public FacetResult Result { get; private set; } = new FacetResult();

        /// <summary>Changes whenever <see cref="Result"/> or item metadata change (UI rebuilds layout caches).</summary>
        public int ViewVersion { get; private set; }

        // --- selection ---
        public readonly HashSet<int> SelectedPoses = new HashSet<int>();
        public readonly HashSet<string> SelectedGroups = new HashSet<string>(StringComparer.Ordinal);
        public int AnchorPose = -1;

        // --- characters ---
        private float _nextCharRefresh, _nextScenePrune;
        private readonly List<OCIChar> _selectedChars = new List<OCIChar>();
        public IReadOnlyList<OCIChar> SelectedChars => _selectedChars;
        public readonly List<OciDicKeyPair> SceneChars = new List<OciDicKeyPair>();
        private int _lastAutoKey = int.MinValue;

        // --- group-apply bookkeeping for "save positions" (legacy semantics) ---
        internal string? _lastAppliedGroupId;
        internal bool _anyPoseAppliedSinceLastGroupApply = true;

        // --- deferred saves ---
        private float _saveFiltersAt = -1f, _saveHistoryAt = -1f;
        private CancellationTokenSource? _scanCts;

        public string LastMessage { get; private set; } = "";
        public float LastMessageAt { get; private set; } = -100f;

        public PoseBrowserController(MonoBehaviour host)
        {
            Host = host;
            string poseRoot = PathEx.Combine(UserData.Path, "studio", "pose");
            _dataService = new PoseDataService(poseRoot);
            PoseBrowserHostService.Register(_dataService);
            _tagDb = new PoseTagDatabase(poseRoot);
            _groupDb = new PoseGroupDatabase(poseRoot);
            _itemDb = new PoseItemDatabase(poseRoot);
            Library = new LibraryIndex(poseRoot, Path.Combine(ConfigDir, "pose_library_index.bin"));
            Library.Changed += OnLibraryChanged;
            Options = LoadOptions();
            Categories = LoadCategories();
            Filters = LoadFilters();
            Index = new FacetIndex(new List<FacetItem>(), Categories);
            _poseHistory.LoadFromDisk();
            _poseHistory.TrimAllTimelines(HistoryMaxEntries);
            _poseStash.LoadFromDisk();
            _characterConfig.ReloadFromDisk();
            InitSuggestions();
            try
            {
                // Studio reuses dicKeys after a scene load: forget session keys (names are remembered)
                KKAPI.Studio.SaveLoad.StudioSaveLoadApi.SceneLoad += (_, __) =>
                {
                    Filters.ClearLive();
                    _lastAutoKey = int.MinValue;
                    Requery();
                };
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: scene-load hook unavailable: " + ex.Message);
            }
        }

        public string PoseRoot => _dataService.PoseRootPath;

        /// <summary>For add-ons (InternalsVisibleTo): the pose file service (apply / save poses).</summary>
        internal PoseDataService DataService => _dataService;

        public static int HistoryMaxEntries =>
            PoseBrowserConfig.HistoryMaxEntries?.Value ?? PoseBrowserHistory.DefaultMaxEntriesPerCharacter;

        public void Message(string text, bool warn = false)
        {
            LastMessage = text;
            LastMessageAt = Time.realtimeSinceStartup;
            if (warn) SandboxServices.Log.LogWarning("PoseBrowser: " + text);
            else SandboxServices.Log.LogMessage("PoseBrowser: " + text);
        }

        // ------------------------------------------------------------------ lifecycle

        public void StartScan()
        {
            _scanCts?.Cancel();
            _scanCts = new CancellationTokenSource();
            Library.ScanAsync(_scanCts.Token);
        }

        /// <summary>Main-thread tick (from the window's Update).</summary>
        public void Tick(bool visible)
        {
            _tagDb.Update();
            _groupDb.Update();
            Library.Poll();
            float now = Time.realtimeSinceStartup;
            if (visible && now >= _nextCharRefresh)
            {
                _nextCharRefresh = now + 0.25f;
                RefreshCharacters(now);
            }
            if (_saveFiltersAt > 0 && now >= _saveFiltersAt) SaveFiltersNow();
            SuggestTick(now);
            SmartCaptureTick(now);
            if (_saveHistoryAt > 0 && now >= _saveHistoryAt)
            {
                _saveHistoryAt = -1f;
                _poseHistory.SaveToDiskIfDirty();
            }
        }

        public void FlushSaves()
        {
            if (_saveFiltersAt > 0) SaveFiltersNow();
            _poseHistory.SaveToDiskIfDirty();
            _saveHistoryAt = -1f;
            _tagDb.ForceSave();
            SaveOptions();
            FlushSuggestionSaves();
        }

        private void HistoryChanged() => _saveHistoryAt = Time.realtimeSinceStartup + 3f;

        // ------------------------------------------------------------------ library → items → facets

        private void OnLibraryChanged()
        {
            var keepSelected = new HashSet<string>(SelectedPoses.Where(i => i >= 0 && i < Items.Count).Select(i => Items[i].FilePath), StringComparer.OrdinalIgnoreCase);
            string? anchorPath = AnchorPose >= 0 && AnchorPose < Items.Count ? Items[AnchorPose].FilePath : null;
            Items.Clear();
            Entries.Clear();
            _indexByPath.Clear();
            foreach (var e in Library.Snapshot)
            {
                var item = new PoseGridItem
                {
                    FilePath = e.FullPath,
                    DisplayName = e.Name,
                    IsPng = e.IsPng,
                    DataPosition = e.DataPosition,
                    LastWriteTime = new DateTime(e.ModifiedTicks, DateTimeKind.Utc).ToLocalTime(),
                    CreationTimeUtc = new DateTime(e.CreatedTicks, DateTimeKind.Utc)
                };
                _tagDb.ApplyToItem(item);
                _indexByPath[e.FullPath] = Items.Count;
                Items.Add(item);
                Entries.Add(e);
            }
            _groupDb.ApplyMembershipToItems(Items);
            SelectedPoses.Clear();
            foreach (var p in keepSelected)
                if (_indexByPath.TryGetValue(p, out int i)) SelectedPoses.Add(i);
            AnchorPose = anchorPath != null && _indexByPath.TryGetValue(anchorPath, out int a) ? a : -1;
            SelectedGroups.RemoveWhere(g => _groupDb.TryGetGroup(g) == null);
            RebuildFacets();
            ClearSuggestions(); // indices changed: the old set must not be clicked
            ScheduleSuggestions();
        }

        /// <summary>Tags / groups / favourites changed: refresh item metadata and the facet index.</summary>
        public void RefreshMetadata()
        {
            foreach (var it in Items) _tagDb.ApplyToItem(it);
            _groupDb.ApplyMembershipToItems(Items);
            SelectedGroups.RemoveWhere(g => _groupDb.TryGetGroup(g) == null);
            RebuildFacets();
            ScheduleSuggestions();
        }

        public void RebuildFacets()
        {
            var facets = new List<FacetItem>(Items.Count);
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                var e = Entries[i];
                IEnumerable<string> tags = it.Tags;
                if (!string.IsNullOrEmpty(it.GroupId) && _groupDb.TryGetGroup(it.GroupId!) is PoseGroup g && g.Tags.Count > 0)
                    tags = tags.Concat(g.Tags);
                facets.Add(new FacetItem
                {
                    Index = i,
                    RelPath = e.RelPath,
                    NameLower = SearchName(it),
                    Tags = tags.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                    HasThumb = e.IsPng && e.ThumbWidth > 0,
                    IsFavorite = it.IsFavorite,
                    GroupId = it.GroupId,
                    LastUsedTicks = it.LastUsedUtc.Ticks,
                    ModifiedTicks = e.ModifiedTicks,
                    CreatedTicks = e.CreatedTicks
                });
            }
            Index = new FacetIndex(facets, Categories);
            Requery();
        }

        public void Requery()
        {
            Result = Index.Evaluate(Filters.Current);
            ViewVersion++;
        }

        /// <summary>Call after changing <see cref="CharacterFilters.Current"/>.</summary>
        public void FilterChanged()
        {
            Requery();
            _saveFiltersAt = Time.realtimeSinceStartup + 1.5f;
        }

        public int IndexOfPath(string fullPath) => _indexByPath.TryGetValue(fullPath, out int i) ? i : -1;

        public IEnumerable<string> AllKnownTags()
        {
            var set = new HashSet<string>(_tagDb.GetAllKnownTags(), StringComparer.OrdinalIgnoreCase);
            foreach (var g in _groupDb.GroupsById.Values) set.UnionWith(g.Tags);
            foreach (var t in Index.KnownTags) set.Add(t);
#if HS2 || AI
            set.UnionWith(HeelzControlService.GetAllRuleTags());
#endif
            return set.OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Members of a group in group order (members missing on disk are skipped).</summary>
        public List<int> GroupMembers(string groupId)
        {
            var list = new List<int>();
            var g = _groupDb.TryGetGroup(groupId);
            if (g == null) return list;
            foreach (var rel in g.MemberRelativePaths)
            {
                string full = Path.GetFullPath(Path.Combine(PoseRoot, PoseGroupDatabase.NormalizeMemberPath(rel).Replace('/', Path.DirectorySeparatorChar)));
                if (_indexByPath.TryGetValue(full, out int i) && !list.Contains(i)) list.Add(i);
            }
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].GroupId == groupId && !list.Contains(i)) list.Add(i);
            return list;
        }

        public List<PoseGridItem> GroupMemberItems(string groupId) => GroupMembers(groupId).Select(i => Items[i]).ToList();

        public PoseGroup? Group(string id) => _groupDb.TryGetGroup(id);

        public List<PoseGridItem> SelectedItems() =>
            SelectedPoses.Where(i => i >= 0 && i < Items.Count).OrderBy(i => i).Select(i => Items[i]).ToList();

        // ------------------------------------------------------------------ characters + per-character filters

        private void RefreshCharacters(float now)
        {
            _selectedChars.Clear();
            try
            {
                foreach (var c in _dataService.GetSelectedCharacters()) _selectedChars.Add(c);
            }
            catch (Exception)
            {
                // Studio not ready
            }
            if (now >= _nextScenePrune)
            {
                _nextScenePrune = now + 1f;
                SceneChars.Clear();
                SceneChars.AddRange(StudioCharacterSelection.GetSceneCharacters());
                int? before = Filters.ActiveKey;
                Filters.PruneTo(SceneChars.Select(p => (p.DicKey, StudioCharacterSelection.GetDisplayName(p.Oci))));
                if (before != Filters.ActiveKey) Requery();
            }
            if (Filters.Mode == FilterFollowMode.Automatic && _selectedChars.Count > 0 &&
                StudioCharacterSelection.TryGetDicKey(_selectedChars[0], out int key) && key != _lastAutoKey)
            {
                _lastAutoKey = key;
                if (Filters.ActiveKey != key)
                {
                    Filters.Activate(key, StudioCharacterSelection.GetDisplayName(_selectedChars[0]));
                    Requery();
                }
            }
        }

        public void ActivateCharacterFilter(int dicKey, string name)
        {
            Filters.Activate(dicKey, name);
            Requery();
        }

        public void SetFollowMode(FilterFollowMode mode)
        {
            Filters.Mode = mode;
            _lastAutoKey = int.MinValue;
            _saveFiltersAt = Time.realtimeSinceStartup + 0.5f;
        }

        // ------------------------------------------------------------------ apply

        /// <summary>Single pose → every selected character (legacy ApplyPoseToSelectedWithUsage).</summary>
        public void ApplyPose(PoseGridItem item)
        {
            if (_selectedChars.Count == 0 && !_dataService.GetSelectedCharacters().Any())
            {
                Message("Select a character in Studio first.");
                return;
            }
            RecordHistoryBefore(item);
            _anyPoseAppliedSinceLastGroupApply = true;
            _tagDb.RecordLastUsed(item);
            _dataService.ApplyPoseToSelected(item);
            RecordHistoryAfter(item);
#if HS2 || AI
            HeelzControlService.ApplyTagRulesForSelectedCharacters(_dataService.GetSelectedCharacters(), item.Tags);
#endif
            if (Filters.Current.Sort == SortMode.LastUsed) RebuildFacets();
        }

        /// <summary>Several poses distributed over the selected characters by the Chars priority lists.</summary>
        public void ApplyPosesToCharacters(IList<PoseGridItem> poses, string? knownGroupId = null)
        {
            _characterConfig.ReloadFromDisk();
            PoseGroup? layoutGroup = null;
            string? gid = knownGroupId ?? ExactGroupOf(poses);
            if (!string.IsNullOrEmpty(gid))
            {
                _lastAppliedGroupId = gid;
                _anyPoseAppliedSinceLastGroupApply = false;
                layoutGroup = _groupDb.TryGetGroup(gid!);
            }
            else
                _anyPoseAppliedSinceLastGroupApply = true;

            foreach (var pose in poses) _tagDb.ApplyToItem(pose);
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (poses.Count == 0)
            {
                Message("No poses selected.");
                return;
            }
            if (chars.Count == 0)
            {
                Message("Select one or more characters in Studio first.");
                return;
            }
            RecordHistoryBeforeMulti(poses, chars);
            int applied = PoseBrowserCharacterApply.ApplyPosesToSelectedCharacters(_dataService, _characterConfig, poses, chars, p => _tagDb.RecordLastUsed(p));
#if HS2 || AI
            HeelzControlService.ApplyTagRulesForMultiApply(chars, poses);
#endif
            int moved = 0, returned = 0;
            bool rel = Options.ApplyRelPositions;
            if (rel && layoutGroup != null)
            {
                if (GroupHasLayout(layoutGroup))
                    moved = PoseBrowserCharacterApply.ApplyGroupRelativePositions(layoutGroup, _characterConfig, poses, chars, PoseRoot,
                        Options.ApplyRelHeights, Options.ApplyRelScales, Options.ApplyRelReturn ? _arrangement : null);
                else if (Options.ApplyRelReturn)
                    returned = PoseBrowserCharacterApply.ReturnToOwnArrangement(_arrangement, chars);
            }
            RecordHistoryAfterMulti(poses, chars);
            if (Filters.Current.Sort == SortMode.LastUsed) RebuildFacets();
            Message(moved > 0
                ? $"Applied {applied} pose(s) to {chars.Count} character(s) with the saved group layout."
                : returned > 0
                    ? $"Applied {applied} pose(s) to {chars.Count} character(s); {returned} back in their own arrangement (the group has no saved layout)."
                    : $"Applied {applied} pose(s) to {chars.Count} character(s).");
        }

        public void ApplyGroup(string groupId) => ApplyPosesToCharacters(GroupMemberItems(groupId), groupId);

        /// <summary>The pose the quick actions work on: the anchor (last stepped to / clicked), else the single selection.</summary>
        public int CurrentPoseIndex =>
            AnchorPose >= 0 && AnchorPose < Items.Count ? AnchorPose : SelectedPoses.Count == 1 ? SelectedPoses.First() : -1;

        public void ToggleFavoriteCurrent()
        {
            int i = CurrentPoseIndex;
            if (i < 0) { Message("No current pose — click or step to one first."); return; }
            ToggleFavorite(new[] { Items[i] });
            Message((Items[i].IsFavorite ? "Added to" : "Removed from") + " favourites: " + Items[i].DisplayName);
        }

        public void CaptureCurrentPose()
        {
            int i = CurrentPoseIndex;
            if (i < 0) { Message("No current pose — click or step to one first."); return; }
            if (SmartCaptureAvailable) StartSmartCaptureFor(new[] { i });
            else CaptureThumbnails(new List<PoseGridItem> { Items[i] });
        }

        /// <summary>Hotkey: the selected group, or the selected pose(s), onto the selected characters.</summary>
        public void ApplySelectedPoses()
        {
            if (SelectedGroups.Count == 1) { ApplyGroup(SelectedGroups.First()); return; }
            var sel = SelectedItems();
            if (sel.Count == 1) ApplyPose(sel[0]);
            else if (sel.Count > 1) ApplyPosesToCharacters(sel);
            else Message("Nothing selected.");
        }

        private string? ExactGroupOf(IList<PoseGridItem> poses)
        {
            if (poses.Count == 0 || string.IsNullOrEmpty(poses[0].GroupId)) return null;
            string gid = poses[0].GroupId!;
            if (poses.Any(p => p.GroupId != gid)) return null;
            var ordered = GroupMemberItems(gid);
            if (ordered.Count != poses.Count) return null;
            for (int i = 0; i < poses.Count; i++)
                if (!string.Equals(poses[i].FilePath, ordered[i].FilePath, StringComparison.OrdinalIgnoreCase)) return null;
            return gid;
        }

        // ------------------------------------------------------------------ history / stash

        private void RecordHistoryBefore(PoseGridItem item)
        {
            if (_thumbCapture.IsActive || _poseHistory.IsSuppressed) return;
            try
            {
                var chars = _dataService.GetSelectedCharacters().ToList();
                if (chars.Count == 0) return;
                _poseHistory.RecordBeforePoseApply(chars, item.DisplayName);
                _poseHistory.TrimAllTimelines(HistoryMaxEntries);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped before apply: {ex.Message}");
            }
        }

        private void RecordHistoryAfter(PoseGridItem item)
        {
            if (_thumbCapture.IsActive || _poseHistory.IsSuppressed) return;
            try
            {
                var chars = _dataService.GetSelectedCharacters().ToList();
                if (chars.Count == 0) return;
                _poseHistory.RecordAfterPoseApply(chars, item.DisplayName);
                _poseHistory.TrimAllTimelines(HistoryMaxEntries);
                HistoryChanged();
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped after apply: {ex.Message}");
            }
        }

        private List<OciLabelPair> PlanLabels(IList<PoseGridItem> poses, IList<OCIChar> chars)
        {
            var plan = PoseBrowserCharacterApply.BuildFullPlannedPoseAssignmentPlan(_characterConfig, poses, chars);
            var list = new List<OciLabelPair>();
            foreach (PoseCharListPair p in plan)
                foreach (var c in p.Characters)
                    list.Add(new OciLabelPair(c, p.Pose.DisplayName));
            return list;
        }

        private void RecordHistoryBeforeMulti(IList<PoseGridItem> poses, IList<OCIChar> chars)
        {
            if (_thumbCapture.IsActive || _poseHistory.IsSuppressed) return;
            try
            {
                var a = PlanLabels(poses, chars);
                if (a.Count == 0) return;
                _poseHistory.RecordBeforePoseApplyPlan(a);
                _poseHistory.TrimAllTimelines(HistoryMaxEntries);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped before multi-apply: {ex.Message}");
            }
        }

        private void RecordHistoryAfterMulti(IList<PoseGridItem> poses, IList<OCIChar> chars)
        {
            if (_thumbCapture.IsActive || _poseHistory.IsSuppressed) return;
            try
            {
                var a = PlanLabels(poses, chars);
                if (a.Count == 0) return;
                _poseHistory.RecordAfterPoseApplyPlan(a);
                _poseHistory.TrimAllTimelines(HistoryMaxEntries);
                HistoryChanged();
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped after multi-apply: {ex.Message}");
            }
        }

        public PoseBrowserHistory History => _poseHistory;
        public PoseBrowserStash Stash => _poseStash;

        public bool CanUndo => _selectedChars.Count > 0 && _poseHistory.CanUndo(_selectedChars);
        public bool CanRedo => _selectedChars.Count > 0 && _poseHistory.CanRedo(_selectedChars);

        public void Undo()
        {
            var sel = _dataService.GetSelectedCharacters().ToList();
            if (sel.Count == 0) { Message("Select one or more characters in Studio to undo."); return; }
            if (!_poseHistory.CanUndo(sel)) return;
            _poseHistory.Undo(_dataService, sel, HistoryMaxEntries);
            HistoryChanged();
            ResetHeelz(sel);
        }

        public void Redo()
        {
            var sel = _dataService.GetSelectedCharacters().ToList();
            if (sel.Count == 0) { Message("Select one or more characters in Studio to redo."); return; }
            if (!_poseHistory.CanRedo(sel)) return;
            _poseHistory.Redo(_dataService, sel, HistoryMaxEntries);
            HistoryChanged();
            ResetHeelz(sel);
        }

        /// <summary>The user's own arrangement while group layouts move characters (a group without layout returns to it).</summary>
        private readonly ArrangementMemory _arrangement = new ArrangementMemory();

        public bool CanMirror => _selectedChars.Count > 0;

        /// <summary>Mirrors the FK/IK pose of the selected characters left ↔ right (one history step, undoable).</summary>
        public void MirrorPose()
        {
            var sel = _dataService.GetSelectedCharacters().ToList();
            if (sel.Count == 0) { Message("Select one or more characters in Studio to mirror."); return; }
            const string label = "Mirrored";
            bool record = !_thumbCapture.IsActive && !_poseHistory.IsSuppressed;
            if (record)
            {
                try { _poseHistory.RecordBeforePoseApply(sel, label); }
                catch (Exception ex) { SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped before mirror: {ex.Message}"); }
            }
            var done = new List<OCIChar>();
            int skipped = 0;
            foreach (var oci in sel)
            {
                try
                {
                    if (PosePartsService.Mirror(oci)) done.Add(oci);
                    else skipped++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    SandboxServices.Log.LogWarning($"PoseBrowser: Could not mirror the pose: {ex}");
                }
            }
            if (record && done.Count > 0)
            {
                try
                {
                    _poseHistory.RecordAfterPoseApply(done, label);
                    _poseHistory.TrimAllTimelines(HistoryMaxEntries);
                    HistoryChanged();
                }
                catch (Exception ex) { SandboxServices.Log.LogWarning($"PoseBrowser: History capture skipped after mirror: {ex.Message}"); }
            }
            if (skipped > 0)
                Message(done.Count == 0
                    ? "Mirror works on FK or IK poses: turn on FK or IK for the character first."
                    : skipped + " character(s) without FK or IK were not mirrored.", warn: true);
        }

        public bool HistoryRestorePose = true, HistoryRestorePosition = true, HistoryRestoreRotation = true;

        public void JumpHistory(OCIChar oci, int index)
        {
            _poseHistory.JumpToEntry(_dataService, oci, index, HistoryRestorePose, HistoryRestorePosition, HistoryRestoreRotation, HistoryMaxEntries);
            HistoryChanged();
            ResetHeelz(new[] { oci });
        }

        /// <summary>Undo / history jump: characters on Auto go back to Heelz' default; pinned ones stay pinned.</summary>
        private static void ResetHeelz(IEnumerable<OCIChar> chars)
        {
#if HS2 || AI
            foreach (var oci in chars)
                if (oci?.charInfo != null && HeelzControlService.GetAutoEnabled(oci.charInfo))
                    HeelzControlService.SetOverride(oci.charInfo, HeelzOverride.Default);
#endif
        }

        /// <summary>Heelz is installed (HS2/AI only) — enables the Heelz card and the radial Heelz slot.</summary>
        public bool HeelzAvailable
        {
            get
            {
#if HS2 || AI
                return HeelzControlService.IsHeelzDetected;
#else
                return false;
#endif
            }
        }

        /// <summary>Radial Heelz slot: if any selected character has heels active, all go Off, else all On (pinned).</summary>
        public void ToggleHeelzSelected()
        {
#if HS2 || AI
            var sel = _dataService.GetSelectedCharacters().Where(c => c?.charInfo != null).ToList();
            if (sel.Count == 0) { Message("Select characters in Studio to switch their heels."); return; }
            var target = HS2SandboxPlugin.PoseBrowserNext.Model.Plugins.HeelzModes.ToggleTarget(sel.Select(HeelzControlService.IsHeelsActive));
            foreach (var oci in sel) HeelzControlService.SetMode(oci.charInfo, target);
            Message("Heels " + (target == HS2SandboxPlugin.PoseBrowserNext.Model.Plugins.HeelzMode.On ? "on" : "off") + " for " + sel.Count + (sel.Count == 1 ? " character" : " characters") + " (pinned).");
#endif
        }

        /// <summary>★ on a history row: keep that state in the stash.</summary>
        public void StashHistoryEntry(string characterName, int dicKey, PoseBrowserHistoryEntry entry)
        {
            if (_poseStash.AddSnapshot(characterName, dicKey, entry.Snapshot) == null)
            {
                Message("This history entry has no pose to keep.", warn: true);
                return;
            }
            _poseStash.SaveToDiskIfDirty();
            Message("Kept in the stash.");
        }

        public void StashSelected()
        {
            var sel = _dataService.GetSelectedCharacters().ToList();
            if (sel.Count != 1)
            {
                Message(sel.Count == 0 ? "Select exactly one character in Studio to stash a pose." : "Select only one character to stash a pose.");
                return;
            }
            if (!_poseStash.TryStashFromCharacter(sel[0], out _))
            {
                Message("Could not stash the pose of the selected character.", warn: true);
                return;
            }
            _poseStash.SaveToDiskIfDirty();
            Message($"Stashed pose from {PoseDataService.GetOCICharDisplayName(sel[0])}.");
        }

        public void ApplyStash(PoseBrowserStashEntry entry)
        {
            var sel = _dataService.GetSelectedCharacters().ToList();
            if (sel.Count == 0) { Message("Select one or more characters in Studio to apply a stashed pose."); return; }
            if (_poseStash.ApplyEntryToCharacters(entry, sel) == 0) { Message("Could not apply the stashed pose.", warn: true); return; }
            if (_poseStash.AutoDeleteAfterApply) _poseStash.RemoveEntry(entry.Id);
            _poseStash.SaveToDiskIfDirty();
        }

        public void RemoveStash(string id)
        {
            _poseStash.RemoveEntry(id);
            _poseStash.SaveToDiskIfDirty();
        }

        public void ClearStash()
        {
            _poseStash.ClearAll();
            _poseStash.SaveToDiskIfDirty();
        }

        // ------------------------------------------------------------------ persistence of next-only files

        private static string OptionsPath => Path.Combine(ConfigDir, "pose_browser_next_options.json");
        private static string CategoriesPath => Path.Combine(ConfigDir, "pose_tag_categories.tsv");
        private static string FiltersPath => Path.Combine(ConfigDir, "pose_char_filters.json");

        private static NextOptions LoadOptions()
        {
            try { return File.Exists(OptionsPath) ? NextOptions.FromJson(File.ReadAllText(OptionsPath)) : new NextOptions(); }
            catch (Exception) { return new NextOptions(); }
        }

        public void SaveOptions() => WriteFile(OptionsPath, Options.ToJson());

        private TagCategories LoadCategories()
        {
            try
            {
                if (File.Exists(CategoriesPath))
                {
                    var loaded = TagCategories.Parse(File.ReadAllText(CategoriesPath));
                    WriteFile(CategoriesPath, loaded.Serialize()); // persists format upgrades (v1 → v2)
                    return loaded;
                }
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: could not read tag categories: " + ex.Message);
            }
            var seeded = TagCategories.Seed(_tagDb.GetAllKnownTags());
            WriteFile(CategoriesPath, seeded.Serialize());
            return seeded;
        }

        public void SaveCategories()
        {
            WriteFile(CategoriesPath, Categories.Serialize());
            RebuildFacets();
        }

        private CharacterFilters LoadFilters()
        {
            try
            {
                if (File.Exists(FiltersPath)) return CharacterFilters.FromJson(File.ReadAllText(FiltersPath));
            }
            catch (Exception)
            {
                // defaults
            }
            return new CharacterFilters();
        }

        private void SaveFiltersNow()
        {
            _saveFiltersAt = -1f;
            WriteFile(FiltersPath, Filters.ToJson());
        }

        internal static void WriteFile(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                FileEx.WriteAllTextAtomic(path, text, new System.Text.UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: could not write " + Path.GetFileName(path) + ": " + ex.Message);
            }
        }
    }
}
