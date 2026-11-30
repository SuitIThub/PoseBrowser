using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Shared draw context for the kit: current style tokens (as Unity colours), cached GUIStyles,
    /// and small input helpers. Everything is allocation-free after the first frame.</summary>
    internal static class Kit
    {
        public static StyleTokens T { get; private set; } = StylePresets.Build(StylePreset.Graphite, StylePresets.DefaultAccent, 1f);

        // Unity colour copies of the tokens (avoid converting every draw)
        public static Color WindowBg, PanelBg, CardBg, CardHover, FieldBg, Border, Text, TextDim, Accent, AccentText, Danger, Placeholder, Shadow;

        private static readonly Dictionary<int, GUIStyle> _styles = new Dictionary<int, GUIStyle>();
        private static readonly GUIContent _content = new GUIContent();
        private static GUIStyle? _field;

        static Kit()
        {
            Apply(T);
        }

        public static void Apply(StyleTokens t)
        {
            T = t;
            WindowBg = t.WindowBg.C();
            PanelBg = t.PanelBg.C();
            CardBg = t.CardBg.C();
            CardHover = t.CardBgHover.C();
            FieldBg = t.FieldBg.C();
            Border = t.Border.C();
            Text = t.Text.C();
            TextDim = t.TextDim.C();
            Accent = t.Accent.C();
            AccentText = t.AccentText.C();
            Danger = t.Danger.C();
            Placeholder = t.Placeholder.C();
            Shadow = t.Shadow.C();
            _styles.Clear();
            _field = null;
        }

        /// <summary>Label style by size/bold/alignment; created once per combination.</summary>
        public static GUIStyle Style(float size, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false, bool clip = true)
        {
            int px = Mathf.Max(6, Mathf.RoundToInt(size));
            int key = px * 1000 + (bold ? 100 : 0) + (int)align * 2 + (wrap ? 1 : 0) + (clip ? 0 : 500000);
            if (_styles.TryGetValue(key, out var st)) return st;
            st = new GUIStyle(GUI.skin.label)
            {
                fontSize = px,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = align,
                wordWrap = wrap,
                clipping = clip ? TextClipping.Clip : TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                richText = false
            };
            _styles[key] = st;
            return st;
        }

        public static GUIStyle Body => Style(T.FontSize);
        public static GUIStyle Small => Style(T.FontSizeSmall);
        public static GUIStyle Title => Style(T.FontSizeTitle, true);

        public static GUIStyle FieldStyle
        {
            get
            {
                if (_field != null) return _field;
                _field = new GUIStyle(GUI.skin.textField)
                {
                    fontSize = Mathf.RoundToInt(T.FontSize),
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(Mathf.RoundToInt(6 * T.Scale), Mathf.RoundToInt(6 * T.Scale), 0, 0),
                    border = new RectOffset(0, 0, 0, 0)
                };
                Texture2D? none = null;
                foreach (var s in new[] { _field.normal, _field.hover, _field.focused, _field.active, _field.onNormal, _field.onFocused })
                {
                    s.background = none;
                    s.textColor = Text;
                }
                _field.normal.textColor = Text;
                return _field;
            }
        }

        public static float TextWidth(string s, GUIStyle st)
        {
            _content.text = s;
            return st.CalcSize(_content).x;
        }

        /// <summary>Truncates with an ellipsis to fit <paramref name="maxW"/>. Allocates only when cutting.</summary>
        public static string Fit(string s, GUIStyle st, float maxW)
        {
            if (string.IsNullOrEmpty(s) || TextWidth(s, st) <= maxW) return s;
            int lo = 0, hi = s.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TextWidth(s.Substring(0, mid) + "…", st) <= maxW) lo = mid;
                else hi = mid - 1;
            }
            return lo <= 0 ? "…" : s.Substring(0, lo) + "…";
        }

        /// <summary>Pointer over <paramref name="r"/> and not covered by an open menu; false while another control is dragged.</summary>
        public static bool Hover(Rect r) =>
            r.Contains(Event.current.mousePosition) && !Menus.BlocksPointer() && (GUIUtility.hotControl == 0 || !Input.GetMouseButton(0));

        public static Rect Sq(Rect r, float size) => new Rect(r.center.x - size * 0.5f, r.center.y - size * 0.5f, size, size);

        public static float S(float v) => v * T.Scale;
    }
}
