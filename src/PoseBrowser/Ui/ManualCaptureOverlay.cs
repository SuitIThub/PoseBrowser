using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>The manual capture screen (spec v3): the scene with a capture frame of a fixed ratio, darkened outside,
    /// resized at its corners and moved at its border, plus a bar with format, auto-scale, Skip, Capture and Cancel. The
    /// Studio camera is steered as usual everywhere else.</summary>
    internal sealed class ManualCaptureOverlay
    {
        private static readonly string[] FormatTabs = { "Auto", "16:9", "1:1", "9:16" };

        private readonly PoseBrowserController C;
        private int _version = -1;
        private int _format; // index into FormatTabs
        private bool _autoScale = true;
        private Box _rect;
        private CaptureFormat _shown = CaptureFormat.Square;
        private int _drag = -1; // 0..3 corner, 4 move
        private Vector2 _last;

        public ManualCaptureOverlay(PoseBrowserController c) => C = c;

        public void Draw()
        {
            float sw = Screen.width, sh = Screen.height;
            if (_version != C.ManualShotVersion)
            {
                _version = C.ManualShotVersion;
                _format = System.Math.Max(0, System.Array.IndexOf(FormatTabs, PoseBrowserNextConfig.SmartCaptureFormat?.Value ?? "Auto"));
                _autoScale = true;
                _drag = -1;
                _rect = new Box(sw * 0.3f, sh * 0.1f, sh * 0.8f * 9f / 16f, sh * 0.8f);
            }
            var subject = C.ManualSubjectBox();
            var fixedFormat = PoseBrowserNextConfig.FormatOf(FormatTabs[_format]);
            var format = fixedFormat ?? (subject is { } sb ? ManualFrame.AutoFormat(sb.W, sb.H) : _shown);
            float aspect = CaptureFormats.Aspect(format);
            if (_autoScale && subject is { } box)
                _rect = ManualFrame.Fit(box, aspect, PoseBrowserNextConfig.SmartCaptureMargin?.Value ?? 0.05f, sw, sh);
            else if (format != _shown || Mathf.Abs(_rect.W / Mathf.Max(1f, _rect.H) - aspect) > 0.01f)
                _rect = ManualFrame.WithAspect(_rect, aspect, sw, sh);
            _shown = format;

            Event e = Event.current;
            float hs = Kit.S(16), band = Kit.S(8), minH = Kit.S(60);
            Rect r = new Rect(_rect.X, _rect.Y, _rect.W, _rect.H);
            Rect[] corners =
            {
                new Rect(r.x - hs / 2, r.y - hs / 2, hs, hs), new Rect(r.xMax - hs / 2, r.y - hs / 2, hs, hs),
                new Rect(r.xMax - hs / 2, r.yMax - hs / 2, hs, hs), new Rect(r.x - hs / 2, r.yMax - hs / 2, hs, hs)
            };
            Rect[] edges =
            {
                new Rect(r.x + hs / 2, r.y - band / 2, r.width - hs, band), new Rect(r.x + hs / 2, r.yMax - band / 2, r.width - hs, band),
                new Rect(r.x - band / 2, r.y + hs / 2, band, r.height - hs), new Rect(r.xMax - band / 2, r.y + hs / 2, band, r.height - hs)
            };

            // ---- dragging (before the bar, so a press on a handle starts a drag)
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (int i = 0; i < 4 && _drag < 0; i++)
                    if (corners[i].Contains(e.mousePosition)) _drag = i;
                for (int i = 0; i < 4 && _drag < 0; i++)
                    if (edges[i].Contains(e.mousePosition)) _drag = 4;
                if (_drag >= 0)
                {
                    _last = e.mousePosition;
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && _drag >= 0)
            {
                _autoScale = false;
                if (_drag == 4) _rect = ManualFrame.Move(_rect, e.mousePosition.x - _last.x, e.mousePosition.y - _last.y, sw, sh);
                else _rect = ManualFrame.DragCorner(_rect, _drag, e.mousePosition.x, e.mousePosition.y, aspect, minH, sw, sh);
                _last = e.mousePosition;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _drag >= 0)
            {
                _drag = -1;
                e.Use();
            }

            // ---- frame
            if (e.type == EventType.Repaint)
            {
                var dim = new Color(0, 0, 0, 0.5f);
                Gfx.Rect(new Rect(0, 0, sw, r.y), dim, 0);
                Gfx.Rect(new Rect(0, r.yMax, sw, sh - r.yMax), dim, 0);
                Gfx.Rect(new Rect(0, r.y, r.x, r.height), dim, 0);
                Gfx.Rect(new Rect(r.xMax, r.y, sw - r.xMax, r.height), dim, 0);
                Gfx.Outline(r, Kit.Accent, 0, Mathf.Max(2f, Kit.S(2)));
                foreach (var c in corners) Gfx.Rect(c, Kit.Accent, Kit.S(3));
            }

            // ---- bar
            float rowH = Kit.T.RowH, pad = Kit.S(10), w = Mathf.Min(sw - Kit.S(20), Kit.S(820));
            float h = pad + Kit.S(20) + Kit.S(6) + rowH + pad;
            Rect bar = new Rect((sw - w) / 2f, sh - h - Kit.S(16), w, h);
            if (bar.Overlaps(r) && r.y > h + Kit.S(32)) bar.y = Kit.S(16); // keep the bar off the frame where possible
            Gfx.Rect(bar, Kit.PanelBg, Kit.S(8));
            Gfx.Outline(bar, Kit.Border, Kit.S(8), 1f);
            float y = bar.y + pad, x = bar.x + pad;
            Widgets.Label(new Rect(x, y, w - 2 * pad, Kit.S(20)), C.ManualCaption + "  ·  " + FormatTabs[_format] + (fixedFormat == null ? " → " + Name(format) : ""));
            y += Kit.S(26);
            float tabsW = Kit.S(220);
            int nf = Widgets.Tabs(new Rect(x, y, tabsW, rowH), FormatTabs, _format);
            if (nf != _format) _format = nf;
            x += tabsW + Kit.S(10);
            bool auto = Widgets.Toggle(new Rect(x, y + (rowH - Kit.S(20)) / 2f, Kit.S(120), Kit.S(20)), "Auto-scale", _autoScale,
                tooltip: "The frame follows the character");
            if (auto != _autoScale) _autoScale = auto;
            float bw = Kit.S(100);
            Rect cancel = new Rect(bar.xMax - pad - bw, y, bw, rowH);
            Rect capture = new Rect(cancel.x - bw - Kit.S(6), y, bw, rowH);
            Rect skip = new Rect(capture.x - bw - Kit.S(6), y, bw, rowH);
            if (Widgets.Button(skip, "Skip", "chevron-right", tooltip: "Next shot without an image")) C.ManualSkip();
            if (Widgets.Button(capture, "Capture", "camera", ButtonKind.Primary, enabled: C.ManualReady)) C.ManualCapture(_rect, format);
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (Widgets.Button(cancel, "Cancel", "x", ButtonKind.Ghost, tooltip: "Back to the Smart Capture dialog") || esc)
            {
                if (esc) e.Use();
                C.EndManualCapture();
            }

            // the bar, the handles and a running drag do not reach the Studio camera
            IMGUIUtils.EatInputInRect(bar);
            foreach (var c in corners) IMGUIUtils.EatInputInRect(c);
            foreach (var c in edges) IMGUIUtils.EatInputInRect(c);
            if (_drag >= 0) IMGUIUtils.EatInputInRect(new Rect(0, 0, sw, sh));
        }

        private static string Name(CaptureFormat f) => f == CaptureFormat.Landscape16x9 ? "16:9" : f == CaptureFormat.Portrait9x16 ? "9:16" : "1:1";
    }
}
