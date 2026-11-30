using System;
using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Layout
{
    /// <summary>Input tile: <see cref="Key"/> identifies the pose or group, <see cref="Aspect"/> = width/height.</summary>
    public readonly struct GalleryTile
    {
        public readonly int Key;
        public readonly float Aspect;
        public readonly bool IsGroup;
        public readonly int ExpandedOf;

        public GalleryTile(int key, float aspect, bool isGroup, int expandedOf = -1)
        {
            Key = key; Aspect = aspect; IsGroup = isGroup; ExpandedOf = expandedOf;
        }
    }

    public readonly struct PlacedTile
    {
        public readonly int Key;
        public readonly Box Rect;
        public readonly bool IsGroup;

        /// <summary>Key of the expanded group this tile belongs to; -1 for top-level tiles.</summary>
        public readonly int ExpandedOf;

        public PlacedTile(int key, Box rect, bool isGroup, int expandedOf)
        {
            Key = key; Rect = rect; IsGroup = isGroup; ExpandedOf = expandedOf;
        }
    }

    public readonly struct GalleryRow
    {
        public readonly float Y, Height;
        public readonly int Start, Count;
        public readonly bool IsExpansion;

        public GalleryRow(float y, float height, int start, int count, bool isExpansion)
        {
            Y = y; Height = height; Start = start; Count = count; IsExpansion = isExpansion;
        }
    }

    public sealed class GalleryLayout
    {
        public readonly List<GalleryRow> Rows = new List<GalleryRow>();
        public readonly List<PlacedTile> Tiles = new List<PlacedTile>();
        public float TotalHeight;
        private readonly Dictionary<int, int> _byKey = new Dictionary<int, int>();

        internal void Index()
        {
            _byKey.Clear();
            for (int i = 0; i < Tiles.Count; i++) _byKey[Tiles[i].Key] = i;
        }

        public bool TryGetRect(int key, out Box rect)
        {
            if (_byKey.TryGetValue(key, out int i))
            {
                rect = Tiles[i].Rect;
                return true;
            }
            rect = default;
            return false;
        }

        /// <summary>Rows intersecting [scrollY, scrollY+viewHeight], widened by <paramref name="buffer"/> rows.
        /// (0, -1) when there are no rows.</summary>
        public (int first, int last) VisibleRows(float scrollY, float viewHeight, int buffer)
        {
            if (Rows.Count == 0) return (0, -1);
            int lo = 0, hi = Rows.Count - 1, first = Rows.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (Rows[mid].Y + Rows[mid].Height >= scrollY) { first = mid; hi = mid - 1; }
                else lo = mid + 1;
            }
            float bottom = scrollY + viewHeight;
            int last = first;
            while (last + 1 < Rows.Count && Rows[last + 1].Y <= bottom) last++;
            return (Math.Max(0, first - buffer), Math.Min(Rows.Count - 1, last + buffer));
        }
    }

    /// <summary>Justified gallery rows (spec §6.4): each row fills the width exactly, its height follows the
    /// aspects; the last row keeps the target height. Expanded groups get their member rows right below the
    /// row that contains the group card.</summary>
    public static class JustifiedRows
    {
        public const float MinAspect = 0.25f, MaxAspect = 4f;

        public static float SafeAspect(float a) =>
            float.IsNaN(a) || float.IsInfinity(a) || a <= 0f ? 1f : a < MinAspect ? MinAspect : a > MaxAspect ? MaxAspect : a;

        public static GalleryLayout Build(IReadOnlyList<GalleryTile> tiles, float width, float targetHeight, float gap,
            IReadOnlyCollection<int> expandedGroups, Func<int, IReadOnlyList<GalleryTile>> membersOf)
        {
            var layout = new GalleryLayout();
            width = Math.Max(1f, width);
            targetHeight = Math.Max(1f, targetHeight);
            var expanded = new HashSet<int>(expandedGroups);
            float y = 0;
            Pack(layout, tiles, width, targetHeight, gap, ref y, false, -1, expanded, membersOf);
            layout.TotalHeight = layout.Rows.Count == 0 ? 0 : y - gap;
            layout.Index();
            return layout;
        }

        private static void Pack(GalleryLayout layout, IReadOnlyList<GalleryTile> tiles, float width, float target, float gap, ref float y,
            bool expansion, int expandedOf, HashSet<int> expanded, Func<int, IReadOnlyList<GalleryTile>> membersOf)
        {
            int i = 0;
            while (i < tiles.Count)
            {
                int start = i;
                float sumA = 0;
                float h = target;
                bool closed = false;
                while (i < tiles.Count)
                {
                    sumA += SafeAspect(tiles[i].Aspect);
                    i++;
                    int count = i - start;
                    float fit = (width - (count - 1) * gap) / sumA;
                    if (fit <= target)
                    {
                        h = Math.Max(1f, fit);
                        closed = true;
                        break;
                    }
                }
                if (!closed) h = target; // last row: not stretched
                int n = i - start;
                int rowStart = layout.Tiles.Count;
                float x = 0;
                for (int k = start; k < i; k++)
                {
                    float w = Math.Max(1f, SafeAspect(tiles[k].Aspect) * h);
                    if (closed && k == i - 1) w = Math.Max(1f, width - x); // absorb rounding in the last tile
                    layout.Tiles.Add(new PlacedTile(tiles[k].Key, new Box(x, y, w, h), tiles[k].IsGroup, expansion ? expandedOf : tiles[k].ExpandedOf));
                    x += w + gap;
                }
                layout.Rows.Add(new GalleryRow(y, h, rowStart, n, expansion));
                y += h + gap;

                if (expansion) continue;
                for (int k = start; k < i; k++)
                {
                    if (!tiles[k].IsGroup || !expanded.Contains(tiles[k].Key)) continue;
                    var members = membersOf(tiles[k].Key);
                    if (members == null || members.Count == 0) continue;
                    Pack(layout, members, width, target, gap, ref y, true, tiles[k].Key, expanded, membersOf);
                }
            }
        }
    }
}
