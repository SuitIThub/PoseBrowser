using System;
using System.Collections.Generic;
using System.Linq;
using Studio;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using UnityEngine;

namespace HS2SandboxPlugin
{
    internal static class PoseBrowserCharacterApply
    {
        /// <summary>Min |member − anchor| at save to use spread ratio for layout scaling (else anchor-only / averaged).</summary>
        private const float LayoutSpreadEpsilon = 0.001f;

        private enum PoseGenderTag
        {
            Untagged,
            Male,
            Female
        }

        public static int ApplyPosesToSelectedCharacters(
            PoseDataService dataService,
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection,
            Action<PoseGridItem>? onPoseApplied = null)
        {
            if (poses.Count == 0 || studioSelection.Count == 0)
                return 0;

            var selected = new List<OCIChar>(studioSelection);
            var posed = new HashSet<OCIChar>();
            var priorityOrder = BuildOrderedSelectedCharacters(
                selected, config, PoseGenderTag.Untagged, appendUnlisted: true);

            int maleCursor = 0;
            int femaleCursor = 0;
            int untaggedCharIndex = 0;
            int applied = 0;

            foreach (var pose in poses)
            {
                var tag = GetPoseGenderTag(pose);
                OCIChar? target = null;

                if (tag == PoseGenderTag.Untagged)
                {
                    while (untaggedCharIndex < priorityOrder.Count)
                    {
                        var candidate = priorityOrder[untaggedCharIndex++];
                        if (posed.Contains(candidate))
                            continue;
                        target = candidate;
                        break;
                    }
                }
                else
                {
                    var pool = BuildOrderedSelectedCharacters(selected, config, tag, appendUnlisted: false);
                    if (pool.Count == 0)
                        continue;

                    ref int cursor = ref (tag == PoseGenderTag.Male ? ref maleCursor : ref femaleCursor);
                    target = PickNextUnposedCharacter(pool, posed, ref cursor);
                }

                if (target == null)
                    continue;

                if (!dataService.ApplyPose(pose, target))
                    continue;

                posed.Add(target);
                applied++;
                onPoseApplied?.Invoke(pose);
            }

            for (int i = 0; i < priorityOrder.Count; i++)
            {
                var oci = priorityOrder[i];
                if (posed.Contains(oci))
                    continue;

                var pose = poses[i % poses.Count];
                if (!IsCharacterEligibleForPose(oci, pose, selected, config))
                    continue;

                if (!dataService.ApplyPose(pose, oci))
                    continue;

                posed.Add(oci);
                applied++;
                onPoseApplied?.Invoke(pose);
            }

            return applied;
        }

        /// <summary>
        /// Returns whether every pose can be assigned to a distinct selected character using the same rules as apply.
        /// Requires an equal pose and character count.
        /// </summary>
        public static bool CanApplyPosesOneToOne(
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection)
        {
            return TryBuildPoseCharacterAssignments(config, poses, studioSelection, out _);
        }

        /// <summary>
        /// Planned first-pass pose-to-character mapping (one character per pose).
        /// </summary>
        public static List<PoseOciNullablePair> BuildPlannedPoseAssignments(
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection)
        {
            var result = new List<PoseOciNullablePair>(poses.Count);
            if (poses.Count == 0 || studioSelection.Count == 0)
                return result;

            var selected = new List<OCIChar>(studioSelection);
            var posed = new HashSet<OCIChar>();
            var priorityOrder = BuildOrderedSelectedCharacters(
                selected, config, PoseGenderTag.Untagged, appendUnlisted: true);

            int maleCursor = 0;
            int femaleCursor = 0;
            int untaggedCharIndex = 0;

            foreach (var pose in poses)
            {
                if (TryPickTargetForPose(
                        pose, selected, config, priorityOrder, posed,
                        ref maleCursor, ref femaleCursor, ref untaggedCharIndex,
                        out var target) &&
                    target != null)
                    posed.Add(target);
                result.Add(new PoseOciNullablePair(pose, target));
            }

            return result;
        }

