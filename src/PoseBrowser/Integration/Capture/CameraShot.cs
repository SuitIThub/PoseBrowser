#if HS2 || AI
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Renders the main camera once from the solved frame into a texture of the target format (spec §6).
    /// The transform is changed only for this render and put back right after, so CameraControl never sees it.</summary>
    internal static class CameraShot
    {
        /// <param name="generation">Mark generation; 0 = no mark (preview).</param>
        /// <param name="outLong">Long side of the saved image.</param>
        /// <remarks>Renders into a target of exactly the screen's size (the camera's aspect is still the format's, so
        /// the picture is stretched and the final resize to the format undoes that). Screen-space effects size their
        /// buffers from the screen: the Graphics plugin's screen-space SSS sets its lighting camera's pixelRect while
        /// that camera still targets a screen-sized texture, so any other render size leaves most of its lighting
        /// buffer empty and the skin renders black.
        /// Post-processing (PPv2, used by the game, DHH and the Graphics plugin) is told that this frame is a cut: the
        /// camera jumps from the live view to the shot for one render, so TAA would blend in the live view's history
        /// and motion blur would read the jump as motion; both make the shot blurry. Depth of field is switched off
        /// for the shot, because its focus distance is set for the live camera (DHH's autofocus measures from the
        /// live camera to the camera target), so the subject of the shot is out of focus.</remarks>
        public static byte[] Render(Camera cam, FrameResult f, int generation, int outLong = 512)
        {
            int rw = Screen.width, rh = Screen.height;
            CaptureFormats.Size(f.Format, outLong, out int ow, out int oh);
            Vector3 pos = cam.transform.position;
            Quaternion rot = cam.transform.rotation;
            float fov = cam.fieldOfView;
            RenderTexture prevTarget = cam.targetTexture, prevActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(rw, rh, 24);
            rt.antiAliasing = 8;
            Texture2D tex;
            var layer = cam.GetComponent<PostProcessLayer>();
            var dof = SuppressDepthOfField();
            try
            {
                if (layer != null) layer.ResetHistory();
                cam.transform.position = new Vector3(f.Position.X, f.Position.Y, f.Position.Z);
                cam.transform.rotation = new Quaternion(f.Rotation.X, f.Rotation.Y, f.Rotation.Z, f.Rotation.W);
                cam.fieldOfView = f.VFov;
                cam.aspect = ow / (float)oh;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(rw, rh, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0, false);
                tex.Apply();
            }
            finally
            {
                RestoreDepthOfField(dof);
                // the live view must not blend with the shot either
                if (layer != null) layer.ResetHistory();
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                cam.transform.position = pos;
                cam.transform.rotation = rot;
                cam.fieldOfView = fov;
                cam.ResetAspect();
            }
            var small = Downscale(tex, ow, oh);
            byte[] png = small.EncodeToPNG();
            Object.Destroy(small);
            return generation > 0 ? CaptureMarker.Add(png, generation) : png;
        }

        private struct DofState
        {
            public DepthOfField Settings;
            public bool Override, Enabled;
        }

        /// <summary>Overrides depth of field to off in every volume profile that has it (the blend of all volumes is
        /// then off, too). Returns what to put back. Shared profiles are changed in place and restored right after,
        /// so no profile gets instantiated.</summary>
        private static List<DofState> SuppressDepthOfField()
        {
            var list = new List<DofState>();
            foreach (var v in Object.FindObjectsOfType<PostProcessVolume>())
            {
                var profile = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (profile == null || !profile.TryGetSettings(out DepthOfField d)) continue;
                list.Add(new DofState { Settings = d, Override = d.enabled.overrideState, Enabled = d.enabled.value });
                d.enabled.Override(false);
            }
            return list;
        }

        private static void RestoreDepthOfField(List<DofState> list)
        {
            foreach (var s in list)
            {
                if (s.Settings == null) continue;
                s.Settings.enabled.overrideState = s.Override;
                s.Settings.enabled.value = s.Enabled;
            }
        }

        /// <summary>Scales down in halving steps, each axis on its own (the render is stretched to the screen): one
        /// bilinear blit only reads 2×2 source pixels, so a single jump by more than 2× skips pixels and aliases.
        /// Destroys <paramref name="tex"/>.</summary>
        private static Texture2D Downscale(Texture2D tex, int w, int h)
        {
            while (tex.width / 2 >= w || tex.height / 2 >= h)
                tex = PoseDataService.ResizeTexture(tex,
                    tex.width / 2 >= w ? tex.width / 2 : tex.width,
                    tex.height / 2 >= h ? tex.height / 2 : tex.height);
            return PoseDataService.ResizeTexture(tex, w, h);
        }
    }
}
#endif
