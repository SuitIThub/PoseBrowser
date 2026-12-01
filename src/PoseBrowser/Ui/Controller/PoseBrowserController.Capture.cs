using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Saving, updating and thumbnail capture (pose, members of a group, the group card image), plus the
    /// pose-items helpers used during capture. Ported from the legacy window; the capture overlay itself is the
    /// shared <see cref="ThumbnailCaptureSession{T}"/>.</summary>
    internal sealed partial class PoseBrowserController
    {
        internal ThumbnailCache? _thumbs;
        private readonly List<OCIItem> _captureSpawned = new List<OCIItem>();
        private Coroutine? _mainItemCoroutine;

        public bool CaptureActive => _thumbCapture.IsActive;
        public PoseThumbnailCapture CaptureSession => _thumbCapture;

        public static string GroupThumbDir => Path.Combine(ConfigDir, "pose_group_thumbs");

        private readonly List<string> _groupImageChanges = new List<string>();

        /// <summary>A group card image was written or removed: drop the cached thumbnail and tell the gallery (it caches
        /// the card's aspect ratio).</summary>
        private void GroupImageChanged(string groupId)
        {
            _thumbs?.InvalidateGroup(groupId);
            _groupImageChanges.Add(groupId);
        }

        /// <summary>Gallery: group ids whose card image changed since the last call (the list is cleared).</summary>
        public List<string>? TakeGroupImageChanges()
        {
            if (_groupImageChanges.Count == 0) return null;
            var l = new List<string>(_groupImageChanges);
            _groupImageChanges.Clear();
            return l;
        }
        public static string GroupThumbPath(string groupId) => Path.Combine(GroupThumbDir, groupId + ".png");

        public void SaveNewPose(string name, string folderFull)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return;
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (chars.Count == 0)
            {
                Message("Select the character whose pose you want to save.");
                return;
            }
            if (SmartCaptureAvailable)
            {
                // save first (with a placeholder image), then Smart Capture frames the new pose(s)
                var tiny = new Texture2D(1, 1, TextureFormat.RGB24, false);
                byte[] placeholder = tiny.EncodeToPNG();
                UnityEngine.Object.Destroy(tiny);
                var saved = new List<string>();
                foreach (var oci in chars)
                {
                    string stem = chars.Count == 1 ? name : $"{name} — {PoseDataService.GetOCICharDisplayName(oci)}";
                    string file = PoseDataService.GetUniqueFilePath(Path.Combine(folderFull, (PoseDataService.SanitizeFileName(stem) is { Length: > 0 } s ? s : "pose") + ".png"));
                    if (_dataService.SavePose(file, name, placeholder, oci))
                    {
                        Library.NotifyChanged(file);
                        saved.Add(file);
                    }
                }
                RefreshMetadata();
                var idx = saved.Select(IndexOfPath).Where(i => i >= 0).ToList();
                if (idx.Count > 0) StartSmartCaptureFor(idx, "Saved \"" + name + "\"");
                else if (saved.Count == 0) Message("Saving failed.", warn: true);
                return;
            }
            _thumbCapture.StartCapture(Host,
                new List<PoseGridItem> { new PoseGridItem { FilePath = Path.Combine(folderFull, name + ".png"), DisplayName = name } },
                onApplyItem: _ => { },
                onCaptured: (_, png) =>
                {
                    foreach (var oci in chars)
                    {
                        string stem = chars.Count == 1 ? name : $"{name} — {PoseDataService.GetOCICharDisplayName(oci)}";
                        string file = PoseDataService.GetUniqueFilePath(Path.Combine(folderFull, (PoseDataService.SanitizeFileName(stem) is { Length: > 0 } s ? s : "pose") + ".png"));
                        if (_dataService.SavePose(file, name, png, oci)) Library.NotifyChanged(file);
                    }
                    RefreshMetadata();
                },
                onComplete: () => { });
        }

        /// <summary>Overwrite a pose from the scene (first selected character); optionally recapture its image.</summary>
        public void UpdatePose(PoseGridItem item, bool newThumb)
        {
            if (!_dataService.GetSelectedCharacters().Any())
            {
                Message("Select the character whose pose should be stored.");
                return;
            }
            if (!newThumb)
            {
                DoUpdatePose(item, null);
                return;
            }
            if (SmartCaptureAvailable)
            {
                DoUpdatePose(item, null);
                int i = IndexOfPath(item.FilePath);
                if (i >= 0) StartSmartCaptureFor(new[] { i }, "Updated \"" + item.DisplayName + "\"");
                return;
            }
            _thumbCapture.StartCapture(Host, new List<PoseGridItem> { item }, _ => { }, (it, png) => DoUpdatePose(it, png), () => { });
        }

        private void DoUpdatePose(PoseGridItem item, byte[]? png)
        {
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (chars.Count == 0) return;
            string oldPath = item.FilePath;
            string oldRel = item.RelativePath(PoseRoot);
            if (!_dataService.UpdatePose(item, chars[0], png)) { Message("Update failed.", warn: true); return; }
            if (!string.Equals(oldPath, item.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                _tagDb.OnItemPathChanged(oldRel, item);
                _groupDb.OnItemPathChanged(oldRel, item);
                _itemDb.OnItemPathChanged(oldRel, item);
                Library.NotifyMoved(oldPath, item.FilePath);
            }
            else
                Library.NotifyChanged(item.FilePath);
            _thumbs?.InvalidatePath(oldPath);
            _thumbs?.InvalidatePath(item.FilePath);
            _tagDb.RecordLastUsed(item);
            for (int i = 1; i < chars.Count; i++) _dataService.ApplyPose(item, chars[i]);
            RefreshMetadata();
            Message($"Updated \"{item.DisplayName}\" from {PoseDataService.GetOCICharDisplayName(chars[0])}.");
        }

        public void CaptureThumbnails(List<PoseGridItem> items)
        {
            if (items.Count == 0) return;
            CleanupCaptureItems();
            _thumbCapture.ShowLoadMainItemOption = true;
            _thumbCapture.OnLoadMainItemChanged = OnLoadMainItemChanged;
            _thumbCapture.StartCapture(Host, items,
                onApplyItem: ApplyForCapture,
                onCaptured: CommitThumbnail,
                onComplete: () => { },
                onTempCleanup: CleanupCaptureItems,
                onSessionEnd: () =>
                {
                    StopMainItemCoroutine();
                    _thumbCapture.ShowLoadMainItemOption = false;
                    _thumbCapture.OnLoadMainItemChanged = null;
                    CleanupCaptureItems();
                });
        }

        /// <summary>One thumbnail per member; the non-focus characters are drawn in simple colour.</summary>
        public void CaptureMemberThumbnails(PoseGroup group)
        {
            if (!CanCaptureGroup(group, out string? reason)) { Message("Cannot capture — " + reason); return; }
            var members = GroupMemberItems(group.Id);
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (!PoseBrowserCharacterApply.TryBuildPoseCharacterAssignments(_characterConfig, members, chars, out var assignments) || assignments == null || assignments.Count == 0)
            {
                Message("Cannot capture — assignment failed.");
                return;
            }
            var list = assignments;
            _thumbCapture.StartGroupCapture(Host, members,
                onGroupSetup: () => ApplyGroup(group.Id),
                onGroupFocusIndex: i => PoseBrowserCharacterSimpleColor.ApplyGroupThumbnailFocus(list, i),
                onGroupCleanup: () => PoseBrowserCharacterSimpleColor.RestoreAll(list),
                onCaptured: CommitThumbnail,
                onComplete: () => { });
        }

        /// <summary>The image shown on the group card: applies the whole group, then one capture of the scene.</summary>
        public void CaptureGroupImage(PoseGroup group)
        {
            if (_thumbCapture.IsActive) { Message("Finish or cancel the current capture first."); return; }
            var stand = new PoseGridItem { FilePath = GroupThumbPath(group.Id), DisplayName = group.Name };
            _thumbCapture.StartCapture(Host, new List<PoseGridItem> { stand },
                onApplyItem: _ => ApplyGroup(group.Id),
                onCaptured: (_, png) =>
                {
                    try
                    {
                        Directory.CreateDirectory(GroupThumbDir);
                        File.WriteAllBytes(GroupThumbPath(group.Id), png);
                        GroupImageChanged(group.Id);
                        ViewVersion++;
                    }
                    catch (Exception ex)
                    {
                        Message("Could not save the group image: " + ex.Message, warn: true);
                    }
                },
                onComplete: () => { });
        }

        private void CommitThumbnail(PoseGridItem item, byte[] png)
        {
            string oldPath = item.FilePath;
            if (item.IsPng)
            {
                _dataService.BackupFile(item.FilePath);
                byte[] poseData = _dataService.ReadPoseDataBytes(item);
                using (var fs = new FileStream(item.FilePath, FileMode.Create, FileAccess.Write))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(png);
                    bw.Write(poseData);
                }
                item.DataPosition = png.Length;
            }
            else
            {
                string oldRel = item.RelativePath(PoseRoot);
                _dataService.ConvertDatToPng(item, png);
                _tagDb.OnItemPathChanged(oldRel, item);
                _groupDb.OnItemPathChanged(oldRel, item);
                _itemDb.OnItemPathChanged(oldRel, item);
            }
            _thumbs?.InvalidatePath(oldPath);
            _thumbs?.InvalidatePath(item.FilePath);
            NotifyLibrary(oldPath, item.FilePath);
        }

        // ---------------------------------------------------------------- pose items (used by Items tab + capture)

        public PoseItemDatabase ItemDb => _itemDb;

        public int LoadItems(PoseGridItem pose, IEnumerable<int> indices, PoseItemLoadOptions options, List<OCIItem>? track = null, Dictionary<int, string?>? warnings = null)
        {
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (chars.Count != 1) { Message("Select exactly one character to load items."); return 0; }
            var records = _itemDb.GetItems(pose);
            int loaded = 0;
            foreach (int i in indices)
            {
                if (i < 0 || i >= records.Count) continue;
                if (PoseBrowserItemService.TryApplyRecordToCharacter(records[i], chars[0], adjustForBodyHeight: true, adjustForObjectScale: true, options, out OCIItem? spawned, out string? warn))
                {
                    loaded++;
                    if (warnings != null) warnings[i] = warn;
                }
                if (spawned != null) track?.Add(spawned);
            }
            if (loaded > 0) Message($"Loaded {loaded} item(s) for \"{pose.DisplayName}\".");
            return loaded;
        }

        public int AddSelectedWorkspaceItems(PoseGridItem pose)
        {
            var chars = _dataService.GetSelectedCharacters().ToList();
            var items = PoseBrowserItemService.GetSelectedItems().ToList();
            if (chars.Count != 1 || items.Count == 0)
            {
                Message("Select one character and the item(s) to add in Studio.");
                return 0;
            }
            var add = new List<PoseAssociatedItemRecord>();
            foreach (var it in items)
            {
                var rec = PoseBrowserItemService.TryCreateRecordFromWorkspaceItem(it, chars[0], out string? err);
                if (rec != null) add.Add(rec);
                else if (!string.IsNullOrEmpty(err)) Message(err!);
            }
            if (add.Count > 0)
            {
                _itemDb.AddItems(pose, add);
                Message($"Added {add.Count} item(s) to \"{pose.DisplayName}\".");
            }
            return add.Count;
        }

        private void ApplyForCapture(PoseGridItem item)
        {
            StopMainItemCoroutine();
            CleanupCaptureItems();
            ApplyPose(item);
            if (_thumbCapture.LoadMainItem) _mainItemCoroutine = Host.StartCoroutine(LoadMainItemAfterPose(item));
        }

        private void OnLoadMainItemChanged()
        {
            if (!_thumbCapture.IsActive) return;
            if (!_thumbCapture.LoadMainItem)
            {
                StopMainItemCoroutine();
                CleanupCaptureItems();
                return;
            }
            if (_thumbCapture.CurrentItem != null) TryLoadMainItem(_thumbCapture.CurrentItem);
        }

        private IEnumerator LoadMainItemAfterPose(PoseGridItem pose)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            _mainItemCoroutine = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (!_thumbCapture.IsActive || !_thumbCapture.LoadMainItem || !ReferenceEquals(_thumbCapture.CurrentItem, pose)) yield break;
                if (TryLoadMainItem(pose) || !MainItemParentPending(pose)) yield break;
                yield return null;
            }
        }

        private bool TryLoadMainItem(PoseGridItem pose)
        {
            var records = _itemDb.GetItems(pose);
            int main = -1;
            for (int i = 0; i < records.Count; i++)
                if (records[i].IsMain) { main = i; break; }
            if (main < 0) return true;
            if (MainItemParentPending(pose, records[main])) return false;
            LoadItems(pose, new[] { main }, new PoseItemLoadOptions { LoadPosition = true, LoadRotation = true, LoadScale = true, ForceFreePlacement = false }, _captureSpawned);
            return true;
        }

        private bool MainItemParentPending(PoseGridItem pose, PoseAssociatedItemRecord? record = null)
        {
            if (record == null && !_itemDb.TryGetMainItem(pose, out record)) return false;
            if (StringEx.IsNullOrWhiteSpace(record!.ParentTreePath) && StringEx.IsNullOrWhiteSpace(record.ParentObjectName)) return false;
            var anchor = _dataService.GetSelectedCharacters().FirstOrDefault();
            if (anchor == null) return false;
            if (PoseItemTreeAttach.ResolveParentTreeNode(anchor, record.ParentTreePath) != null) return false;
            if (!StringEx.IsNullOrWhiteSpace(record.ParentObjectName) && PoseItemTreeAttach.FindDescendantUnderCharacter(anchor, record.ParentObjectName.Trim()) != null) return false;
            return true;
        }

        private void StopMainItemCoroutine()
        {
            if (_mainItemCoroutine == null) return;
            Host.StopCoroutine(_mainItemCoroutine);
            _mainItemCoroutine = null;
        }

        private void CleanupCaptureItems()
        {
            foreach (var it in _captureSpawned)
            {
                try { PoseBrowserItemService.TryDeleteWorkspaceItem(it); }
                catch (Exception) { }
            }
            _captureSpawned.Clear();
        }
    }
}