        /// <summary>
        /// Full planned apply (first pass + second pass), grouped by pose display order.
        /// </summary>
        public static List<PoseCharListPair> BuildFullPlannedPoseAssignmentPlan(
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection)
        {
            var charsPerPose = new List<OCIChar>[poses.Count];
            for (int i = 0; i < poses.Count; i++)
                charsPerPose[i] = new List<OCIChar>();

            if (poses.Count == 0 || studioSelection.Count == 0)
            {
                var empty = new List<PoseCharListPair>(poses.Count);
                foreach (var pose in poses)
                    empty.Add(new PoseCharListPair(pose, new List<OCIChar>()));
                return empty;
            }

            var selected = new List<OCIChar>(studioSelection);
            var posed = new HashSet<OCIChar>();
            var priorityOrder = BuildOrderedSelectedCharacters(
                selected, config, PoseGenderTag.Untagged, appendUnlisted: true);

            int maleCursor = 0;
            int femaleCursor = 0;
            int untaggedCharIndex = 0;

            for (int pi = 0; pi < poses.Count; pi++)
            {
                if (TryPickTargetForPose(
                        poses[pi], selected, config, priorityOrder, posed,
                        ref maleCursor, ref femaleCursor, ref untaggedCharIndex,
                        out var target) &&
                    target != null)
                {
                    posed.Add(target);
                    charsPerPose[pi].Add(target);
                }
            }

            for (int i = 0; i < priorityOrder.Count; i++)
            {
                var oci = priorityOrder[i];
                if (posed.Contains(oci))
                    continue;

                int pi = i % poses.Count;
                var pose = poses[pi];
                if (!IsCharacterEligibleForPose(oci, pose, selected, config))
                    continue;

                posed.Add(oci);
                charsPerPose[pi].Add(oci);
            }

            var result = new List<PoseCharListPair>(poses.Count);
            for (int i = 0; i < poses.Count; i++)
                result.Add(new PoseCharListPair(poses[i], charsPerPose[i]));
            return result;
        }

        private static bool TryPickTargetForPose(
            PoseGridItem pose,
            List<OCIChar> selected,
            IStudioCharacterPriorityList config,
            List<OCIChar> priorityOrder,
            HashSet<OCIChar> posed,
            ref int maleCursor,
            ref int femaleCursor,
            ref int untaggedCharIndex,
            out OCIChar? target)
        {
            target = null;
            var tag = GetPoseGenderTag(pose);

            if (tag == PoseGenderTag.Untagged)
            {
                while (untaggedCharIndex < priorityOrder.Count)
                {
                    var candidate = priorityOrder[untaggedCharIndex++];
                    if (posed.Contains(candidate))
                        continue;
                    target = candidate;
                    return true;
                }
            }
            else
            {
                var pool = BuildOrderedSelectedCharacters(selected, config, tag, appendUnlisted: false);
                if (pool.Count == 0)
                    return false;

                ref int cursor = ref (tag == PoseGenderTag.Male ? ref maleCursor : ref femaleCursor);
                target = PickNextUnposedCharacter(pool, posed, ref cursor);
                return target != null;
            }

            return false;
        }

        /// <summary>
        /// Builds pose-to-character assignments in pose order when a full one-to-one apply is possible.
        /// </summary>
        public static bool TryBuildPoseCharacterAssignments(
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection,
            out List<PoseOciPair>? assignments)
        {
            assignments = null;
            if (poses.Count == 0 || studioSelection.Count != poses.Count)
                return false;

            var planned = BuildPlannedPoseAssignments(config, poses, studioSelection);
            if (planned.Count != poses.Count)
                return false;

            assignments = new List<PoseOciPair>(poses.Count);
            for (int i = 0; i < planned.Count; i++)
            {
                OCIChar? character = planned[i].Character;
                if (character == null)
                    return false;
                assignments.Add(new PoseOciPair(planned[i].Pose, character));
            }

            return true;
        }

