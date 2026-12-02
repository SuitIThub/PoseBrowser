using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Plugins;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class PluginsTabModelTests
    {
        [Theory]
        [InlineData(0, true, HeelzMode.Auto)]
        [InlineData(1, true, HeelzMode.Auto)]   // a rule switched it off; still following the rules
        [InlineData(2, true, HeelzMode.Auto)]
        [InlineData(2, false, HeelzMode.On)]
        [InlineData(1, false, HeelzMode.Off)]
        [InlineData(0, false, HeelzMode.Auto)]  // legacy: auto off without a pin
        public void Mode_from_override_and_auto(int overrideValue, bool auto, HeelzMode expected)
        {
            Assert.Equal(expected, HeelzModes.FromState(overrideValue, auto));
        }

        [Theory]
        [InlineData(HeelzMode.Auto, 0, true)]
        [InlineData(HeelzMode.On, 2, false)]
        [InlineData(HeelzMode.Off, 1, false)]
        public void Mode_to_override_and_auto(HeelzMode mode, int overrideValue, bool auto)
        {
            var (ov, au) = HeelzModes.ToState(mode);
            Assert.Equal(overrideValue, ov);
            Assert.Equal(auto, au);
        }

        [Fact]
        public void Radial_toggle_switches_off_when_any_character_wears_heels()
        {
            Assert.Equal(HeelzMode.Off, HeelzModes.ToggleTarget(new[] { false, true }));
            Assert.Equal(HeelzMode.On, HeelzModes.ToggleTarget(new[] { false, false }));
            Assert.Equal(HeelzMode.On, HeelzModes.ToggleTarget(new bool[0]));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(2, 1)] // old Stash tab -> History
        [InlineData(3, 2)] // Items
        [InlineData(4, 3)] // Chars
        [InlineData(9, 0)]
        public void Old_tab_index_is_migrated(int oldTab, int newTab)
        {
            Assert.Equal(newTab, InspectorTabs.Migrate(oldTab));
        }

        [Fact]
        public void Options_without_tab_layout_version_migrate_the_saved_tab_once()
        {
            Assert.Equal(2, NextOptions.FromJson("{\"version\":1,\"inspectorTab\":3}").InspectorTab);
            var o = new NextOptions { InspectorTab = 3 };
            Assert.Equal(3, NextOptions.FromJson(o.ToJson()).InspectorTab);
            Assert.Equal(InspectorTabs.Plugins, NextOptions.FromJson(new NextOptions { InspectorTab = InspectorTabs.Plugins }.ToJson()).InspectorTab);
        }
    }
}
