using HS2SandboxPlugin.PoseBrowserNext.Model.Update;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class UpdateCheckModelTests
    {
        [Theory]
        [InlineData("6.0.1", "6.0.0", 1)]
        [InlineData("v6.1.0", "6.0.9", 1)]
        [InlineData("6.0.0", "6.0.0", 0)]
        [InlineData("v6.0", "6.0.0", 0)]
        [InlineData("5.9.9", "6.0.0", -1)]
        [InlineData("6.0.0-beta", "6.0.0", -1)]
        [InlineData("6.10.0", "6.9.0", 1)]
        [InlineData("garbage", "6.0.0", -1)]
        public void Versions_compare_numerically(string a, string b, int sign)
        {
            Assert.Equal(sign, System.Math.Sign(Semver.Compare(a, b)));
        }

        [Fact]
        public void Latest_release_json_gives_version_and_page()
        {
            const string json = "{\"url\":\"x\",\"html_url\":\"https://github.com/SuitIThub/PoseBrowser/releases/tag/v6.1.0\"," +
                                "\"tag_name\":\"v6.1.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.dll\"}]}";
            Assert.True(LatestRelease.TryParse(json, out var v, out var page));
            Assert.Equal("6.1.0", v);
            Assert.Equal("https://github.com/SuitIThub/PoseBrowser/releases/tag/v6.1.0", page);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{\"message\":\"API rate limit exceeded\"}")]
        [InlineData("{\"tag_name\":\"v7.0.0\",\"html_url\":\"https://github.com/x\",\"prerelease\":true}")]
        [InlineData("{\"tag_name\":\"v7.0.0\",\"html_url\":\"http://evil.example/x\"}")]
        public void Unusable_answers_are_ignored(string json)
        {
            Assert.False(LatestRelease.TryParse(json, out _, out _));
        }

        [Fact]
        public void Real_github_answer_is_understood()
        {
            string json = System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "Data", "latest-release.json"));
            Assert.True(LatestRelease.TryParse(json, out var v, out var page));
            Assert.Equal("6.0.0", v);
            Assert.StartsWith("https://github.com/SuitIThub/PoseBrowser/releases/tag/", page);
        }

        [Fact]
        public void Update_only_when_the_release_is_newer()
        {
            Assert.True(LatestRelease.IsUpdate("6.0.1", "6.0.0"));
            Assert.False(LatestRelease.IsUpdate("6.0.0", "6.0.0"));
            Assert.False(LatestRelease.IsUpdate("5.7.2", "6.0.0"));
        }
    }
}