        /// <summary>
        /// Applies stored relative layout (position and/or rotation) for non-anchor poses from the anchor (first pose).
        /// Uses the same pose-to-character plan as multi-character apply (including when more characters than poses).
        /// Offsets are keyed by pose path; every character that received a given pose gets that pose's saved layout.
        /// When a member has a saved offset but no saved relative rotation (near-identity at save), facing is aligned to the anchor.
        /// </summary>
        public static int ApplyGroupRelativePositions(
            PoseGroup group,
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection,
            string poseRootPath,
            bool adjustForBodyHeight = false,
            bool adjustForObjectScale = false,
            ArrangementMemory? arrangement = null)
        {
            if ((group.MemberRelativeOffsets.Count == 0 && group.MemberRelativeRotations.Count == 0) ||
                poses.Count == 0)
                return 0;

            var plan = BuildFullPlannedPoseAssignmentPlan(config, poses, studioSelection);
            if (plan.Count == 0 || plan[0].Characters.Count == 0)
                return 0;

            OCIChar anchorChar = plan[0].Characters[0];
            // the anchor stays put; if a previous group layout moved it, it first goes back to its own arrangement
            if (arrangement != null)
                ReturnToOwnArrangement(arrangement, plan[0].Characters);
            bool haveAnchorPos = PoseDataService.TryGetCharacterWorldPosition(anchorChar, out Vector3 anchorPos);
            bool haveAnchorRot = PoseDataService.TryGetCharacterWorldRotation(anchorChar, out Quaternion anchorRot);

            string anchorRel = PoseGroupDatabase.NormalizeMemberPath(plan[0].Pose.RelativePath(poseRootPath));
            float savedAnchorH = 0f;
            float currentAnchorH = 0f;
            bool useHeights = adjustForBodyHeight &&
                              group.MemberBodyHeights.Count > 0 &&
                              !string.IsNullOrEmpty(anchorRel) &&
                              group.MemberBodyHeights.TryGetValue(anchorRel, out savedAnchorH) &&
                              PoseDataService.TryGetCharacterBodyHeight(anchorChar, out currentAnchorH);

            Vector3 savedAnchorScale = Vector3.one;
            Vector3 currentAnchorScale = Vector3.one;
            bool useObjectScales = adjustForObjectScale &&
                                   group.MemberObjectScales.Count > 0 &&
                                   !string.IsNullOrEmpty(anchorRel) &&
                                   group.MemberObjectScales.TryGetValue(anchorRel, out savedAnchorScale) &&
                                   PoseDataService.TryGetCharacterObjectScale(anchorChar, out currentAnchorScale);

            int moved = 0;
            for (int pi = 1; pi < plan.Count; pi++)
            {
                PoseCharListPair planEntry = plan[pi];
                PoseGridItem pose = planEntry.Pose;
                List<OCIChar> characters = planEntry.Characters;
                if (characters.Count == 0)
                    continue;

                string rel = PoseGroupDatabase.NormalizeMemberPath(pose.RelativePath(poseRootPath));
                bool hasOffset = false, hasStoredRotation = false;
                Vector3 localOffset = Vector3.zero;
                Quaternion relativeRot = Quaternion.identity;
                if (!string.IsNullOrEmpty(rel))
                {
                    hasOffset = group.MemberRelativeOffsets.TryGetValue(rel, out localOffset);
                    hasStoredRotation = group.MemberRelativeRotations.TryGetValue(rel, out relativeRot);
                }
                if (!hasOffset && !hasStoredRotation)
                {
                    // a member without saved layout: back to the own arrangement instead of the previous group's place
                    if (arrangement != null)
                        ReturnToOwnArrangement(arrangement, characters);
                    continue;
                }

                foreach (var character in characters)
                {
                    bool applied = false;
                    int arrKey = 0;
                    Placement before = default;
                    bool remember = arrangement != null && TryGetPlacement(character, out arrKey, out before);
                    if (remember)
                        arrangement!.BeforeLayoutMove(arrKey, before);
                    if (haveAnchorPos && hasOffset)
                    {
                        Vector3 offset = localOffset;
                        if (useObjectScales &&
                            group.MemberObjectScales.TryGetValue(rel, out Vector3 savedMemberScale) &&
                            PoseDataService.TryGetCharacterObjectScale(character, out Vector3 currentMemberScale))
                        {
                            offset = ScaleRelativeOffset(
                                offset,
                                savedAnchorScale,
                                savedMemberScale,
                                currentAnchorScale,
                                currentMemberScale);
                        }

                        if (useHeights &&
                            group.MemberBodyHeights.TryGetValue(rel, out float savedMemberH) &&
                            PoseDataService.TryGetCharacterBodyHeight(character, out float currentMemberH))
                        {
                            offset.y = ScaleRelativeOffsetComponent(
                                offset.y, savedAnchorH, savedMemberH, currentAnchorH, currentMemberH);
                        }

                        Vector3 target = WorldPositionFromRelativeOffset(
                            haveAnchorRot ? anchorRot : Quaternion.identity,
                            anchorPos,
                            offset);

                        if (PoseDataService.TrySetCharacterWorldPosition(character, target))
                            applied = true;
                    }

                    // Apply facing whenever this pose has layout data. Near-identity rotations are not persisted on save;
                    // use identity so a prior group's guide rotation on the member is cleared.
                    if (haveAnchorRot && (hasStoredRotation || hasOffset))
                    {
                        Quaternion memberRelative = hasStoredRotation ? relativeRot : Quaternion.identity;
                        Quaternion targetRot = anchorRot * memberRelative;
                        if (PoseDataService.TrySetCharacterWorldRotation(character, targetRot))
                            applied = true;
                    }

                    if (applied)
                        moved++;
                    if (remember && TryGetPlacement(character, out _, out Placement placed))
                        arrangement!.AfterLayoutMove(arrKey, placed);
                }
            }

            return moved;
        }

