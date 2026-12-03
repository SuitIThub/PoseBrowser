#if HS2 || AI
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Renders the main camera once from the solved frame into a texture of the target format (spec §6).
    /// The transform is changed only for this render and put back right after, so CameraControl never sees it.</summary>
    internal static class CameraShot
    {
        private const int MinRenderLong = 1024, MaxRenderLong = 2048;

        /// <param name="generation">Mark generation; 0 = no mark (preview).</param>
        /// <param name="outLong">Long side of the saved image; rendered at least twice as large and scaled down.</param>
        public static byte[] Render(Camera cam, FrameResult f, int generation, int outLong = 512)
        {
            int renderLong = Mathf.Clamp(outLong * 2, MinRenderLong, MaxRenderLong);
            CaptureFormats.Size(f.Format, renderLong, out int rw, out int rh);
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
            var small = Downscale(tex, ow, oh);
            byte[] png = small.EncodeToPNG();
            Object.Destroy(small);
            return generation > 0 ? CaptureMarker.Add(png, generation) : png;
        }

        /// <summary>Scales down in halving steps: one bilinear blit only reads 2×2 source pixels, so a single jump
        /// by more than 2× skips pixels and aliases. Destroys <paramref name="tex"/>.</summary>
        private static Texture2D Downscale(Texture2D tex, int w, int h)
        {
            while (tex.width / 2 >= w && tex.height / 2 >= h)
                tex = PoseDataService.ResizeTexture(tex, tex.width / 2, tex.height / 2);
            return PoseDataService.ResizeTexture(tex, w, h);
        }
    }
}
#endif
