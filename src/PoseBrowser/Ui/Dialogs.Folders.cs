using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed partial class Dialogs
    {
        private Action<string>? _onPick;
        private string _pickSelected = "";
        private readonly List<(string full, int depth)> _pickRows = new List<(string, int)>();

        /// <summary>Folder picker for move/copy targets (whole tree, root first).</summary>
        public void PickFolder(string title, Action<string> onPick)
        {
            _onPick = onPick;
            _pickSelected = C.PoseRoot;
            _pickRows.Clear();
            _pickRows.Add((C.PoseRoot, 0));
            AddRows(C.PoseRoot, 1);
            OpenCustom(title, 380, 460, DrawPick);
        }

        private void AddRows(string full, int depth)
        {
            foreach (var sub in PoseBrowserController.SubfoldersOf(full))
            {
                _pickRows.Add((sub, depth));
                if (depth < 12) AddRows(sub, depth + 1);
            }
        }

        private float _pickH = 100f;

        private float DrawPick(Rect body)
        {
            float rowH = Kit.T.RowH;
            Rect list = new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(10));
            Gfx.Rect(list, Kit.FieldBg, Kit.T.RadiusChip);
            Rect view = new Rect(list.x + Kit.S(4), list.y + Kit.S(4), list.width - Kit.S(8), list.height - Kit.S(8));
            float scroll = VirtualScroll.Begin(view, "pb_pick", _pickH);
            float w = VirtualScroll.ContentWidth(view, _pickH);
            float h = Kit.S(22);
            int first = Mathf.Max(0, (int)(scroll / h) - 1);
            int last = Mathf.Min(_pickRows.Count - 1, (int)((scroll + view.height) / h) + 1);
            try
            {
                for (int i = first; i <= last; i++)
                {
                    var (full, depth) = _pickRows[i];
                    Rect row = new Rect(0, i * h - scroll, w, h);
                    bool sel = string.Equals(full, _pickSelected, StringComparison.OrdinalIgnoreCase);
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (sel) Gfx.Rect(row, Kit.Accent * new Color(1, 1, 1, 0.25f), Kit.T.RadiusChip);
                        else if (Kit.Hover(row)) Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                        float x = Kit.S(6) + depth * Kit.S(14);
                        Icons.Draw(new Rect(x, row.y + Kit.S(4), Kit.S(14), Kit.S(14)), depth == 0 ? "layers" : "folder", sel ? Kit.Accent : Kit.TextDim);
                        string name = depth == 0 ? "Pose library (root)" : Path.GetFileName(full);
                        Gfx.Text(new Rect(x + Kit.S(20), row.y, w - x - Kit.S(22), h), Kit.Fit(name, Kit.Body, w - x - Kit.S(22)), Kit.Body, Kit.Text);
                    }
                    if (Widgets.Clicked(row)) _pickSelected = full;
                }
            }
            finally
            {
                VirtualScroll.End();
            }
            _pickH = _pickRows.Count * h;
            float bw = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            if (Widgets.Button(new Rect(ok.x - bw - Kit.S(6), ok.y, bw, rowH), "Cancel")) return -1;
            if (Widgets.Button(ok, "Choose", null, ButtonKind.Primary))
            {
                var cb = _onPick;
                string target = _pickSelected;
                Close();
                cb?.Invoke(target);
                return 0;
            }
            return 0;
        }
    }
}
