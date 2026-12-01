using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class NextOptionsMinimizeTests
    {
        [Fact]
        public void Minimized_state_and_logo_position_roundtrip()
        {
            var o = new NextOptions { Minimized = true, LogoX = 123.5f, LogoY = 456f };
            var b = NextOptions.FromJson(o.ToJson());
            Assert.True(b.Minimized);
            Assert.Equal(123.5f, b.LogoX);
            Assert.Equal(456f, b.LogoY);
        }

        [Fact]
        public void Old_options_file_means_not_minimized_and_no_logo_position()
        {
            var b = NextOptions.FromJson("{\"version\":1,\"preset\":1}");
            Assert.False(b.Minimized);
            Assert.True(b.LogoX < 0 && b.LogoY < 0);
        }
    }
}
