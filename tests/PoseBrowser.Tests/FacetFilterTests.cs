using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class FacetFilterTests
    {
        private static readonly TagCategories Cats = TagCategories.Seed(new string[0]);

        private static FacetItem Item(int i, string rel, params string[] tags) => new FacetItem
        {
            Index = i,
            RelPath = rel,
            NameLower = System.IO.Path.GetFileNameWithoutExtension(rel).ToLowerInvariant(),
            Tags = tags,
            HasThumb = true,
            ModifiedTicks = 1000 - i,
            CreatedTicks = i,
            LastUsedTicks = i == 2 ? 5000 : 0
        };

        private static FacetIndex Library(out List<FacetItem> items, TagCategories? cats = null)
        {
            items = new List<FacetItem>
            {
                Item(0, "a/chair_sit.png", "Sitting", "Chair"),
                Item(1, "a/sofa_sit.png", "Sitting", "Sofa"),
                Item(2, "a/any_sit.png", "Sitting"),
                Item(3, "b/floor_sit.png", "Sitting", "Floor"),
                Item(4, "b/stand.png", "Standing", "Male"),
                Item(5, "b/sub/stand_f.png", "Standing", "Female"),
                Item(6, "root.png", "Standing", "Posing"),
            };
            return new FacetIndex(items, cats ?? Cats);
        }

        private static FilterState Inc(params string[] tags)
        {
            var s = new FilterState();
            foreach (var t in tags) s.Include.Add(t);
            return s;
        }

        private static int[] Sorted(FacetResult r) => r.Matches.OrderBy(x => x).ToArray();

        [Fact]
        public void Or_within_category()
        {
            var idx = Library(out _, CatsWithAnywhere());
            var r = idx.Evaluate(Inc("Chair", "Sofa"));
            // chair + sofa + universal (no place tag): 2, 4, 5, 6
            Assert.Contains(0, r.Matches);
            Assert.Contains(1, r.Matches);
            Assert.DoesNotContain(3, r.Matches);
        }

        [Fact]
        public void And_across_categories()
        {
            var idx = Library(out _);
            var s = Inc("Sitting", "Chair");
            s.ShowUniversal.Clear();
            Assert.Equal(new[] { 0 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Exclude_removes()
        {
            var idx = Library(out _);
            var s = Inc("Sitting");
            s.Exclude.Add("Floor");
            Assert.Equal(new[] { 0, 1, 2 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Default_place_filter_is_exclusive()
        {
            var idx = Library(out _);
            Assert.Equal(new[] { 0 }, Sorted(idx.Evaluate(Inc("Sitting", "Chair"))));
        }

        [Fact]
        public void Whole_category_selection_requires_any_tag_of_it()
        {
            var idx = Library(out _);
            var s = Inc("Sitting");
            Assert.True(s.SetCategory(Cats, new[] { "Chair", "Sofa", "Floor", "Bed" }, include: true));
            Assert.Equal(new[] { 0, 1, 3 }, Sorted(idx.Evaluate(s)));
            Assert.True(s.IsCategoryFullyIncluded(new[] { "Chair", "Sofa", "Floor", "Bed" }));
            s.SetCategory(Cats, new[] { "Chair", "Sofa", "Floor", "Bed" }, include: false);
            Assert.Equal(new[] { 0, 1, 2, 3 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Whole_category_selection_clears_excludes_of_that_category()
        {
            var s = Inc();
            s.Exclude.Add("Floor");
            s.SetCategory(Cats, new[] { "Chair", "Floor" }, include: true);
            Assert.DoesNotContain("Floor", s.Exclude);
            Assert.Contains("Floor", s.Include);
        }

        private static TagCategories CatsWithAnywhere()
        {
            var c = TagCategories.Seed(new string[0]);
            c.SetMissingMeansAny("place", true);
            return c;
        }

        [Fact]
        public void Missing_place_tag_is_universal_when_enabled()
        {
            var idx = Library(out _, CatsWithAnywhere());
            var r = idx.Evaluate(Inc("Sitting", "Chair"));
            Assert.Equal(new[] { 0, 2 }, Sorted(r));
            Assert.True(r.IsUniversal(2));
            Assert.False(r.IsUniversal(0));
        }

        [Fact]
        public void Hide_universal_drops_them()
        {
            var idx = Library(out _, CatsWithAnywhere());
            var s = Inc("Sitting", "Chair");
            s.ShowUniversal.Remove("place");
            Assert.Equal(new[] { 0 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Gender_filter_does_not_add_untagged_poses_by_default()
        {
            var idx = Library(out _);
            var r = idx.Evaluate(Inc("Standing", "Male"));
            Assert.Equal(new[] { 4 }, Sorted(r));
        }

        [Fact]
        public void Counts_reflect_adding_tag()
        {
            var idx = Library(out _, CatsWithAnywhere());
            var r = idx.Evaluate(Inc("Sitting"));
            // adding Chair: chair_sit + universal any_sit
            Assert.Equal(2, r.CountIfToggled["Chair"]);
            // adding Standing (same category, OR): 4 sitting + 3 standing
            Assert.Equal(7, r.CountIfToggled["Standing"]);
        }

        [Fact]
        public void Zero_count_tags_reported_as_zero()
        {
            var idx = Library(out _);
            var r = idx.Evaluate(Inc("Sitting"));
            Assert.Equal(0, r.CountIfToggled["Posing"]);
        }

        [Fact]
        public void Text_search_matches_name_or_path()
        {
            var idx = Library(out _);
            var s = new FilterState { Search = "SUB/" };
            Assert.Equal(new[] { 5 }, Sorted(idx.Evaluate(s)));
            s.Search = "sofa";
            Assert.Equal(new[] { 1 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Invalid_regex_sets_error_and_ignores_text_filter()
        {
            var idx = Library(out _);
            var s = Inc("Standing");
            s.Search = "([";
            s.Regex = true;
            var r = idx.Evaluate(s);
            Assert.NotNull(r.RegexError);
            Assert.Equal(new[] { 4, 5, 6 }, Sorted(r));
        }

        [Fact]
        public void Regex_search_is_case_insensitive()
        {
            var idx = Library(out _);
            var s = new FilterState { Search = "^STAND", Regex = true };
            Assert.Equal(new[] { 4, 5 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Folder_non_recursive_limits_to_direct_children()
        {
            var idx = Library(out _);
            var s = new FilterState { Folder = "b", FolderRecursive = false };
            Assert.Equal(new[] { 3, 4 }, Sorted(idx.Evaluate(s)));
            s.FolderRecursive = true;
            Assert.Equal(new[] { 3, 4, 5 }, Sorted(idx.Evaluate(s)));
            s.Folder = "";
            s.FolderRecursive = false;
            Assert.Equal(new[] { 6 }, Sorted(idx.Evaluate(s)));
        }

        [Fact]
        public void Thumbs_and_groups_tri_state()
        {
            var idx0 = Library(out var items);
            items[1].HasThumb = false;
            items[2].GroupId = "g1";
            var idx = new FacetIndex(items, Cats);
            Assert.Equal(new[] { 1 }, Sorted(idx.Evaluate(new FilterState { Thumbs = TriState.Without })));
            Assert.Equal(new[] { 2 }, Sorted(idx.Evaluate(new FilterState { Groups = TriState.Only })));
            Assert.DoesNotContain(2, idx.Evaluate(new FilterState { Groups = TriState.Without }).Matches);
        }

        [Fact]
        public void Group_visible_when_a_member_matches()
        {
            Library(out var items);
            items[4].GroupId = "pair";
            items[5].GroupId = "pair";
            var idx = new FacetIndex(items, Cats);
            var r = idx.Evaluate(Inc("Male"));
            Assert.Contains("pair", r.GroupsVisible);
            Assert.DoesNotContain(5, r.Matches);
        }

        [Fact]
        public void Sort_by_name_and_direction()
        {
            var idx = Library(out _);
            var s = new FilterState { Sort = SortMode.Name, Ascending = true, Folder = "a" };
            Assert.Equal(new[] { 2, 0, 1 }, idx.Evaluate(s).Matches);
            s.Ascending = false;
            Assert.Equal(new[] { 1, 0, 2 }, idx.Evaluate(s).Matches);
        }

        [Fact]
        public void Sort_last_used_puts_used_first_when_descending()
        {
            var idx = Library(out _);
            var s = new FilterState { Sort = SortMode.LastUsed, Ascending = false };
            Assert.Equal(2, idx.Evaluate(s).Matches[0]);
        }

        [Fact]
        public void Empty_library_returns_empty_result()
        {
            var idx = new FacetIndex(new List<FacetItem>(), Cats);
            var r = idx.Evaluate(Inc("Sitting"));
            Assert.Empty(r.Matches);
            Assert.Null(r.RegexError);
        }

        [Fact]
        public void Tags_are_case_insensitive()
        {
            var idx = Library(out _);
            Assert.Equal(new[] { 4, 5, 6 }, Sorted(idx.Evaluate(Inc("standing"))));
        }
    }
}