        /// <summary>
        /// Group without saved layout: characters still standing where a group layout put them go back to their own
        /// arrangement (see <see cref="ArrangementMemory"/>). Returns how many were moved.
        /// </summary>
        public static int ReturnToOwnArrangement(ArrangementMemory arrangement, IEnumerable<OCIChar> characters)
        {
            int moved = 0;
            foreach (var character in characters)
            {
                if (!TryGetPlacement(character, out int key, out Placement cur)) continue;
                if (!arrangement.TryTakeReturn(key, cur, out Placement own)) continue;
                bool ok = PoseDataService.TrySetCharacterWorldPosition(character, new Vector3(own.Pos.X, own.Pos.Y, own.Pos.Z));
                ok |= PoseDataService.TrySetCharacterWorldRotation(character, new Quaternion(own.Rot.X, own.Rot.Y, own.Rot.Z, own.Rot.W));
                if (ok) moved++;
            }
            return moved;
        }

        private static bool TryGetPlacement(OCIChar character, out int key, out Placement placement)
        {
            placement = default;
            key = 0;
            if (character == null || !PoseDataService.TryGetDicKey(character, out key)) return false;
            if (!PoseDataService.TryGetCharacterWorldPosition(character, out Vector3 p)) return false;
            if (!PoseDataService.TryGetCharacterWorldRotation(character, out Quaternion r)) return false;
            placement = new Placement(new V3(p.x, p.y, p.z), new Q(r.x, r.y, r.z, r.w));
            return true;
        }

        internal static Vector3 RelativePositionOffset(Quaternion anchorRot, Vector3 anchorPos, Vector3 memberPos) =>
            Quaternion.Inverse(anchorRot) * (memberPos - anchorPos);

        internal static Vector3 WorldPositionFromRelativeOffset(
            Quaternion anchorRot,
            Vector3 anchorPos,
            Vector3 localOffset) =>
            anchorPos + anchorRot * localOffset;

        internal static Quaternion RelativeRotation(Quaternion anchorRot, Quaternion memberRot)
        {
            Quaternion relative = Quaternion.Inverse(anchorRot) * memberRot;
            float mag = Mathf.Sqrt(
                relative.x * relative.x + relative.y * relative.y +
                relative.z * relative.z + relative.w * relative.w);
            if (mag < 1e-8f)
                return Quaternion.identity;
            if (Mathf.Abs(mag - 1f) > 1e-4f)
                relative = new Quaternion(
                    relative.x / mag, relative.y / mag, relative.z / mag, relative.w / mag);
            return relative;
        }

        internal static bool IsNearIdentityRelativeRotation(Quaternion relative) =>
            Quaternion.Angle(relative, Quaternion.identity) < 0.05f;

        public static List<OCIChar> BuildEligiblePoolForApply(
            PoseGridItem pose,
            IList<OCIChar> studioSelection,
            IStudioCharacterPriorityList config)
        {
            return BuildOrderedSelectedCharacters(
                studioSelection, config, GetPoseGenderTag(pose), appendUnlisted: false);
        }

        private static bool IsCharacterEligibleForPose(
            OCIChar oci,
            PoseGridItem pose,
            IList<OCIChar> studioSelection,
            IStudioCharacterPriorityList config)
        {
            var pool = BuildOrderedSelectedCharacters(
                studioSelection, config, GetPoseGenderTag(pose), appendUnlisted: false);
            return pool.Contains(oci);
        }

        private static List<OCIChar> BuildOrderedSelectedCharacters(
            IList<OCIChar> studioSelection,
            IStudioCharacterPriorityList config,
            PoseGenderTag tagFilter,
            bool appendUnlisted)
        {
            return StudioCharacterPriorityResolver.ResolveCharacters(
                config.Priority,
                ToOrderQuery(tagFilter, appendUnlisted),
                studioSelection);
        }

        private static StudioCharacterOrderQuery ToOrderQuery(PoseGenderTag tag, bool appendUnlisted)
        {
            StudioCharacterGenderFilter gender = StudioCharacterGenderFilter.Any;
            if (tag == PoseGenderTag.Male)
                gender = StudioCharacterGenderFilter.Male;
            else if (tag == PoseGenderTag.Female)
                gender = StudioCharacterGenderFilter.Female;

            return StudioCharacterOrderQuery.SelectedByPriority(gender, appendUnlisted);
        }

