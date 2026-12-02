using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class FavouritesSelectionTests
    {
        private static FacetItem Item(int i, bool fav, string? group = null) => new FacetItem
        {
            Index = i, RelPath = "p" + i + ".png", NameLower = "p" + i, IsFavorite = fav, GroupId = group
        };

        [Fact]
        public void Favourites_only_keeps_the_favourites()
        {
            var idx = new FacetIndex(new[] { Item(0, true), Item(1, false), Item(2, true) }, TagCategories.Seed(new string[0]));
            Assert.Equal(3, idx.Evaluate(new FilterState()).Matches.Length);
            Assert.Equal(new[] { 0, 2 }, idx.Evaluate(new FilterState { FavoritesOnly = true }).Matches.OrderBy(i => i).ToArray());
            Assert.Equal(2, idx.FavoriteCount);
        }

        [Fact]
        public void Favourites_only_is_kept_in_clones_and_saved_filters()
        {
            var s = new FilterState { FavoritesOnly = true };
            Assert.True(s.Clone().FavoritesOnly);
            Assert.True(FilterStateJson.Parse(FilterStateJson.Write(s)).FavoritesOnly);
            Assert.False(FilterStateJson.Parse("{\"search\":\"\"}").FavoritesOnly);
        }

        [Fact]
        public void Select_all_none_and_invert_work_on_what_is_shown()
        {
            var poses = new[] { 1, 2, 3 };
            var groups = new[] { "g1", "g2" };
            var (ap, ag) = SelectionOps.All(poses, groups);
            Assert.Equal(poses, ap.OrderBy(x => x));
            Assert.Equal(groups, ag.OrderBy(x => x));

            // invert: shown ones flip, a selection outside the view (pose 9) stays
            var (ip, ig) = SelectionOps.Invert(poses, groups, new HashSet<int> { 2, 9 }, new HashSet<string> { "g1" });
            Assert.Equal(new[] { 1, 3, 9 }, ip.OrderBy(x => x));
            Assert.Equal(new[] { "g2" }, ig.ToArray());
        }
    }
}
