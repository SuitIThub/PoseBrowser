using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class CaptureColorTests
    {
        [Fact]
        public void GhostAlpha_caps_at_half()
        {
            Assert.Equal(0.5f, CaptureColors.GhostAlpha(1f));
            Assert.Equal(0.3f, CaptureColors.GhostAlpha(0.3f));
            Assert.Equal(0f, CaptureColors.GhostAlpha(0f));
        }
    }
}
