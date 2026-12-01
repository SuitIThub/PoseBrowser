using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class RestorePlanTests
    {
        private static int At(RestoreStep s) => RestorePlan.Order().ToList().IndexOf(s);

        [Fact]
        public void MonoColour_off_before_poses() => Assert.True(At(RestoreStep.MonoColourOff) < At(RestoreStep.ApplySavedPoses));

        [Fact]
        public void Poses_before_transforms() => Assert.True(At(RestoreStep.ApplySavedPoses) < At(RestoreStep.RestoreTransforms));

        [Fact]
        public void Eyes_restored_after_poses() => Assert.True(At(RestoreStep.ApplySavedPoses) < At(RestoreStep.RestoreEyes));

        [Fact]
        public void Camera_last() => Assert.Equal(RestoreStep.RestoreCamera, RestorePlan.Order().Last());

        [Fact]
        public void Every_step_once()
        {
            var all = System.Enum.GetValues(typeof(RestoreStep)).Cast<RestoreStep>().OrderBy(x => x).ToArray();
            Assert.Equal(all, RestorePlan.Order().OrderBy(x => x).ToArray());
        }
    }
}
