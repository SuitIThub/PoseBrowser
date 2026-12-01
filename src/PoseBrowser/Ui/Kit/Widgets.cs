using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal enum ButtonKind
    {
        Normal,
        Primary,
        Ghost,
        Danger
    }

    internal enum ChipState
    {
        Neutral,
        Include,
        Exclude,
        Disabled
    }

    internal enum ChipClick
    {
        None,
        Left,
        Right
    }

    /// <summary>The PoseBrowser component kit. Rect-based (no GUILayout), styled by <see cref="Kit"/>.</summary>
    internal static class Widgets
    {
        private static readonly int ButtonHash = "pb_btn".GetHashCode();
        private static readonly int SliderHash = "pb_slider".GetHashCode();

        /// <summary>Press-and-release click inside <paramref name="r"/>; button 0 = left, 1 = right.</summary>
        public static bool Clicked(Rect r, int button = 0)
        {
            int id = GUIUtility.GetControlID(ButtonHash, FocusType.Passive, r);
            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == button && r.Contains(e.mousePosition) && !Menus.BlocksPointer())
                    {
                        GUIUtility.hotControl = id;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id && e.button == button)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                        return r.Contains(e.mousePosition);
                    }
                    break;
            }
            return false;
        }

        public static bool Button(Rect r, string label, string? icon = null, ButtonKind kind = ButtonKind.Normal, bool enabled = true, string? tooltip = null)
        {
            bool hover = enabled && Kit.Hover(r);
            if (Event.current.type == EventType.Repaint)
            {
                Color bg, fg;
                switch (kind)
                {
                    case ButtonKind.Primary: bg = Kit.Accent; fg = Kit.AccentText; break;
                    case ButtonKind.Danger: bg = Kit.Danger; fg = Color.white; break;
                    case ButtonKind.Ghost: bg = hover ? Kit.CardBg : Color.clear; fg = Kit.Text; break;
                    default: bg = hover ? Kit.CardHover : Kit.CardBg; fg = Kit.Text; break;
                }
                if (hover && (kind == ButtonKind.Primary || kind == ButtonKind.Danger)) bg = Color.Lerp(bg, Color.white, 0.12f);
                if (!enabled) { bg.a *= 0.45f; fg.a *= 0.45f; }
                Gfx.Rect(r, bg, Kit.T.RadiusChip);
                GUIStyle st = Kit.Style(Kit.T.FontSize, kind == ButtonKind.Primary, TextAnchor.MiddleCenter);
                float iconSize = Mathf.Min(r.height - Kit.S(8), Kit.S(16));
                if (!string.IsNullOrEmpty(icon) && string.IsNullOrEmpty(label))
                {
                    Icons.Draw(Kit.Sq(r, iconSize), icon!, fg);
                }
                else if (!string.IsNullOrEmpty(icon))
                {
                    float tw = Kit.TextWidth(label, st);
                    float total = iconSize + Kit.S(5) + tw;
                    float x = r.center.x - Mathf.Min(total, r.width - Kit.S(8)) * 0.5f;
                    Icons.Draw(new Rect(x, r.center.y - iconSize * 0.5f, iconSize, iconSize), icon!, fg);
                    float lx = x + iconSize + Kit.S(5);
                    Gfx.Text(new Rect(lx, r.y, r.xMax - lx - Kit.S(4), r.height), Kit.Fit(label, st, r.xMax - lx - Kit.S(4)), Kit.Style(Kit.T.FontSize, kind == ButtonKind.Primary), fg);
                }
                else
                {
                    Gfx.Text(r, Kit.Fit(label, st, r.width - Kit.S(8)), st, fg);
                }
            }
            if (hover && tooltip != null) Tooltip.Set(r, tooltip);
            bool clicked = Clicked(r);
            return enabled && clicked;
        }

        public static bool IconButton(Rect r, string icon, string? tooltip = null, bool active = false, bool enabled = true)
        {
            bool hover = enabled && Kit.Hover(r);
            if (Event.current.type == EventType.Repaint)
            {
                if (active) Gfx.Rect(r, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.T.RadiusChip);
                else if (hover) Gfx.Rect(r, Kit.CardHover, Kit.T.RadiusChip);
                Color fg = active ? Kit.Accent : hover ? Kit.Text : Kit.TextDim;
                if (!enabled) fg.a *= 0.4f;
                Icons.Draw(Kit.Sq(r, Mathf.Min(r.width, r.height) * 0.62f), icon, fg);
            }
            if (hover && tooltip != null) Tooltip.Set(r, tooltip);
            bool clicked = Clicked(r);
            return enabled && clicked;
        }

        public static float ChipWidth(string label, int? count)
        {
            float w = Kit.TextWidth(label, Kit.Small) + Kit.S(16);
            if (count.HasValue) w += Kit.TextWidth(Kit.Num(count.Value), Kit.Small) + Kit.S(6);
            return w;
        }

        public static ChipClick Chip(Rect r, string label, int? count, ChipState state, string? tooltip = null)
        {
            bool enabled = state != ChipState.Disabled;
            bool hover = Kit.Hover(r);
            if (Event.current.type == EventType.Repaint)
            {
                Color bg, fg;
                switch (state)
                {
                    case ChipState.Include: bg = Kit.Accent; fg = Kit.AccentText; break;
                    case ChipState.Exclude: bg = new Color(Kit.Danger.r, Kit.Danger.g, Kit.Danger.b, 0.28f); fg = Color.Lerp(Kit.Danger, Color.white, 0.55f); break;
                    case ChipState.Disabled: bg = Kit.CardBg * new Color(1, 1, 1, 0.5f); fg = Kit.TextDim * new Color(1, 1, 1, 0.5f); break;
                    default: bg = hover ? Kit.CardHover : Kit.CardBg; fg = Kit.Text; break;
                }
                Gfx.Rect(r, bg, Kit.T.RadiusChip);
                if (state == ChipState.Exclude) Gfx.Line(new Rect(r.x + Kit.S(7), r.center.y, r.width - Kit.S(14), Mathf.Max(1f, Kit.S(1))), fg * new Color(1, 1, 1, 0.8f));
                GUIStyle st = Kit.Small;
                float x = r.x + Kit.S(8);
                if (count.HasValue)
                {
                    string c = Kit.Num(count.Value);
                    float cw = Kit.TextWidth(c, st);
                    Gfx.Text(new Rect(x, r.y, r.width - Kit.S(16) - cw - Kit.S(6), r.height), label, st, fg);
                    Gfx.Text(new Rect(r.xMax - Kit.S(8) - cw, r.y, cw, r.height), c, st, fg * new Color(1, 1, 1, 0.65f));
                }
                else
                {
                    Gfx.Text(new Rect(x, r.y, r.width - Kit.S(16), r.height), label, st, fg);
                }
            }
            if (hover && tooltip != null) Tooltip.Set(r, tooltip);
            // right click is allowed on disabled chips (exclude works even with 0 hits)
            bool right = Clicked(r, 1);
            bool left = Clicked(r, 0);
            if (right) return ChipClick.Right;
            return enabled && left ? ChipClick.Left : ChipClick.None;
        }

        /// <summary>Checkbox with label. Returns the new value.</summary>
        public static bool Toggle(Rect r, string label, bool value, bool enabled = true, string? tooltip = null)
        {
            bool hover = enabled && Kit.Hover(r);
            if (Event.current.type == EventType.Repaint)
            {
                float b = Kit.S(15);
                Rect box = new Rect(r.x, r.center.y - b * 0.5f, b, b);
                Gfx.Rect(box, value ? Kit.Accent : (hover ? Kit.CardHover : Kit.CardBg), Kit.S(4));
                if (!value) Gfx.Outline(box, Kit.Border, Kit.S(4), Mathf.Max(1f, Kit.S(1)));
                if (value) Icons.Draw(Kit.Sq(box, b * 0.8f), "check", Kit.AccentText);
                Color fg = enabled ? Kit.Text : Kit.TextDim;
                Gfx.Text(new Rect(box.xMax + Kit.S(6), r.y, r.width - b - Kit.S(6), r.height), label, Kit.Body, fg);
            }
            if (hover && tooltip != null) Tooltip.Set(r, tooltip);
            bool clicked = Clicked(r);
            return enabled && clicked ? !value : value;
        }

        /// <summary>On/off pill switch. Returns the new value.</summary>
        public static bool Switch(Rect r, bool value, string? tooltip = null)
        {
            bool hover = Kit.Hover(r);
            if (Event.current.type == EventType.Repaint)
            {
                Rect track = new Rect(r.x, r.center.y - Kit.S(8), Kit.S(28), Kit.S(16));
                Gfx.Rect(track, value ? Kit.Accent : (hover ? Kit.CardHover : Kit.CardBg), Kit.S(8));
                float k = Kit.S(12);
                Rect knob = new Rect(value ? track.xMax - k - Kit.S(2) : track.x + Kit.S(2), track.center.y - k * 0.5f, k, k);
                Gfx.Rect(knob, value ? Kit.AccentText : Kit.Text, k * 0.5f);
            }
            if (hover && tooltip != null) Tooltip.Set(r, tooltip);
            return Clicked(r) ? !value : value;
        }

        public static float Slider(Rect r, float value, float min, float max)
        {
            int id = GUIUtility.GetControlID(SliderHash, FocusType.Passive, r);
            Event e = Event.current;
            float t = max > min ? Mathf.Clamp01((value - min) / (max - min)) : 0f;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && r.Contains(e.mousePosition) && !Menus.BlocksPointer())
                    {
                        GUIUtility.hotControl = id;
                        e.Use();
                        value = Pick(r, e.mousePosition.x, min, max);
                        GUI.changed = true;
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        e.Use();
                        value = Pick(r, e.mousePosition.x, min, max);
                        GUI.changed = true;
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    float h = Kit.S(4);
                    Rect track = new Rect(r.x, r.center.y - h * 0.5f, r.width, h);
                    Gfx.Rect(track, Kit.CardBg, h * 0.5f);
                    Gfx.Rect(new Rect(track.x, track.y, track.width * t, h), Kit.Accent, h * 0.5f);
                    float k = Kit.S(12);
                    bool hot = GUIUtility.hotControl == id || Kit.Hover(r);
                    Gfx.Rect(new Rect(track.x + track.width * t - k * 0.5f, r.center.y - k * 0.5f, k, k), hot ? Color.white : Kit.Text, k * 0.5f);
                    break;
            }
            return value;
        }

        private static float Pick(Rect r, float x, float min, float max) =>
            min + Mathf.Clamp01((x - r.x) / Mathf.Max(1f, r.width)) * (max - min);

        /// <summary>Single-line text field; returns the current text every frame.</summary>
        public static string TextField(Rect r, string id, string value, string? placeholder = null, string? icon = null)
        {
            bool focused = GUI.GetNameOfFocusedControl() == id;
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(r, Kit.FieldBg, Kit.T.RadiusChip);
                if (focused) Gfx.Outline(r, Kit.Accent, Kit.T.RadiusChip, Mathf.Max(1f, Kit.S(1)));
            }
            Rect inner = r;
            if (icon != null)
            {
                float s = Mathf.Min(r.height * 0.55f, Kit.S(14));
                Icons.Draw(new Rect(r.x + Kit.S(7), r.center.y - s * 0.5f, s, s), icon, Kit.TextDim);
                inner = new Rect(r.x + s + Kit.S(6), r.y, r.width - s - Kit.S(6), r.height);
            }
            if (string.IsNullOrEmpty(value) && !focused && placeholder != null)
                Gfx.Text(new Rect(inner.x + Kit.S(6), inner.y, inner.width - Kit.S(12), inner.height), placeholder, Kit.Body, Kit.TextDim);
            GUI.SetNextControlName(id);
            string next = GUI.TextField(inner, value ?? "", Kit.FieldStyle);
            return next;
        }

        /// <summary>Segmented control; returns the selected index.</summary>
        public static int Tabs(Rect r, string[] labels, int selected)
        {
            if (labels.Length == 0) return selected;
            Gfx.Rect(r, Kit.FieldBg, Kit.T.RadiusChip);
            float w = r.width / labels.Length;
            int result = selected;
            for (int i = 0; i < labels.Length; i++)
            {
                Rect c = new Rect(r.x + i * w, r.y, w, r.height);
                bool on = i == selected;
                bool hover = Kit.Hover(c);
                if (Event.current.type == EventType.Repaint)
                {
                    if (on) Gfx.Rect(new Rect(c.x + Kit.S(2), c.y + Kit.S(2), c.width - Kit.S(4), c.height - Kit.S(4)), Kit.CardHover, Kit.T.RadiusChip);
                    GUIStyle st = Kit.Style(Kit.T.FontSizeSmall, on, TextAnchor.MiddleCenter);
                    Gfx.Text(c, Kit.Fit(labels[i], st, c.width - Kit.S(6)), st, on ? Kit.Text : hover ? Kit.Text : Kit.TextDim);
                }
                if (Clicked(c)) result = i;
            }
            return result;
        }

        /// <summary>Section caption with a thin rule.</summary>
        public static void Section(Rect r, string text)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUIStyle st = Kit.Style(Kit.T.FontSizeSmall, true);
            float tw = Kit.TextWidth(text, st);
            Gfx.Text(new Rect(r.x, r.y, tw + 2, r.height), text, st, Kit.TextDim);
            Gfx.Line(new Rect(r.x + tw + Kit.S(8), r.center.y, Mathf.Max(0, r.width - tw - Kit.S(8)), Mathf.Max(1f, Kit.S(1))), Kit.Border);
        }

        public static void Label(Rect r, string text, bool dim = false, bool small = false)
        {
            GUIStyle st = small ? Kit.Small : Kit.Body;
            Gfx.Text(r, Kit.Fit(text, st, r.width), st, dim ? Kit.TextDim : Kit.Text);
        }

        /// <summary>Centered explanatory message for empty states.</summary>
        public static void Empty(Rect r, string icon, string text)
        {
            if (Event.current.type != EventType.Repaint) return;
            float s = Kit.S(28);
            Icons.Draw(new Rect(r.center.x - s * 0.5f, r.center.y - s - Kit.S(6), s, s), icon, Kit.TextDim * new Color(1, 1, 1, 0.7f));
            Gfx.Text(new Rect(r.x + Kit.S(12), r.center.y, r.width - Kit.S(24), Kit.S(40)), text, Kit.Style(Kit.T.FontSize, false, TextAnchor.UpperCenter, wrap: true), Kit.TextDim);
        }

    }
}
