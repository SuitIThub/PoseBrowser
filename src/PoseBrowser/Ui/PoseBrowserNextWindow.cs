using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Layout;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>PoseBrowser Next window (spec §5): header, filter column · gallery · inspector. Rect-cut layout only,
    /// so nothing can push the window wider; side columns collapse automatically when space runs out.</summary>
    public sealed partial class PoseBrowserNextWindow : SubWindow
    {
        internal PoseBrowserController C = null!;
        internal ThumbnailCache Thumbs = new ThumbnailCache();
        private FilterColumn _filter = null!;
        private GalleryView _gallery = null!;
        private SuggestionReviewView _review = null!;

        /// <summary>The centre column shows the tag-suggestion review instead of the gallery.</summary>
        internal bool ReviewMode;

        /// <summary>The centre column shows the handbook.</summary>
        internal bool HelpMode;
        private HandbookView _help = null!;

        /// <summary>Opens the handbook at a page (see <see cref="Model.Help.HelpTopics"/>); restores a minimized window.</summary>
        internal void OpenHelp(string? pageId = null)
        {
            if (Minimized) SetMinimized(false);
            if (!isVisible) SetVisibleFromUi(true);
            Menus.Close();
            _help.Open(pageId);
            ReviewMode = false;
            HelpMode = true;
        }

        /// <summary>Shows the Plugins tab with one card open (restores a minimized or hidden window).</summary>
        internal void OpenPlugins(string card)
        {
            if (Minimized) SetMinimized(false);
            if (!isVisible) SetVisibleFromUi(true);
            Menus.Close();
            if (HelpMode) CloseHelp();
            ReviewMode = false;
            C.Options.RightCollapsed = false;
            C.Options.InspectorTab = Model.InspectorTabs.Plugins;
            _inspector.OpenCard(card);
            C.SaveOptions();
        }

        /// <summary>Heelz hotkey: open the Heelz card, or close the browser when it is already showing.</summary>
        internal void ToggleHeelzPanel()
        {
            bool showing = isVisible && !Minimized && !C.Options.RightCollapsed && C.Options.InspectorTab == Model.InspectorTabs.Plugins
                           && _inspector.IsCardOpen(Inspector.CardHeelz);
            if (showing) SetVisibleFromUi(false);
            else OpenPlugins(Inspector.CardHeelz);
        }

        internal void CloseHelp()
        {
            HelpMode = false;
            _help.Release();
        }

        /// <summary>Review mode on/off; turning it on leaves the handbook.</summary>
        internal void SetReviewMode(bool on)
        {
            ReviewMode = on;
            if (on && HelpMode) CloseHelp();
        }
        private Inspector _inspector = null!;
        internal Dialogs Dialogs = null!;
        private ManualCaptureOverlay? _manualOverlay;

        private float _hiddenSince = -1f;
        private bool _started;
        private readonly int _resizeId = "pb_next_resize".GetHashCode();
        private int _resizeEdges;
        private Vector2 _resizeStartMouse;
        private Rect _resizeStartRect;
        private int _splitDrag; // 1 = left splitter, 2 = right splitter
        private float _splitStartX, _splitStartW;
        private StyleTokens? _appliedTokens;
        private int _appliedPreset = -1;
        private string _appliedAccent = "";
        private float _appliedScale = -1f;

        // header overflow
        private readonly List<OverflowItem> _headerItems = new List<OverflowItem>();
        private readonly List<string> _headerTabKeys = new List<string>();

        protected override void Start()
        {
            base.Start();
            windowID = SandboxImguiWindowIds.PoseBrowser.Main;
            windowTitle = "Poses";
            C = new PoseBrowserController(this) { _thumbs = Thumbs };
            _filter = new FilterColumn(this);
            _gallery = new GalleryView(this);
            _review = new SuggestionReviewView(this);
            _help = new HandbookView(this);
            _inspector = new Inspector(this);
            Dialogs = new Dialogs(this);
            var o = C.Options;
            windowRect = new Rect(o.X, o.Y, o.W, o.H);
            ClampToScreen();
            PoseBrowserNextApi.Window = this;
            PoseBrowserExternalApi.ActiveInstance = C;
            _started = true;
            C.StartScan();
            Integration.UpdateCheck.Start(this);
        }

        protected override void OnVisibilityChanged(bool visible)
        {
            if (!visible)
            {
                _hiddenSince = Time.realtimeSinceStartup;
                if (HelpMode) CloseHelp();
                C?.EndManualCapture();
                if (C != null)
                {
                    SaveRect();
                    C.FlushSaves();
                }
                Menus.Close();
                Dialogs?.Close();
            }
            else
            {
                _hiddenSince = -1f;
                if (C != null && C.Options.Minimized) SetMinimized(false); // opening from the toolbar shows the window
                if (C != null && !C.Library.Scanning) C.StartScan();
            }
        }

        public bool IsVisible => isVisible;

        public override bool ShouldDrawWhileHidden => _inspector != null && _inspector.FloatingStashOpen;

        internal List<string> GetAllLibraryTagNames() => C?.AllKnownTags().ToList() ?? new List<string>();

        /// <summary>Per-frame work, called from the plugin's own <c>Update</c> (not a Unity message here): profilers such as
        /// the BepInEx Profiler only hook <c>Update</c> on the plugin class, so the Pose Browser's frame time shows up there.</summary>
        internal void Tick()
        {
            if (!_started) return;
            C.Tick(isVisible);
            if (isVisible)
            {
                Thumbs.TickMainThread();
                Hotkeys();
            }
            else if (_hiddenSince > 0 && Time.realtimeSinceStartup - _hiddenSince > 10f && Thumbs.LoadedCount > 0)
            {
                Thumbs.ReleaseAll();
            }
            if (GUIUtility.keyboardControl == 0 && Down(PoseBrowserConfig.HotkeyToggleVisible)) SetVisibleFromUi(!isVisible);
            if (PoseBrowserConfig.HotkeyToggleUndockedStash is { } hk && hk.Value.MainKey != KeyCode.None && hk.Value.IsDown())
                _inspector.ToggleFloatingStash();
#if HS2 || AI
            if (GUIUtility.keyboardControl == 0 && Down(HeelzControlService.HotkeyToggleHeelzControl)) ToggleHeelzPanel();
#endif
        }

        private void OnDestroy()
        {
            _help?.Release();
            if (_started) C.FlushSaves();
            if (PoseBrowserNextApi.Window == this) PoseBrowserNextApi.Window = null;
            if (_started && PoseBrowserExternalApi.ActiveInstance == C) PoseBrowserExternalApi.ActiveInstance = null;
        }

        private void Hotkeys()
        {
            if (GUIUtility.keyboardControl != 0) return;
            if (PoseBrowserConfig.HotkeyUndo is { } u && u.Value.MainKey != KeyCode.None && u.Value.IsDown()) C.Undo();
            if (PoseBrowserConfig.HotkeyRedo is { } r && r.Value.MainKey != KeyCode.None && r.Value.IsDown()) C.Redo();
            if (Down(PoseBrowserConfig.HotkeyNextPose)) _gallery.Step(1);
            if (Down(PoseBrowserConfig.HotkeyPrevPose)) _gallery.Step(-1);
            if (Down(PoseBrowserConfig.HotkeyNextBrowse)) _gallery.Step(1, apply: false);
            if (Down(PoseBrowserConfig.HotkeyPrevBrowse)) _gallery.Step(-1, apply: false);
            if (Down(PoseBrowserConfig.HotkeyToggleMinimize)) SetMinimized(!Minimized);
            if (Down(PoseBrowserConfig.HotkeyRandomPose)) _gallery.StepRandom();
            if (Down(PoseBrowserConfig.HotkeyToggleFavorite)) C.ToggleFavoriteCurrent();
            if (Down(PoseBrowserConfig.HotkeyCaptureCurrent)) C.CaptureCurrentPose();
            if (Down(PoseBrowserConfig.HotkeyApplySelected)) C.ApplySelectedPoses();
            if (Down(PoseBrowserConfig.HotkeyMirrorPose)) C.MirrorPose();
            if (Down(PoseBrowserConfig.HotkeyOpenCapture))
            {
                SetMinimized(false);
                Dialogs.ShowSmartCaptureStart();
            }
            if (Down(PoseBrowserConfig.HotkeyFocusSearch))
            {
                SetMinimized(false);
                _focusSearchPending = true;
            }
            if (Down(PoseBrowserConfig.HotkeyToggleReview) && C.SuggestionsEnabled)
            {
                SetMinimized(false);
                SetReviewMode(!ReviewMode);
            }
        }

        private bool _focusSearchPending;

        private static bool Down(BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut>? e) =>
            e != null && e.Value.MainKey != KeyCode.None && e.Value.IsDown();

        // ------------------------------------------------------------------ drawing

        public override void DrawWindow()
        {
            if (!_started) return;
            ApplyStyle();
            if (_inspector.FloatingStashOpen) _inspector.DrawFloatingStash();
            if (!isVisible) return;
            if (C.ManualCaptureActive)
            {
                // window and dialog step aside; the dialog comes back when the manual capture ends. The dialog is still
                // open (Menus.ModalOpen), so the overlay draws as the modal: otherwise every button ignores the pointer.
                bool modalDrawing = Menus.ModalDrawing;
                Menus.ModalDrawing = true;
                try { (_manualOverlay ??= new ManualCaptureOverlay(C)).Draw(); }
                finally { Menus.ModalDrawing = modalDrawing; }
                return;
            }
            if (C.SmartCaptureActive)
            {
                // the window steps aside so the scene is visible; only the progress panel is drawn
                DrawSmartProgress();
                return;
            }
            if (C.CaptureActive)
            {
                // the window steps aside so the capture frame sees the scene
                C.CaptureSession.DrawOverlay();
                return;
            }
            if (Minimized)
            {
                DrawMinimized();
                return;
            }
            HandleResize();
            windowRect = GUI.Window(windowID, windowRect, DrawContents, GUIContent.none, GUIStyle.none);
            IMGUIUtils.EatInputInRect(windowRect);
            Dialogs.DrawScreenLevel();
        }

        private void DrawSmartProgress()
        {
            float w = Kit.S(420), thumbH = Kit.S(96), rowH = Kit.T.RowH, pad = Kit.S(10);
            float h = pad + Kit.S(20) + Kit.S(6) + thumbH + Kit.S(8) + rowH + pad;
            var r = new Rect((Screen.width - w) / 2f, Screen.height - h - Kit.S(24), w, h);
            Gfx.Rect(r, Kit.PanelBg, Kit.S(8));
            Gfx.Outline(r, Kit.Border, Kit.S(8), 1f);
            float y = r.y + pad;
            Widgets.Label(new Rect(r.x + pad, y, w - 2 * pad, Kit.S(20)), C.SmartCapturePaused ? "Paused · " + C.SmartProgressText : C.SmartProgressText);
            y += Kit.S(26);
            var img = C.SmartLastImage;
            if (img != null && img.height > 0)
            {
                float iw = thumbH * img.width / img.height;
                Gfx.Texture(new Rect(r.x + (w - iw) / 2f, y, iw, thumbH), img, Kit.S(4), Color.white);
            }
            y += thumbH + Kit.S(8);
            float bw = Kit.S(110);
            Rect cancel = new Rect(r.xMax - pad - bw, y, bw, rowH);
            Rect pause = new Rect(cancel.x - bw - Kit.S(6), y, bw, rowH);
            if (Widgets.Button(pause, C.SmartCapturePaused ? "Resume" : "Pause", C.SmartCapturePaused ? "play" : "square"))
                C.PauseSmartCapture(!C.SmartCapturePaused);
            Event e = Event.current;
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (Widgets.Button(cancel, "Cancel", "x", ButtonKind.Ghost) || esc)
            {
                if (esc) e.Use();
                C.CancelSmartCapture();
            }
            IMGUIUtils.EatInputInRect(r);
        }

        private void ApplyStyle()
        {
            var o = C.Options;
            if (_appliedTokens != null && _appliedPreset == o.Preset && _appliedAccent == o.AccentHex && Mathf.Approximately(_appliedScale, o.UiScale)) return;
            _appliedPreset = o.Preset;
            _appliedAccent = o.AccentHex;
            _appliedScale = o.UiScale;
            Rgba accent;
            try { accent = Rgba.Hex(o.AccentHex); }
            catch (Exception) { accent = StylePresets.DefaultAccent; }
            _appliedTokens = StylePresets.Build((StylePreset)o.Preset, accent, o.UiScale);
            Kit.Apply(_appliedTokens);
            _gallery?.Invalidate();
        }

        private void DrawContents(int id)
        {
            Menus.CurrentWindow = windowID;
            var t = Kit.T;
            Rect all = new Rect(0, 0, windowRect.width, windowRect.height);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(new Rect(Kit.S(2), Kit.S(4), all.width, all.height), Kit.Shadow * new Color(1, 1, 1, 0.6f), t.RadiusWindow);
                Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusWindow);
                Gfx.Outline(all, Kit.Border, t.RadiusWindow, Mathf.Max(1f, t.BorderWidth));
            }
            if (_focusSearchPending && Event.current.type == EventType.Layout)
            {
                _focusSearchPending = false;
                GUI.FocusControl("pb_search");
            }
            Box rest = all.B();
            Box header = RectCut.CutTop(ref rest, t.HeaderH);
            DrawHeader(header.R());
            rest = RectCut.Inset(rest, t.Pad, 0);
            RectCut.CutBottom(ref rest, t.Pad);
            DrawBody(rest);
            DrawMessage(all);
            Dialogs.DrawWindowLevel(all);
            Menus.DrawActive(all);
            Tooltip.DrawActive(all);
            DrawResizeGrips(all);
            GUI.DragWindow(new Rect(0, 0, windowRect.width, t.HeaderH));
        }

        private void DrawHeader(Rect r)
        {
            var t = Kit.T;
            float h = t.HeaderH;
            float icon = Kit.S(24);
            float pad = t.Pad;
            Rect closeR = new Rect(r.xMax - pad - icon, r.center.y - icon * 0.5f, icon, icon);
            Rect moreR = new Rect(closeR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            Rect minR = new Rect(moreR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            Rect helpR = new Rect(minR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            if (Widgets.IconButton(closeR, "x", "Close")) SetVisibleFromUi(false);
            if (Widgets.IconButton(helpR, "circle-help", "Handbook", HelpMode))
            {
                if (HelpMode) CloseHelp();
                else OpenHelp(Model.Help.HelpTopics.Start);
            }
            if (Widgets.IconButton(minR, "minus", "Minimize to the floating logo")) SetMinimized(true);
            if (Widgets.IconButton(moreR, "ellipsis", "More", Menus.IsOpenFor("pb_main")))
                Menus.Toggle("pb_main", new Vector2(moreR.x, moreR.yMax + Kit.S(4)), Dialogs.MainMenuItems(overflow: _overflowMenuItems));
            float rightEdge = helpR.x;
            if (Integration.UpdateCheck.AvailableVersion is { } newVersion)
            {
                string label = "Update " + newVersion;
                float cw = Widgets.ChipWidth(label, null) + Kit.S(18);
                Rect chip = new Rect(helpR.x - Kit.S(6) - cw, r.center.y - Kit.S(11), cw, Kit.S(22));
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(chip, Kit.Hover(chip) ? Kit.Accent : Kit.Accent * new Color(1, 1, 1, 0.85f), chip.height * 0.5f);
                    Icons.Draw(new Rect(chip.x + Kit.S(7), chip.y + Kit.S(4), Kit.S(14), Kit.S(14)), "download", Kit.AccentText);
                    Gfx.Text(new Rect(chip.x + Kit.S(24), chip.y, chip.width - Kit.S(28), chip.height), label, Kit.Style(Kit.T.FontSizeSmall, true, TextAnchor.MiddleLeft), Kit.AccentText);
                }
                if (Kit.Hover(chip))
                    Tooltip.Set(chip, "Pose Browser " + newVersion + " is available (you have " + PoseBrowserVersionInfo.Version + ").\nClick: open the release page with the download.");
                if (Widgets.Clicked(chip)) Application.OpenURL(Integration.UpdateCheck.ReleasePage);
                rightEdge = chip.x;
            }

            Rect titleR = new Rect(r.x + pad, r.y, Kit.S(80), h);
            Icons.Draw(new Rect(titleR.x, r.center.y - Kit.S(9), Kit.S(18), Kit.S(18)), "images", Kit.Accent);
            Gfx.Text(new Rect(titleR.x + Kit.S(24), r.y, Kit.S(60), h), "Poses", Kit.Title, Kit.Text);

            // middle: character tabs (p1), mirror | undo/redo (p2), column toggles (p3) — overflow into the menu
            float x0 = titleR.x + Kit.S(84), x1 = rightEdge - Kit.S(6);
            _headerItems.Clear();
            _headerTabKeys.Clear();
            var tabs = CharacterTabs();
            float tabH = Kit.S(22);
            for (int i = 0; i < tabs.Count; i++)
            {
                _headerItems.Add(new OverflowItem("tab", Widgets.ChipWidth(tabs[i].Label, null) + Kit.S(6), 1));
                _headerTabKeys.Add(tabs[i].Name);
            }
            float sepW = Kit.S(9); // gap with a divider between the mirror button and undo
            _headerItems.Add(new OverflowItem("mirror", icon + sepW, 2));
            _headerItems.Add(new OverflowItem("undo", icon, 2));
            _headerItems.Add(new OverflowItem("redo", icon, 2));
            _headerItems.Add(new OverflowItem("left", icon, 3));
            _headerItems.Add(new OverflowItem("right", icon, 3));
            // the fit only changes with the width or the tab list: recompute then, not on every event
            float avail = Mathf.Max(0, x1 - x0);
            if (_fit == null || Mathf.Abs(avail - _fitW) > 0.5f || _fitTabsVersion != _tabsVersion || _fitScale != Kit.T.Scale)
            {
                _fit = OverflowRow.Fit(_headerItems, avail, Kit.S(4), 0f);
                _fitW = avail;
                _fitTabsVersion = _tabsVersion;
                _fitScale = Kit.T.Scale;
                _fitVisible.Clear();
                foreach (int v in _fit.Visible) _fitVisible.Add(v);
            }
            var fit = _fit;
            _overflowMenuItems.Clear();
            float x = x0;
            var visible = _fitVisible;
            // tabs left-aligned, icons right-aligned
            for (int i = 0; i < _headerItems.Count; i++)
            {
                if (!visible.Contains(i) || i >= tabs.Count) continue;
                var tb = tabs[i];
                Rect cr = new Rect(x, r.center.y - tabH * 0.5f, _headerItems[i].Width, tabH);
                bool active = C.Filters.ActiveKey == tb.Key;
                var state = active ? ChipState.Include : ChipState.Neutral;
                if (Widgets.Chip(cr, tb.Label, null, state, tb.Tip) != ChipClick.None)
                    C.ActivateCharacterFilter(tb.Key, tb.Name);
                x += cr.width + Kit.S(4);
            }
            float rx = x1;
            for (int i = _headerItems.Count - 1; i >= tabs.Count; i--)
            {
                if (!visible.Contains(i)) continue;
                if (_headerItems[i].Id == "mirror")
                {
                    rx -= sepW;
                    if (Event.current.type == EventType.Repaint)
                        Gfx.Line(new Rect(rx + sepW * 0.5f - Kit.S(1), r.center.y - icon * 0.35f, 1, icon * 0.7f), Kit.Border);
                }
                rx -= icon;
                Rect ir = new Rect(rx, r.center.y - icon * 0.5f, icon, icon);
                rx -= Kit.S(2);
                switch (_headerItems[i].Id)
                {
                    case "mirror":
                        if (Widgets.IconButton(ir, "flip-horizontal-2", "Mirror pose (selected characters): left and right swap", enabled: C.CanMirror)) C.MirrorPose();
                        break;
                    case "undo":
                        if (Widgets.IconButton(ir, "undo-2", "Undo pose change (selected characters)", enabled: C.CanUndo)) C.Undo();
                        break;
                    case "redo":
                        if (Widgets.IconButton(ir, "redo-2", "Redo pose change", enabled: C.CanRedo)) C.Redo();
                        break;
                    case "left":
                        if (Widgets.IconButton(ir, "panel-left", "Filter column", !C.Options.LeftCollapsed)) { C.Options.LeftCollapsed = !C.Options.LeftCollapsed; C.SaveOptions(); }
                        break;
                    case "right":
                        if (Widgets.IconButton(ir, "panel-right", "Inspector column", !C.Options.RightCollapsed)) { C.Options.RightCollapsed = !C.Options.RightCollapsed; C.SaveOptions(); }
                        break;
                }
            }
            foreach (int i in fit.Overflow)
            {
                if (i < tabs.Count)
                {
                    var tb = tabs[i];
                    _overflowMenuItems.Add(new MenuItem("Filter of " + tb.Name, "user", () => C.ActivateCharacterFilter(tb.Key, tb.Name)));
                    continue;
                }
                switch (_headerItems[i].Id)
                {
                    case "mirror": _overflowMenuItems.Add(new MenuItem("Mirror pose", "flip-horizontal-2", C.MirrorPose, C.CanMirror)); break;
                    case "undo": _overflowMenuItems.Add(new MenuItem("Undo", "undo-2", C.Undo, C.CanUndo)); break;
                    case "redo": _overflowMenuItems.Add(new MenuItem("Redo", "redo-2", C.Redo, C.CanRedo)); break;
                    case "left": _overflowMenuItems.Add(new MenuItem(C.Options.LeftCollapsed ? "Show filters" : "Hide filters", "panel-left", () => { C.Options.LeftCollapsed = !C.Options.LeftCollapsed; C.SaveOptions(); })); break;
                    case "right": _overflowMenuItems.Add(new MenuItem(C.Options.RightCollapsed ? "Show inspector" : "Hide inspector", "panel-right", () => { C.Options.RightCollapsed = !C.Options.RightCollapsed; C.SaveOptions(); })); break;
                }
            }
            if (Event.current.type == EventType.Repaint)
                Gfx.Line(new Rect(r.x, r.yMax - 1, r.width, 1), Kit.Border);
        }

        private readonly List<MenuItem> _overflowMenuItems = new List<MenuItem>();

        internal struct CharTab
        {
            public int Key;
            public string Name;
            public bool Selected;
            public string Label, Tip;
        }

        private readonly List<CharTab> _tabs = new List<CharTab>();
        private readonly List<CharTab> _tabsScratch = new List<CharTab>();
        private int _tabsVersion;
        private OverflowResult? _fit;
        private float _fitW, _fitScale;
        private int _fitTabsVersion = -1;
        private readonly HashSet<int> _fitVisible = new HashSet<int>();
        private float _tabsAt;

        /// <summary>Characters that get a filter tab: selected ones, the active one and those with a live filter.</summary>
        private List<CharTab> CharacterTabs()
        {
            if (Time.realtimeSinceStartup - _tabsAt < 0.25f) return _tabs;
            _tabsAt = Time.realtimeSinceStartup;
            _tabsScratch.Clear();
            _tabsScratch.AddRange(_tabs);
            _tabs.Clear();
            var selectedKeys = new HashSet<int>();
            foreach (var oci in C.SelectedChars)
                if (StudioCharacterSelection.TryGetDicKey(oci, out int k)) selectedKeys.Add(k);
            var live = new HashSet<int>(C.Filters.LiveKeys);
            foreach (var p in C.SceneChars)
            {
                if (!selectedKeys.Contains(p.DicKey) && !live.Contains(p.DicKey) && C.Filters.ActiveKey != p.DicKey) continue;
            {
                string name = StudioCharacterSelection.GetDisplayName(p.Oci);
                bool sel = selectedKeys.Contains(p.DicKey);
                int old = _tabsScratch.FindIndex(t => t.Key == p.DicKey && t.Name == name && t.Selected == sel);
                _tabs.Add(old >= 0 ? _tabsScratch[old] : new CharTab { Key = p.DicKey, Name = name, Selected = sel, Label = (sel ? "● " : "") + name, Tip = "Filter of " + name });
            }
            }
            bool same = _tabs.Count == _tabsScratch.Count;
            for (int k = 0; same && k < _tabs.Count; k++)
                same = _tabs[k].Key == _tabsScratch[k].Key && ReferenceEquals(_tabs[k].Label, _tabsScratch[k].Label);
            if (!same) _tabsVersion++;
            return _tabs;
        }

        private void DrawBody(Box body)
        {
            var o = C.Options;
            float split = Kit.S(8);
            float minGallery = Kit.S(240);
            float leftW = Mathf.Clamp(Kit.S(o.LeftW), Kit.S(160), body.W * 0.45f);
            float rightW = Mathf.Clamp(Kit.S(o.RightW), Kit.S(200), body.W * 0.5f);
            bool showLeft = !o.LeftCollapsed, showRight = !o.RightCollapsed;
            // auto-collapse (render only): right first, then left
            if (showRight && body.W - (showLeft ? leftW + split : 0) - rightW - split < minGallery) showRight = false;
            if (showLeft && body.W - leftW - split < minGallery) showLeft = false;

            Box rest = body;
            if (showLeft)
            {
                Box left = RectCut.CutLeft(ref rest, leftW);
                Box sp = RectCut.CutLeft(ref rest, split);
                _filter.Draw(left.R());
                Splitter(sp.R(), 1, leftW);
            }
            if (showRight)
            {
                Box right = RectCut.CutRight(ref rest, rightW);
                Box sp = RectCut.CutRight(ref rest, split);
                _inspector.Draw(right.R());
                Splitter(sp.R(), 2, rightW);
            }
            if (HelpMode) _help.Draw(rest.R());
            else if (ReviewMode) _review.Draw(rest.R());
            else _gallery.Draw(rest.R());
        }

        private void Splitter(Rect r, int which, float currentW)
        {
            int id = GUIUtility.GetControlID(which == 1 ? 0x5B1 : 0x5B2, FocusType.Passive);
            Event e = Event.current;
            bool hover = r.Contains(e.mousePosition) && !Menus.IsOpen;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (hover && e.button == 0)
                    {
                        GUIUtility.hotControl = id;
                        _splitDrag = which;
                        _splitStartX = e.mousePosition.x;
                        _splitStartW = currentW;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        float dx = e.mousePosition.x - _splitStartX;
                        float w = which == 1 ? _splitStartW + dx : _splitStartW - dx;
                        if (which == 1) C.Options.LeftW = Mathf.Clamp(w / Kit.T.Scale, 160, 800);
                        else C.Options.RightW = Mathf.Clamp(w / Kit.T.Scale, 200, 900);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        _splitDrag = 0;
                        C.SaveOptions();
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    if (hover || GUIUtility.hotControl == id)
                        Gfx.Rect(new Rect(r.center.x - Kit.S(1.5f), r.y + Kit.S(4), Kit.S(3), r.height - Kit.S(8)), Kit.Accent * new Color(1, 1, 1, 0.6f), Kit.S(1.5f));
                    break;
            }
        }

        private void DrawMessage(Rect all)
        {
            float age = Time.realtimeSinceStartup - C.LastMessageAt;
            if (age > 4f || string.IsNullOrEmpty(C.LastMessage) || Event.current.type != EventType.Repaint) return;
            float a = age > 3.5f ? (4f - age) * 2f : 1f;
            GUIStyle st = Kit.Small;
            float w = Mathf.Min(all.width - Kit.S(40), Kit.TextWidth(C.LastMessage, st) + Kit.S(24));
            Rect r = new Rect(all.center.x - w * 0.5f, all.yMax - Kit.S(40), w, Kit.S(26));
            Gfx.Rect(r, new Color(0.05f, 0.055f, 0.07f, 0.94f * a), Kit.S(13));
            Gfx.Text(new Rect(r.x + Kit.S(12), r.y, r.width - Kit.S(24), r.height), Kit.Fit(C.LastMessage, st, r.width - Kit.S(24)), st, new Color(1, 1, 1, a));
        }

        // ------------------------------------------------------------------ window resize (all edges, screen space)

        private void HandleResize()
        {
            Event e = Event.current;
            float b = Kit.S(6);
            Rect wr = windowRect;
            Vector2 m = e.mousePosition;
            int edges = 0;
            if (Mathf.Abs(m.x - wr.x) <= b && m.y >= wr.y - b && m.y <= wr.yMax + b) edges |= 1;
            if (Mathf.Abs(m.x - wr.xMax) <= b && m.y >= wr.y - b && m.y <= wr.yMax + b) edges |= 2;
            if (Mathf.Abs(m.y - wr.y) <= b && m.x >= wr.x - b && m.x <= wr.xMax + b) edges |= 4;
            if (Mathf.Abs(m.y - wr.yMax) <= b && m.x >= wr.x - b && m.x <= wr.xMax + b) edges |= 8;
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && edges != 0 && !Menus.IsOpen && GUIUtility.hotControl == 0)
                    {
                        _resizeEdges = edges;
                        _resizeStartMouse = m;
                        _resizeStartRect = wr;
                        GUIUtility.hotControl = _resizeId;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == _resizeId && _resizeEdges != 0)
                    {
                        Vector2 d = m - _resizeStartMouse;
                        Rect s = _resizeStartRect;
                        float minW = Kit.S(360), minH = Kit.S(300);
                        float xMin = s.x, xMax = s.xMax, yMin = s.y, yMax = s.yMax;
                        if ((_resizeEdges & 1) != 0) xMin = Mathf.Min(s.x + d.x, xMax - minW);
                        if ((_resizeEdges & 2) != 0) xMax = Mathf.Max(s.xMax + d.x, xMin + minW);
                        if ((_resizeEdges & 4) != 0) yMin = Mathf.Min(s.y + d.y, yMax - minH);
                        if ((_resizeEdges & 8) != 0) yMax = Mathf.Max(s.yMax + d.y, yMin + minH);
                        windowRect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
                        _gallery.Invalidate();
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == _resizeId)
                    {
                        GUIUtility.hotControl = 0;
                        _resizeEdges = 0;
                        ClampToScreen();
                        SaveRect();
                        e.Use();
                    }
                    break;
            }
        }

        private void DrawResizeGrips(Rect all)
        {
            if (Event.current.type != EventType.Repaint) return;
            float s = Kit.S(10);
            Color c = Kit.TextDim * new Color(1, 1, 1, 0.5f);
            Gfx.Line(new Rect(all.xMax - s, all.yMax - Kit.S(4), s - Kit.S(4), Mathf.Max(1, Kit.S(1))), c);
            Gfx.Line(new Rect(all.xMax - Kit.S(4), all.yMax - s, Mathf.Max(1, Kit.S(1)), s - Kit.S(4)), c);
        }

        private void ClampToScreen()
        {
            float w = Mathf.Min(Mathf.Max(windowRect.width, 360f), Screen.width);
            float h = Mathf.Min(Mathf.Max(windowRect.height, 300f), Screen.height);
            windowRect = new Rect(Mathf.Clamp(windowRect.x, 0, Screen.width - w), Mathf.Clamp(windowRect.y, 0, Screen.height - h), w, h);
        }

        private void SaveRect()
        {
            if (C == null) return;
            C.Options.X = windowRect.x;
            C.Options.Y = windowRect.y;
            C.Options.W = windowRect.width;
            C.Options.H = windowRect.height;
            C.SaveOptions();
        }

        protected override void DrawWindowContent(int windowID)
        {
            // unused: DrawWindow is overridden
        }

        /// <summary>Close/open from inside the window (keeps the toolbar button in sync).</summary>
        internal void SetVisibleFromUi(bool visible) => PoseBrowserNextApi.SetVisible(visible);

        internal GalleryView Gallery => _gallery;
        internal Inspector InspectorView => _inspector;
        internal FilterColumn FilterView => _filter;
    }
}
