using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>File operations: rename, move/copy (including whole groups), duplicate, delete, folders, tags,
    /// favourites. Ported from the legacy window; every change notifies the library index and rebuilds facets.</summary>
    internal sealed partial class PoseBrowserController
    {
        public string FolderFull(string? folderRel) =>
            string.IsNullOrEmpty(folderRel) ? PoseRoot : Path.GetFullPath(Path.Combine(PoseRoot, folderRel!.Replace('/', Path.DirectorySeparatorChar)));

        public string FolderRelOf(string full) => Library.Rel(full);

        // ---------------------------------------------------------------- rename / favourite / tags

        public bool Rename(PoseGridItem item, string newName, bool renameFile)
        {
            string oldPath = item.FilePath;
            string oldRelPath = item.RelativePath(PoseRoot);
            if (!_dataService.RenamePoseDisplayNameAndOptionalFile(item, newName, renameFile, _tagDb, _groupDb, _itemDb))
            {
                Message("Rename failed.", warn: true);
                return false;
            }
            if (!string.Equals(oldPath, item.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                _thumbs?.InvalidatePath(oldPath);
                RemapSuggestPose(oldRelPath, item.RelativePath(PoseRoot));
                Library.NotifyMoved(oldPath, item.FilePath);
            }
            else
                Library.NotifyChanged(item.FilePath);
            return true;
        }

        public void ToggleFavorite(IEnumerable<PoseGridItem> items)
        {
            var list = items.ToList();
            bool target = list.Any(i => !i.IsFavorite);
            foreach (var it in list) _tagDb.SetFavorite(it, target);
            RefreshMetadata();
        }

        public void SetTag(IEnumerable<PoseGridItem> items, string tag, bool add)
        {
            tag = (tag ?? "").Trim();
            if (tag.Length == 0) return;
            foreach (var it in items)
            {
                if (add) _tagDb.AddTags(it, new[] { tag });
                else _tagDb.RemoveTags(it, new[] { tag });
            }
            RefreshMetadata();
        }

        public void SetGroupTag(IEnumerable<string> groupIds, string tag, bool add)
        {
            tag = (tag ?? "").Trim();
            if (tag.Length == 0) return;
            foreach (var gid in groupIds)
            {
                var g = _groupDb.TryGetGroup(gid);
                if (g == null) continue;
                var tags = new HashSet<string>(g.Tags, StringComparer.OrdinalIgnoreCase);
                if (add) tags.Add(tag);
                else tags.Remove(tag);
                _groupDb.SetGroupTags(gid, tags);
            }
            RefreshMetadata();
        }

        // ---------------------------------------------------------------- move / copy / duplicate

        public void Move(IList<PoseGridItem> items, string destFull)
        {
            if (!Directory.Exists(destFull)) return;
            var removed = new List<string>();
            var added = new List<string>();
            foreach (var it in items)
            {
                string oldPath = it.FilePath;
                string oldRel = it.RelativePath(PoseRoot);
                if (!_dataService.MovePoseFileToFolder(it, destFull, _tagDb)) continue;
                _groupDb.OnItemPathChanged(oldRel, it);
                _itemDb.OnItemPathChanged(oldRel, it);
                RemapSuggestPose(oldRel, it.RelativePath(PoseRoot));
                _thumbs?.InvalidatePath(oldPath);
                removed.Add(oldPath);
                added.Add(it.FilePath);
            }
            Library.NotifyBatch(removed, added);
            RefreshMetadata();
        }

        public List<PoseGridItem> Copy(IList<PoseGridItem> items, string destFull)
        {
            var copies = new List<PoseGridItem>();
            if (!Directory.Exists(destFull)) return copies;
            foreach (var it in items)
            {
                var copy = _dataService.CopyPoseFileToFolder(it, destFull, _tagDb);
                if (copy == null) continue;
                _itemDb.CopyItemsFromTo(it, copy);
                copies.Add(copy);
            }
            Library.NotifyBatch(new string[0], copies.Select(c => c.FilePath));
            RefreshMetadata();
            return copies;
        }

        /// <summary>Copy next to the original (new unique file name in the same folder).</summary>
        public void Duplicate(IList<PoseGridItem> items)
        {
            foreach (var group in items.GroupBy(i => Path.GetDirectoryName(i.FilePath) ?? PoseRoot))
                Copy(group.ToList(), group.Key);
        }

        public void MoveGroups(IEnumerable<string> groupIds, string destFull, bool copy)
        {
            foreach (var gid in groupIds.ToList())
            {
                var g = _groupDb.TryGetGroup(gid);
                if (g == null) continue;
                var members = GroupMemberItems(gid);
                if (!copy)
                {
                    Move(members, destFull);
                    continue;
                }
                var copies = Copy(members, destFull);
                if (copies.Count == 0) continue;
                var ng = _groupDb.CreateGroup(g.Name, copies, g.Tags);
                CopyGroupRelativeOffsets(g, members, copies, ng);
            }
            RefreshMetadata();
        }

        private void CopyGroupRelativeOffsets(PoseGroup sourceGroup, IList<PoseGridItem> sourceMembers, IList<PoseGridItem> copyMembers, PoseGroup destGroup)
        {
            if ((sourceGroup.MemberRelativeOffsets.Count == 0 && sourceGroup.MemberBodyHeights.Count == 0 &&
                 sourceGroup.MemberObjectScales.Count == 0 && sourceGroup.MemberRelativeRotations.Count == 0) ||
                sourceMembers.Count != copyMembers.Count)
                return;
            var offsets = new Dictionary<string, UnityEngine.Vector3>(StringComparer.OrdinalIgnoreCase);
            var heights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            var scales = new Dictionary<string, UnityEngine.Vector3>(StringComparer.OrdinalIgnoreCase);
            var rotations = new Dictionary<string, UnityEngine.Quaternion>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < copyMembers.Count; i++)
            {
                string oldRel = PoseGroupDatabase.NormalizeMemberPath(sourceMembers[i].RelativePath(PoseRoot));
                string newRel = PoseGroupDatabase.NormalizeMemberPath(copyMembers[i].RelativePath(PoseRoot));
                if (string.IsNullOrEmpty(newRel)) continue;
                if (i > 0 && sourceGroup.MemberRelativeOffsets.TryGetValue(oldRel, out var offset)) offsets[newRel] = offset;
                if (i > 0 && sourceGroup.MemberRelativeRotations.TryGetValue(oldRel, out var rot)) rotations[newRel] = rot;
                if (sourceGroup.MemberBodyHeights.TryGetValue(oldRel, out float h)) heights[newRel] = h;
                if (sourceGroup.MemberObjectScales.TryGetValue(oldRel, out var scale)) scales[newRel] = scale;
            }
            if (offsets.Count > 0 || heights.Count > 0 || scales.Count > 0 || rotations.Count > 0)
                _groupDb.SetMemberRelativeLayout(destGroup.Id, offsets, heights, rotations, scales);
        }

        // ---------------------------------------------------------------- delete

        /// <summary>Deletes pose files (each is copied to !_AutoBackup first) and their group/item entries.</summary>
        public void Delete(IList<PoseGridItem> items)
        {
            foreach (var it in items)
            {
                _groupDb.RemoveItem(it);
                _itemDb.RemovePoseKey(it.RelativePath(PoseRoot));
                _thumbs?.InvalidatePath(it.FilePath);
            }
            _dataService.DeletePoseFiles(items, _tagDb);
            Library.NotifyBatch(items.Select(i => i.FilePath), new string[0]);
            SelectedPoses.Clear();
            AnchorPose = -1;
            RefreshMetadata();
            Message($"Deleted {items.Count} pose file(s) (backups in {LibraryIndex.BackupFolder}).");
        }

        // ---------------------------------------------------------------- folders

        public bool CreateFolder(string parentFull, string name, out string? created)
        {
            if (_dataService.TryCreateChildFolder(parentFull, name, out created, out var err)) return true;
            Message(err ?? "Could not create the folder.", warn: true);
            return false;
        }

        public bool RenameFolder(string folderFull, string newName, out string? newFull)
        {
            string oldFolderRel = FolderRelOf(folderFull);
            if (_dataService.RenameFolder(Path.GetFullPath(folderFull), newName, _tagDb, out newFull, _groupDb))
            {
                if (newFull != null) RemapSuggestFolder(oldFolderRel, FolderRelOf(newFull));
                Library.NotifyFolderChanged();
                RefreshMetadata();
                return true;
            }
            Message("Could not rename the folder.", warn: true);
            return false;
        }

        public bool DeleteEmptyFolder(string folderFull)
        {
            if (_dataService.TryDeleteEmptyFolder(folderFull, _tagDb, out var err)) return true;
            Message(err ?? "Only empty folders can be deleted.", warn: true);
            return false;
        }

        public static IEnumerable<string> SubfoldersOf(string full)
        {
            try
            {
                return Directory.GetDirectories(full)
                    .Where(d => !string.Equals(Path.GetFileName(d), LibraryIndex.BackupFolder, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                return new string[0];
            }
        }
    }
}
