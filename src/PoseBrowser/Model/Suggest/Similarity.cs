using System;
using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>One scored tag from one source (0..1) with a short English reason.</summary>
    public readonly struct Scored
    {
        public readonly string Tag;
        public readonly float Score;
        public readonly string Reason;

        public Scored(string tag, float score, string reason)
        {
            Tag = tag;
            Score = score;
            Reason = reason;
        }

        public override string ToString() => $"{Tag} {Score:0.00} ({Reason})";
    }

    /// <summary>k nearest labelled fingerprints within a radius (spec §4.3). Brute force with early exit; built once per pass.</summary>
    public sealed class KnnIndex
    {
        public const int K = 9;
        public const int MinVotes = 5;
        public const float Radius = 0.8f;

        private readonly float[] _data;
        private readonly string[][] _tags;
        private readonly int _dim, _n;

        public KnnIndex(IReadOnlyList<(float[] fp, string[] tags)> labelled)
        {
            _dim = labelled.Count > 0 ? labelled[0].fp.Length : 0;
            var rows = labelled.Where(l => l.fp != null && l.fp.Length == _dim && _dim > 0 && l.tags != null && l.tags.Length > 0).ToList();
            _n = rows.Count;
            _data = new float[_n * _dim];
            _tags = new string[_n][];
            for (int i = 0; i < _n; i++)
            {
                Array.Copy(rows[i].fp, 0, _data, i * _dim, _dim);
                _tags[i] = rows[i].tags;
            }
            _rowOf = new int[labelled.Count];
            int r = 0;
            for (int i = 0; i < labelled.Count; i++)
                _rowOf[i] = labelled[i].fp != null && labelled[i].fp.Length == _dim && _dim > 0 && labelled[i].tags != null && labelled[i].tags.Length > 0 ? r++ : -1;
        }

        private readonly int[] _rowOf;

        public int Count => _n;

        /// <param name="exclude">Index into the labelled list given to the constructor to leave out (the query itself), or -1.</param>
        public IEnumerable<Scored> Query(float[] fp, int exclude = -1)
        {
            if (_n == 0 || fp == null || fp.Length != _dim) return Enumerable.Empty<Scored>();
            int skip = exclude >= 0 && exclude < _rowOf.Length ? _rowOf[exclude] : -1;
            var bestD = new float[K];
            var bestI = new int[K];
            int have = 0;
            float limit = Radius * Radius;
            for (int i = 0; i < _n; i++)
            {
                if (i == skip) continue;
                float bound = have < K ? limit : Math.Min(limit, bestD[have - 1]);
                float d = 0;
                int o = i * _dim;
                for (int j = 0; j < _dim && d <= bound; j++)
                {
                    float x = _data[o + j] - fp[j];
                    d += x * x;
                }
                if (d > bound) continue;
                int pos = have < K ? have++ : K - 1;
                while (pos > 0 && bestD[pos - 1] > d)
                {
                    bestD[pos] = bestD[pos - 1];
                    bestI[pos] = bestI[pos - 1];
                    pos--;
                }
                bestD[pos] = d;
                bestI[pos] = i;
            }
            if (have < MinVotes) return Enumerable.Empty<Scored>();
            var votes = new Dictionary<string, (int n, float dmin)>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < have; k++)
                foreach (var t in _tags[bestI[k]])
                {
                    float dist = (float)Math.Sqrt(bestD[k]);
                    votes[t] = votes.TryGetValue(t, out var v) ? (v.n + 1, Math.Min(v.dmin, dist)) : (1, dist);
                }
            var result = new List<Scored>();
            foreach (var kv in votes)
            {
                if (kv.Value.n < MinVotes) continue;
                float share = kv.Value.n / (float)K;
                float score = share * (1f - kv.Value.dmin / Radius * 0.5f);
                result.Add(new Scored(kv.Key, score, $"like {kv.Value.n} poses tagged {kv.Key}"));
            }
            return result;
        }
    }

    public static class Similarity
    {
        public static IEnumerable<Scored> Knn(float[] fp, IReadOnlyList<(float[] fp, string[] tags)> labelled, int exclude = -1) =>
            new KnnIndex(labelled).Query(fp, exclude);

        /// <summary>Learned word → tag links: a word seen in ≥ <paramref name="minCount"/> labelled poses whose share carrying
        /// the tag is ≥ <paramref name="minShare"/>.</summary>
        public static Dictionary<string, List<(string tag, float share)>> WordCorrelation(
            IReadOnlyList<(string[] words, string[] tags)> labelled, int minCount = 6, float minShare = 0.7f)
        {
            var wordCount = new Dictionary<string, int>(StringComparer.Ordinal);
            var pair = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            foreach (var (words, tags) in labelled)
                foreach (var w in words.Distinct(StringComparer.Ordinal))
                {
                    wordCount[w] = wordCount.TryGetValue(w, out int c) ? c + 1 : 1;
                    if (!pair.TryGetValue(w, out var tc)) pair[w] = tc = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var t in tags.Distinct(StringComparer.OrdinalIgnoreCase))
                        tc[t] = tc.TryGetValue(t, out int x) ? x + 1 : 1;
                }
            var result = new Dictionary<string, List<(string tag, float share)>>(StringComparer.Ordinal);
            foreach (var kv in wordCount)
            {
                if (kv.Value < minCount) continue;
                foreach (var tc in pair[kv.Key])
                {
                    float share = tc.Value / (float)kv.Value;
                    if (share < minShare) continue;
                    if (!result.TryGetValue(kv.Key, out var list)) result[kv.Key] = list = new List<(string, float)>();
                    list.Add((tc.Key, share));
                }
            }
            return result;
        }
    }
}
