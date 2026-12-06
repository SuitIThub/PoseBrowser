using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Smart-capture start dialog (spec §4.2, round 2 §5/§6): what to capture, camera sliders, eyes option and a
    /// live preview of the shots exactly as they would be taken. Cancel puts the scene back.</summary>
    internal sealed partial class Dialogs
    {
        private bool _scNoImage = true, _scOld = true, _scAuto, _scMainItem = true;

        /// <param name="only">Exactly these poses (inspector buttons); null = selection of the view / the whole view.</param>
        /// <param name="expand">Groups captured as a whole when <paramref name="only"/> is given.</param>
        public void ShowSmartCaptureStart(IReadOnlyList<int>? only = null, ISet<string>? expand = null)
        {
            C.SetCaptureScope(only, expand);
            var plan0 = C.DialogPlan;
            if (plan0 == null || plan0.Images() == 0)
            {
                C.SetCaptureScope(null, null);
                var skip = plan0?.Skipped.FirstOrDefault();
                C.Message(skip != null ? "Nothing to capture — " + skip.Name + ": " + skip.Reason : "Nothing to capture.", warn: skip != null);
                return;
            }
            _scNoImage = true;
            _scOld = true;
            _scAuto = only != null; // an explicit "capture this" also re-captures auto-captured images
            _scMainItem = PoseBrowserNextConfig.SmartCaptureLoadMainItem?.Value ?? true;
            OpenCustom("Smart capture", 940, 680, DrawSmartCaptureStart);
            C.BeginSmartPreview(ScChosen(), _scMainItem);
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
            var plan = C.DialogPlan;
            Event e = Event.current;
            if (plan == null)
            {
                C.SetCaptureScope(null, null);
                C.EndSmartPreview(true);
                return -1;
            }
            if (!C.SmartPreviewActive) C.BeginSmartPreview(ScChosen(), _scMainItem); // e.g. ended while the window was hidden
            C.SmartPreviewHeartbeat();
            float rowH = Kit.T.RowH, leftW = Kit.S(380), y = body.y;
            if (Widgets.IconButton(new Rect(body.x + leftW - rowH, body.y, rowH, rowH), "circle-help", "How Smart Capture works"))
            {
                C.SetCaptureScope(null, null);
                C.EndSmartPreview(true);
                Close();
                _w.OpenHelp(Model.Help.HelpTopics.Capture);
                return 0;
            }
            Rect left = new Rect(body.x, body.y, leftW, body.height - rowH - Kit.S(10));
            Rect right = new Rect(body.x + leftW + Kit.S(16), body.y, body.width - leftW - Kit.S(16), body.height - rowH - Kit.S(10));

            // ---- left: what to capture, camera, estimate
            int groups = plan.Jobs.Count(j => j.IsGroup), members = plan.Jobs.Where(j => j.IsGroup).Sum(j => j.Members.Length);
            int singles = plan.Jobs.Count(j => !j.IsGroup);
            string summary = $"{plan.Images():N0} images ({singles:N0} poses" + (groups > 0 ? $", {groups} groups with {members} members" : "") + ")" +
                             (plan.Skipped.Count > 0 ? $" · {plan.Skipped.Count} skipped" : "");
            Gfx.Text(new Rect(left.x, y, left.width - rowH - Kit.S(6), Kit.S(40)), summary, Wrap(false), Kit.Text);
            y += Kit.S(44);
            Widgets.Label(new Rect(left.x, y, left.width, Kit.S(18)), "Capture", dim: true, small: true);
            y += Kit.S(22);
            bool changed = false;
            y = ScToggle(left, y, ref _scNoImage, "Poses without image (.dat)", plan.Images(CaptureClass.NoImage), ref changed);
            y = ScToggle(left, y, ref _scOld, "Poses with an old or own image", plan.Images(CaptureClass.OldImage), ref changed);
            y = ScToggle(left, y, ref _scAuto, "Already auto-captured", plan.Images(CaptureClass.AutoCaptured), ref changed);
            y += Kit.S(4);
            bool item = Widgets.Toggle(new Rect(left.x, y, left.width, Kit.S(20)), "Load main item (single poses)", _scMainItem);
            if (item != _scMainItem) { _scMainItem = item; changed = true; }
            y += Kit.S(30);
            if (changed) C.BeginSmartPreview(ScChosen(), _scMainItem);

            Widgets.Label(new Rect(left.x, y, left.width, Kit.S(18)), "Camera", dim: true, small: true);
            y += Kit.S(22);
            if (PoseBrowserNextConfig.SmartCaptureAnchor is { } anchor)
            {
                int a = ScTabs(left, y, rowH, "Anchor", new[] { "Head", "Chest", "Hips" }, (int)anchor.Value);
                if (a != (int)anchor.Value) { anchor.Value = (CaptureAnchor)a; C.SmartPreviewDirty(0f); }
                y += rowH + Kit.S(4);
            }
            if (PoseBrowserNextConfig.SmartCaptureFormat is { } format)
            {
                var names = PoseBrowserNextConfig.FormatNames;
                int cur = System.Math.Max(0, System.Array.IndexOf(names, format.Value));
                int f = ScTabs(left, y, rowH, "Format", names, cur);
                if (f != cur) { format.Value = names[f]; C.SmartPreviewDirty(0f); }
                y += rowH + Kit.S(4);
            }
            y = ScSlider(left, y, rowH, PoseBrowserNextConfig.SmartCaptureSideAngle, "Side angle: {0}°", -180f, 180f, 5f, 1f);
            y = ScSlider(left, y, rowH, PoseBrowserNextConfig.SmartCapturePitch, "From above: {0}°", -90f, 90f, 5f, 1f);
            y = ScSlider(left, y, rowH, PoseBrowserNextConfig.SmartCaptureMargin, "Margin: {0} %", 0f, 0.2f, 0.01f, 100f);
            y = ScSlider(left, y, rowH, PoseBrowserNextConfig.SmartCaptureZoom, "Zoom: {0:0.0}×", 1f, 4f, 0.1f, 1f, whole: false);
            if (PoseBrowserConfig.AutoCaptureDelaySeconds is { } delay)
            {
                float lw = Kit.S(150);
                Widgets.Label(new Rect(left.x, y, lw, rowH), "Wait per shot: " + delay.Value.ToString("0.0") + " s", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(left.x + lw + Kit.S(4), y, left.width - lw - Kit.S(4), rowH), delay.Value, 0.5f, 5f) * 10f) / 10f;
                if (Mathf.Abs(nv - delay.Value) > 0.01f) delay.Value = nv;
                y += rowH;
                Widgets.Label(new Rect(left.x, y, left.width, Kit.S(16)), "Time for hair and clothes to settle · recommended 1.5 s", dim: true, small: true);
                y += Kit.S(20);
            }
            if (PoseBrowserNextConfig.SmartCaptureEyesToCamera is { } eyes)
            {
                bool v = Widgets.Toggle(new Rect(left.x, y, left.width, Kit.S(20)), "Eyes look at the camera", eyes.Value,
                    tooltip: "Only the eyes turn to the capture camera; the head stays as the pose has it");
                if (v != eyes.Value) { eyes.Value = v; C.SmartPreviewDirty(0f); }
                y += Kit.S(28);
            }

            var chosen = ScChosen();
            int n = plan.Images(chosen);
            float per = Mathf.Clamp(PoseBrowserConfig.AutoCaptureDelaySeconds?.Value ?? 2f, 0.2f, 30f) + 0.7f;
            float min = n * per / 60f;
            Widgets.Label(new Rect(left.x, left.yMax - Kit.S(18), left.width, Kit.S(18)),
                n == 0 ? "Nothing selected." : $"{n:N0} images · ≈ {(min < 1f ? "<1" : Mathf.CeilToInt(min).ToString())} min · Esc cancels", dim: true, small: true);

            // ---- right: preview
            float navH = rowH;
            Rect box = new Rect(right.x, right.y, right.width, right.height - navH - Kit.S(26));
            Gfx.Rect(box, Kit.FieldBg, Kit.S(6));
            var tex = C.SmartPreviewImage;
            if (tex != null && tex.width > 2 && tex.height > 2)
            {
                float s = Mathf.Min(box.width / tex.width, box.height / tex.height);
                float iw = tex.width * s, ih = tex.height * s;
                Gfx.Texture(new Rect(box.x + (box.width - iw) / 2f, box.y + (box.height - ih) / 2f, iw, ih), tex, Kit.S(4), Color.white);
            }
            if (C.SmartPreviewBusy)
                Widgets.Label(new Rect(box.x + Kit.S(8), box.y + Kit.S(6), box.width, Kit.S(18)), "Rendering preview…", dim: true, small: true);
            Widgets.Label(new Rect(right.x, box.yMax + Kit.S(4), right.width, Kit.S(18)), C.SmartPreviewCaption, small: true);
            float bw = Kit.S(44);
            Rect prev = new Rect(right.x + right.width / 2f - bw - Kit.S(4), right.yMax - navH, bw, navH);
            Rect next = new Rect(right.x + right.width / 2f + Kit.S(4), right.yMax - navH, bw, navH);
            if (Widgets.Button(prev, "", "chevron-left", tooltip: "Previous shot")) C.SmartPreviewStep(-1);
            if (Widgets.Button(next, "", "chevron-right", tooltip: "Next shot")) C.SmartPreviewStep(1);

            // ---- buttons
            float bw2 = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw2, body.yMax - rowH, bw2, rowH);
            Rect cancel = new Rect(ok.x - bw2 - Kit.S(6), ok.y, bw2, rowH);
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                C.SetCaptureScope(null, null);
                C.EndSmartPreview(true);
                return -1;
            }
            float bw3 = Kit.S(124);
            Rect one = new Rect(body.x, ok.y, bw3, rowH);
            Rect manual = new Rect(one.xMax + Kit.S(6), ok.y, bw3, rowH);
            bool canShoot = C.SmartPreviewActive && !C.SmartPreviewBusy && plan.Jobs.Count > 0;
            if (Widgets.Button(one, "Capture this", "camera", enabled: canShoot,
                    tooltip: "Capture only the shot in the preview with these settings, then show the next one"))
                C.CapturePreviewShot();
            if (Widgets.Button(manual, "Manual…", "square-dashed", enabled: canShoot,
                    tooltip: "Frame and capture the shots yourself with the Studio camera, starting at the one in the preview"))
                C.BeginManualCapture();
            if (Widgets.Button(ok, "Start", "camera", ButtonKind.Primary, enabled: n > 0))
            {
                bool loadItem = _scMainItem;
                Close();
                C.StartSmartCapture(chosen, loadItem);
                return 0;
            }
            return 0;
        }

        private static float ScToggle(Rect area, float y, ref bool value, string label, int count, ref bool changed)
        {
            if (count == 0) return y;
            bool v = Widgets.Toggle(new Rect(area.x, y, area.width, Kit.S(20)), label + "  (" + count.ToString("N0") + ")", value);
            if (v != value) { value = v; changed = true; }
            return y + Kit.S(24);
        }

        private float ScSlider(Rect area, float y, float rowH, BepInEx.Configuration.ConfigEntry<float>? entry, string label,
            float min, float max, float step, float shown, bool whole = true)
        {
            if (entry == null) return y;
            float lw = Kit.S(150);
            string text = whole ? string.Format(label, Mathf.RoundToInt(entry.Value * shown)) : string.Format(label, entry.Value * shown);
            Widgets.Label(new Rect(area.x, y, lw, rowH), text, small: true);
            float nv = Mathf.Round(Widgets.Slider(new Rect(area.x + lw + Kit.S(4), y, area.width - lw - Kit.S(4), rowH), entry.Value, min, max) / step) * step;
            if (Mathf.Abs(nv - entry.Value) > step * 0.01f)
            {
                entry.Value = nv;
                C.SmartPreviewDirty();
            }
            return y + rowH + Kit.S(4);
        }

        /// <summary>Label + segmented control on one row; returns the selected index.</summary>
        private static int ScTabs(Rect area, float y, float rowH, string label, string[] options, int selected)
        {
            float lw = Kit.S(150);
            Widgets.Label(new Rect(area.x, y, lw, rowH), label, small: true);
            return Widgets.Tabs(new Rect(area.x + lw + Kit.S(4), y, area.width - lw - Kit.S(4), rowH), options, selected);
        }
    }
}
