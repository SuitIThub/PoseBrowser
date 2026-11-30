using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>ZIP import (with preview) and export. Pack formats are unchanged (PosePackExchange).</summary>
    internal sealed partial class PoseBrowserController
    {
        public sealed class ImportState
        {
            public string ZipPath = "";
            public PosePackExchange.PosePackReadResult Result = null!;
            public readonly HashSet<string> Checked = new HashSet<string>(StringComparer.Ordinal);
            public bool IsTree => Result.IsTreePack;
        }

        public ImportState? Import { get; private set; }

        public bool BeginImport(string zipPath)
        {
            if (!PosePackExchange.TryReadPack(zipPath, out var result, out var err) || result == null)
            {
                Message("Could not read the pack: " + err, warn: true);
                return false;
            }
            Import = new ImportState { ZipPath = zipPath, Result = result };
            foreach (var e in result.Entries) Import.Checked.Add(e.Id);
            return true;
        }

        public void CancelImport() => Import = null;

        /// <summary>Writes the checked entries into <paramref name="destFull"/> (tree packs: into a new sub folder).
        /// Returns the folder that received the files.</summary>
        public string? CommitImport(string destFull)
        {
            var imp = Import;
            if (imp == null || !Directory.Exists(destFull)) return null;
            string target = destFull;
            if (imp.IsTree)
            {
                string rootName = PoseDataService.SanitizeFileName(imp.Result.TreeRootFolderName);
                if (string.IsNullOrEmpty(rootName)) rootName = "folder";
                target = PoseDataService.GetUniqueDirectoryPath(Path.Combine(destFull, rootName));
                Directory.CreateDirectory(target);
            }
            var zipToRel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int written = 0;
            foreach (var e in imp.Result.Entries)
            {
                if (!imp.Checked.Contains(e.Id)) continue;
                string outPath;
                if (imp.IsTree)
                {
                    if (!PosePackExchange.TryValidateTreeRelativePath(e.RelPath, out var norm, out _)) continue;
                    outPath = Path.Combine(target, norm.Replace('/', Path.DirectorySeparatorChar));
                    string? sub = Path.GetDirectoryName(outPath);
                    if (!string.IsNullOrEmpty(sub)) Directory.CreateDirectory(sub);
                }
                else
                {
                    string baseName = Path.GetFileName(e.SuggestedFileName);
                    if (string.IsNullOrEmpty(baseName)) baseName = PoseDataService.SanitizeFileName(e.DisplayName) + (e.IsPng ? ".png" : ".dat");
                    string ext = Path.GetExtension(baseName);
                    string stem = PoseDataService.SanitizeFileName(Path.GetFileNameWithoutExtension(baseName));
                    if (string.IsNullOrEmpty(stem)) stem = "pose";
                    if (string.IsNullOrEmpty(ext)) ext = e.IsPng ? ".png" : ".dat";
                    outPath = Path.Combine(target, stem + ext);
                }
                outPath = PoseDataService.GetUniqueFilePath(outPath);
                File.WriteAllBytes(outPath, e.FileBytes);
                written++;
                var loaded = _dataService.TryLoadPoseItem(new FileInfo(outPath));
                if (loaded == null) continue;
                _tagDb.SetTags(loaded, e.Tags);
                _tagDb.SetFavorite(loaded, e.Favorite);
                if (!string.IsNullOrEmpty(e.ZipInternalPath))
                {
                    string zipKey = PoseGroupDatabase.NormalizeMemberPath(e.ZipInternalPath);
                    string rel = PoseGroupDatabase.NormalizeMemberPath(loaded.RelativePath(PoseRoot));
                    if (!string.IsNullOrEmpty(zipKey) && !string.IsNullOrEmpty(rel)) zipToRel[zipKey] = rel;
                }
            }
            if (imp.Result.Groups.Count > 0) ImportGroupsFromPack(imp.Result.Groups, zipToRel);
            ImportGroupThumbs(imp, zipToRel);
            Import = null;
            Library.NotifyFolderChanged();
            RefreshMetadata();
            Message($"Imported {written} pose(s).");
            return target;
        }

        public void ExportPoses(IList<PoseGridItem> items, string zipPath)
        {
            if (items.Count == 0) return;
            foreach (var it in items) _tagDb.ApplyToItem(it);
            var list = items.ToList();
            var relToZip = PosePackExchange.MapItemsToFlatZipPaths(PoseRoot, list);
            var groups = BuildExportGroupsForItems(list, relToZip);
            if (PosePackExchange.TryExportPosePack(zipPath, PoseRoot, list, groups))
            {
                AppendGroupThumbs(zipPath, groups);
                Message($"Exported {list.Count} pose(s).");
            }
            else Message("Export failed.", warn: true);
        }

        public void ExportBranch(string folderFull, string zipPath)
        {
            var items = _dataService.LoadPosesRecursive(folderFull);
            if (items.Count == 0) { Message("Nothing to export in this folder."); return; }
            foreach (var it in items) _tagDb.ApplyToItem(it);
            string label = Path.GetFileName(folderFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrEmpty(label)) label = "pose";
            var relToZip = PosePackExchange.MapItemsToTreeZipPaths(PoseRoot, folderFull, label, items);
            var groups = BuildExportGroupsForItems(items, relToZip);
            if (PosePackExchange.TryExportTreePack(zipPath, PoseRoot, folderFull, label, items, groups))
            {
                AppendGroupThumbs(zipPath, groups);
                Message($"Exported {items.Count} pose(s) from \"{label}\".");
            }
            else Message("Export failed.", warn: true);
        }

        // Group card images travel as extra "group_thumbs/<groupId>.png" entries; older readers ignore them.
        private void AppendGroupThumbs(string zipPath, List<PosePackExchange.PoseZipGroupJson> groups) =>
            GroupThumbZip.Append(zipPath, groups.Select(g => g.id).Where(id => File.Exists(GroupThumbPath(id))).ToDictionary(id => id, GroupThumbPath));

        private void ImportGroupThumbs(ImportState imp, Dictionary<string, string> zipToRel)
        {
            var thumbs = GroupThumbZip.Read(imp.ZipPath);
            if (thumbs.Count == 0) return;
            // pack group ids map to new groups through their (first) member path
            foreach (var pg in imp.Result.Groups)
            {
                if (!thumbs.TryGetValue(pg.Id, out var png)) continue;
                string? first = pg.MemberZipPaths.Select(p => zipToRel.TryGetValue(PoseGroupDatabase.NormalizeMemberPath(p), out var r) ? r : null).FirstOrDefault(r => r != null);
                if (first == null) continue;
                var target = _groupDb.GroupsById.Values.FirstOrDefault(g => g.MemberRelativePaths.Any(m => string.Equals(PoseGroupDatabase.NormalizeMemberPath(m), first, StringComparison.OrdinalIgnoreCase)));
                if (target == null) continue;
                Directory.CreateDirectory(GroupThumbDir);
                File.WriteAllBytes(GroupThumbPath(target.Id), png);
                _thumbs?.InvalidateGroup(target.Id);
            }
        }
    }
}
