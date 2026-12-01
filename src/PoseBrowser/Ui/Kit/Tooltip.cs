using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Hover tooltip: controls call <see cref="Set"/> while hovered; the window draws it last.
    /// Appears after a short delay.</summary>
    internal static class Tooltip
    {
        private static string? _text, _pending;
        private static Rect _target, _pendingTarget;
        private static float _since;
        private static int _owner;
        private static readonly GUIContent _content = new GUIContent();

        public static void Set(Rect target, string text)
        {
            if (Event.current.type != EventType.Repaint) return;
            _pending = text;
            _pendingTarget = target;
            _owner = Menus.CurrentWindow;
        }

        public static void DrawActive(Rect clip)
        {
            Event e = Event.current;
            if (e.type != EventType.Repaint) return;
            if (_pending != null && _owner != Menus.CurrentWindow) return;
            if (_pending == null)
            {
                _text = null;
                return;
            }
            if (_text != _pending || _target != _pendingTarget)
            {
                _text = _pending;
                _target = _pendingTarget;
                _since = Time.realtimeSinceStartup;
            }
            _pending = null;
            if (Time.realtimeSinceStartup - _since < 0.45f || Menus.IsOpen) return;
            GUIStyle st = Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true);
            float w = Mathf.Min(Kit.S(260), Kit.TextWidth(_text, st) + Kit.S(16));
            _content.text = _text;
            float h = st.CalcHeight(_content, w - Kit.S(14)) + Kit.S(10);
            float x = Mathf.Clamp(e.mousePosition.x + Kit.S(12), clip.x + 2, clip.xMax - w - 2);
            float y = e.mousePosition.y + Kit.S(18);
            if (y + h > clip.yMax - 2) y = e.mousePosition.y - h - Kit.S(6);
            Rect r = new Rect(x, y, w, h);
            Gfx.Rect(r, new Color(0.06f, 0.065f, 0.08f, 0.96f), Kit.S(6));
            Gfx.Text(new Rect(r.x + Kit.S(7), r.y + Kit.S(5), r.width - Kit.S(14), r.height - Kit.S(10)), _text, st, new Color(0.92f, 0.93f, 0.95f, 1f));
        }
    }
}
