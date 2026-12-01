using System.Collections.Generic;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Scroll area without GUI.BeginScrollView: the caller learns the scroll offset and draws only what
    /// is visible inside a clipped group (coordinates start at 0,0; subtract <c>scrollY</c> from content y).
    /// Wheel scrolling, a draggable thumb, and no layout pass.</summary>
    internal static class VirtualScroll
    {
        private sealed class State
        {
            public float Y;
            public float DragOffset;
        }

        private static readonly Dictionary<string, State> _states = new Dictionary<string, State>();
        private static readonly int ThumbHash = "pb_vscroll".GetHashCode();
        private static readonly Stack<(string id, Rect view, float content, int cid)> _open = new Stack<(string, Rect, float, int)>();

        public static float BarWidth => Kit.S(8);

        /// <summary>Width usable by content (minus the scrollbar when it is needed).</summary>
        public static float ContentWidth(Rect view, float contentHeight) =>
            contentHeight > view.height ? view.width - BarWidth - Kit.S(4) : view.width;

        public static float Get(string id) => _states.TryGetValue(id, out var s) ? s.Y : 0f;

        public static void Set(string id, float y)
        {
            if (!_states.TryGetValue(id, out var s)) _states[id] = s = new State();
            s.Y = Mathf.Max(0, y);
        }

        /// <summary>Starts the clipped area; returns the scroll offset (already clamped).</summary>
        public static float Begin(Rect view, string id, float contentHeight)
        {
            if (!_states.TryGetValue(id, out var s)) _states[id] = s = new State();
            float max = Mathf.Max(0f, contentHeight - view.height);
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition) && !Menus.BlocksPointer() && !e.control)
            {
                s.Y += e.delta.y * Kit.S(36);
                e.Use();
            }
            s.Y = Mathf.Clamp(s.Y, 0f, max);
            // the thumb's control id is taken before the content so it stays stable while rows change during a drag
            int cid = GUIUtility.GetControlID(ThumbHash, FocusType.Passive, view);
            _open.Push((id, view, contentHeight, cid));
            GUI.BeginGroup(view);
            return s.Y;
        }

        public static void End()
        {
            GUI.EndGroup();
            if (_open.Count == 0) return;
            var (id, view, content, cid) = _open.Pop();
            if (content <= view.height) return;
            var s = _states[id];
            float max = content - view.height;
            float barW = BarWidth;
            Rect track = new Rect(view.xMax - barW, view.y + Kit.S(2), barW, view.height - Kit.S(4));
            float thumbH = Mathf.Max(Kit.S(28), track.height * view.height / content);
            float thumbY = track.y + (track.height - thumbH) * (max > 0 ? s.Y / max : 0f);
            Rect thumb = new Rect(track.x, thumbY, barW, thumbH);
            Event e = Event.current;
            switch (e.GetTypeForControl(cid))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && track.Contains(e.mousePosition) && !Menus.BlocksPointer())
                    {
                        GUIUtility.hotControl = cid;
                        s.DragOffset = thumb.Contains(e.mousePosition) ? e.mousePosition.y - thumbY : thumbH * 0.5f;
                        SetFromThumb(s, e.mousePosition.y - s.DragOffset, track, thumbH, max);
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == cid)
                    {
                        SetFromThumb(s, e.mousePosition.y - s.DragOffset, track, thumbH, max);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == cid)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    bool hot = GUIUtility.hotControl == cid || track.Contains(e.mousePosition);
                    Gfx.Rect(thumb, hot ? Kit.TextDim : Kit.CardHover, barW * 0.5f);
                    break;
            }
        }

        private static void SetFromThumb(State s, float thumbTop, Rect track, float thumbH, float max)
        {
            float t = (thumbTop - track.y) / Mathf.Max(1f, track.height - thumbH);
            s.Y = Mathf.Clamp01(t) * max;
        }
    }
}
