using System;
using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>What Smart Capture works on (polish spec §8): the selected poses/groups of the current view, or the whole
    /// view when nothing in it is selected.</summary>
    public static class CaptureScope
    {
        public static IReadOnlyList<int> Resolve(IReadOnlyList<int> view, ISet<int> selectedPoses, ISet<string> selectedGroups,
            Func<string, IReadOnlyList<int>> groupMembers)
        {
            var wanted = new HashSet<int>(selectedPoses);
            foreach (var g in selectedGroups)
                foreach (int m in groupMembers(g)) wanted.Add(m);
            var result = new List<int>();
            foreach (int i in view)
                if (wanted.Contains(i)) result.Add(i);
            return result.Count > 0 ? result : view;
        }
    }
}
