namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Scan-worker hook for <see cref="LibraryIndex.FeatureExtractor"/>. Returns null until the reference
    /// skeleton exists (plan Task 4).</summary>
    public static class PoseFeatureExtractor
    {
        public static PoseFeatures? Extract(PoseData data, int sex) => null;
    }
}
