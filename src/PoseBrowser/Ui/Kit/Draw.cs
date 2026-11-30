using HS2SandboxPlugin.PoseBrowserNext.Layout;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Conversions between the engine-free model types and Unity, plus cheap draw primitives.
    /// Rounded rects use Unity's built-in border-radius DrawTexture (2018.3+): one draw call, no textures.</summary>
    internal static class Draw
    {
        public static Color C(this Rgba c) => new Color(c.R, c.G, c.B, c.A);
        public static Color C(this Rgba c, float alphaMul) => new Color(c.R, c.G, c.B, c.A * alphaMul);
        public static Rgba ToRgba(this Color c) => new Rgba(c.r, c.g, c.b, c.a);
        public static Rect R(this Box b) => new Rect(b.X, b.Y, b.W, b.H);
        public static Box B(this Rect r) => new Box(r.x, r.y, r.width, r.height);

        public static void Rect(Rect r, Color c, float radius)
        {
            if (Event.current.type != EventType.Repaint || c.a <= 0f || r.width <= 0f || r.height <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        public static void Outline(Rect r, Color c, float radius, float width)
        {
            if (Event.current.type != EventType.Repaint || c.a <= 0f || width <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        public static void Line(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint || c.a <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
        }

        public static void Texture(Rect r, Texture tex, float radius, Color tint)
        {
            if (Event.current.type != EventType.Repaint || tex == null) return;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleAndCrop, true, 0f, tint, 0f, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        public static void Text(Rect r, string s, GUIStyle st, Color c)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            Color prev = GUI.contentColor;
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            GUI.contentColor = prev;
        }
    }
}
