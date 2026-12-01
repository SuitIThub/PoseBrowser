using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class TagCategoriesTests
    {
        private static TagCategories Seeded() => TagCategories.Seed(new[] { "Chair", "Male", "Foo", "Standing", "Posing" });

        [Fact]
        public void Seed_places_known_tags()
        {
            var c = Seeded();
            Assert.Equal("place", c.CategoryOf("Chair"));
            Assert.Equal("gender", c.CategoryOf("Male"));
            Assert.Equal("posture", c.CategoryOf("Standing"));
            Assert.Equal("activity", c.CategoryOf("Posing"));
            Assert.Equal("other", c.CategoryOf("Foo"));
            Assert.Equal("other", c.CategoryOf("NeverSeen"));
        }

        [Fact]
        public void No_category_is_fits_anywhere_by_default()
        {
            var c = Seeded();
            Assert.False(c.Get("place")!.MissingMeansAny);
            Assert.False(c.Get("gender")!.MissingMeansAny);
            Assert.False(c.Get("posture")!.MissingMeansAny);
            Assert.False(c.Get("other")!.MissingMeansAny);
        }

        [Fact]
        public void Categories_ordered_with_other_last()
        {
            var ids = Seeded().Categories.Select(x => x.Id).ToArray();
            Assert.Equal(new[] { "posture", "place", "activity", "prop", "gender", "other" }, ids);
        }

        [Fact]
        public void CategoryOf_is_case_insensitive()
        {
            Assert.Equal("place", Seeded().CategoryOf("cHaIr"));
        }

        [Fact]
        public void Roundtrip_preserves_everything()
        {
            var c = Seeded();
            var mine = c.Add("Mood");
            c.Assign("Foo", mine.Id);
            c.Rename("prop", "Props");
            c.SetMissingMeansAny("posture", true);
            c.Move(mine.Id, 0);
            var back = TagCategories.Parse(c.Serialize());
            Assert.Equal(c.Categories.Select(x => x.Id + "|" + x.Name + "|" + x.MissingMeansAny).ToArray(),
                back.Categories.Select(x => x.Id + "|" + x.Name + "|" + x.MissingMeansAny).ToArray());
            Assert.Equal(mine.Id, back.CategoryOf("Foo"));
            Assert.Equal("place", back.CategoryOf("Chair"));
            Assert.True(back.Get("posture")!.MissingMeansAny);
        }

        [Fact]
        public void Parse_ignores_unknown_lines_and_bad_rows()
        {
            string tsv = "PB_TAG_CATEGORIES\t1\ncat\tplace\tPlace\t0\t1\ngarbage line\ncat\tbroken\ntag\tChair\tplace\ntag\tSofa\tmissingcat\n";
            var c = TagCategories.Parse(tsv);
            Assert.Equal("place", c.CategoryOf("Chair"));
            Assert.Equal("other", c.CategoryOf("Sofa"));
            Assert.NotNull(c.Get("other"));
        }

        [Fact]
        public void Assign_unknown_category_falls_back_to_other()
        {
            var c = Seeded();
            c.Assign("Chair", "nope");
            Assert.Equal("other", c.CategoryOf("Chair"));
        }

        [Fact]
        public void Other_cannot_be_removed_by_move_or_rename_breaking_it()
        {
            var c = Seeded();
            c.Rename("other", "Misc");
            Assert.Equal("Misc", c.Get("other")!.Name);
            Assert.Equal("other", c.CategoryOf("Foo"));
        }
    
        [Fact]
        public void Old_files_turn_fits_anywhere_off_for_place_and_gender()
        {
            string v1 = "PB_TAG_CATEGORIES\t1\ncat\tplace\tPlace\t0\t1\ncat\tgender\tGender\t1\t1\ncat\tother\tOther\t2\t0\n";
            var c = TagCategories.Parse(v1);
            Assert.False(c.Get("gender")!.MissingMeansAny);
            Assert.False(c.Get("place")!.MissingMeansAny);
            Assert.False(TagCategories.Parse("PB_TAG_CATEGORIES\t2\ncat\tplace\tPlace\t0\t1\n").Get("place")!.MissingMeansAny);
            Assert.True(TagCategories.Parse(c.Serialize().Replace("gender\tGender\t1\t0", "gender\tGender\t1\t1")).Get("gender")!.MissingMeansAny);
        }
    }
}
