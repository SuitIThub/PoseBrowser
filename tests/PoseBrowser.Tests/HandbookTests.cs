using System;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Help;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class HandbookTests
    {
        private const string Sample =
            "# start | Getting started\n" +
            "The browser lists your poses.\n" +
            "It has **three** columns.\n" +
            "\n" +
            "![overview.jpg]\n" +
            "1. Filter column\n" +
            "2. Gallery\n" +
            "\n" +
            "- first point\n" +
            "- second point\n" +
            "> Tip: hover anything.\n" +
            "\n" +
            "## Opening the window\n" +
            "Click the mannequin in the toolbar.\n" +
            "# capture | Smart Capture\n" +
            "Automatic thumbnails with a camera.\n";

        [Fact]
        public void Pages_with_ids_and_titles()
        {
            var h = Handbook.Parse(Sample);
            Assert.Equal(new[] { "start", "capture" }, h.Pages.Select(p => p.Id).ToArray());
            Assert.Equal("Getting started", h.Pages[0].Title);
        }

        [Fact]
        public void Blocks_are_typed()
        {
            var b = Handbook.Parse(Sample).Pages[0].Blocks;
            Assert.Equal(BlockKind.Paragraph, b[0].Kind);
            Assert.Equal("The browser lists your poses. It has **three** columns.", b[0].Text);
            Assert.Equal(BlockKind.Image, b[1].Kind);
            Assert.Equal("overview.jpg", b[1].Text);
            Assert.Equal(BlockKind.Numbered, b[2].Kind);
            Assert.Equal("1", b[2].Marker);
            Assert.Equal("Filter column", b[2].Text);
            Assert.Equal(BlockKind.Bullet, b[4].Kind);
            Assert.Equal(BlockKind.Tip, b[6].Kind);
            Assert.Equal("Tip: hover anything.", b[6].Text);
            Assert.Equal(BlockKind.Heading, b[7].Kind);
            Assert.Equal("Opening the window", b[7].Text);
        }

        [Fact]
        public void Bold_is_turned_into_rich_text_and_escapes_angle_brackets()
        {
            Assert.Equal("It has <b>three</b> columns ‹x›", Handbook.ToRich("It has **three** columns <x>"));
        }

        [Fact]
        public void Single_asterisks_become_italics()
        {
            Assert.Equal("<i>Sitting</i> or <b>Sofa</b> and <i>F</i> / <i>M</i>", Handbook.ToRich("*Sitting* or **Sofa** and *F* / *M*"));
            Assert.Equal("a * b", Handbook.ToRich("a * b"));
        }

        [Fact]
        public void Search_ranks_title_hits_first_and_ignores_case()
        {
            var h = Handbook.Parse(Sample);
            Assert.Equal(new[] { "capture" }, h.Search("smart").Select(p => p.Id).ToArray());
            Assert.Equal(new[] { "start" }, h.Search("MANNEQUIN").Select(p => p.Id).ToArray());
            Assert.Equal(2, h.Search("").Count);
            Assert.Empty(h.Search("zzz-no-hit"));
            Assert.Empty(h.Search("(*["));
        }

        [Fact]
        public void Unknown_id_falls_back_to_first_page()
        {
            var h = Handbook.Parse(Sample);
            Assert.Equal("start", h.Find("nope").Id);
            Assert.Equal("capture", h.Find("capture").Id);
        }

        [Fact]
        public void Empty_text_gives_one_placeholder_page()
        {
            var h = Handbook.Parse("");
            Assert.Single(h.Pages);
        }

        private static string HelpDir()
        {
            string d = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && d != null; i++, d = Path.GetDirectoryName(d)!)
                if (Directory.Exists(Path.Combine(d, "src", "PoseBrowser", "Help"))) return Path.Combine(d, "src", "PoseBrowser", "Help");
            throw new DirectoryNotFoundException("src/PoseBrowser/Help");
        }

        [Fact]
        public void Real_handbook_images_exist_and_context_ids_exist()
        {
            string dir = HelpDir();
            var h = Handbook.Parse(File.ReadAllText(Path.Combine(dir, "handbook.md")));
            Assert.True(h.Pages.Count >= 20, "expected the full handbook");
            foreach (var p in h.Pages)
                foreach (var b in p.Blocks.Where(b => b.Kind == BlockKind.Image))
                    Assert.True(File.Exists(Path.Combine(dir, "img", b.Text)), "missing image " + b.Text + " on page " + p.Id);
            foreach (var id in HelpTopics.All)
                Assert.True(h.Pages.Any(p => p.Id == id), "context help points to a missing page: " + id);
            Assert.Equal(h.Pages.Count, h.Pages.Select(p => p.Id).Distinct().Count());
        }
    }
}
