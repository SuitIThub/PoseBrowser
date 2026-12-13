using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Studio;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Backs <see cref="PoseBrowserExternalApi"/> (other plugins apply poses/groups by path). Ported from the
    /// legacy window's ExternalApi partial.</summary>
    internal sealed partial class PoseBrowserController
    {
        internal bool ExternalApplyPoseByPath(string posePath, OCIChar? target)
        {
            var item = ResolvePoseItemByPath(posePath);
            if (item == null)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: pose not found for path '{posePath}'.");
                return false;
            }
            _tagDb.ApplyToItem(item);
            _groupDb.ApplyMembershipToItems(new[] { item });
            if (target != null)
            {
                _tagDb.RecordLastUsed(item);
                bool ok = _dataService.ApplyPose(item, target);
#if HS2 || AI
                if (ok) HeelzControlService.ApplyTagRulesForSelectedCharacters(new[] { target }, item.Tags);
#endif
                return ok;
            }
            if (!_dataService.GetSelectedCharacters().Any()) return false;
            ApplyPose(item);
            return true;
        }

        internal bool ExternalApplyGroupPoseByPath(string groupPath, IList<OCIChar>? characters)
        {
            string raw = (groupPath ?? "").Trim();
            if (raw.Length == 0) return false;
            var g = _groupDb.TryGetGroup(raw) ?? _groupDb.GroupsById.Values.FirstOrDefault(x => string.Equals(x.Name?.Trim(), raw, StringComparison.OrdinalIgnoreCase));
            if (g == null)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: pose group not found for '{groupPath}'.");
                return false;
            }
            var members = GroupMemberItems(g.Id);
            if (members.Count == 0) return false;
            if (characters != null && characters.Count > 0)
            {
                // distribute over the given characters (same rules as the UI)
                _characterConfig.ReloadFromDisk();
                foreach (var p in members) _tagDb.ApplyToItem(p);
                int applied = PoseBrowserCharacterApply.ApplyPosesToSelectedCharacters(_dataService, _characterConfig, members, characters, p => _tagDb.RecordLastUsed(p));
                if (Options.ApplyRelPositions && GroupHasLayout(g))
                    PoseBrowserCharacterApply.ApplyGroupRelativePositions(g, _characterConfig, members, characters, PoseRoot, Options.ApplyRelHeights, Options.ApplyRelScales,
                        Options.ApplyRelReturn ? _arrangement : null);
                else if (Options.ApplyRelPositions && Options.ApplyRelReturn)
                    PoseBrowserCharacterApply.ReturnToOwnArrangement(_arrangement, characters);
                return applied > 0;
            }
            if (!_dataService.GetSelectedCharacters().Any()) return false;
            ApplyGroup(g.Id);
            return true;
        }

        internal List<string> GetSelectedLibraryAbsolutePaths() => SelectedItems().Select(i => i.FilePath).ToList();

        internal List<string> GetSelectedLibraryRelativePaths() => SelectedItems().Select(i => i.RelativePath(PoseRoot)).Where(r => r.Length > 0).ToList();

        private PoseGridItem? ResolvePoseItemByPath(string posePath)
        {
            string raw = (posePath ?? "").Trim().Trim('"');
            if (raw.Length == 0) return null;
            string full;
            try { full = Path.IsPathRooted(raw) ? Path.GetFullPath(raw) : Path.GetFullPath(Path.Combine(PoseRoot, raw)); }
            catch (Exception) { return null; }
            int i = IndexOfPath(full);
            if (i >= 0) return Items[i];
            return File.Exists(full) ? _dataService.TryLoadPoseItem(new FileInfo(full)) : null;
        }
    }
}
