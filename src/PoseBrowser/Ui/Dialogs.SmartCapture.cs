using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Smart-capture start dialog (spec §4.2): summary, the three class toggles, main item, estimate.</summary>
    internal sealed partial class Dialogs
    {
        private bool _scNoImage = true, _scOld = true, _scAuto, _scMainItem = true;

        public void ShowSmartCaptureStart()
        {
            if (C.SmartPlan == null || C.SmartPlan.Images() == 0) return;
            _scNoImage = true;
            _scOld = true;
            _scAuto = false;
            _scMainItem = PoseBrowserNextConfig.SmartCaptureLoadMainItem?.Value ?? true;
            OpenCustom("Smart capture", 440, 330, DrawSmartCaptureStart);
        }

        private HashSet<CaptureClass> ScChosen()
        {
            var set = new HashSet<CaptureClass>();
            if (_scNoImage) set.Add(CaptureClass.NoImage);
            if (_scOld) set.Add(CaptureClass.OldImage);
            if (_scAuto) set.Add(CaptureClass.AutoCaptured);
            return set;
        }

        private float DrawSmartCaptureStart(Rect body)
        {
            var plan = C.SmartPlan;
            Event e = Event.current;
            if (plan == null) return -1;
            float rowH = Kit.T.RowH, y = body.y;
            int groups = plan.Jobs.Count(j => j.IsGroup), members = plan.Jobs.Where(j => j.IsGroup).Sum(j => j.Members.Length);
            int singles = plan.Jobs.Count(j => !j.IsGroup);
            string summary = $"{plan.Images():N0} images ({singles:N0} poses" + (groups > 0 ? $", {groups} groups with {members} members" : "") + ")" +
                             (plan.Skipped.Count > 0 ? $" · {plan.Skipped.Count} skipped" : "");
            Gfx.Text(new Rect(body.x, y, body.width, Kit.S(40)), summary, Wrap(false), Kit.Text);
            y += Kit.S(44);
            Widgets.Label(new Rect(body.x, y, body.width, Kit.S(18)), "Capture", dim: true, small: true);
            y += Kit.S(22);
            y = ScToggle(body, y, ref _scNoImage, "Poses without image (.dat)", plan.Images(CaptureClass.NoImage));
            y = ScToggle(body, y, ref _scOld, "Poses with an old or own image", plan.Images(CaptureClass.OldImage));
            y = ScToggle(body, y, ref _scAuto, "Already auto-captured", plan.Images(CaptureClass.AutoCaptured));
            y += Kit.S(6);
            _scMainItem = Widgets.Toggle(new Rect(body.x, y, body.width, Kit.S(20)), "Load main item (single poses)", _scMainItem);
            y += Kit.S(28);
            var chosen = ScChosen();
            int n = plan.Images(chosen);
            float per = Mathf.Clamp(PoseBrowserConfig.AutoCaptureDelaySeconds?.Value ?? 2f, 0.2f, 30f) + 0.3f;
            float min = n * per / 60f;
            Widgets.Label(new Rect(body.x, y, body.width, Kit.S(18)),
                n == 0 ? "Nothing selected." : $"{n:N0} images · ≈ {(min < 1f ? "<1" : Mathf.CeilToInt(min).ToString())} min · Esc cancels", dim: true, small: true);

            float bw = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - bw - Kit.S(6), ok.y, bw, rowH);
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                return -1;
            }
            if (Widgets.Button(ok, "Start", "camera", ButtonKind.Primary, enabled: n > 0))
            {
                bool item = _scMainItem;
                Close();
                C.StartSmartCapture(chosen, item);
                return 0;
            }
            return 0;
        }

        private static float ScToggle(Rect body, float y, ref bool value, string label, int count)
        {
            if (count == 0) return y;
            value = Widgets.Toggle(new Rect(body.x, y, body.width, Kit.S(20)), label + "  (" + count.ToString("N0") + ")", value);
            return y + Kit.S(24);
        }
    }
}
