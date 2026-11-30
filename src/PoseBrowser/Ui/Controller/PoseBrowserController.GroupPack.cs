using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    // Moved verbatim from PoseBrowserWindow.Groups.cs (ZIP export/import of group metadata).
    internal sealed partial class PoseBrowserController
    {
        private List<PosePackExchange.PoseZipGroupJson> BuildExportGroupsForItems(
            IList<PoseGridItem> items,
            IDictionary<string, string> relToZipPath)
        {
            var relToZipNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in relToZipPath)
            {
                string key = PoseGroupDatabase.NormalizeMemberPath(kvp.Key);
                if (!string.IsNullOrEmpty(key))
                    relToZipNorm[key] = kvp.Value;
            }

            var rels = items
                .Select(i => PoseGroupDatabase.NormalizeMemberPath(i.RelativePath(_dataService.PoseRootPath)))
                .Where(r => !string.IsNullOrEmpty(r))
                .ToList();
            var groups = _groupDb.GetGroupsFullyContainedIn(rels);
            var result = new List<PosePackExchange.PoseZipGroupJson>();
            foreach (var g in groups)
            {
                var members = new List<string>();
                foreach (var rel in g.MemberRelativePaths)
                {
                    string normRel = PoseGroupDatabase.NormalizeMemberPath(rel);
                    if (relToZipNorm.TryGetValue(normRel, out var zipPath))
                        members.Add(PoseGroupDatabase.NormalizeMemberPath(zipPath));
                }

                if (members.Count == 0) continue;
                result.Add(new PosePackExchange.PoseZipGroupJson
                {
                    id = g.Id,
                    name = g.Name,
                    tags = g.Tags.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray(),
                    members = members.ToArray(),
                    memberRelativeOffsets = BuildExportGroupMemberOffsets(g),
                    memberBodyHeights = BuildExportGroupMemberBodyHeights(g),
                    memberRelativeRotations = BuildExportGroupMemberRotations(g),
                    memberObjectScales = BuildExportGroupMemberObjectScales(g)
                });
            }

            return result;
        }

        private static float[]? BuildExportGroupMemberBodyHeights(PoseGroup group)
        {
            if (group.MemberRelativePaths.Count == 0 || group.MemberBodyHeights.Count == 0)
                return null;

            var rows = new float[group.MemberRelativePaths.Count];
            bool any = false;
            for (int i = 0; i < group.MemberRelativePaths.Count; i++)
            {
                string rel = group.MemberRelativePaths[i];
                if (group.MemberBodyHeights.TryGetValue(rel, out float h))
                {
                    rows[i] = h;
                    any = true;
                }
            }

            return any ? rows : null;
        }

        private static float[][]? BuildExportGroupMemberObjectScales(PoseGroup group)
        {
            if (group.MemberRelativePaths.Count == 0 || group.MemberObjectScales.Count == 0)
                return null;

            bool any = false;
            var rows = new float[group.MemberRelativePaths.Count][];
            for (int i = 0; i < group.MemberRelativePaths.Count; i++)
            {
                string rel = group.MemberRelativePaths[i];
                if (group.MemberObjectScales.TryGetValue(rel, out Vector3 scale))
                {
                    rows[i] = new float[] { scale.x, scale.y, scale.z };
                    any = true;
                }
                else
                {
                    rows[i] = new float[] { 1f, 1f, 1f };
                }
            }

            return any ? rows : null;
        }

        private static float[][]? BuildExportGroupMemberOffsets(PoseGroup group)
        {
            if (group.MemberRelativePaths.Count == 0 || group.MemberRelativeOffsets.Count == 0)
                return null;

            bool any = false;
            var rows = new float[group.MemberRelativePaths.Count][];
            for (int i = 0; i < group.MemberRelativePaths.Count; i++)
            {
                if (i == 0)
                {
                    rows[i] = new float[] { 0f, 0f, 0f };
                    continue;
                }

                string rel = group.MemberRelativePaths[i];
                if (group.MemberRelativeOffsets.TryGetValue(rel, out var offset))
                {
                    rows[i] = new float[] { offset.x, offset.y, offset.z };
                    if (offset.sqrMagnitude >= 1e-12f)
                        any = true;
                }
                else
                {
                    rows[i] = new float[] { 0f, 0f, 0f };
                }
            }

            return any ? rows : null;
        }

        private static float[][]? BuildExportGroupMemberRotations(PoseGroup group)
        {
            if (group.MemberRelativePaths.Count == 0 || group.MemberRelativeRotations.Count == 0)
                return null;

            bool any = false;
            var rows = new float[group.MemberRelativePaths.Count][];
            for (int i = 0; i < group.MemberRelativePaths.Count; i++)
            {
                if (i == 0)
                {
                    rows[i] = new float[] { 0f, 0f, 0f, 1f };
                    continue;
                }

                string rel = group.MemberRelativePaths[i];
                if (group.MemberRelativeRotations.TryGetValue(rel, out var rot) &&
                    !PoseBrowserCharacterApply.IsNearIdentityRelativeRotation(rot))
                {
                    rows[i] = new float[] { rot.x, rot.y, rot.z, rot.w };
                    any = true;
                }
                else
                {
                    rows[i] = new float[] { 0f, 0f, 0f, 1f };
                }
            }

            return any ? rows : null;
        }

        private void ImportGroupsFromPack(
            IList<PosePackExchange.PosePackReadGroup> packGroups,
            IDictionary<string, string> zipPathToNewRel)
        {
            var zipToRelNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in zipPathToNewRel)
            {
                string key = PoseGroupDatabase.NormalizeMemberPath(kvp.Key);
                if (string.IsNullOrEmpty(key)) continue;
                string val = PoseGroupDatabase.NormalizeMemberPath(kvp.Value);
                if (!string.IsNullOrEmpty(val))
                    zipToRelNorm[key] = val;
            }

            foreach (var pg in packGroups)
            {
                var oldToNew = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var zipPath in pg.MemberZipPaths)
                {
                    string norm = PoseGroupDatabase.NormalizeMemberPath(zipPath);
                    if (string.IsNullOrEmpty(norm)) continue;
                    if (zipToRelNorm.TryGetValue(norm, out var newRel) && !string.IsNullOrEmpty(newRel))
                        oldToNew[norm] = newRel;
                }

                if (oldToNew.Count == 0) continue;
                var group = new PoseGroup
                {
                    Id = string.IsNullOrEmpty(pg.Id) ? Guid.NewGuid().ToString("N") : pg.Id,
                    Name = pg.Name,
                    Tags = new HashSet<string>(pg.Tags ?? new string[0], StringComparer.OrdinalIgnoreCase)
                };
                _groupDb.ImportGroup(group, oldToNew, pg.MemberRelativeOffsets, pg.MemberBodyHeights, pg.MemberRelativeRotations, pg.MemberObjectScales);
            }
        }
    }
}
