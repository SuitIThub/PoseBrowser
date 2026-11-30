using HS2SandboxPlugin.PoseBrowserNext.Style;
using Xunit;

namespace PoseBrowser.Tests
{
    public class StylePresetsTests
    {
        private static readonly Rgba Accent = new Rgba(0.2f, 0.6f, 0.9f, 1f);

        [Fact]
        public void Graphite_uses_given_accent()
        {
            var t = StylePresets.Build(StylePreset.Graphite, Accent, 1f);
            Assert.Equal(Accent, t.Accent);
        }

        [Fact]
        public void Glass_panels_are_translucent()
        {
            Assert.True(StylePresets.Build(StylePreset.Glass, Accent, 1f).PanelAlpha < 1f);
            Assert.Equal(1f, StylePresets.Build(StylePreset.Graphite, Accent, 1f).PanelAlpha);
        }

        [Fact]
        public void Gallery_uses_caption_overlay()
        {
            Assert.True(StylePresets.Build(StylePreset.Gallery, Accent, 1f).CaptionOverlay);
            Assert.False(StylePresets.Build(StylePreset.Graphite, Accent, 1f).CaptionOverlay);
            Assert.False(StylePresets.Build(StylePreset.Glass, Accent, 1f).CaptionOverlay);
        }

        [Theory]
        [InlineData(StylePreset.Graphite)]
        [InlineData(StylePreset.Glass)]
        [InlineData(StylePreset.Gallery)]
        public void Radii_scale_with_ui_scale(StylePreset p)
        {
            var a = StylePresets.Build(p, Accent, 1f);
            var b = StylePresets.Build(p, Accent, 2f);
            Assert.Equal(a.RadiusCard * 2f, b.RadiusCard, 3);
            Assert.Equal(a.Pad * 2f, b.Pad, 3);
        }

        [Fact]
        public void Accent_text_is_readable_on_accent()
        {
            // light accent -> dark text, dark accent -> light text
            Assert.True(StylePresets.Build(StylePreset.Graphite, new Rgba(1f, 0.85f, 0.4f, 1f), 1f).AccentText.R < 0.5f);
            Assert.True(StylePresets.Build(StylePreset.Graphite, new Rgba(0.1f, 0.1f, 0.4f, 1f), 1f).AccentText.R > 0.5f);
        }
    }
}
