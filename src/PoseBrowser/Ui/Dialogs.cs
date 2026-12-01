using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Modal dialogs inside the window (prompt, confirm, and the larger views from the "⋯" menu) plus the
    /// main menu. One modal at a time; while open, everything else ignores the pointer.</summary>
    internal sealed partial class Dialogs
    {
        private readonly PoseBrowserNextWindow _w;

        private enum Kind
        {
            None,
            Prompt,
            Confirm,
            Custom
        }

        private Kind _kind;
        private string _title = "", _label = "", _text = "", _confirmText = "";
        private Action<string>? _onPrompt;
        private Action? _onConfirm;
        private bool _focusPending;
        private Func<Rect, float>? _custom;
        private float _customW, _customH;

        public Dialogs(PoseBrowserNextWindow w) => _w = w;

        private PoseBrowserController C => _w.C;

        public bool Open => _kind != Kind.None;

        public void Prompt(string title, string initial, string label, Action<string> onOk)
        {
            _kind = Kind.Prompt;
            _title = title;
            _label = label;
            _text = initial ?? "";
            _onPrompt = onOk;
            _focusPending = true;
            Menus.Close();
        }

        public void Confirm(string title, string text, string confirmLabel, Action onOk)
        {
            _kind = Kind.Confirm;
            _title = title;
            _label = text;
            _confirmText = confirmLabel;
            _onConfirm = onOk;
            Menus.Close();
        }

        /// <summary>Custom modal body: <paramref name="draw"/> gets the inner rect and returns false to close.</summary>
        private void OpenCustom(string title, float w, float h, Func<Rect, float> draw)
        {
            _kind = Kind.Custom;
            _title = title;
            _custom = draw;
            _customW = w;
            _customH = h;
            Menus.Close();
        }

        public void Close()
        {
            _kind = Kind.None;
            _onPrompt = null;
            _onConfirm = null;
            _custom = null;
            Menus.ModalOpen = false;
            GUI.FocusControl(null);
        }

        public void DrawWindowLevel(Rect all)
        {
            Menus.ModalOpen = _kind != Kind.None;
            if (_kind == Kind.None) return;
            Event e = Event.current;
            Menus.ModalDrawing = true;
            try
            {
                if (e.type == EventType.Repaint) Gfx.Rect(all, new Color(0, 0, 0, 0.45f), Kit.T.RadiusWindow);
                float w, h;
                switch (_kind)
                {
                    case Kind.Prompt: w = Mathf.Min(Kit.S(340), all.width - Kit.S(24)); h = Kit.S(132); break;
                    case Kind.Confirm: w = Mathf.Min(Kit.S(360), all.width - Kit.S(24)); h = Kit.S(128); break;
                    default: w = Mathf.Min(Kit.S(_customW), all.width - Kit.S(24)); h = Mathf.Min(Kit.S(_customH), all.height - Kit.S(24)); break;
                }
                Rect card = new Rect(all.center.x - w * 0.5f, all.center.y - h * 0.5f, w, h);
                Gfx.Rect(new Rect(card.x + Kit.S(2), card.y + Kit.S(4), w, h), Kit.Shadow, Kit.T.RadiusPanel);
                Gfx.Rect(card, Kit.T.PanelAlpha < 1f ? new Color(Kit.WindowBg.r, Kit.WindowBg.g, Kit.WindowBg.b, 0.98f) : Kit.PanelBg, Kit.T.RadiusPanel);
                Gfx.Outline(card, Kit.Border, Kit.T.RadiusPanel, Mathf.Max(1f, Kit.S(1)));
                Rect inner = new Rect(card.x + Kit.S(14), card.y + Kit.S(12), card.width - Kit.S(28), card.height - Kit.S(24));
                Gfx.Text(new Rect(inner.x, inner.y, inner.width, Kit.S(20)), _title, Kit.Title, Kit.Text);
                Rect body = new Rect(inner.x, inner.y + Kit.S(28), inner.width, inner.height - Kit.S(28));
                switch (_kind)
                {
                    case Kind.Prompt: DrawPrompt(body); break;
                    case Kind.Confirm: DrawConfirm(body); break;
                    case Kind.Custom:
                        if (_custom != null && _custom(body) < 0) Close();
                        break;
                }
                if (_kind != Kind.None && (e.type == EventType.MouseDown || e.type == EventType.ScrollWheel) && !Menus.IsOpen) e.Use();
            }
            finally
            {
                Menus.ModalDrawing = false;
            }
        }

        public void DrawScreenLevel()
        {
        }

        private void DrawPrompt(Rect body)
        {
            float rowH = Kit.T.RowH;
            Event e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "pb_prompt";
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            _text = Widgets.TextField(new Rect(body.x, body.y, body.width, rowH), "pb_prompt", _text, _label);
            if (_focusPending && e.type == EventType.Repaint)
            {
                GUI.FocusControl("pb_prompt");
                _focusPending = false;
            }
            float bw = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - bw - Kit.S(6), ok.y, bw, rowH);
            bool doOk = Widgets.Button(ok, "OK", null, ButtonKind.Primary, enabled: _text.Trim().Length > 0) || (enter && _text.Trim().Length > 0);
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                Close();
                return;
            }
            if (doOk)
            {
                if (enter) e.Use();
                var cb = _onPrompt;
                string v = _text.Trim();
                Close();
                cb?.Invoke(v);
            }
        }

        private void DrawConfirm(Rect body)
        {
            float rowH = Kit.T.RowH;
            Gfx.Text(new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(6)), _label, Kit.Style(Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            float bw = Kit.S(110);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - Kit.S(96) - Kit.S(6), ok.y, Kit.S(96), rowH);
            if (Widgets.Button(cancel, "Cancel"))
            {
                Close();
                return;
            }
            if (Widgets.Button(ok, _confirmText, null, ButtonKind.Danger))
            {
                var cb = _onConfirm;
                Close();
                cb?.Invoke();
            }
        }

        // ---------------------------------------------------------------- export / file dialogs

        private string? AskZipSavePath(string title)
        {
            string ext = PosePackExchange.ZipExtension.TrimStart('.');
            string? path = NativeFileDialog.SaveFile(title, ext, "Pose pack (*.zip)\0*.zip\0All files (*.*)\0*.*\0", C.PoseRoot);
            if (string.IsNullOrEmpty(path)) return null;
            if (!path!.EndsWith(PosePackExchange.ZipExtension, StringComparison.OrdinalIgnoreCase)) path += PosePackExchange.ZipExtension;
            return path;
        }

        public void ExportBranch(string folderFull)
        {
            string? path = AskZipSavePath("Export folder (ZIP)");
            if (path != null) C.ExportBranch(folderFull, path);
        }

        public void ExportPoses(IList<PoseGridItem> items)
        {
            if (items.Count == 0) return;
            string? path = AskZipSavePath("Export poses (ZIP)");
            if (path != null) C.ExportPoses(items, path);
        }
    }
}
