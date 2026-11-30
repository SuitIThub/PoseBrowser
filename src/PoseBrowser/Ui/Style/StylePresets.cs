namespace HS2SandboxPlugin.PoseBrowserNext.Style
{
    /// <summary>The three looks from spec §9. Accent is free; every size scales with the UI scale.</summary>
    public static class StylePresets
    {
        public static readonly Rgba DefaultAccent = Rgba.Hex("E0A040");

        public static StyleTokens Build(StylePreset preset, Rgba accent, float uiScale)
        {
            float s = uiScale <= 0f ? 1f : uiScale;
            var t = new StyleTokens { Preset = preset, Scale = s, Accent = accent };
            t.AccentText = accent.Luminance > 0.5f ? Rgba.Hex("15161A") : Rgba.Hex("FFFFFF");
            t.Danger = Rgba.Hex("E5484D");
            t.Shadow = new Rgba(0f, 0f, 0f, 0.35f);
            switch (preset)
            {
                case StylePreset.Glass:
                    t.WindowBg = Rgba.Hex("1E2433", 0.72f);
                    t.PanelBg = new Rgba(1f, 1f, 1f, 0.06f);
                    t.CardBg = new Rgba(1f, 1f, 1f, 0.09f);
                    t.CardBgHover = new Rgba(1f, 1f, 1f, 0.15f);
                    t.FieldBg = new Rgba(1f, 1f, 1f, 0.08f);
                    t.Border = new Rgba(1f, 1f, 1f, 0.12f);
                    t.Text = Rgba.Hex("EEF1F7");
                    t.TextDim = Rgba.Hex("AEB6C6");
                    t.Placeholder = new Rgba(1f, 1f, 1f, 0.05f);
                    t.PanelAlpha = 0.78f;
                    t.SelectionGlow = true;
                    Sizes(t, s, window: 16, panel: 14, card: 12, chip: 12, border: 1);
                    break;
                case StylePreset.Gallery:
                    t.WindowBg = Rgba.Hex("111214");
                    t.PanelBg = Rgba.Hex("16171A");
                    t.CardBg = Rgba.Hex("1D1D20");
                    t.CardBgHover = Rgba.Hex("26262A");
                    t.FieldBg = Rgba.Hex("1A1B1E");
                    t.Border = Rgba.Hex("2A2B2F");
                    t.Text = Rgba.Hex("E9E9EA");
                    t.TextDim = Rgba.Hex("8E8E93");
                    t.Placeholder = Rgba.Hex("1A1A1D");
                    t.CaptionOverlay = true;
                    Sizes(t, s, window: 4, panel: 3, card: 3, chip: 3, border: 1);
                    break;
                default:
                    t.WindowBg = Rgba.Hex("1B1D22");
                    t.PanelBg = Rgba.Hex("22252B");
                    t.CardBg = Rgba.Hex("2A2E36");
                    t.CardBgHover = Rgba.Hex("333844");
                    t.FieldBg = Rgba.Hex("262A31");
                    t.Border = Rgba.Hex("2F333B");
                    t.Text = Rgba.Hex("D8DBE2");
                    t.TextDim = Rgba.Hex("8A92A0");
                    t.Placeholder = Rgba.Hex("24272D");
                    Sizes(t, s, window: 12, panel: 10, card: 8, chip: 10, border: 1);
                    break;
            }
            t.Selection = accent;
            return t;
        }

        private static void Sizes(StyleTokens t, float s, float window, float panel, float card, float chip, float border)
        {
            t.RadiusWindow = window * s;
            t.RadiusPanel = panel * s;
            t.RadiusCard = card * s;
            t.RadiusChip = chip * s;
            t.BorderWidth = border * s;
            t.Gap = 6f * s;
            t.Pad = 8f * s;
            t.RowH = 24f * s;
            t.HeaderH = 34f * s;
            t.FontSize = 12f * s;
            t.FontSizeSmall = 10f * s;
            t.FontSizeTitle = 13f * s;
        }
    }
}
