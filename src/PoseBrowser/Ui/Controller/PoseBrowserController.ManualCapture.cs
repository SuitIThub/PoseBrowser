using System;
using System.Collections;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;
#if HS2 || AI
using HS2SandboxPlugin.PoseBrowserNext.Integration.Capture;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
#endif

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Manual capture (spec 2026-12-06-smart-capture-v3): the shots of the Smart Capture preview, one by one,
    /// framed by the user with the Studio camera and a frame on the screen. Uses the preview's scene snapshot; the
    /// dialog stays open underneath and comes back when the manual capture ends.</summary>
    internal sealed partial class PoseBrowserController
    {
#if HS2 || AI
        private sealed class ManualState
        {
            public PreviewState P = null!;
            public object? SavedCamera;
            public int StartJob, StartShot;
            public int Token;
            public bool Busy = true;
            public float ReadyAt = float.MaxValue;
            public string? Error;
            public Coroutine? Routine;
            public float EyesAt;
        }

        private ManualState? _manual;

        public bool ManualCaptureActive => _manual != null;

        /// <summary>Changes with every new shot (the overlay resets its frame).</summary>
        public int ManualShotVersion { get; private set; }

        /// <summary>The shot is set up and has settled: Capture may be pressed.</summary>
        public bool ManualReady => _manual != null && !_manual.Busy && _manual.Error == null && Time.realtimeSinceStartup >= _manual.ReadyAt;

        public string ManualCaption
        {
            get
            {
                var m = _manual;
                if (m == null || m.P.Jobs.Count == 0) return "";
                var p = m.P;
                var sj = p.Jobs[p.Job];
                int index = 0, all = 0;
                for (int j = 0; j < p.Jobs.Count; j++)
                {
                    if (j < p.Job) index += p.Jobs[j].Shots;
                    all += p.Jobs[j].Shots;
                }
                string text = $"Image {index + p.Shot + 1}/{all} · {sj.ShotName(p.Shot)}";
                if (m.Error != null) return text + " — " + m.Error;
                if (m.Busy || Time.realtimeSinceStartup < m.ReadyAt) return text + " · settling…";
                return text;
            }
        }

        /// <summary>Leaves the dialog for the manual capture, starting at the shot in the preview.</summary>
        public void BeginManualCapture()
        {
            var p = _preview;
            if (p == null || _manual != null || SmartPreviewBusy || p.Jobs.Count == 0) return;
            if (Camera.main == null) { Message("No camera found.", warn: true); return; }
            // the preview stops rendering while the manual capture owns the scene
            p.Token++;
            p.DueAt = -1f;
            if (p.Routine != null)
            {
                try { Host.StopCoroutine(p.Routine); }
                catch (Exception) { }
                p.Routine = null;
            }
            SmartPreviewBusy = false;
            _manual = new ManualState { P = p, SavedCamera = StudioCamera.Save(), StartJob = p.Job, StartShot = p.Shot };
            CharacterMeasure.ClearCache();
            ManualSetup();
        }

        /// <summary>Back to the dialog: Studio camera as before, preview of the current shot rendered again.</summary>
        public void EndManualCapture()
        {
            var m = _manual;
            if (m == null) return;
            _manual = null;
            m.Token++;
            if (m.Routine != null)
            {
                try { Host.StopCoroutine(m.Routine); }
                catch (Exception) { }
            }
            StudioCamera.Restore(m.SavedCamera);
            FlushDeferredLibraryNotes();
            ViewVersion++;
            RefreshMetadata();
            _previewHeartbeat = Time.frameCount;
            if (_preview == m.P) SmartPreviewDirty(0f);
        }

        /// <summary>Next shot without an image.</summary>
        public void ManualSkip()
        {
            var m = _manual;
            if (m == null || (m.Busy && m.Error == null)) return;
            ManualAdvance();
        }

        /// <summary>Captures the screen rectangle <paramref name="rect"/> (GUI pixels) in format <paramref name="format"/>
        /// from the live camera (no mark: it counts as an own image), then goes to the next shot.</summary>
        public void ManualCapture(Box rect, CaptureFormat format)
        {
            var m = _manual;
            if (m == null || !ManualReady) return;
            m.Busy = true;
            m.Routine = Host.StartCoroutine(ManualShoot(m, m.Token, rect, format));
        }

        /// <summary>The characters of the shot (+ main item) as a screen rectangle in GUI pixels; null when off screen.</summary>
        public Box? ManualSubjectBox()
        {
            var m = _manual;
            var cam = Camera.main;
            if (m == null || cam == null || m.P.JobChars.Count == 0) return null;
            var spheres = new List<Sphere>();
            try
            {
                foreach (var c in m.P.JobChars) spheres.AddRange(CharacterMeasure.Spheres(c));
            }
            catch (Exception) { return null; }
            if (m.P.Extra != null) spheres.Add(m.P.Extra.Value);
            float k = Screen.height / 2f / Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2f);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var s in spheres)
            {
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(s.C.X, s.C.Y, s.C.Z));
                if (sp.z <= 0.01f) continue;
                float r = s.R * k / sp.z, gy = Screen.height - sp.y;
                x0 = Mathf.Min(x0, sp.x - r);
                x1 = Mathf.Max(x1, sp.x + r);
                y0 = Mathf.Min(y0, gy - r);
                y1 = Mathf.Max(y1, gy + r);
            }
            if (x0 > x1) return null;
            return new Box(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>From <see cref="SmartPreviewTick"/> while the manual capture is open: eyes follow the live camera.</summary>
        private void ManualTick(float now)
        {
            var m = _manual;
            if (m == null || m.Busy || !EyesToCamera || now < m.EyesAt) return;
            m.EyesAt = now + 0.1f;
            var cam = Camera.main;
            if (cam == null) return;
            var at = cam.transform.position;
            foreach (var c in m.P.JobChars)
            {
                try { EyeTarget.LookAt(c, at); }
                catch (Exception) { }
            }
        }

        private void ManualSetup()
        {
            var m = _manual;
            if (m == null) return;
            m.Token++;
            m.Busy = true;
            m.Error = null;
            m.ReadyAt = float.MaxValue;
            ManualShotVersion++;
            m.Routine = Host.StartCoroutine(ManualSetupRoutine(m, m.Token));
        }

        private IEnumerator ManualSetupRoutine(ManualState m, int token)
        {
            var p = m.P;
            var sj = p.Jobs[p.Job];
            if (p.AppliedJob != p.Job)
            {
                try { CleanupCaptureItems(); } catch (Exception) { }
                p.Extra = null;
                string? err = SetupJob(sj, p.Selected, p.Snap, out var chars);
                p.JobChars = chars;
                p.AppliedJob = p.Job;
                if (err != null)
                {
                    m.Error = err;
                    m.Busy = false;
                    yield break;
                }
                yield return null;
                if (_manual != m || m.Token != token) yield break;
                if (!sj.Job.IsGroup && p.LoadMainItem) p.Extra = SpawnMainItem(sj.Items[0], p.JobChars[0]);
            }
            try { SetupShot(sj, p.Shot, p.JobChars, p.Snap); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: mono: " + ex.Message); }
            yield return null;
            yield return new WaitForEndOfFrame();
            if (_manual != m || m.Token != token) yield break;
            try { StudioCamera.SetTo(ComputeFrame(p.JobChars, Math.Max(0, sj.MemberOf(p.Shot)), p.Extra, sj.IsGroupImage(p.Shot))); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: manual frame: " + ex.Message); }
            float delay = Mathf.Clamp(PoseBrowserConfig.AutoCaptureDelaySeconds?.Value ?? 2f, 0.2f, 30f);
            m.ReadyAt = Time.realtimeSinceStartup + delay;
            m.Busy = false;
        }

        private IEnumerator ManualShoot(ManualState m, int token, Box rect, CaptureFormat format)
        {
            yield return new WaitForEndOfFrame();
            if (_manual != m || m.Token != token) yield break;
            var p = m.P;
            var sj = p.Jobs[p.Job];
            byte[]? png = null;
            try
            {
                var cam = Camera.main ?? throw new InvalidOperationException("no camera");
                var t = cam.transform;
                var frame = ManualFrame.ToFrame(new V3(t.position.x, t.position.y, t.position.z),
                    new Q(t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w), cam.fieldOfView, Screen.width, Screen.height, rect, format);
                png = CameraShot.Render(cam, frame, 0, PoseBrowserConfig.ThumbnailLongSide);
            }
            catch (Exception ex)
            {
                Message("Not captured: " + ex.Message, warn: true);
                m.Busy = false;
                yield break;
            }
            var summary = new SmartSummary();
            if (sj.IsGroupImage(p.Shot)) WriteGroupImage(sj.Job.GroupId!, png, summary);
            else CommitSmart(sj.Items[Math.Max(0, sj.MemberOf(p.Shot))], png, summary);
            if (summary.Failed > 0) Message("Not saved: " + string.Join("; ", summary.Lines), warn: true);
            else Message("Captured: " + sj.ShotName(p.Shot));
            ManualAdvance();
        }

        /// <summary>Next shot; after a full round (back at the first one) the manual capture ends.</summary>
        private void ManualAdvance()
        {
            var m = _manual;
            if (m == null) return;
            var p = m.P;
            SmartPreviewStep(1);
            p.DueAt = -1f; // no preview render while the manual capture owns the scene
            if (p.Job == m.StartJob && p.Shot == m.StartShot)
            {
                EndManualCapture();
                return;
            }
            ManualSetup();
        }
#else
        public bool ManualCaptureActive => false;
        public int ManualShotVersion => 0;
        public bool ManualReady => false;
        public string ManualCaption => "";
        public void BeginManualCapture() { }
        public void EndManualCapture() { }
        public void ManualSkip() { }
        public void ManualCapture(Box rect, CaptureFormat format) { }
        public Box? ManualSubjectBox() => null;
#endif
    }
}
