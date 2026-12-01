using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class WordsTests
    {
        private static readonly TagDictionary Dict = TagDictionary.Load();

        private static List<string> Tok(string rel, string name = "") => Words.Tokenize(rel, name, Dict).ToList();

        [Fact]
        public void Dictionary_resource_loads_and_covers_seed_postures()
        {
            foreach (var t in new[] { "Standing", "Sitting", "Lying", "Kneeling" })
                Assert.True(Dict.TryTag(t.ToLowerInvariant(), out var tag) && tag == t, t);
        }

        [Fact]
        public void Tokenize_splits_camel_and_separators()
        {
            var t = Tok("Yoga/WarriorPose_02.png");
            Assert.Contains("yoga", t);
            Assert.Contains("warrior", t);
            Assert.DoesNotContain("pose", t);
            Assert.DoesNotContain("png", t);
        }

        [Fact]
        public void Tokenize_drops_digits_and_single_chars()
        {
            var t = Tok("a/12/x_3 b-7.dat", "F001 M 42");
            Assert.Empty(t);
        }

        [Fact]
        public void Cjk_segmented_by_dictionary()
        {
            var t = Tok("座る_ポーズ01.png");
            Assert.Contains("座る", t);
            Assert.True(Dict.TryTag("座る", out var tag));
            Assert.Equal("Sitting", tag);
        }

        [Fact]
        public void Chinese_terms_map()
        {
            Assert.True(Dict.TryTag("坐", out var a)); Assert.Equal("Sitting", a);
            Assert.True(Dict.TryTag("沙发", out var b)); Assert.Equal("Sofa", b);
            Assert.True(Dict.TryTag("沙發", out var c)); Assert.Equal("Sofa", c);
        }

        [Fact]
        public void Cjk_run_with_known_and_unknown_parts()
        {
            var t = Tok("坐在沙发上看书");
            Assert.Contains("坐", t);
            Assert.Contains("沙发", t);
        }

        [Fact]
        public void Long_path_and_emoji_do_not_throw()
        {
            string rel = string.Join("/", Enumerable.Repeat("VeryLongFolderNameWithStuff", 60)) + "/😀pose🎉_x.png";
            var t = Tok(rel, "名前😀");
            Assert.NotNull(t);
        }

        [Fact]
        public void PackName_detected()
        {
            var paths = Enumerable.Range(0, 20).Select(i => $"ABCPack/abc_sit{i}.png")
                .Concat(Enumerable.Range(0, 50).Select(i => $"Other/stand{i}.png")).ToList();
            var packs = Words.PackNames(paths.Select(p => (p, "")).ToList(), Dict);
            Assert.Contains("abc", packs);
            Assert.DoesNotContain("stand", packs); // standing is in only one folder but is a dictionary word
        }

        private static List<(string rel, string name)> Poses(string word, int n, string folder = "misc") =>
            Enumerable.Range(0, n).Select(i => ($"{folder}{i % 3}/{word}_{i}.png", "")).ToList();

        [Fact]
        public void Unknown_frequent_word_becomes_candidate()
        {
            var poses = Poses("Twerk", 8).Concat(Poses("Other", 30, "pad")).ToList();
            var c = Words.Candidates(poses, Dict, _ => null, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            var tw = Assert.Single(c, x => x.Word == "twerk");
            Assert.Equal("Twerk", tw.SuggestedTag);
            Assert.True(tw.IsNewTag);
            Assert.Equal(8, tw.PoseIndices.Length);
            Assert.False(tw.Translated);
        }

        [Fact]
        public void Rare_word_does_not()
        {
            var c = Words.Candidates(Poses("Twerk", 7), Dict, _ => null, new HashSet<string>());
            Assert.DoesNotContain(c, x => x.Word == "twerk");
        }

        [Fact]
        public void Known_word_maps_to_dictionary_tag_even_when_rare()
        {
            var c = Words.Candidates(Poses("sofa", 2), Dict, _ => null, new HashSet<string>());
            var s = Assert.Single(c, x => x.SuggestedTag == "Sofa");
            Assert.True(s.IsNewTag); // cold start: tag exists nowhere yet
            Assert.Equal("place", s.Category);
        }

        [Fact]
        public void Existing_tag_word_is_not_new()
        {
            var c = Words.Candidates(Poses("Twerk", 9), Dict, _ => null, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Twerk" });
            Assert.False(Assert.Single(c, x => x.Word == "twerk").IsNewTag);
        }

        [Fact]
        public void Folder_only_word_is_not_candidate()
        {
            var poses = Enumerable.Range(0, 12).Select(i => ($"Pack{i % 3}/Vible/x_{i}.png", "")).ToList();
            Assert.DoesNotContain(Words.Candidates(poses, Dict, _ => null, new HashSet<string>()), x => x.Word == "vible");
        }

        [Fact]
        public void Word_from_one_top_folder_is_not_candidate()
        {
            var poses = Enumerable.Range(0, 12).Select(i => ($"Vible/sub{i % 3}/vible_{i}.png", "")).ToList();
            Assert.DoesNotContain(Words.Candidates(poses, Dict, _ => null, new HashSet<string>()), x => x.Word == "vible");
        }

        [Fact]
        public void Short_and_filler_unknown_words_dropped()
        {
            var poses = Poses("sta", 10).Concat(Poses("her", 10)).Concat(Poses("with_her", 10)).ToList();
            var c = Words.Candidates(poses, Dict, _ => null, new HashSet<string>());
            Assert.DoesNotContain(c, x => !x.FromDictionary);
        }

        [Fact]
        public void Translated_candidate_flagged()
        {
            var poses = Poses("扭臀", 9);
            var c = Words.Candidates(poses, Dict, w => w == "扭臀" ? "twerk" : null, new HashSet<string>());
            var t = Assert.Single(c, x => x.Word == "扭臀");
            Assert.True(t.Translated);
            Assert.Equal("Twerk", t.SuggestedTag);
        }
    }
}
