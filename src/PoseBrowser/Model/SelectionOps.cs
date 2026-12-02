using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Gallery mass selection over what is currently shown (single poses + group cards).</summary>
    public static class SelectionOps
    {
        public static (HashSet<int> Poses, HashSet<string> Groups) All(IEnumerable<int> shownPoses, IEnumerable<string> shownGroups) =>
            (new HashSet<int>(shownPoses), new HashSet<string>(shownGroups));

        /// <summary>Shown items flip; selected items that are not shown (filtered out) stay selected.</summary>
        public static (HashSet<int> Poses, HashSet<string> Groups) Invert(IEnumerable<int> shownPoses, IEnumerable<string> shownGroups,
            ISet<int> selectedPoses, ISet<string> selectedGroups)
        {
            var sp = new HashSet<int>(shownPoses);
            var sg = new HashSet<string>(shownGroups);
            var p = new HashSet<int>(selectedPoses.Where(i => !sp.Contains(i)));
            foreach (int i in sp)
                if (!selectedPoses.Contains(i)) p.Add(i);
            var g = new HashSet<string>(selectedGroups.Where(x => !sg.Contains(x)));
            foreach (string x in sg)
                if (!selectedGroups.Contains(x)) g.Add(x);
            return (p, g);
        }
    }
}
