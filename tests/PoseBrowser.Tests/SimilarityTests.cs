using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class SimilarityTests
    {
        private static float[] Fp(float a, float b = 0) => new[] { a, b, 0f };

        private static List<(float[] fp, string[] tags)> Cluster(float at, string tag, int n, float spread = 0.05f) =>
            Enumerable.Range(0, n).Select(i => (Fp(at + spread * i / n, spread * (n - i) / n), new[] { tag })).ToList();

        [Fact]
        public void Knn_suggests_majority_tag()
        {
            var lab = Cluster(0, "Hug", 7).Concat(Cluster(5, "Combat", 10)).ToList();
            var r = Similarity.Knn(Fp(0.01f), lab).ToList();
            var hug = Assert.Single(r);
            Assert.Equal("Hug", hug.Tag);
            Assert.InRange(hug.Score, 0.3f, 1f);
            Assert.Contains("7 poses tagged Hug", hug.Reason);
        }

        [Fact]
        public void Knn_needs_five_of_nine()
        {
            var lab = Cluster(0, "Hug", 4).Concat(Cluster(0.02f, "Kiss", 5)).ToList();
            var r = Similarity.Knn(Fp(0.01f), lab).Select(s => s.Tag).ToList();
            Assert.Equal(new[] { "Kiss" }, r);
        }

        [Fact]
        public void Knn_far_neighbours_ignored()
        {
            var lab = Cluster(3, "Hug", 9);
            Assert.Empty(Similarity.Knn(Fp(0), lab));
        }

        [Fact]
        public void Knn_empty_training_returns_nothing()
        {
            Assert.Empty(Similarity.Knn(Fp(0), new List<(float[], string[])>()));
            Assert.Empty(Similarity.Knn(new float[0], Cluster(0, "Hug", 9)));
        }

        [Fact]
        public void Knn_skips_query_itself_when_excluded()
        {
            var lab = Cluster(0, "Hug", 5);
            var q = lab[0].fp;
            Assert.Empty(Similarity.Knn(q, lab, exclude: 0)); // only 4 others left
        }

        [Fact]
        public void Correlation_requires_min_count_and_share()
        {
            var lab = new List<(string[] words, string[] tags)>();
            for (int i = 0; i < 6; i++) lab.Add((new[] { "bunny" }, i < 5 ? new[] { "Posing" } : new string[0]));  // 5/6 = .83
            for (int i = 0; i < 5; i++) lab.Add((new[] { "rare" }, new[] { "Yoga" }));                              // only 5
            for (int i = 0; i < 10; i++) lab.Add((new[] { "mixed" }, i < 6 ? new[] { "Sitting" } : new string[0])); // .6
            var c = Similarity.WordCorrelation(lab);
            Assert.Equal("Posing", Assert.Single(c["bunny"]).tag);
            Assert.False(c.ContainsKey("rare"));
            Assert.False(c.ContainsKey("mixed"));
        }

        [Fact]
        public void Perf_3500_labelled_x_6500_queries_under_3s()
        {
            var rnd = new Random(1);
            float[] R() => Enumerable.Range(0, 36).Select(_ => (float)rnd.NextDouble()).ToArray();
            var lab = Enumerable.Range(0, 3500).Select(i => (R(), new[] { "T" + (i % 20) })).ToList();
            var queries = Enumerable.Range(0, 6500).Select(_ => R()).ToList();
            var index = new KnnIndex(lab);
            var sw = Stopwatch.StartNew();
            int n = 0;
            foreach (var q in queries) n += index.Query(q).Count();
            sw.Stop();
            Assert.True(sw.Elapsed.TotalSeconds < 3, $"took {sw.Elapsed.TotalSeconds:0.00}s");
        }
    }
}
