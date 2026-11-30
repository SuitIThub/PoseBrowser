using System.Globalization;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Inline HSV colour picker (saturation/value square, hue bar, hex field). Used for the accent colour.
    /// Height = width * 0.62 + one row.</summary>
    internal static class ColorPicker
    {
        private static Texture2D? _sv, _hue;
        private static float _svHue = -1f;
        private static readonly int PickHash = "pb_colorpick".GetHashCode();
        private static string? _hexId, _hexText;

        public static float HeightFor(float width) => width * 0.62f + Kit.S(30);

        public static bool Draw(Rect r, string id, ref Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            bool changed = false;
            float hueW = Kit.S(16);
            float sqH = r.width * 0.62f;
            Rect sq = new Rect(r.x, r.y, r.width - hueW - Kit.S(8), sqH);
            Rect hueBar = new Rect(sq.xMax + Kit.S(8), r.y, hueW, sqH);
            EnsureTextures(h);

            int sqId = GUIUtility.GetControlID(PickHash, FocusType.Passive, sq);
            int hueId = GUIUtility.GetControlID(PickHash, FocusType.Passive, hueBar);
            Event e = Event.current;
            if (Track(sqId, sq, e, out Vector2 p))
            {
                s = Mathf.Clamp01((p.x - sq.x) / sq.width);
                v = 1f - Mathf.Clamp01((p.y - sq.y) / sq.height);
                changed = true;
            }
            if (Track(hueId, hueBar, e, out Vector2 q))
            {
                h = 1f - Mathf.Clamp01((q.y - hueBar.y) / hueBar.height);
                changed = true;
            }
            if (e.type == EventType.Repaint)
            {
                GUI.DrawTexture(sq, _sv);
                GUI.DrawTexture(hueBar, _hue);
                Vector2 dot = new Vector2(sq.x + s * sq.width, sq.y + (1f - v) * sq.height);
                float d = Kit.S(10);
                Ui.Draw.Outline(new Rect(dot.x - d * 0.5f, dot.y - d * 0.5f, d, d), Color.white, d * 0.5f, Kit.S(2));
                float hy = hueBar.y + (1f - h) * hueBar.height;
                Ui.Draw.Rect(new Rect(hueBar.x - Kit.S(2), hy - Kit.S(1.5f), hueBar.width + Kit.S(4), Kit.S(3)), Color.white, Kit.S(1));
            }

            Rect row = new Rect(r.x, r.y + sqH + Kit.S(6), r.width, Kit.S(24));
            Rect swatch = new Rect(row.x, row.y, Kit.S(24), row.height);
            Ui.Draw.Rect(swatch, new Color(c.r, c.g, c.b, 1f), Kit.T.RadiusChip);
            string fieldId = "pb_hex_" + id;
            bool focused = GUI.GetNameOfFocusedControl() == fieldId;
            string shown = focused && _hexId == id && _hexText != null ? _hexText : ColorUtility.ToHtmlStringRGB(c);
            string next = Widgets.TextField(new Rect(swatch.xMax + Kit.S(6), row.y, row.width - swatch.width - Kit.S(6), row.height), fieldId, shown);
            if (focused)
            {
                _hexId = id;
                _hexText = next;
                if (next.Length == 6 && ColorUtility.TryParseHtmlString("#" + next, out Color parsed) && next != ColorUtility.ToHtmlStringRGB(c))
                {
                    c = parsed;
                    return true;
                }
            }
            else if (_hexId == id)
            {
                _hexId = null;
                _hexText = null;
            }

            if (changed)
            {
                Color n = Color.HSVToRGB(h, s, v);
                n.a = c.a;
                c = n;
            }
            return changed;
        }

        private static bool Track(int id, Rect r, Event e, out Vector2 p)
        {
            p = e.mousePosition;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && r.Contains(p) && !Menus.BlocksPointer())
                    {
                        GUIUtility.hotControl = id;
                        e.Use();
                        return true;
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        e.Use();
                        return true;
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
            }
            return false;
        }

        private static void EnsureTextures(float hue)
        {
            const int n = 48;
            if (_hue == null)
            {
                _hue = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < 64; y++) _hue.SetPixel(0, y, Color.HSVToRGB(y / 63f, 1f, 1f));
                _hue.Apply(false, false);
            }
            if (_sv == null)
                _sv = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            if (Mathf.Abs(_svHue - hue) < 0.002f) return;
            _svHue = hue;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    _sv.SetPixel(x, y, Color.HSVToRGB(hue, x / (n - 1f), y / (n - 1f)));
            _sv.Apply(false, false);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c).ToString(CultureInfo.InvariantCulture);
    }
}
