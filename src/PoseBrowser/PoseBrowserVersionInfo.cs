namespace HS2SandboxPlugin
{
    /// <summary>
    /// Pose Browser version per game (block picked by the game's define: KKS, KK, HS2, else AI).
    /// The build reads these lines for the DLL's file/assembly version (see Directory.Build.props).
    /// </summary>
    public static class PoseBrowserVersionInfo
    {
#if KKS
        public const string Version = "6.0.0";
        public const string StandaloneDllAssetName = "KKSSandbox.PoseBrowser.dll";
        public const string VersionsJsonVersionKey = "poseBrowserKks";
        public const string VersionsJsonDownloadKey = "poseBrowserKksDownload";
        public const string UpdateCheckUserAgent = "KKSSandbox-PoseBrowser-UpdateCheck";
#elif KK
        public const string Version = "6.0.0";
        public const string StandaloneDllAssetName = "KKSandbox.PoseBrowser.dll";
        public const string VersionsJsonVersionKey = "poseBrowserKk";
        public const string VersionsJsonDownloadKey = "poseBrowserKkDownload";
        public const string UpdateCheckUserAgent = "KKSandbox-PoseBrowser-UpdateCheck";
#elif HS2
        public const string Version = "6.0.0";
        public const string StandaloneDllAssetName = "HS2Sandbox.PoseBrowser.dll";
        public const string VersionsJsonVersionKey = "poseBrowser";
        public const string VersionsJsonDownloadKey = "poseBrowserDownload";
        public const string UpdateCheckUserAgent = "HS2Sandbox-PoseBrowser-UpdateCheck";
#else
        public const string Version = "6.0.0";
        public const string StandaloneDllAssetName = "AISandbox.PoseBrowser.dll";
        public const string VersionsJsonVersionKey = "poseBrowserAi";
        public const string VersionsJsonDownloadKey = "poseBrowserAiDownload";
        public const string UpdateCheckUserAgent = "AISandbox-PoseBrowser-UpdateCheck";
#endif

        public const string GitHubRepo = "SuitIThub/PoseBrowser";
        public const string VersionsJsonUrl =
            "https://raw.githubusercontent.com/SuitIThub/PoseBrowser/main/versions.json";
        public const string GitHubReleasesApiUrl =
            "https://api.github.com/repos/SuitIThub/PoseBrowser/releases?per_page=25";
        public const string AllInOneDllAssetName = "HS2SandboxPlugin.dll";
        public const string LatestReleasePageUrl = "https://github.com/SuitIThub/PoseBrowser/releases/latest";
    }
}
