using System;
using System.Collections.Generic;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed class MenuItem
    {
        public string Label;
        public string? Icon;
        public Action? Run;
        public bool Enabled;
        public bool Separator;
        public bool Danger;

        public MenuItem(string label, string? icon, Action? run, bool enabled = true, bool danger = false)
        {
            Label = label; Icon = icon; Run = run; Enabled = enabled; Danger = danger;
        }

        public static MenuItem Sep() => new MenuItem("", null, null) { Separator = true };
    }

    /// <summary>One popup menu at a time. Open it from a click; call <see cref="DrawActive"/> last in the
    /// window. While open, every other kit control ignores the pointer; a click outside closes it.</summary>
    internal static class Menus
    {
        private static string? _id;
        private static Vector2 _at;
        private static IReadOnlyList<MenuItem>? _items;
        private static Rect _rect;
        private static int _openedFrame;
        private static bool _drawingMenu;
        private static int _owner;

        /// <summary>Set by each window at the start of its window function; menus remember where they were opened.</summary>
        public static int CurrentWindow;

        public static bool IsOpen => _id != null;

        public static bool IsOpenFor(string id) => _id == id;

        public static Rect CurrentRect => _id != null ? _rect : default;

        /// <summary>True while a menu is open (other controls must ignore the pointer).</summary>
        public static bool BlocksPointer() => (_id != null && !_drawingMenu) || (ModalOpen && !ModalDrawing && !_drawingMenu);

        /// <summary>Set by a modal dialog: everything except the dialog (and menus it opens) ignores the pointer.</summary>
        public static bool ModalOpen;

        public static bool ModalDrawing;

        public static void Open(string id, Vector2 at, IReadOnlyList<MenuItem> items)
        {
            _id = id;
            _owner = CurrentWindow;
            _at = GUIUtility.GUIToScreenPoint(at); // stored in screen space: menus may be opened inside scroll groups
            _items = items;
            _openedFrame = Time.frameCount;
        }

        public static void Toggle(string id, Vector2 at, IReadOnlyList<MenuItem> items)
        {
            if (_id == id) Close();
            else Open(id, at, items);
        }

        public static void Close()
        {
            _id = null;
            _items = null;
        }

        public static void DrawActive(Rect clip)
        {
            if (_id == null || _items == null || _owner != CurrentWindow) return;
            _drawingMenu = true;
            try
            {
                float rowH = Kit.S(24), sepH = Kit.S(9), pad = Kit.S(4);
                float w = Kit.S(160);
                float h = pad * 2;
                foreach (var it in _items)
                {
                    h += it.Separator ? sepH : rowH;
                    if (!it.Separator) w = Mathf.Max(w, Kit.TextWidth(it.Label, Kit.Body) + Kit.S(48));
                }
                Vector2 at = GUIUtility.ScreenToGUIPoint(_at);
                float x = Mathf.Min(at.x, clip.xMax - w - Kit.S(4));
                float y = at.y + h > clip.yMax - Kit.S(4) ? Mathf.Max(clip.y + Kit.S(4), at.y - h) : at.y;
                _rect = new Rect(Mathf.Max(clip.x + Kit.S(4), x), y, w, h);

                Event e = Event.current;
                if (e.type == EventType.MouseDown && !_rect.Contains(e.mousePosition) && Time.frameCount != _openedFrame)
                {
                    Close();
                    e.Use();
                    return;
                }
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    Close();
                    e.Use();
                    return;
                }
                Gfx.Rect(new Rect(_rect.x + Kit.S(2), _rect.y + Kit.S(3), _rect.width, _rect.height), Kit.Shadow, Kit.T.RadiusPanel);
                Color bg = Kit.T.PanelAlpha < 1f ? new Color(Kit.WindowBg.r * 0.8f, Kit.WindowBg.g * 0.8f, Kit.WindowBg.b * 0.8f, 0.97f) : Kit.PanelBg;
                Gfx.Rect(_rect, bg, Kit.T.RadiusPanel);
                Gfx.Outline(_rect, Kit.Border, Kit.T.RadiusPanel, Mathf.Max(1f, Kit.S(1)));
                float cy = _rect.y + pad;
                MenuItem? run = null;
                foreach (var it in _items)
                {
                    if (it.Separator)
                    {
                        Gfx.Line(new Rect(_rect.x + Kit.S(8), cy + sepH * 0.5f, _rect.width - Kit.S(16), Mathf.Max(1f, Kit.S(1))), Kit.Border);
                        cy += sepH;
                        continue;
                    }
                    Rect row = new Rect(_rect.x + pad, cy, _rect.width - pad * 2, rowH);
                    bool hover = it.Enabled && row.Contains(e.mousePosition);
                    if (e.type == EventType.Repaint)
                    {
                        if (hover) Gfx.Rect(row, Kit.CardHover, Kit.T.RadiusChip);
                        Color fg = !it.Enabled ? Kit.TextDim * new Color(1, 1, 1, 0.5f) : it.Danger ? Color.Lerp(Kit.Danger, Color.white, 0.3f) : Kit.Text;
                        if (it.Icon != null) Icons.Draw(new Rect(row.x + Kit.S(6), row.center.y - Kit.S(7), Kit.S(14), Kit.S(14)), it.Icon, fg);
                        Gfx.Text(new Rect(row.x + Kit.S(28), row.y, row.width - Kit.S(32), row.height), it.Label, Kit.Body, fg);
                    }
                    if (hover && e.type == EventType.MouseUp && e.button == 0)
                    {
                        run = it;
                        e.Use();
                    }
                    cy += rowH;
                }
                if ((e.type == EventType.MouseDown || e.type == EventType.ScrollWheel) && _rect.Contains(e.mousePosition)) e.Use();
                if (run != null)
                {
                    Close();
                    run.Run?.Invoke();
                }
            }
            finally
            {
                _drawingMenu = false;
            }
        }
    }
}
