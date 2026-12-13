using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>World position and rotation of a Studio character (engine-free).</summary>
    public readonly struct Placement
    {
        public readonly V3 Pos;
        public readonly Q Rot;

        public Placement(V3 pos, Q rot)
        {
            Pos = pos;
            Rot = rot;
        }

        /// <summary>Same place within 1 mm and 0.1°.</summary>
        public bool Near(Placement o)
        {
            if ((Pos - o.Pos).Length > 1e-3f) return false;
            float dot = Math.Abs(Rot.X * o.Rot.X + Rot.Y * o.Rot.Y + Rot.Z * o.Rot.Z + Rot.W * o.Rot.W);
            return dot >= 0.9999996f; // cos(0.1° / 2)
        }
    }

    /// <summary>
    /// Remembers the user's own arrangement of characters while group layouts move them around, so a group without a
    /// saved layout can put them back instead of leaving them where the previous group put them.
    /// <list type="bullet">
    /// <item>Before a layout moves a character: its current place is its own arrangement — unless it still stands
    /// where a layout put it (then the arrangement remembered earlier stays).</item>
    /// <item>A group without layout: a character still standing where a layout put it goes back to its own
    /// arrangement. One the user has moved since keeps its place (that is its new own arrangement).</item>
    /// </list>
    /// </summary>
    public sealed class ArrangementMemory
    {
        private sealed class Entry
        {
            public Placement Own;
            public Placement LastSet;
        }

        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

        public int Count => _entries.Count;

        /// <summary>Call right before a layout moves character <paramref name="key"/>.</summary>
        public void BeforeLayoutMove(int key, Placement current)
        {
            if (_entries.TryGetValue(key, out var e) && current.Near(e.LastSet)) return;
            _entries[key] = new Entry { Own = current, LastSet = current };
        }

        /// <summary>Call after a layout moved character <paramref name="key"/> to <paramref name="placed"/>.</summary>
        public void AfterLayoutMove(int key, Placement placed)
        {
            if (_entries.TryGetValue(key, out var e)) e.LastSet = placed;
        }

        /// <summary>
        /// For a group without layout: the place to return character <paramref name="key"/> to, when it still stands
        /// where a layout put it. Forgets the character either way (a returned or user-moved character is in its own
        /// arrangement again).
        /// </summary>
        public bool TryTakeReturn(int key, Placement current, out Placement own)
        {
            own = default;
            if (!_entries.TryGetValue(key, out var e)) return false;
            _entries.Remove(key);
            if (!current.Near(e.LastSet) || current.Near(e.Own)) return false;
            own = e.Own;
            return true;
        }

        public void Clear() => _entries.Clear();
    }
}
