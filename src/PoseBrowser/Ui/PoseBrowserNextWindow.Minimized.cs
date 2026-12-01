using HS2SandboxPlugin.PoseBrowserNext.Model.Ui;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Minimized state (polish spec §2/§3): only the floating mannequin logo is drawn. Click restores, drag moves
    /// it, hovering opens a radial menu with the quick actions.</summary>
    public sealed partial class PoseBrowserNextWindow
    {
        private Texture2D? _logo;
        private bool _logoLoaded;
        private bool _logoPress, _logoDragging;
        private Vector2 _logoPressMouse, _logoPressPos;
        private float _ringOpenUntil;

        private static readonly string[] RingIcons = { "maximize-2", "camera", "chevron-right", "redo-2", "shuffle", "undo-2", "chevron-left", "star" };
        private static readonly string[] RingLabels =
        {
            "Restore window", "Smart capture this pose", "Next pose", "Redo", "Random pose", "Undo", "Previous pose", "Favourite"
        };

        internal bool Minimized => C.Options.Minimized;

        internal void SetMinimized(bool minimized)
        {
            var o = C.Options;
            if (o.Minimized == minimized) return;
            if (minimized)
            {
                Menus.Close();
                Dialogs?.Close();
                SaveRect();
                if (o.LogoX < 0 || o.LogoY < 0)
                {
                    o.LogoX = windowRect.x;
                    o.LogoY = windowRect.y;
                }
            }
            o.Minimized = minimized;
            _logoPress = _logoDragging = false;
            _ringOpenUntil = 0f;
            C.SaveOptions();
        }

        private Rect LogoRect()
        {
            float s = Kit.S(56);
            var p = RadialLayout.ClampToScreen(C.Options.LogoX, C.Options.LogoY, s, s, Screen.width, Screen.height);
            return new Rect(p.X, p.Y, s, s);
        }

        private void DrawMinimized()
        {
            if (!_logoLoaded)
            {
                _logoLoaded = true;
                try { _logo = ToolbarIconLoader.LoadPng("pose-logo.png"); }
                catch (System.Exception) { _logo = null; }
            }
            Event e = Event.current;
            Rect lr = LogoRect();
            float btn = Kit.S(36), radius = Kit.S(68);
            var c = RadialLayout.RingCentre(lr.center.x, lr.center.y, radius, btn * 0.5f, Screen.width, Screen.height);
            var centre = new Vector2(c.X, c.Y);
            Vector2 m = e.mousePosition;
            bool overLogo = lr.Contains(m);
            bool ringWasOpen = Time.realtimeSinceStartup < _ringOpenUntil;
            bool overRing = ringWasOpen && (m - centre).magnitude <= radius + btn * 0.7f;
            if (!_logoDragging && (overLogo || overRing)) _ringOpenUntil = Time.realtimeSinceStartup + 0.35f;
            bool ringOpen = !_logoDragging && Time.realtimeSinceStartup < _ringOpenUntil;

            // ---- radial menu
            int hover = -1;
            if (ringOpen)
            {
                var pos = RadialLayout.Positions(RingIcons.Length, radius, -90f);
                if (e.type == EventType.Repaint)
                    Gfx.Rect(new Rect(centre.x - radius - btn * 0.7f, centre.y - radius - btn * 0.7f, (radius + btn * 0.7f) * 2, (radius + btn * 0.7f) * 2),
                        Kit.Shadow * new Color(1, 1, 1, 0.35f), radius + btn * 0.7f);
                for (int i = 0; i < pos.Length; i++)
                {
                    var br = new Rect(centre.x + pos[i].X - btn * 0.5f, centre.y + pos[i].Y - btn * 0.5f, btn, btn);
                    bool h = br.Contains(m);
                    if (h) hover = i;
                    if (e.type == EventType.Repaint)
                    {
                        Gfx.Rect(br, h ? Kit.Accent : Kit.PanelBg * new Color(1, 1, 1, 0.95f), btn * 0.5f);
                        Gfx.Outline(br, Kit.Border, btn * 0.5f, 1f);
                        float s = btn * 0.5f;
                        Icons.Draw(new Rect(br.center.x - s * 0.5f, br.center.y - s * 0.5f, s, s), RingIcons[i], h ? Kit.AccentText : Kit.Text);
                    }
                    if (h && e.type == EventType.MouseDown && e.button == 0)
                    {
                        e.Use();
                        RadialAction(i);
                        return;
                    }
                }
                if (hover >= 0)
                {
                    var lab = new Rect(centre.x - Kit.S(90), centre.y + radius + btn * 0.75f, Kit.S(180), Kit.S(22));
                    if (e.type == EventType.Repaint) Gfx.Rect(lab, Kit.PanelBg * new Color(1, 1, 1, 0.92f), Kit.S(6));
                    Widgets.Label(lab, "  " + RingLabels[hover], small: true);
                }
                IMGUIUtils.EatInputInRect(new Rect(centre.x - radius - btn, centre.y - radius - btn, (radius + btn) * 2, (radius + btn) * 2));
            }

            // ---- the logo: accent disc + mannequin
            if (e.type == EventType.Repaint)
            {
                Gfx.Rect(new Rect(lr.x + Kit.S(1), lr.y + Kit.S(3), lr.width, lr.height), Kit.Shadow * new Color(1, 1, 1, 0.5f), lr.width * 0.5f);
                Gfx.Rect(lr, Kit.Accent * new Color(1, 1, 1, overLogo ? 0.95f : 0.85f), lr.width * 0.5f);
                Rect gr = new Rect(lr.x + lr.width * 0.16f, lr.y + lr.height * 0.14f, lr.width * 0.68f, lr.height * 0.72f);
                if (_logo != null) Gfx.Texture(gr, _logo, 0f, new Color(1, 1, 1, 0.92f));
                else Icons.Draw(gr, "user", Kit.AccentText);
            }

            // click restores, drag moves
            if (e.type == EventType.MouseDown && e.button == 0 && overLogo)
            {
                _logoPress = true;
                _logoDragging = false;
                _logoPressMouse = m;
                _logoPressPos = new Vector2(lr.x, lr.y);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _logoPress)
            {
                Vector2 d = m - _logoPressMouse;
                if (_logoDragging || RadialLayout.IsDrag(d.x, d.y, Kit.S(4)))
                {
                    _logoDragging = true;
                    var p = RadialLayout.ClampToScreen(_logoPressPos.x + d.x, _logoPressPos.y + d.y, lr.width, lr.height, Screen.width, Screen.height);
                    C.Options.LogoX = p.X;
                    C.Options.LogoY = p.Y;
                }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && _logoPress)
            {
                bool wasDrag = _logoDragging;
                _logoPress = _logoDragging = false;
                e.Use();
                if (wasDrag) C.SaveOptions();
                else SetMinimized(false);
            }
            IMGUIUtils.EatInputInRect(lr);
            Tooltip.DrawActive(new Rect(0, 0, Screen.width, Screen.height));
        }

        private void RadialAction(int i)
        {
            switch (i)
            {
                case 0: SetMinimized(false); break;
                case 1: C.CaptureCurrentPose(); break;
                case 2: _gallery.Step(1); break;
                case 3: C.Redo(); break;
                case 4: _gallery.StepRandom(); break;
                case 5: C.Undo(); break;
                case 6: _gallery.Step(-1); break;
                case 7: C.ToggleFavoriteCurrent(); break;
            }
        }
    }
}
