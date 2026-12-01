namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Scan-worker hook for <see cref="LibraryIndex.FeatureExtractor"/>.</summary>
    public static class PoseFeatureExtractor
    {
        public static PoseFeatures? Extract(PoseData data, int sex) => PoseFeatures.Compute(data, sex);
    }
}
