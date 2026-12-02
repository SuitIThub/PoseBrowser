using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Help
{
    public enum BlockKind { Paragraph, Heading, Bullet, Numbered, Tip, Image }

    public sealed class HelpBlock
    {
        public BlockKind Kind;
        /// <summary>Text (markdown-light), or the image file name for <see cref="BlockKind.Image"/>.</summary>
        public string Text = "";
        /// <summary>Number of a numbered item ("1", "2" …) — matches the markers drawn on the image above it.</summary>
        public string Marker = "";
    }

    public sealed class HelpPage
    {
        public string Id = "";
        public string Title = "";
        public readonly List<HelpBlock> Blocks = new List<HelpBlock>();
        internal string SearchText = "";
    }

    /// <summary>Page ids the in-UI "?" buttons jump to (checked by a test against the real handbook).</summary>
    public static class HelpTopics
    {
        public const string Start = "start", Gallery = "gallery", Filters = "filters", Folders = "folders", Apply = "apply",
            Inspector = "inspector", History = "history", Stash = "stash", Items = "items", Chars = "chars", Tags = "tags",
            Suggestions = "suggestions", Groups = "groups", Capture = "capture", Files = "files", ImportExport = "zip",
            Translation = "translation", Minimize = "minimize", Hotkeys = "hotkeys", Settings = "settings", Data = "data",
            Integration = "integration", Plugins = "plugins";

        public static readonly string[] All =
        {
            Start, Gallery, Filters, Folders, Apply, Inspector, History, Stash, Items, Chars, Tags, Suggestions, Groups, Capture,
            Files, ImportExport, Translation, Minimize, Hotkeys, Settings, Data, Integration, Plugins
        };
    }

    /// <summary>The native handbook (spec 2026-12-02): a small text format — <c># id | Title</c> starts a page,
    /// <c>## </c> a heading, blank lines separate paragraphs, <c>- </c> bullets, <c>1. </c> numbered items (they refer to
    /// the markers on the image above), <c>&gt; </c> tips, <c>![file.jpg]</c> images, <c>**bold**</c>.</summary>
    public sealed class Handbook
    {
        public readonly List<HelpPage> Pages = new List<HelpPage>();

        public static Handbook Parse(string text)
        {
            var h = new Handbook();
            HelpPage? page = null;
            var para = new StringBuilder();

            void Flush()
            {
                if (para.Length == 0 || page == null) { para.Clear(); return; }
                page.Blocks.Add(new HelpBlock { Kind = BlockKind.Paragraph, Text = para.ToString() });
                para.Clear();
            }

            foreach (var raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = raw.TrimEnd();
                string t = line.Trim();
                if (t.StartsWith("# ", StringComparison.Ordinal))
                {
                    Flush();
                    string head = t.Substring(2);
                    int bar = head.IndexOf('|');
                    page = new HelpPage
                    {
                        Id = (bar >= 0 ? head.Substring(0, bar) : head).Trim(),
                        Title = (bar >= 0 ? head.Substring(bar + 1) : head).Trim()
                    };
                    h.Pages.Add(page);
                    continue;
                }
                if (page == null) continue;
                if (t.Length == 0) { Flush(); continue; }
                if (t.StartsWith("## ", StringComparison.Ordinal)) { Flush(); page.Blocks.Add(new HelpBlock { Kind = BlockKind.Heading, Text = t.Substring(3).Trim() }); continue; }
                if (t.StartsWith("- ", StringComparison.Ordinal)) { Flush(); page.Blocks.Add(new HelpBlock { Kind = BlockKind.Bullet, Text = t.Substring(2).Trim() }); continue; }
                if (t.StartsWith("> ", StringComparison.Ordinal)) { Flush(); page.Blocks.Add(new HelpBlock { Kind = BlockKind.Tip, Text = t.Substring(2).Trim() }); continue; }
                if (t.StartsWith("![", StringComparison.Ordinal) && t.EndsWith("]", StringComparison.Ordinal))
                {
                    Flush();
                    page.Blocks.Add(new HelpBlock { Kind = BlockKind.Image, Text = t.Substring(2, t.Length - 3).Trim() });
                    continue;
                }
                int dot = t.IndexOf(". ", StringComparison.Ordinal);
                if (dot > 0 && dot <= 2 && t.Substring(0, dot).All(char.IsDigit))
                {
                    Flush();
                    page.Blocks.Add(new HelpBlock { Kind = BlockKind.Numbered, Marker = t.Substring(0, dot), Text = t.Substring(dot + 2).Trim() });
                    continue;
                }
                if (para.Length > 0) para.Append(' ');
                para.Append(t);
            }
            Flush();
            if (h.Pages.Count == 0) h.Pages.Add(new HelpPage { Id = HelpTopics.Start, Title = "Handbook" });
            foreach (var p in h.Pages)
                p.SearchText = (p.Title + " " + string.Join(" ", p.Blocks.Where(b => b.Kind != BlockKind.Image).Select(b => b.Text).ToArray()))
                    .Replace("**", "").ToLowerInvariant();
            return h;
        }

        /// <summary>The page with this id, else the first page.</summary>
        public HelpPage Find(string? id) => Pages.FirstOrDefault(p => p.Id == id) ?? Pages[0];

        /// <summary>Pages containing every word of the query (title hits rank first); empty query = all pages.</summary>
        public List<HelpPage> Search(string? query)
        {
            var words = (query ?? "").ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return Pages.ToList();
            var hits = new List<(HelpPage Page, int Score)>();
            foreach (var p in Pages)
            {
                int score = 0;
                bool all = true;
                string title = p.Title.ToLowerInvariant();
                foreach (var w in words)
                {
                    if (!p.SearchText.Contains(w)) { all = false; break; }
                    score += title.Contains(w) ? 100 : 0;
                    score += Count(p.SearchText, w);
                }
                if (all) hits.Add((p, score));
            }
            return hits.OrderByDescending(x => x.Score).Select(x => x.Page).ToList();
        }

        private static int Count(string s, string w)
        {
            int n = 0, i = 0;
            while ((i = s.IndexOf(w, i, StringComparison.Ordinal)) >= 0) { n++; i += w.Length; }
            return n;
        }

        /// <summary>Unity rich text: <c>**x**</c> → bold, <c>*x*</c> → italic. Unity does not decode entities, so angle
        /// brackets become ‹ › (they would otherwise start tags).</summary>
        public static string ToRich(string s)
        {
            string r = (s ?? "").Replace('<', '‹').Replace('>', '›');
            var outp = new StringBuilder(r.Length + 16);
            bool bold = false, italic = false;
            for (int i = 0; i < r.Length; i++)
            {
                if (r[i] == '*' && i + 1 < r.Length && r[i + 1] == '*')
                {
                    outp.Append(bold ? "</b>" : "<b>");
                    bold = !bold;
                    i++;
                    continue;
                }
                if (r[i] == '*')
                {
                    bool nextWord = i + 1 < r.Length && !char.IsWhiteSpace(r[i + 1]);
                    bool prevWord = i > 0 && !char.IsWhiteSpace(r[i - 1]);
                    if (!italic && nextWord) { outp.Append("<i>"); italic = true; continue; }
                    if (italic && prevWord) { outp.Append("</i>"); italic = false; continue; }
                }
                outp.Append(r[i]);
            }
            if (italic) outp.Append("</i>");
            if (bold) outp.Append("</b>");
            return outp.ToString();
        }
    }
}
