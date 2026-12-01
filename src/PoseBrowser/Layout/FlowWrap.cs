using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Layout
{
    /// <summary>Wraps fixed-height items (chips, buttons) into lines. Items wider than a line get their own
    /// line, clamped to the line width. Positions are relative to (0,0).</summary>
    public static class FlowWrap
    {
        public static List<Box> Layout(IReadOnlyList<float> widths, float lineWidth, float itemHeight, float gap, out float totalHeight)
        {
            var result = new List<Box>(widths.Count);
            Layout(widths, lineWidth, itemHeight, gap, result, out totalHeight);
            return result;
        }

        /// <summary>Allocation-free variant: <paramref name="result"/> is cleared and filled.</summary>
        public static void Layout(IReadOnlyList<float> widths, float lineWidth, float itemHeight, float gap, List<Box> result, out float totalHeight)
        {
            result.Clear();
            float x = 0, y = 0;
            bool lineHasItems = false;
            for (int i = 0; i < widths.Count; i++)
            {
                float w = widths[i] > lineWidth ? lineWidth : widths[i];
                if (lineHasItems && x + w > lineWidth)
                {
                    x = 0;
                    y += itemHeight + gap;
                    lineHasItems = false;
                }
                result.Add(new Box(x, y, w, itemHeight));
                x += w + gap;
                lineHasItems = true;
                if (widths[i] >= lineWidth)
                {
                    // a full-width item closes its line
                    x = lineWidth + 1;
                }
            }
            totalHeight = widths.Count == 0 ? 0 : y + itemHeight;
        }
    }
}
