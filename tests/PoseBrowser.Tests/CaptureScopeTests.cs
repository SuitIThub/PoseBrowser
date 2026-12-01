using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class CaptureScopeTests
    {
        private static readonly int[] View = { 4, 7, 9, 12 };
        private static IReadOnlyList<int> Members(string g) => g == "g" ? new[] { 9, 12 } : new int[0];

        [Fact]
        public void Nothing_selected_means_whole_view() =>
            Assert.Equal(View, CaptureScope.Resolve(View, new HashSet<int>(), new HashSet<string>(), Members));

        [Fact]
        public void Selected_poses_in_view_order() =>
            Assert.Equal(new[] { 4, 12 }, CaptureScope.Resolve(View, new HashSet<int> { 12, 4 }, new HashSet<string>(), Members));

        [Fact]
        public void Selection_outside_view_is_ignored() =>
            Assert.Equal(new[] { 7 }, CaptureScope.Resolve(View, new HashSet<int> { 7, 99 }, new HashSet<string>(), Members));

        [Fact]
        public void Only_outside_selection_falls_back_to_view() =>
            Assert.Equal(View, CaptureScope.Resolve(View, new HashSet<int> { 99 }, new HashSet<string>(), Members));

        [Fact]
        public void Selected_group_adds_its_members_in_view() =>
            Assert.Equal(new[] { 4, 9, 12 }, CaptureScope.Resolve(View, new HashSet<int> { 4 }, new HashSet<string> { "g" }, Members));
    }
}
