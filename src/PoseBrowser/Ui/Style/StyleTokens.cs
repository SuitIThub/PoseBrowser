using System;

namespace HS2SandboxPlugin.PoseBrowserNext.Style
{
    /// <summary>Engine-free colour (converted to UnityEngine.Color in the Ui layer).</summary>
    public readonly struct Rgba : IEquatable<Rgba>
    {
        public readonly float R, G, B, A;

        public Rgba(float r, float g, float b, float a = 1f)
        {
            R = r; G = g; B = b; A = a;
        }

        public static Rgba Hex(string hex, float a = 1f)
        {
            hex = hex.TrimStart('#');
            int v = Convert.ToInt32(hex, 16);
            return new Rgba(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, a);
        }

        public Rgba WithAlpha(float a) => new Rgba(R, G, B, a);

        public Rgba Lerp(Rgba o, float t) =>
            new Rgba(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t, A + (o.A - A) * t);

        /// <summary>Relative luminance (sRGB approximation).</summary>
        public float Luminance => 0.2126f * R + 0.7152f * G + 0.0722f * B;

        public string ToHex() =>
            ((int)Math.Round(R * 255)).ToString("X2") + ((int)Math.Round(G * 255)).ToString("X2") + ((int)Math.Round(B * 255)).ToString("X2");

        public bool Equals(Rgba o) => R == o.R && G == o.G && B == o.B && A == o.A;
        public override bool Equals(object? obj) => obj is Rgba o && Equals(o);
        public override int GetHashCode() => (R, G, B, A).GetHashCode();
        public static bool operator ==(Rgba a, Rgba b) => a.Equals(b);
        public static bool operator !=(Rgba a, Rgba b) => !a.Equals(b);
        public override string ToString() => "#" + ToHex();
    }

    public enum StylePreset
    {
        Graphite,
        Glass,
        Gallery
    }

    /// <summary>Every colour, radius and spacing the UI uses. Built by <see cref="StylePresets"/>.</summary>
    public sealed class StyleTokens
    {
        public StylePreset Preset;
        public float Scale = 1f;

        public Rgba WindowBg, PanelBg, CardBg, CardBgHover, FieldBg, Border, Text, TextDim, Accent, AccentText,
            Danger, Selection, Placeholder, Shadow;

        public float RadiusWindow, RadiusPanel, RadiusCard, RadiusChip, BorderWidth, Gap, Pad;
        public float RowH, HeaderH, FontSize, FontSizeSmall, FontSizeTitle;

        /// <summary>Opacity applied to window/panel backgrounds (Glass &lt; 1).</summary>
        public float PanelAlpha = 1f;

        /// <summary>Pose names drawn over the image instead of below it.</summary>
        public bool CaptionOverlay;

        /// <summary>Selected cards get an outer glow instead of a plain outline.</summary>
        public bool SelectionGlow;
    }
}
