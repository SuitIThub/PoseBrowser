using System;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    public static class CaptureColors
    {
        /// <summary>Partners in member thumbnails are drawn as see-through silhouettes: at most 50 % opaque.</summary>
        public const float MaxGhostAlpha = 0.5f;

        public static float GhostAlpha(float alpha) => Math.Max(0f, Math.Min(alpha, MaxGhostAlpha));
    }
}