        /// <summary>
        /// Scales one saved relative offset component from saved vs current layout ratios (no fixed world multiplier).
        /// Uses spread ratio when save had distinct anchor/member values; otherwise anchor ratio or average.
        /// </summary>
        internal static float ScaleRelativeOffsetComponent(
            float savedComponent,
            float savedAnchor,
            float savedMember,
            float currentAnchor,
            float currentMember)
        {
            float savedSpread = savedMember - savedAnchor;
            if (Mathf.Abs(savedSpread) >= LayoutSpreadEpsilon)
            {
                float currentSpread = currentMember - currentAnchor;
                return savedComponent * (currentSpread / savedSpread);
            }

            if (Mathf.Abs(savedAnchor) >= LayoutSpreadEpsilon)
                return savedComponent * (currentAnchor / savedAnchor);

            float scaleAnchor = Mathf.Abs(savedAnchor) >= LayoutSpreadEpsilon
                ? currentAnchor / savedAnchor
                : 1f;
            float scaleMember = Mathf.Abs(savedMember) >= LayoutSpreadEpsilon
                ? currentMember / savedMember
                : 1f;
            return savedComponent * 0.5f * (scaleAnchor + scaleMember);
        }

        internal static float ScaleRelativeOffsetY(
            float rySaved,
            float savedAnchorH,
            float savedMemberH,
            float currentAnchorH,
            float currentMemberH) =>
            ScaleRelativeOffsetComponent(rySaved, savedAnchorH, savedMemberH, currentAnchorH, currentMemberH);

        /// <summary>Scales saved anchor-local offset XYZ from Studio object-scale ratios (same rules as body-height Y).</summary>
        internal static Vector3 ScaleRelativeOffset(
            Vector3 savedOffset,
            Vector3 savedAnchorScale,
            Vector3 savedMemberScale,
            Vector3 currentAnchorScale,
            Vector3 currentMemberScale) =>
            new Vector3(
                ScaleRelativeOffsetComponent(
                    savedOffset.x, savedAnchorScale.x, savedMemberScale.x, currentAnchorScale.x, currentMemberScale.x),
                ScaleRelativeOffsetComponent(
                    savedOffset.y, savedAnchorScale.y, savedMemberScale.y, currentAnchorScale.y, currentMemberScale.y),
                ScaleRelativeOffsetComponent(
                    savedOffset.z, savedAnchorScale.z, savedMemberScale.z, currentAnchorScale.z, currentMemberScale.z));

        /// <summary>
        /// Next eligible character in pool order, skipping anyone already posed in this apply batch.
        /// </summary>
        private static OCIChar? PickNextUnposedCharacter(
            IList<OCIChar> pool,
            HashSet<OCIChar> posed,
            ref int cursor)
        {
            if (pool.Count == 0)
                return null;

            for (int i = 0; i < pool.Count; i++)
            {
                var candidate = pool[(cursor + i) % pool.Count];
                if (posed.Contains(candidate))
                    continue;

                cursor = (cursor + i + 1) % pool.Count;
                return candidate;
            }

            return null;
        }

        /// <summary>Smart capture: like <see cref="TryBuildPoseCharacterAssignments"/> but more characters than poses
        /// may be selected; succeeds when every pose gets its own character.</summary>
        public static bool TryAssignSubset(
            IStudioCharacterPriorityList config,
            IList<PoseGridItem> poses,
            IList<OCIChar> studioSelection,
            out List<PoseOciPair>? assignments)
        {
            assignments = null;
            if (poses.Count == 0 || studioSelection.Count < poses.Count) return false;
            var planned = BuildPlannedPoseAssignments(config, poses, studioSelection);
            if (planned.Count != poses.Count) return false;
            var used = new HashSet<OCIChar>();
            var list = new List<PoseOciPair>(poses.Count);
            foreach (var p in planned)
            {
                if (p.Character == null || !used.Add(p.Character)) return false;
                list.Add(new PoseOciPair(p.Pose, p.Character));
            }
            assignments = list;
            return true;
        }

        /// <summary>"Male", "Female" or "any" from the pose's gender tags (used in skip reasons).</summary>
        public static string GenderLabel(PoseGridItem pose) =>
            GetPoseGenderTag(pose) switch { PoseGenderTag.Male => "Male", PoseGenderTag.Female => "Female", _ => "any" };

        private static PoseGenderTag GetPoseGenderTag(PoseGridItem pose)
        {
            bool hasMale = false;
            bool hasFemale = false;
            foreach (var t in pose.Tags)
            {
                if (string.Equals(t, "male", StringComparison.OrdinalIgnoreCase))
                    hasMale = true;
                else if (string.Equals(t, "female", StringComparison.OrdinalIgnoreCase))
                    hasFemale = true;
            }

            if (hasMale && !hasFemale) return PoseGenderTag.Male;
            if (hasFemale && !hasMale) return PoseGenderTag.Female;
            return PoseGenderTag.Untagged;
        }
    }
}
