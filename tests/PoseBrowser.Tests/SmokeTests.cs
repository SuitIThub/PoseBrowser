using HS2SandboxPlugin.PoseBrowserNext.Layout;
using Xunit;

namespace PoseBrowser.Tests
{
    public class SmokeTests
    {
        [Fact]
        public void Box_is_usable_in_tests()
        {
            Assert.Equal(10f, new Box(0, 0, 10, 5).W);
        }
    }
}
