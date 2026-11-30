using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Group operations (create, ungroup, rename, saved relative layout). Ported from the legacy window.</summary>
    internal sealed partial class PoseBrowserController
    {
        public string SuggestGroupName(IList<PoseGridItem> members) =>
            PoseGroupNameSuggest.Suggest(members.Select(m => m.DisplayName).ToList());

        public PoseGroup? CreateGroup(IList<PoseGridItem> members, string name)
        {
            var ungrouped = members.Where(m => string.IsNullOrEmpty(m.GroupId)).ToList();
            if (ungrouped.Count < 2)
            {
                Message("Select two or more ungrouped poses to group them.");
                return null;
            }
            if (string.IsNullOrEmpty(name?.Trim())) name = SuggestGroupName(ungrouped);
            var g = _groupDb.CreateGroup(name!.Trim(), ungrouped);
            foreach (var it in ungrouped) it.GroupId = g.Id;
            SelectedPoses.Clear();
            SelectedGroups.Clear();
            SelectedGroups.Add(g.Id);
            RefreshMetadata();
            return g;
        }

        public void Ungroup(string groupId)
        {
            foreach (var m in GroupMemberItems(groupId)) m.GroupId = null;
            _groupDb.DissolveGroup(groupId);
            SelectedGroups.Remove(groupId);
            _thumbs?.InvalidateGroup(groupId);
            RefreshMetadata();
        }

        public void RemoveFromGroup(IList<PoseGridItem> items)
        {
            foreach (var it in items)
            {
                if (string.IsNullOrEmpty(it.GroupId)) continue;
                _groupDb.RemoveMember(it.GroupId!, it.RelativePath(PoseRoot));
                it.GroupId = null;
            }
            RefreshMetadata();
        }

        public void RenameGroup(string groupId, string name)
        {
            if (string.IsNullOrEmpty(name?.Trim())) return;
            _groupDb.SetGroupName(groupId, name!.Trim());
            RefreshMetadata();
        }

        public bool GroupHasLayout(PoseGroup g) => g.MemberRelativeOffsets.Count > 0 || g.MemberRelativeRotations.Count > 0;

        public void ClearGroupPositions(string groupId)
        {
            _groupDb.ClearMemberRelativeOffsets(groupId);
            RefreshMetadata();
        }

        public bool CanSaveGroupPositions(PoseGroup group, out string? reason)
        {
            reason = null;
            var members = GroupMemberItems(group.Id);
            if (_anyPoseAppliedSinceLastGroupApply || !string.Equals(_lastAppliedGroupId, group.Id, StringComparison.Ordinal))
            {
                reason = "Apply this group to the characters first (and don't apply other poses in between).";
                return false;
            }
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (chars.Count != members.Count)
            {
                reason = $"Select exactly {members.Count} character(s) in Studio (currently {chars.Count}).";
                return false;
            }
            if (!PoseBrowserCharacterApply.CanApplyPosesOneToOne(_characterConfig, members, chars))
            {
                reason = "The selected characters must match the group's Male/Female tags and the Chars lists.";
                return false;
            }
            return true;
        }

        public void SaveGroupPositions(PoseGroup group)
        {
            if (!CanSaveGroupPositions(group, out string? reason))
            {
                Message("Cannot save positions — " + reason);
                return;
            }
            var poses = GroupMemberItems(group.Id);
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (!PoseBrowserCharacterApply.TryBuildPoseCharacterAssignments(_characterConfig, poses, chars, out var assignments) || assignments == null || assignments.Count == 0)
            {
                Message("Cannot save positions — assignment failed.");
                return;
            }
            if (!PoseDataService.TryGetCharacterWorldPosition(assignments[0].Character, out Vector3 anchorPos) ||
                !PoseDataService.TryGetCharacterWorldRotation(assignments[0].Character, out Quaternion anchorRot))
            {
                Message("Cannot read the anchor character's position.", warn: true);
                return;
            }
            var offsets = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
            var heights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            var scales = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
            var rotations = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);
            string anchorRel = assignments[0].Pose.RelativePath(PoseRoot);
            if (!string.IsNullOrEmpty(anchorRel) && PoseDataService.TryGetCharacterBodyHeight(assignments[0].Character, out float anchorH)) heights[anchorRel] = anchorH;
            if (!string.IsNullOrEmpty(anchorRel) && PoseDataService.TryGetCharacterObjectScale(assignments[0].Character, out Vector3 anchorScale)) scales[anchorRel] = anchorScale;
            for (int i = 1; i < assignments.Count; i++)
            {
                var c = assignments[i].Character;
                if (!PoseDataService.TryGetCharacterWorldPosition(c, out Vector3 pos) || !PoseDataService.TryGetCharacterWorldRotation(c, out Quaternion memberRot))
                {
                    Message("Cannot read the position of " + PoseDataService.GetOCICharDisplayName(c) + ".", warn: true);
                    return;
                }
                string rel = assignments[i].Pose.RelativePath(PoseRoot);
                if (string.IsNullOrEmpty(rel)) continue;
                offsets[rel] = PoseBrowserCharacterApply.RelativePositionOffset(anchorRot, anchorPos, pos);
                Quaternion r = PoseBrowserCharacterApply.RelativeRotation(anchorRot, memberRot);
                if (!PoseBrowserCharacterApply.IsNearIdentityRelativeRotation(r)) rotations[rel] = r;
                if (PoseDataService.TryGetCharacterBodyHeight(c, out float h)) heights[rel] = h;
                if (PoseDataService.TryGetCharacterObjectScale(c, out Vector3 s)) scales[rel] = s;
            }
            _groupDb.SetMemberRelativeLayout(group.Id, offsets, heights, rotations, scales);
            Message($"Saved the layout of \"{group.Name}\" (anchor: {Path.GetFileName(anchorRel)}).");
        }

        public bool CanCaptureGroup(PoseGroup group, out string? reason)
        {
            reason = null;
            var members = GroupMemberItems(group.Id);
            if (_thumbCapture.IsActive) { reason = "Finish or cancel the current capture first."; return false; }
            if (members.Count == 0) { reason = "The group has no poses."; return false; }
            var chars = _dataService.GetSelectedCharacters().ToList();
            if (chars.Count != members.Count) { reason = $"Select exactly {members.Count} character(s) in Studio (currently {chars.Count})."; return false; }
            if (!PoseBrowserCharacterApply.CanApplyPosesOneToOne(_characterConfig, members, chars)) { reason = "The selected characters must match the group's Male/Female tags and the Chars lists."; return false; }
            return true;
        }
    }
}
