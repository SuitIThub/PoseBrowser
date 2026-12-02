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
            "  Restore window", "  Smart capture this pose", "  Next pose", "  Redo", "  Random pose", "  Undo", "  Previous pose", "  Favourite"
        };
        private const string HeelzRingIcon = "footprints";
        private const string HeelzRingLabel = "  Heels on/off · right-click: Heelz";

        /// <summary>With Heelz installed the first slot switches heels instead of restoring (the logo itself restores).</summary>
        private bool HeelzSlot => C.HeelzAvailable;
        private string RingIcon(int i) => i == 0 && HeelzSlot ? HeelzRingIcon : RingIcons[i];
        private string RingLabel(int i) => i == 0 && HeelzSlot ? HeelzRingLabel : RingLabels[i];

        private RadialLayout.P[]? _ring;
        private float _ringKeyX = float.NaN, _ringKeyY, _ringKeyW, _ringKeyH, _ringKeyS, _ringReach;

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
            var centre = lr.center;
            if (_ring == null || lr.x != _ringKeyX || lr.y != _ringKeyY || Screen.width != _ringKeyW || Screen.height != _ringKeyH || btn != _ringKeyS)
            {
                _ring = RadialLayout.Ring(centre.x, centre.y, lr.width, RingIcons.Length, radius, btn, Screen.width, Screen.height);
                _ringKeyX = lr.x; _ringKeyY = lr.y; _ringKeyW = Screen.width; _ringKeyH = Screen.height; _ringKeyS = btn;
                _ringReach = 0f;
                foreach (var q in _ring) _ringReach = Mathf.Max(_ringReach, (new Vector2(q.X, q.Y) - centre).magnitude);
            }
            Vector2 m = e.mousePosition;
            bool overLogo = lr.Contains(m);
            bool ringWasOpen = Time.realtimeSinceStartup < _ringOpenUntil;
            bool overRing = ringWasOpen && (m - centre).magnitude <= _ringReach + btn * 0.7f;
            if (!_logoPress && (overLogo || overRing)) _ringOpenUntil = Time.realtimeSinceStartup + 0.35f;

            // a press whose MouseUp went to another window must not stay stuck: the next click elsewhere clears it.
            // (Input.GetMouseButton can't be used here: EatInputInRect calls Input.ResetInputAxes, which reports the
            // button as released for the rest of the frame.)
            if (e.type == EventType.MouseDown && !overLogo) _logoPress = _logoDragging = false;

            // the logo's own input first (the ring must never swallow its drag / mouse-up)
            if (e.type == EventType.MouseDown && e.button == 0 && overLogo)
            {
                _logoPress = true;
                _logoDragging = false;
                _logoPressMouse = m;
                _logoPressPos = new Vector2(lr.x, lr.y);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && e.button == 0 && _logoPress)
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
            if (!Minimized) return; // restored by the click above
            bool ringOpen = !_logoPress && Time.realtimeSinceStartup < _ringOpenUntil;

            // ---- radial menu
            int hover = -1;
            if (ringOpen)
            {
                var pos = _ring!;
                for (int i = 0; i < pos.Length; i++)
                {
                    var br = new Rect(pos[i].X - btn * 0.5f, pos[i].Y - btn * 0.5f, btn, btn);
                    bool h = br.Contains(m);
                    if (e.type == EventType.Repaint)
                        Gfx.Rect(new Rect(br.x - Kit.S(3), br.y - Kit.S(1), br.width + Kit.S(6), br.height + Kit.S(6)), Kit.Shadow * new Color(1, 1, 1, 0.4f), btn * 0.6f);
                    if (h) hover = i;
                    if (e.type == EventType.Repaint)
                    {
                        Gfx.Rect(br, h ? Kit.Accent : Kit.PanelBg * new Color(1, 1, 1, 0.95f), btn * 0.5f);
                        Gfx.Outline(br, Kit.Border, btn * 0.5f, 1f);
                        float s = btn * 0.5f;
                        Icons.Draw(new Rect(br.center.x - s * 0.5f, br.center.y - s * 0.5f, s, s), RingIcon(i), h ? Kit.AccentText : Kit.Text);
                    }
                    if (h && e.type == EventType.MouseDown && e.button == 0)
                    {
                        e.Use();
                        RadialAction(i);
                        return;
                    }
                    if (h && e.type == EventType.MouseDown && e.button == 1 && i == 0 && HeelzSlot)
                    {
                        e.Use();
                        OpenPlugins(Inspector.CardHeelz);
                        return;
                    }
                    IMGUIUtils.EatInputInRect(br); // only the buttons themselves block Studio input
                }
                if (hover >= 0)
                {
                    var hp = pos[hover];
                    float lw = Kit.S(180), lh = Kit.S(22);
                    // label on the outer side of the ring, so it never covers the neighbouring buttons
                    bool above = hp.Y < lr.center.y - btn * 0.25f;
                    float below = hp.Y + btn * 0.6f, over = hp.Y - btn * 0.6f - lh;
                    float ly = above ? (over >= 0 ? over : below) : (below + lh <= Screen.height ? below : over);
                    var lab = new Rect(Mathf.Clamp(hp.X - lw * 0.5f, 0, Screen.width - lw), ly, lw, lh);
                    if (e.type == EventType.Repaint) Gfx.Rect(lab, Kit.PanelBg * new Color(1, 1, 1, 0.92f), Kit.S(6));
                    Widgets.Label(lab, RingLabel(hover), small: true);
                }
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

            IMGUIUtils.EatInputInRect(lr);
            Tooltip.DrawActive(new Rect(0, 0, Screen.width, Screen.height));
        }

        private void RadialAction(int i)
        {
            switch (i)
            {
                case 0:
                    if (HeelzSlot) C.ToggleHeelzSelected();
                    else SetMinimized(false);
                    break;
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
