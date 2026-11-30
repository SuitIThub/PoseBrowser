using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Layout
{
    /// <summary>One item of a toolbar row. Lower <see cref="Priority"/> = more important (stays longest).</summary>
    public readonly struct OverflowItem
    {
        public readonly string Id;
        public readonly float Width;
        public readonly int Priority;

        public OverflowItem(string id, float width, int priority)
        {
            Id = id; Width = width; Priority = priority;
        }
    }

    public sealed class OverflowResult
    {
        /// <summary>Indices into the input, in original order, that are drawn in the row.</summary>
        public int[] Visible = new int[0];

        /// <summary>Indices into the input, in original order, that go into the "⋯" menu.</summary>
        public int[] Overflow = new int[0];
    }

    /// <summary>Fits a toolbar row into a width: drops the least important items into an overflow menu,
    /// reserving room for the menu button only when something overflows. Never widens the row.</summary>
    public static class OverflowRow
    {
        public static OverflowResult Fit(IReadOnlyList<OverflowItem> items, float available, float gap, float menuButtonWidth)
        {
            var visible = new List<int>();
            for (int i = 0; i < items.Count; i++) visible.Add(i);
            if (Width(items, visible, gap) <= available)
                return new OverflowResult { Visible = visible.ToArray() };

            // drop highest priority number first (ties: rightmost first), with the menu reserved
            var dropOrder = Enumerable.Range(0, items.Count)
                .OrderByDescending(i => items[i].Priority).ThenByDescending(i => i).ToList();
            var dropped = new List<int>();
            foreach (int i in dropOrder)
            {
                float need = Width(items, visible, gap) + (visible.Count > 0 ? gap : 0) + menuButtonWidth;
                if (need <= available) break;
                visible.Remove(i);
                dropped.Add(i);
            }
            dropped.Sort();
            return new OverflowResult { Visible = visible.ToArray(), Overflow = dropped.ToArray() };
        }

        private static float Width(IReadOnlyList<OverflowItem> items, List<int> idx, float gap)
        {
            float w = 0;
            for (int k = 0; k < idx.Count; k++) w += items[idx[k]].Width + (k > 0 ? gap : 0);
            return w;
        }
    }
}
