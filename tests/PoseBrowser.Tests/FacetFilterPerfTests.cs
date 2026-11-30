using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public class FacetFilterPerfTests
    {
        [Fact]
        [Trait("Category", "Perf")]
        public void Evaluate_10k_under_10ms()
        {
            string[] vocab = { "Standing", "Sitting", "Lying", "Kneeling", "Floor", "Bed", "Sofa", "Chair", "Posing", "Dancing", "Combat", "Male", "Female", "Phone", "Yoga" };
            var rnd = new Random(7);
            var items = new List<FacetItem>();
            for (int i = 0; i < 10000; i++)
            {
                int n = 1 + rnd.Next(4);
                items.Add(new FacetItem
                {
                    Index = i,
                    RelPath = "folder" + (i % 40) + "/pose" + i + ".png",
                    NameLower = "pose" + i,
                    Tags = Enumerable.Range(0, n).Select(_ => vocab[rnd.Next(vocab.Length)]).Distinct().ToArray(),
                    HasThumb = i % 3 != 0,
                    GroupId = i % 25 == 0 ? "g" + (i / 50) : null,
                    ModifiedTicks = rnd.Next(),
                    CreatedTicks = rnd.Next(),
                    LastUsedTicks = rnd.Next()
                });
            }
            var idx = new FacetIndex(items, TagCategories.Seed(vocab));
            var s = new FilterState { Search = "pose1", Sort = SortMode.Name };
            s.Include.Add("Sitting");
            s.Include.Add("Chair");
            s.Include.Add("Sofa");
            s.Exclude.Add("Floor");
            idx.Evaluate(s);
            var times = new List<double>();
            for (int k = 0; k < 20; k++)
            {
                var sw = Stopwatch.StartNew();
                idx.Evaluate(s);
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            Assert.True(times[10] < 10.0, "median " + times[10] + " ms");
        }
    }
}
