using System;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>"Create tag" dialog for suggested new tags: editable English name + category.</summary>
    internal sealed partial class Dialogs
    {
        private string _newTagName = "";
        private string _newTagCat = TagCategories.OtherId;
        private Action<string, string>? _onNewTag;

        public void ShowNewTag(string suggestedName, string? categoryId, Action<string, string> onOk)
        {
            _newTagName = suggestedName ?? "";
            _newTagCat = categoryId != null && C.Categories.Get(categoryId) != null ? categoryId : TagCategories.OtherId;
            _onNewTag = onOk;
            _focusPending = true;
            OpenCustom("New tag", 380, 250, DrawNewTag);
        }

        private float DrawNewTag(Rect body)
        {
            float rowH = Kit.T.RowH;
            Event e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "pb_newtag";
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            float y = body.y;
            Widgets.Label(new Rect(body.x, y, body.width, Kit.S(18)), "Tag name", dim: true, small: true);
            y += Kit.S(20);
            _newTagName = Widgets.TextField(new Rect(body.x, y, body.width, rowH), "pb_newtag", _newTagName, "Tag name");
            if (_focusPending && e.type == EventType.Repaint)
            {
                GUI.FocusControl("pb_newtag");
                _focusPending = false;
            }
            y += rowH + Kit.S(10);
            Widgets.Label(new Rect(body.x, y, body.width, Kit.S(18)), "Category", dim: true, small: true);
            y += Kit.S(20);
            float x = body.x, chipH = Kit.S(22);
            foreach (var cat in C.Categories.Categories)
            {
                float cw = Widgets.ChipWidth(cat.Name, null);
                if (x + cw > body.xMax) { x = body.x; y += chipH + Kit.S(4); }
                var st = cat.Id == _newTagCat ? ChipState.Include : ChipState.Neutral;
                if (Widgets.Chip(new Rect(x, y, cw, chipH), cat.Name, null, st) == ChipClick.Left) _newTagCat = cat.Id;
                x += cw + Kit.S(4);
            }
            float bw = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - bw - Kit.S(6), ok.y, bw, rowH);
            string name = _newTagName.Trim();
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                return -1;
            }
            if (Widgets.Button(ok, "Create", "plus", ButtonKind.Primary, enabled: name.Length > 0) || (enter && name.Length > 0))
            {
                if (enter) e.Use();
                var cb = _onNewTag;
                string cat = _newTagCat;
                Close();
                cb?.Invoke(name, cat);
                return 0;
            }
            return 0;
        }
    }
}
