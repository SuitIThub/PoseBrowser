#if HS2 || AI
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Renders the main camera once from the solved frame into a texture of the target format (spec §6).
    /// The transform is changed only for this render and put back right after, so CameraControl never sees it.</summary>
    internal static class CameraShot
    {
        private const int RenderLong = 1024;

        /// <param name="generation">Mark generation; 0 = no mark (preview).</param>
        public static byte[] Render(Camera cam, FrameResult f, int generation, int outLong = 256)
        {
            CaptureFormats.Size(f.Format, RenderLong, out int rw, out int rh);
            CaptureFormats.Size(f.Format, outLong, out int ow, out int oh);
            Vector3 pos = cam.transform.position;
            Quaternion rot = cam.transform.rotation;
            float fov = cam.fieldOfView;
            RenderTexture prevTarget = cam.targetTexture, prevActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(rw, rh, 24);
            rt.antiAliasing = 8;
            Texture2D tex;
            try
            {
                cam.transform.position = new Vector3(f.Position.X, f.Position.Y, f.Position.Z);
                cam.transform.rotation = new Quaternion(f.Rotation.X, f.Rotation.Y, f.Rotation.Z, f.Rotation.W);
                cam.fieldOfView = f.VFov;
                cam.aspect = rw / (float)rh;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(rw, rh, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0, false);
                tex.Apply();
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                cam.transform.position = pos;
                cam.transform.rotation = rot;
                cam.fieldOfView = fov;
                cam.ResetAspect();
            }
            var small = PoseDataService.ResizeTexture(tex, ow, oh); // destroys tex
            byte[] png = small.EncodeToPNG();
            Object.Destroy(small);
            return generation > 0 ? CaptureMarker.Add(png, generation) : png;
        }
    }
}
#endif
