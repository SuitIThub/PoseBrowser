using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Immutable per-pose input (built on the main thread).</summary>
    public sealed class PoseIn
    {
        /// <summary>The controller's item index; echoed back in <see cref="Suggestion.PoseIndex"/>.</summary>
        public int Index;
        public string Rel = "", Name = "";
        public int Sex = -1;
        public string? GroupId;
        public PoseFeatures? F;
        public string? AnimName;
        public string[] OwnTags = new string[0];
    }

    public sealed class GroupIn
    {
        public string Id = "", Name = "";
        /// <summary><see cref="PoseIn.Index"/> values of the members.</summary>
        public int[] Members = new int[0];
        public string[] Tags = new string[0];
    }

    public sealed class SuggestInput
    {
        public List<PoseIn> Poses = new List<PoseIn>();
        public List<GroupIn> Groups = new List<GroupIn>();
        /// <summary>Cached translation of a CJK word (null = none). Called on the worker: must be thread-safe and non-blocking.</summary>
        public Func<string, string?> Translate = _ => null;
        public int Generation;
    }

    public sealed class Suggestion
    {
        public SuggestTarget Target;
        /// <summary><see cref="PoseIn.Index"/> for pose targets, -1 for groups.</summary>
        public int PoseIndex = -1;
        public string? GroupId;
        /// <summary>Rel path (pose) or group id — the rejection key.</summary>
        public string Key = "";
        public string Tag = "";
        public float Score;
        public string[] Reasons = new string[0];
        public bool IsNewTag;
        public string? NewTagCategory;
        public bool Preselected;
        /// <summary>UI cache for the tooltip text (built once on first hover/draw).</summary>
        public string? UiTip;
    }

    public sealed class TagBucket
    {
        public string Tag = "";
        public bool IsNewTag;
        public string? Category;
        /// <summary>Score descending.</summary>
        public List<Suggestion> Items = new List<Suggestion>();
    }

    public sealed class SuggestionSet
    {
        public int Generation;
        public List<Suggestion> All = new List<Suggestion>();
        public IReadOnlyList<TagBucket> ByTag = new List<TagBucket>();
        /// <summary>Frequent CJK words that had no cached translation (the main thread queues them for XUA).</summary>
        public List<string> UntranslatedWords = new List<string>();
    }

    /// <summary>Merges all sources into suggestions (spec §4.4/4.5). Pure and engine-free; runs on a worker thread.</summary>
    public static class SuggestionEngine
    {
        public const float DictionaryWordScore = 0.65f;
        public const float UnknownWordScore = 0.6f;
        public const float TranslatedFactor = 0.93f;
        public const float CorrelationFactor = 0.8f;
        public const float GroupNameScore = 0.6f;
        public const float PreselectScore = 0.75f;

        private static bool IsGender(string tag) =>
            tag.Equals("Male", StringComparison.OrdinalIgnoreCase) || tag.Equals("Female", StringComparison.OrdinalIgnoreCase);

        private sealed class Acc
        {
            public float Score;
            public readonly List<(float s, string why)> Why = new List<(float, string)>();
            public string? Category;

            public void Add(float s, string why)
            {
                Score = 1f - (1f - Score) * (1f - Math.Max(0f, Math.Min(1f, s)));
                Why.Add((s, why));
            }

            public string[] Reasons() => Why.OrderByDescending(w => w.s).Select(w => w.why).Distinct().Take(3).ToArray();
        }

        public static SuggestionSet Run(SuggestInput input, SuggestionStore rejected, TagDictionary dict, float minScore = 0.55f)
        {
            var poses = input.Poses;
            var groupById = input.Groups.ToDictionary(g => g.Id, StringComparer.Ordinal);
            var posById = new Dictionary<int, int>();
            for (int i = 0; i < poses.Count; i++) posById[poses[i].Index] = i;

            // effective tags = own ∪ group
            var eff = new HashSet<string>[poses.Count];
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < poses.Count; i++)
            {
                var set = new HashSet<string>(poses[i].OwnTags, StringComparer.OrdinalIgnoreCase);
                if (poses[i].GroupId != null && groupById.TryGetValue(poses[i].GroupId!, out var g)) set.UnionWith(g.Tags);
                eff[i] = set;
                existing.UnionWith(set);
            }
            foreach (var g in input.Groups) existing.UnionWith(g.Tags);

            var acc = new Dictionary<string, Acc>[poses.Count];
            for (int i = 0; i < poses.Count; i++) acc[i] = new Dictionary<string, Acc>(StringComparer.OrdinalIgnoreCase);
            void Add(int i, string tag, float s, string why, string? cat = null)
            {
                if (!acc[i].TryGetValue(tag, out var a)) acc[i][tag] = a = new Acc();
                a.Add(s, why);
                a.Category ??= cat ?? dict.CategoryOf(tag);
            }

            // stage 1: posture + gender
            for (int i = 0; i < poses.Count; i++)
            {
                foreach (var s in Recognizers.Posture(poses[i].F, poses[i].AnimName, dict)) Add(i, s.Tag, s.Score, s.Reason, "posture");
                if (Recognizers.Gender(poses[i].Sex) is Scored gs) Add(i, gs.Tag, gs.Score, gs.Reason, "gender");
            }

            // stage 2: words
            var names = poses.Select(p => (p.Rel, p.Name)).ToList();
            var untranslated = new List<string>();
            foreach (var c in Words.Candidates(names, dict, input.Translate, existing, untranslated))
            {
                float s = c.FromDictionary ? DictionaryWordScore : UnknownWordScore;
                if (c.Translated) s *= TranslatedFactor;
                string why = c.Translated ? $"name: '{c.Word}' (translated)" : $"name: '{c.Word}'";
                foreach (int i in c.PoseIndices) Add(i, c.SuggestedTag, s, why, c.Category);
            }

            // stage 3: learned correlation + similarity (labels exclude gender — that comes from the header)
            var tokens = new List<string[]>(poses.Count);
            for (int i = 0; i < poses.Count; i++) tokens.Add(Words.Tokenize(poses[i].Rel, poses[i].Name, dict).ToArray());
            var labelledWords = new List<(string[] words, string[] tags)>();
            var labelledFp = new List<(float[] fp, string[] tags)>();
            var fpRow = new int[poses.Count];
            for (int i = 0; i < poses.Count; i++)
            {
                fpRow[i] = -1;
                var tags = eff[i].Where(t => !IsGender(t)).ToArray();
                if (tags.Length == 0) continue;
                labelledWords.Add((tokens[i], tags));
                if (poses[i].F != null && poses[i].F!.Fingerprint.Length > 0)
                {
                    fpRow[i] = labelledFp.Count;
                    labelledFp.Add((poses[i].F!.Fingerprint, tags));
                }
            }
            var corr = Similarity.WordCorrelation(labelledWords);
            var knn = new KnnIndex(labelledFp);
            for (int i = 0; i < poses.Count; i++)
            {
                foreach (var w in tokens[i])
                    if (corr.TryGetValue(w, out var links))
                        foreach (var (tag, share) in links)
                            Add(i, tag, share * CorrelationFactor, $"'{w}' is usually {tag}");
                if (knn.Count > 0 && poses[i].F != null && poses[i].F!.Fingerprint.Length > 0)
                    foreach (var s in knn.Query(poses[i].F!.Fingerprint, fpRow[i]))
                        Add(i, s.Tag, s.Score, s.Reason);
            }

            // drop what is effective or rejected
            for (int i = 0; i < poses.Count; i++)
                foreach (var tag in acc[i].Keys.ToList())
                    if (eff[i].Contains(tag) || rejected.IsRejected(SuggestTarget.Pose, poses[i].Rel, tag))
                        acc[i].Remove(tag);

            var result = new List<Suggestion>();

            // groups: lift majority member tags, plus group-name words; gender never goes to a group
            foreach (var g in input.Groups)
            {
                var members = g.Members.Where(posById.ContainsKey).Select(m => posById[m]).ToList();
                var groupTags = new HashSet<string>(g.Tags, StringComparer.OrdinalIgnoreCase);
                var gacc = new Dictionary<string, Acc>(StringComparer.OrdinalIgnoreCase);
                if (members.Count > 0)
                {
                    int need = members.Count / 2 + 1; // strict majority
                    foreach (var tag in members.SelectMany(m => acc[m].Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
                    {
                        if (IsGender(tag)) continue;
                        var have = members.Where(m => acc[m].ContainsKey(tag)).ToList();
                        if (have.Count < need) continue;
                        float mean = have.Average(m => acc[m][tag].Score);
                        var a = new Acc { Category = acc[have[0]][tag].Category };
                        a.Add(mean, $"{have.Count} of {members.Count} members");
                        foreach (var r in acc[have[0]][tag].Reasons().Take(2)) a.Why.Add((mean * 0.99f, r));
                        gacc[tag] = a;
                    }
                }
                foreach (var tok in Words.Tokenize("", g.Name, dict))
                    if (dict.TryTag(tok, out var tag) && !IsGender(tag))
                    {
                        if (!gacc.TryGetValue(tag, out var a)) gacc[tag] = a = new Acc { Category = dict.CategoryOf(tag) };
                        a.Add(GroupNameScore, $"group name: '{tok}'");
                    }
                foreach (var kv in gacc)
                {
                    if (groupTags.Contains(kv.Key) || rejected.IsRejected(SuggestTarget.Group, g.Id, kv.Key)) continue;
                    if (kv.Value.Score < minScore) continue;
                    // the group suggestion covers its members
                    foreach (int m in members) acc[m].Remove(kv.Key);
                    result.Add(Make(SuggestTarget.Group, -1, g.Id, g.Id, kv.Key, kv.Value, existing));
                }
            }

            for (int i = 0; i < poses.Count; i++)
                foreach (var kv in acc[i])
                    if (kv.Value.Score >= minScore)
                        result.Add(Make(SuggestTarget.Pose, poses[i].Index, poses[i].GroupId, poses[i].Rel, kv.Key, kv.Value, existing));

            var buckets = result
                .GroupBy(s => s.Tag, StringComparer.OrdinalIgnoreCase)
                .Select(grp => new TagBucket
                {
                    Tag = grp.First().Tag,
                    IsNewTag = grp.First().IsNewTag,
                    Category = grp.Select(x => x.NewTagCategory).FirstOrDefault(c => c != null),
                    Items = grp.OrderByDescending(x => x.Score).ToList()
                })
                .OrderByDescending(b => b.Items.Count).ThenBy(b => b.Tag, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new SuggestionSet { Generation = input.Generation, All = result, ByTag = buckets, UntranslatedWords = untranslated };
        }

        private static Suggestion Make(SuggestTarget t, int poseIndex, string? groupId, string key, string tag, Acc a, ISet<string> existing) =>
            new Suggestion
            {
                Target = t,
                PoseIndex = poseIndex,
                GroupId = groupId,
                Key = key,
                Tag = tag,
                Score = a.Score,
                Reasons = a.Reasons(),
                IsNewTag = !existing.Contains(tag),
                NewTagCategory = a.Category,
                Preselected = IsGender(tag) ? Recognizers.GenderPreselect && a.Score >= PreselectScore : a.Score >= PreselectScore
            };
    }

    /// <summary>Runs passes on a worker; only the newest requested generation is ever handed out (spec §6.3).</summary>
    public sealed class SuggestionRunner
    {
        private readonly SuggestionStore _store;
        private readonly TagDictionary _dict;
        private readonly object _lock = new object();
        private int _requested;
        private SuggestionSet? _done;
        private int _running;

        public SuggestionRunner(SuggestionStore store, TagDictionary dict)
        {
            _store = store;
            _dict = dict;
        }

        public float MinScore { get; set; } = 0.55f;

        public bool Busy => _running > 0;

        /// <summary>Starts a pass; returns its generation.</summary>
        public int Request(SuggestInput input)
        {
            int gen;
            lock (_lock) gen = ++_requested;
            input.Generation = gen;
            float min = MinScore;
            System.Threading.Interlocked.Increment(ref _running);
            Task.Run(() =>
            {
                try
                {
                    var set = SuggestionEngine.Run(input, _store, _dict, min);
                    lock (_lock)
                        if (set.Generation == _requested) _done = set;
                }
                catch (Exception)
                {
                    // a failed pass leaves the previous suggestions in place
                }
                finally
                {
                    System.Threading.Interlocked.Decrement(ref _running);
                }
            });
            return gen;
        }

        /// <summary>Tags or the library changed: results of passes started before now are thrown away.</summary>
        public void Invalidate()
        {
            lock (_lock)
            {
                _requested++;
                _done = null;
            }
        }

        /// <summary>Main thread: the newest finished set, once; null when nothing new.</summary>
        public SuggestionSet? Poll()
        {
            lock (_lock)
            {
                var d = _done;
                _done = null;
                return d != null && d.Generation == _requested ? d : null;
            }
        }
    }
}
