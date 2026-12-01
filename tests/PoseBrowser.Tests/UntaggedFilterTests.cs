using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class UntaggedFilterTests
    {
        private static FacetIndex Lib()
        {
            var items = new List<FacetItem>
            {
                new FacetItem { Index = 0, RelPath = "a.png", NameLower = "a", Tags = new[] { "Sitting" }, HasThumb = true },
                new FacetItem { Index = 1, RelPath = "b.png", NameLower = "b", Tags = new string[0], HasThumb = true },
                new FacetItem { Index = 2, RelPath = "c.png", NameLower = "c", Tags = new[] { "Standing" }, HasThumb = true },
                new FacetItem { Index = 3, RelPath = "sub/d.png", NameLower = "d", Tags = new string[0], HasThumb = true },
            };
            return new FacetIndex(items, TagCategories.Seed(new string[0]));
        }

        [Fact]
        public void Untagged_alone_shows_only_untagged()
        {
            var s = new FilterState { IncludeUntagged = true };
            Assert.Equal(new[] { 1, 3 }, Lib().Evaluate(s).Matches.OrderBy(x => x).ToArray());
        }

        [Fact]
        public void Untagged_is_ored_with_tag_includes()
        {
            var s = new FilterState { IncludeUntagged = true };
            s.Include.Add("Sitting");
            Assert.Equal(new[] { 0, 1, 3 }, Lib().Evaluate(s).Matches.OrderBy(x => x).ToArray());
        }

        [Fact]
        public void Untagged_still_respects_folder_and_search()
        {
            var s = new FilterState { IncludeUntagged = true, Folder = "sub", FolderRecursive = false };
            Assert.Equal(new[] { 3 }, Lib().Evaluate(s).Matches.ToArray());
        }

        [Fact]
        public void Untagged_count_reported()
        {
            var s = new FilterState();
            s.Include.Add("Sitting");
            Assert.Equal(3, Lib().Evaluate(s).UntaggedCountIfToggled);
        }

        [Fact]
        public void Untagged_survives_json_roundtrip()
        {
            var s = new FilterState { IncludeUntagged = true };
            Assert.True(FilterStateJson.Parse(FilterStateJson.Write(s)).IncludeUntagged);
        }
    }
}
