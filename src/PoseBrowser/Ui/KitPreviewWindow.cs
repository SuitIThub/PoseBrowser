using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Debug-only window that shows every kit widget, to check the three presets in game.
    /// Enabled with config "Pose Browser Next / Debug: show kit preview" (default off).</summary>
    internal sealed class KitPreviewWindow : MonoBehaviour
    {
        private Rect _rect = new Rect(120, 120, 520, 560);
        private StylePreset _preset = StylePreset.Graphite;
        private Color _accent = StylePresets.DefaultAccent.C();
        private bool _toggle = true, _switch;
        private float _slider = 0.4f;
        private string _text = "";
        private int _tab;
        private readonly ChipState[] _chips = { ChipState.Neutral, ChipState.Include, ChipState.Exclude, ChipState.Disabled };
        private static readonly string[] PresetNames = { "Graphite", "Glass", "Gallery" };

        private void OnGUI()
        {
            if (PoseBrowserNextConfig.KitPreview == null || !PoseBrowserNextConfig.KitPreview.Value) return;
            Kit.Apply(StylePresets.Build(_preset, _accent.ToRgba(), 1f));
            _rect = GUI.Window(0x50424B50, _rect, DrawWindow, GUIContent.none, GUIStyle.none);
        }

        private void DrawWindow(int id)
        {
            Menus.CurrentWindow = id;
            Rect all = new Rect(0, 0, _rect.width, _rect.height);
            Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, Kit.T.PanelAlpha), Kit.T.RadiusWindow);
            Gfx.Outline(all, Kit.Border, Kit.T.RadiusWindow, 1f);
            float y = Kit.S(10), x = Kit.S(12), w = _rect.width - Kit.S(24), rh = Kit.T.RowH;
            Widgets.Label(new Rect(x, y, w, rh), "PoseBrowser kit preview");
            y += rh + 6;
            _preset = (StylePreset)Widgets.Tabs(new Rect(x, y, w, rh), PresetNames, (int)_preset);
            y += rh + 10;
            Widgets.Section(new Rect(x, y, w, rh), "BUTTONS");
            y += rh;
            float bw = (w - 18) / 4;
            if (Widgets.Button(new Rect(x, y, bw, rh), "Apply", "play", ButtonKind.Primary)) Debug.Log("primary");
            Widgets.Button(new Rect(x + bw + 6, y, bw, rh), "Normal", "copy");
            Widgets.Button(new Rect(x + 2 * (bw + 6), y, bw, rh), "Ghost", null, ButtonKind.Ghost, tooltip: "A ghost button");
            Widgets.Button(new Rect(x + 3 * (bw + 6), y, bw, rh), "Delete", "trash-2", ButtonKind.Danger);
            y += rh + 6;
            if (Widgets.IconButton(new Rect(x, y, rh, rh), "ellipsis", "Open a menu"))
                Menus.Open("preview", new Vector2(x, y + rh), new List<MenuItem>
                {
                    new MenuItem("Save new pose", "save", null), new MenuItem("Import…", "download", null), MenuItem.Sep(),
                    new MenuItem("Disabled", "x", null, enabled: false), new MenuItem("Delete", "trash-2", null, danger: true)
                });
            Widgets.IconButton(new Rect(x + rh + 4, y, rh, rh), "star", "Active", active: true);
            Widgets.IconButton(new Rect(x + 2 * (rh + 4), y, rh, rh), "undo-2", "Disabled", enabled: false);
            y += rh + 10;
            Widgets.Section(new Rect(x, y, w, rh), "CHIPS");
            y += rh;
            float cx = x;
            string[] names = { "Standing", "Sitting", "Floor", "Hanging" };
            for (int i = 0; i < 4; i++)
            {
                float cw = Widgets.ChipWidth(names[i], 12 * (i + 1));
                var click = Widgets.Chip(new Rect(cx, y, cw, Kit.S(22)), names[i], 12 * (i + 1), _chips[i]);
                if (click == ChipClick.Left) _chips[i] = _chips[i] == ChipState.Include ? ChipState.Neutral : ChipState.Include;
                if (click == ChipClick.Right) _chips[i] = _chips[i] == ChipState.Exclude ? ChipState.Neutral : ChipState.Exclude;
                cx += cw + 4;
            }
            y += Kit.S(22) + 10;
            Widgets.Section(new Rect(x, y, w, rh), "INPUTS");
            y += rh;
            _toggle = Widgets.Toggle(new Rect(x, y, w * 0.5f, rh), "Show universal", _toggle);
            _switch = Widgets.Switch(new Rect(x + w * 0.5f, y, 40, rh), _switch, "Switch");
            y += rh + 4;
            _slider = Widgets.Slider(new Rect(x, y, w, rh), _slider, 0, 1);
            y += rh + 4;
            _text = Widgets.TextField(new Rect(x, y, w, rh), "pb_preview_search", _text, "Search poses…", "search");
            y += rh + 4;
            _tab = Widgets.Tabs(new Rect(x, y, w, rh), new[] { "Selection", "History", "Stash", "Items", "Chars" }, _tab);
            y += rh + 10;
            Widgets.Section(new Rect(x, y, w, rh), "ACCENT");
            y += rh;
            ColorPicker.Draw(new Rect(x, y, Mathf.Min(w, 260), 0), "preview", ref _accent);
            Menus.DrawActive(all);
            Tooltip.DrawActive(all);
            GUI.DragWindow(new Rect(0, 0, _rect.width, Kit.S(30)));
        }
    }
}
