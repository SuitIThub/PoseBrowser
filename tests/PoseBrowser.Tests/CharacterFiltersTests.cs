using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class CharacterFiltersTests
    {
        [Fact]
        public void New_character_gets_copy_of_shared()
        {
            var cf = new CharacterFilters();
            cf.Shared.Include.Add("Sitting");
            var mia = cf.Get(3, "Mia");
            Assert.Contains("Sitting", mia.Include);
            mia.Include.Add("Chair");
            Assert.DoesNotContain("Chair", cf.Shared.Include);
        }

        [Fact]
        public void Remembered_by_name_across_scenes()
        {
            var cf = new CharacterFilters();
            var s = new FilterState();
            s.Include.Add("Standing");
            s.Exclude.Add("Floor");
            s.Search = "vible";
            s.Folder = "a/b";
            s.ShowUniversal.Remove("place");
            s.Sort = SortMode.LastUsed;
            s.Ascending = false;
            s.Thumbs = TriState.Only;
            cf.Set(3, "Mia", s);
            cf.Mode = FilterFollowMode.Manual;

            var back = CharacterFilters.FromJson(cf.ToJson());
            var mia = back.Get(9, "Mia");
            Assert.Contains("Standing", mia.Include);
            Assert.Contains("Floor", mia.Exclude);
            Assert.Equal("vible", mia.Search);
            Assert.Equal("a/b", mia.Folder);
            Assert.DoesNotContain("place", mia.ShowUniversal);
            Assert.Equal(SortMode.LastUsed, mia.Sort);
            Assert.False(mia.Ascending);
            Assert.Equal(TriState.Only, mia.Thumbs);
            Assert.Equal(FilterFollowMode.Manual, back.Mode);
        }

        [Fact]
        public void Same_key_returns_same_live_state()
        {
            var cf = new CharacterFilters();
            var a = cf.Get(1, "A");
            a.Include.Add("Lying");
            Assert.Contains("Lying", cf.Get(1, "A").Include);
        }

        [Fact]
        public void Prune_removes_deleted_characters_and_clears_active()
        {
            var cf = new CharacterFilters();
            cf.Get(1, "A");
            cf.Get(2, "B");
            cf.Activate(2, "B");
            cf.PruneTo(new[] { (1, "A") });
            Assert.Null(cf.ActiveKey);
            Assert.Equal(new[] { 1 }, cf.LiveKeys);
        }

        [Fact]
        public void Activate_sets_active_and_current()
        {
            var cf = new CharacterFilters();
            cf.Activate(5, "E");
            cf.Current.Include.Add("Yoga");
            Assert.Equal(5, cf.ActiveKey);
            Assert.Contains("Yoga", cf.Get(5, "E").Include);
        }

        [Fact]
        public void Current_without_active_is_shared()
        {
            var cf = new CharacterFilters();
            Assert.Same(cf.Shared, cf.Current);
        }

        [Fact]
        public void Garbage_json_gives_defaults()
        {
            var cf = CharacterFilters.FromJson("{not json");
            Assert.Equal(FilterFollowMode.Automatic, cf.Mode);
            Assert.Empty(cf.Shared.Include);
        }
    }

    public class PresetMigrationTests
    {
        [Fact]
        public void Legacy_sitting_chair_preset_maps_to_categories()
        {
            var p = new LegacyPreset
            {
                Name = "Sitting-Chair",
                AndMode = false,
                GroupsMode = 1,
                Include = new[] { "Chair", "Sitting", "Sofa" },
                Exclude = new[] { "Floor", "Kneeling", "Leaning", "Lying" }
            };
            var s = PresetMigration.FromLegacy(p);
            Assert.Equal(3, s.Include.Count);
            Assert.Contains("Sofa", s.Include);
            Assert.Equal(4, s.Exclude.Count);
            Assert.Equal(TriState.Without, s.Groups);
        }

        [Fact]
        public void Legacy_and_preset_unchanged()
        {
            var p = new LegacyPreset { AndMode = true, Include = new[] { "Posing", "Standing" }, Search = "x", Regex = true, ThumbnailMode = 2 };
            var s = PresetMigration.FromLegacy(p);
            Assert.Equal(2, s.Include.Count);
            Assert.Equal("x", s.Search);
            Assert.True(s.Regex);
            Assert.Equal(TriState.Only, s.Thumbs);
        }

        [Fact]
        public void Filter_state_json_roundtrip()
        {
            var s = new FilterState { Search = "a\"b\\c", Folder = null };
            s.Include.Add("Tag, with comma");
            var back = FilterStateJson.Parse(FilterStateJson.Write(s));
            Assert.Equal("a\"b\\c", back.Search);
            Assert.Null(back.Folder);
            Assert.Contains("Tag, with comma", back.Include);
        }
    }
}
