#if HS2 || AI
using System;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>The Studio camera (CameraControl) for the manual capture: saved before, set to a computed frame for each
    /// shot, put back afterwards.</summary>
    internal static class StudioCamera
    {
        private static Studio.CameraControl? Ctrl => Studio.Studio.Instance != null ? Studio.Studio.Instance.cameraCtrl : null;

        /// <summary>The camera state to hand to <see cref="Restore"/>; null when there is no Studio camera.</summary>
        public static object? Save()
        {
            try { return Ctrl?.Export(); }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("SmartCapture: camera save: " + ex.Message);
                return null;
            }
        }

        public static void Restore(object? saved)
        {
            if (saved is not Studio.CameraControl.CameraData d) return;
            try { Ctrl?.Import(d); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: camera restore: " + ex.Message); }
        }

        /// <summary>Puts the Studio camera where <paramref name="f"/> has it (orbit target in front of it at the frame's
        /// distance); the field of view stays the user's.</summary>
        public static void SetTo(FrameResult f)
        {
            var cc = Ctrl;
            if (cc == null) return;
            try
            {
                var d = cc.Export();
                var rot = new Quaternion(f.Rotation.X, f.Rotation.Y, f.Rotation.Z, f.Rotation.W);
                float dist = f.Distance > 0.05f ? f.Distance : 2f;
                d.pos = new Vector3(f.Position.X, f.Position.Y, f.Position.Z) + rot * Vector3.forward * dist;
                d.rotate = rot.eulerAngles;
                d.distance = new Vector3(0, 0, -dist);
                cc.Import(d);
            }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: camera set: " + ex.Message); }
        }
    }
}
#endif
