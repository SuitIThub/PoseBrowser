using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HS2SandboxPlugin.PoseBrowserNext.Model.Help;
using HS2SandboxPlugin.PoseBrowserNext.Style;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Native handbook (spec 2026-12-02) in the centre column: contents with search on the left, the page on
    /// the right. Text and images are embedded resources; page layout is cached per width (no per-frame measuring).</summary>
    internal sealed class HandbookView
    {
        private const string ScrollId = "pb_help_page", TocScrollId = "pb_help_toc";
        private readonly PoseBrowserNextWindow _w;
        private Handbook? _book;
        private HelpPage? _page;
        private string _query = "", _builtQuery = "\u0001";
        private List<HelpPage> _toc = new List<HelpPage>();
        private readonly Dictionary<string, Texture2D?> _images = new Dictionary<string, Texture2D?>(StringComparer.OrdinalIgnoreCase);

        // page layout cache
        private sealed class Laid
        {
            public HelpBlock Block = null!;
            public string Rich = "";
            public float Y, H;
        }

        private readonly List<Laid> _laid = new List<Laid>();
        private HelpPage? _laidPage;
        private float _laidWidth = -1, _laidScale = -1, _laidHeight, _titleH;
        private GUIStyle? _body, _head, _title, _tip;
        private object? _stylesFor;

        public HandbookView(PoseBrowserNextWindow w) => _w = w;

        private Handbook Book => _book ??= Load();

        private static Handbook Load()
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PoseBrowserNext.Help.handbook.md");
                if (s != null)
                    using (var r = new StreamReader(s)) return Handbook.Parse(r.ReadToEnd());
                SandboxServices.Log.LogWarning("Handbook resource PoseBrowserNext.Help.handbook.md not found");
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("Handbook could not be loaded: " + ex.Message);
            }
            return Handbook.Parse("# start | Handbook\nThe handbook could not be loaded.");
        }

        /// <summary>Shows a page (unknown or null id → the first page).</summary>
        public void Open(string? id)
        {
            _page = Book.Find(id);
            VirtualScroll.Set(ScrollId, 0f);
        }

        /// <summary>Frees the image textures (called when the handbook is closed).</summary>
        public void Release()
        {
            foreach (var t in _images.Values)
                if (t != null) UnityEngine.Object.Destroy(t);
            _images.Clear();
        }

        public void Draw(Rect r)
        {
            var book = Book;
            _page ??= book.Pages[0];
            float rowH = Kit.T.RowH;
            Rect head = new Rect(r.x, r.y, r.width, rowH);
            if (Widgets.IconButton(new Rect(head.x, head.y, rowH, rowH), "x", "Close the handbook"))
            {
                _w.CloseHelp();
                return;
            }
            Icons.Draw(new Rect(head.x + rowH + Kit.S(8), head.center.y - Kit.S(8), Kit.S(16), Kit.S(16)), "circle-help", Kit.Accent);
            Widgets.Label(new Rect(head.x + rowH + Kit.S(30), head.y, Kit.S(200), rowH), "Handbook");

            Rect body = new Rect(r.x, head.yMax + Kit.S(8), r.width, r.yMax - head.yMax - Kit.S(8));
            float tocW = Mathf.Min(Kit.S(210), body.width * 0.35f);
            DrawToc(new Rect(body.x, body.y, tocW, body.height));
            DrawPage(new Rect(body.x + tocW + Kit.S(12), body.y, body.width - tocW - Kit.S(12), body.height));
        }

        private void DrawToc(Rect r)
        {
            float rowH = Kit.T.RowH;
            _query = Widgets.TextField(new Rect(r.x, r.y, r.width, rowH), "pb_help_search", _query, "Search the handbook", "search");
            if (_query != _builtQuery)
            {
                _builtQuery = _query;
                _toc = Book.Search(_query);
                VirtualScroll.Set(TocScrollId, 0f);
            }
            Rect view = new Rect(r.x, r.y + rowH + Kit.S(6), r.width, r.height - rowH - Kit.S(6));
            if (_toc.Count == 0)
            {
                Widgets.Label(new Rect(view.x, view.y, view.width, Kit.S(18)), "Nothing found.", dim: true, small: true);
                return;
            }
            float itemH = Kit.S(26);
            float scroll = VirtualScroll.Begin(view, TocScrollId, _toc.Count * itemH);
            try
            {
                Event e = Event.current;
                float w = VirtualScroll.ContentWidth(view, _toc.Count * itemH);
                int first = Mathf.Max(0, (int)(scroll / itemH)), last = Mathf.Min(_toc.Count - 1, (int)((scroll + view.height) / itemH) + 1);
                for (int i = first; i <= last; i++)
                {
                    var p = _toc[i];
                    Rect ir = new Rect(0, i * itemH - scroll, w, itemH - Kit.S(2));
                    bool cur = ReferenceEquals(p, _page), hover = ir.Contains(e.mousePosition);
                    if (e.type == EventType.Repaint && (cur || hover))
                        Gfx.Rect(ir, cur ? Kit.Accent * new Color(1, 1, 1, 0.85f) : Kit.CardHover, Kit.S(5));
                    Gfx.Text(new Rect(ir.x + Kit.S(8), ir.y, ir.width - Kit.S(10), ir.height), Kit.Fit(p.Title, Kit.Body, ir.width - Kit.S(10)), Kit.Body,
                        cur ? Kit.AccentText : Kit.Text);
                    if (hover && e.type == EventType.MouseDown && e.button == 0 && !Menus.BlocksPointer())
                    {
                        e.Use();
                        Open(p.Id);
                    }
                }
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private void EnsureStyles()
        {
            if (_body != null && ReferenceEquals(_stylesFor, Kit.T)) return;
            _stylesFor = Kit.T;
            GUIStyle Make(float size, bool bold)
            {
                var st = new GUIStyle(Kit.Style(size, bold, TextAnchor.UpperLeft, wrap: true)) { richText = true };
                st.normal.textColor = Kit.Text; // the shared cached styles carry whatever colour Gfx.Text used last
                return st;
            }
            _body = Make(Kit.T.FontSize, false);
            _tip = Make(Kit.T.FontSize, false);
            _head = Make(Kit.T.FontSize + Kit.S(3), true);
            _title = Make(Kit.T.FontSizeTitle + Kit.S(6), true);
            _laidWidth = -1;
            _laidPage = null;
        }

        private float Indent => Kit.S(26);

        private void Layout(HelpPage page, float w)
        {
            EnsureStyles();
            if (ReferenceEquals(page, _laidPage) && Mathf.Abs(w - _laidWidth) < 0.5f && Mathf.Approximately(_laidScale, Kit.T.Scale)) return;
            _laidPage = page;
            _laidWidth = w;
            _laidScale = Kit.T.Scale;
            _laid.Clear();
            _titleH = _title!.CalcHeight(new GUIContent(page.Title), w);
            float y = _titleH + Kit.S(14);
            foreach (var b in page.Blocks)
            {
                var l = new Laid { Block = b };
                switch (b.Kind)
                {
                    case BlockKind.Image:
                        var tex = Image(b.Text);
                        float iw = tex != null ? Mathf.Min(w, tex.width * Mathf.Max(1f, Kit.T.Scale)) : w;
                        l.H = tex != null && tex.width > 0 ? iw * tex.height / tex.width : Kit.S(60);
                        y += Kit.S(4);
                        break;
                    case BlockKind.Heading:
                        l.Rich = Handbook.ToRich(b.Text);
                        y += Kit.S(10);
                        l.H = _head!.CalcHeight(new GUIContent(l.Rich), w);
                        break;
                    case BlockKind.Tip:
                        l.Rich = Handbook.ToRich(b.Text);
                        l.H = _tip!.CalcHeight(new GUIContent(l.Rich), w - Kit.S(24)) + Kit.S(16);
                        break;
                    case BlockKind.Bullet:
                    case BlockKind.Numbered:
                        l.Rich = Handbook.ToRich(b.Text);
                        l.H = Mathf.Max(Kit.S(20), _body!.CalcHeight(new GUIContent(l.Rich), w - Indent));
                        break;
                    default:
                        l.Rich = Handbook.ToRich(b.Text);
                        l.H = _body!.CalcHeight(new GUIContent(l.Rich), w);
                        break;
                }
                l.Y = y;
                y += l.H + (b.Kind == BlockKind.Bullet || b.Kind == BlockKind.Numbered ? Kit.S(4) : Kit.S(10));
                _laid.Add(l);
            }
            _laidHeight = y + Kit.S(20);
        }

        private void DrawPage(Rect r)
        {
            var page = _page!;
            float w0 = Mathf.Max(Kit.S(120), r.width - VirtualScroll.BarWidth - Kit.S(6));
            Layout(page, w0);
            float scroll = VirtualScroll.Begin(r, ScrollId, _laidHeight);
            try
            {
                bool repaint = Event.current.type == EventType.Repaint;
                GUI.Label(new Rect(0, -scroll, w0, _titleH + Kit.S(4)), page.Title, _title);
                foreach (var l in _laid)
                {
                    float top = l.Y - scroll;
                    if (top > r.height || top + l.H < 0) continue;
                    var b = l.Block;
                    switch (b.Kind)
                    {
                        case BlockKind.Image:
                            var tex = Image(b.Text);
                            if (tex == null)
                            {
                                if (repaint) Gfx.Rect(new Rect(0, top, w0, l.H), Kit.Placeholder, Kit.S(6));
                                break;
                            }
                            float iw = Mathf.Min(w0, tex.width * Mathf.Max(1f, Kit.T.Scale));
                            if (repaint) Gfx.Texture(new Rect(0, top, iw, l.H), tex, Kit.S(6), Color.white);
                            break;
                        case BlockKind.Heading:
                            GUI.Label(new Rect(0, top, w0, l.H), l.Rich, _head);
                            break;
                        case BlockKind.Tip:
                            if (repaint)
                            {
                                Gfx.Rect(new Rect(0, top, w0, l.H), Kit.Accent * new Color(1, 1, 1, 0.14f), Kit.S(6));
                                Gfx.Rect(new Rect(0, top, Kit.S(4), l.H), Kit.Accent, Kit.S(2));
                            }
                            GUI.Label(new Rect(Kit.S(14), top + Kit.S(8), w0 - Kit.S(24), l.H - Kit.S(16)), l.Rich, _tip);
                            break;
                        case BlockKind.Bullet:
                            if (repaint) Gfx.Rect(new Rect(Kit.S(8), top + Kit.S(8), Kit.S(6), Kit.S(6)), Kit.Accent, Kit.S(3));
                            GUI.Label(new Rect(Indent, top, w0 - Indent, l.H), l.Rich, _body);
                            break;
                        case BlockKind.Numbered:
                            if (repaint)
                            {
                                float d = Kit.S(18);
                                Gfx.Rect(new Rect(0, top + Kit.S(1), d, d), new Color(0.84f, 0.12f, 0.16f), d * 0.5f);
                                Gfx.Text(new Rect(0, top + Kit.S(1), d, d), b.Marker, Kit.Style(Kit.T.FontSizeSmall, true, TextAnchor.MiddleCenter), Color.white);
                            }
                            GUI.Label(new Rect(Indent, top, w0 - Indent, l.H), l.Rich, _body);
                            break;
                        default:
                            GUI.Label(new Rect(0, top, w0, l.H), l.Rich, _body);
                            break;
                    }
                }
            }
            finally
            {
                VirtualScroll.End();
            }
        }

        private Texture2D? Image(string name)
        {
            if (_images.TryGetValue(name, out var t)) return t;
            t = null;
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PoseBrowserNext.Help." + name);
                if (s != null)
                {
                    var ms = new MemoryStream();
                    s.CopyTo(ms);
                    t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (!t.LoadImage(ms.ToArray()))
                    {
                        UnityEngine.Object.Destroy(t);
                        t = null;
                    }
                    else t.wrapMode = TextureWrapMode.Clamp;
                }
            }
            catch (Exception)
            {
                t = null;
            }
            _images[name] = t;
            return t;
        }
    }
}
