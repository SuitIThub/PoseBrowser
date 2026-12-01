using System;
using System.IO;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class TranslationCacheTests : IDisposable
    {
        private readonly string _file = Path.Combine(Path.GetTempPath(), "pbtr-" + Guid.NewGuid().ToString("N") + ".tsv");

        public void Dispose()
        {
            try { File.Delete(_file); } catch { }
        }

        [Fact]
        public void HasCjk_detects_ranges()
        {
            Assert.True(TranslationCache.HasCjk("ポーズ"));
            Assert.True(TranslationCache.HasCjk("abc座る"));
            Assert.True(TranslationCache.HasCjk("沙发"));
            Assert.True(TranslationCache.HasCjk("﨑"));
            Assert.False(TranslationCache.HasCjk("Yoga 01 é ß"));
            Assert.False(TranslationCache.HasCjk(""));
            Assert.False(TranslationCache.HasCjk(null));
        }

        [Fact]
        public void Cache_roundtrip_with_tabs_and_newlines_escaped()
        {
            var a = new TranslationCache(_file);
            a.Put("座る\tx", "sit\nting");
            a.Put("寝る", "lie down");
            Assert.True(a.SaveIfDirty());
            Assert.False(a.SaveIfDirty());
            var b = new TranslationCache(_file);
            b.Load();
            Assert.True(b.TryGet("座る\tx", out var t1));
            Assert.Equal("sit\nting", t1);
            Assert.True(b.TryGet("寝る", out var t2));
            Assert.Equal("lie down", t2);
            Assert.False(b.TryGet("立つ", out _));
        }

        [Fact]
        public void Missing_file_is_empty_cache()
        {
            var c = new TranslationCache(_file);
            c.Load();
            Assert.Equal(0, c.Count);
        }

        [Fact]
        public void Put_reports_whether_it_stored()
        {
            var c = new TranslationCache(_file);
            Assert.False(c.Put("01_おいで", "01_ おいで"));
            Assert.True(c.Put("寝る", "Sleep"));
            Assert.False(c.Put("寝る", "Sleep")); // unchanged
        }

        [Fact]
        public void Whitespace_only_change_not_stored()
        {
            var c = new TranslationCache(_file);
            c.Put("01_おいで", "01_ おいで");
            Assert.Equal(0, c.Count);
        }

        [Fact]
        public void Result_still_cjk_not_stored()
        {
            var c = new TranslationCache(_file);
            c.Put("寝る", "寝る pose");
            Assert.Equal(0, c.Count);
        }

        [Fact]
        public void Latin_translation_stored()
        {
            var c = new TranslationCache(_file);
            c.Put("寝る", "Sleep");
            Assert.Equal(1, c.Count);
        }

        [Fact]
        public void Bad_entries_dropped_on_load()
        {
            System.IO.File.WriteAllLines(_file, new[] { "HS2SANDBOX_POSE_TRANSLATIONS\t1", "01_おいで\t01_ おいで", "寝る\tSleep" }, new System.Text.UTF8Encoding(false));
            var c = new TranslationCache(_file);
            c.Load();
            Assert.Equal(1, c.Count);
            Assert.True(c.TryGet("寝る", out var t));
            Assert.Equal("Sleep", t);
        }

        [Fact]
        public void Identity_or_empty_translation_not_stored()
        {
            var c = new TranslationCache(_file);
            c.Put("寝る", "寝る");
            c.Put("立つ", "  ");
            Assert.Equal(0, c.Count);
        }
    }
}
