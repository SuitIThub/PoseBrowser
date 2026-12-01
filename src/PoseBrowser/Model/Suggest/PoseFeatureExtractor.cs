namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Scan-worker hook for <see cref="LibraryIndex.FeatureExtractor"/>.</summary>
    public static class PoseFeatureExtractor
    {
        /// <summary>Bump when skeleton data, key mapping or feature formulas change (invalidates cached features).</summary>
        public const int Version = 2;

        public static PoseFeatures? Extract(PoseData data, int sex) => PoseFeatures.Compute(data, sex);
    }
}
