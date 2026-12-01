using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Tag suggestions (Follow-up project 2) and CJK name translation. The engine runs on a worker
    /// (<see cref="SuggestionRunner"/>); here we build its input on the main thread, adopt results and write accepted tags.</summary>
    internal sealed partial class PoseBrowserController
    {
        private SuggestionStore _suggestStore = null!;
        private SuggestionRunner _suggestRunner = null!;
        private TranslationCache _translations = null!;
        private Dictionary<long, string>? _animNames;
        private float _suggestDueAt = -1f, _rebuildFacetsAt = -1f, _nextTranslationSave, _nextTranslateAt;
        private readonly Queue<string> _translateQueue = new Queue<string>();
        private readonly HashSet<string> _translateQueued = new HashSet<string>(StringComparer.Ordinal);
        private volatile bool _xuaUpdated;
        private readonly Dictionary<int, List<Suggestion>> _byPose = new Dictionary<int, List<Suggestion>>();
        private readonly Dictionary<string, List<Suggestion>> _byGroup = new Dictionary<string, List<Suggestion>>(StringComparer.Ordinal);
        private static readonly List<Suggestion> NoSuggestions = new List<Suggestion>();

        /// <summary>The newest suggestion set (null until the first pass finished or when suggestions are off).</summary>
        public SuggestionSet? Suggestions { get; private set; }

        /// <summary>Incremented whenever <see cref="Suggestions"/> changes (UI caches key on it).</summary>
        public int SuggestionVersion { get; private set; }

        public bool SuggestionsEnabled => PoseBrowserNextConfig.SuggestionsEnabled?.Value ?? true;
        public bool SuggestionsBusy => _suggestRunner.Busy || _suggestDueAt > 0;

        private void InitSuggestions()
        {
            _suggestStore = new SuggestionStore(Path.Combine(ConfigDir, "pose_tag_suggest.tsv"));
            _suggestStore.Load();
            _suggestRunner = new SuggestionRunner(_suggestStore, TagDictionary.Load());
            _translations = new TranslationCache(Path.Combine(ConfigDir, "pose_name_translations.tsv"));
            _translations.Load();
#if HS2 || AI
            Library.FeatureExtractor = PoseFeatureExtractor.Extract; // reference skeleton is HS2/AI only (KKS: no posture)
            Library.FeatureVersion = PoseFeatureExtractor.Version;
#endif
            if (PoseBrowserNextConfig.SuggestionsEnabled != null)
                PoseBrowserNextConfig.SuggestionsEnabled.SettingChanged += (_, __) =>
                {
                    if (!SuggestionsEnabled) ClearSuggestions();
                    else ScheduleSuggestions();
                };
            if (PoseBrowserNextConfig.SuggestionsMinScore != null)
                PoseBrowserNextConfig.SuggestionsMinScore.SettingChanged += (_, __) => ScheduleSuggestions();
            StudioAutoTranslation.TranslationsUpdated += () => _xuaUpdated = true;
        }

        /// <summary>Debounced: a pass starts 2 s after the last library/tag change.</summary>
        private void ScheduleSuggestions()
        {
            _suggestRunner.Invalidate(); // a pass running on the old tags must not come back
            _suggestDueAt = Time.realtimeSinceStartup + 2f;
        }

        /// <summary>Drops the current set (library order changed or suggestions turned off).</summary>
        private void ClearSuggestions()
        {
            _suggestRunner.Invalidate();
            Suggestions = null;
            _byPose.Clear();
            _byGroup.Clear();
            SuggestionVersion++;
        }

        private void SuggestTick(float now)
        {
            if (SuggestionsEnabled && _suggestDueAt > 0 && now >= _suggestDueAt && !Library.Scanning && Items.Count > 0)
            {
                _suggestDueAt = -1f;
                _suggestRunner.MinScore = PoseBrowserNextConfig.SuggestionsMinScore?.Value ?? 0.55f;
                _suggestRunner.Request(BuildSuggestInput());
            }
            var set = _suggestRunner.Poll();
            if (set != null) AdoptSuggestions(set);

            TranslationPump(now);
            if (_rebuildFacetsAt > 0 && now >= _rebuildFacetsAt)
            {
                _rebuildFacetsAt = -1f;
                RebuildFacets();
            }
            if (now >= _nextTranslationSave)
            {
                _nextTranslationSave = now + 10f;
                _translations.SaveIfDirty();
                if (_suggestStore.Dirty) _suggestStore.Save();
            }
        }

        private void FlushSuggestionSaves()
        {
            _translations.SaveIfDirty();
            if (_suggestStore.Dirty) _suggestStore.Save();
        }

        private SuggestInput BuildSuggestInput()
        {
            var input = new SuggestInput();
            var members = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                var e = Entries[i];
                input.Poses.Add(new PoseIn
                {
                    Index = i,
                    Rel = e.RelPath,
                    Name = it.DisplayName ?? "",
                    Sex = e.Sex,
                    GroupId = it.GroupId,
                    F = e.Features,
                    AnimName = AnimName(e),
                    OwnTags = it.Tags.ToArray()
                });
                if (!string.IsNullOrEmpty(it.GroupId))
                {
                    if (!members.TryGetValue(it.GroupId!, out var list)) members[it.GroupId!] = list = new List<int>();
                    list.Add(i);
                }
            }
            foreach (var g in _groupDb.GroupsById.Values)
                input.Groups.Add(new GroupIn
                {
                    Id = g.Id,
                    Name = g.Name ?? "",
                    Members = members.TryGetValue(g.Id, out var m) ? m.ToArray() : new int[0],
                    Tags = g.Tags.ToArray()
                });
            var cache = _translations;
            input.Translate = w => cache.TryGet(w, out var t) ? t : null;
            return input;
        }

        private void AdoptSuggestions(SuggestionSet set)
        {
            Suggestions = set;
            _byPose.Clear();
            _byGroup.Clear();
            foreach (var s in set.All)
            {
                if (s.Target == SuggestTarget.Pose)
                {
                    if (!_byPose.TryGetValue(s.PoseIndex, out var l)) _byPose[s.PoseIndex] = l = new List<Suggestion>();
                    l.Add(s);
                }
                else if (s.GroupId != null)
                {
                    if (!_byGroup.TryGetValue(s.GroupId, out var l)) _byGroup[s.GroupId] = l = new List<Suggestion>();
                    l.Add(s);
                }
            }
            foreach (var w in set.UntranslatedWords) EnqueueTranslation(w);
            SuggestionVersion++;
        }

        public IReadOnlyList<Suggestion> SuggestionsFor(int poseIndex) =>
            SuggestionsEnabled && _byPose.TryGetValue(poseIndex, out var l) ? l : NoSuggestions;

        public IReadOnlyList<Suggestion> SuggestionsForGroup(string groupId) =>
            SuggestionsEnabled && _byGroup.TryGetValue(groupId, out var l) ? l : NoSuggestions;

        /// <summary>Writes <paramref name="accept"/> (optionally under another tag name / into a category for new tags) and
        /// remembers <paramref name="rejectRest"/> as rejected. One metadata refresh for the whole batch.</summary>
        public void AcceptSuggestions(IEnumerable<Suggestion> accept, IEnumerable<Suggestion> rejectRest, string? tagName = null, string? categoryId = null)
        {
            var acc = accept.ToList();
            var rej = rejectRest.ToList();
            foreach (var grp in acc.GroupBy(s => (tagName ?? s.Tag).Trim(), StringComparer.OrdinalIgnoreCase))
            {
                string tag = grp.Key;
                if (tag.Length == 0) continue;
                if (categoryId != null && Categories.Get(categoryId) != null) Categories.Assign(tag, categoryId);
                else if (grp.First().IsNewTag && grp.First().NewTagCategory is string cat && Categories.Get(cat) != null
                         && Categories.CategoryOf(tag) == TagCategories.OtherId)
                    Categories.Assign(tag, cat);
                foreach (var s in grp)
                {
                    if (s.Target == SuggestTarget.Pose && s.PoseIndex >= 0 && s.PoseIndex < Items.Count &&
                        string.Equals(Entries[s.PoseIndex].RelPath, s.Key, StringComparison.OrdinalIgnoreCase))
                        _tagDb.AddTags(Items[s.PoseIndex], new[] { tag });
                    else if (s.Target == SuggestTarget.Group && s.GroupId != null && _groupDb.TryGetGroup(s.GroupId) is PoseGroup g)
                    {
                        var tags = new HashSet<string>(g.Tags, StringComparer.OrdinalIgnoreCase) { tag };
                        _groupDb.SetGroupTags(g.Id, tags);
                    }
                }
            }
            foreach (var s in rej) _suggestStore.Reject(s.Target, s.Key, s.Tag);
            if (acc.Count > 0 && (categoryId != null || acc.Any(a => a.IsNewTag))) SaveCategories();
            DropFromCurrent(acc.Concat(rej));
            if (acc.Count > 0) RefreshMetadata();
            if (rej.Count > 0) _suggestStore.Save();
            if (acc.Count > 0) Message($"Added tags to {acc.Count} pose(s)/group(s).");
        }

        public void RejectSuggestion(Suggestion s) => AcceptSuggestions(new Suggestion[0], new[] { s });

        public void ResetRejections()
        {
            _suggestStore.Clear();
            _suggestStore.Save();
            ScheduleSuggestions();
        }

        // Removes handled suggestions from the current set at once, so the UI does not wait for the next pass.
        private void DropFromCurrent(IEnumerable<Suggestion> handled)
        {
            var set = Suggestions;
            if (set == null) return;
            var gone = new HashSet<Suggestion>(handled);
            if (gone.Count == 0) return;
            set.All.RemoveAll(gone.Contains);
            var buckets = set.ByTag.ToList();
            foreach (var b in buckets) b.Items.RemoveAll(gone.Contains);
            set.ByTag = buckets.Where(b => b.Items.Count > 0).ToList();
            AdoptSuggestions(set);
        }

        // ------------------------------------------------------------------ base animation names

        private string? AnimName(PoseEntry e)
        {
            if (e.AnimGroup < 0) return null;
            if (_animNames == null)
            {
                _animNames = new Dictionary<long, string>();
                try
                {
                    var info = Singleton<Studio.Info>.Instance;
                    foreach (var g in info.dicAnimeLoadInfo)
                        foreach (var c in g.Value)
                            foreach (var n in c.Value)
                                _animNames[AnimKey(g.Key, c.Key, n.Key)] = n.Value.name;
                }
                catch (Exception ex)
                {
                    SandboxServices.Log.LogWarning("PoseBrowser: base animation names unavailable: " + ex.Message);
                }
            }
            return _animNames.TryGetValue(AnimKey(e.AnimGroup, e.AnimCategory, e.AnimNo), out var name) ? name : null;
        }

        private static long AnimKey(int g, int c, int n) => ((long)(g & 0xFFFFF) << 40) | ((long)(c & 0xFFFFF) << 20) | (uint)(n & 0xFFFFF);

        // ------------------------------------------------------------------ translation (spec §5)

        private bool TranslateEnabled => PoseBrowserNextConfig.TranslateNames?.Value ?? true;
        private bool ShowTranslated => PoseBrowserNextConfig.ShowTranslatedNames?.Value ?? true;

        /// <summary>The name to show: the cached English translation of a CJK name, else the original (queued for XUA).</summary>
        public string Translated(string? source)
        {
            string s = source ?? "";
            if (!ShowTranslated || !TranslationCache.HasCjk(s)) return s;
            if (_translations.TryGet(s, out var t)) return t;
            EnqueueTranslation(s);
            return s;
        }

        public string DisplayNameOf(PoseGridItem item) => Translated(item.DisplayName);

        public string DisplayFolderName(string name) => Translated(name);

        /// <summary>Original name when the shown name is a translation, else null.</summary>
        public string? OriginalNameIfTranslated(PoseGridItem item)
        {
            string shown = DisplayNameOf(item);
            return string.Equals(shown, item.DisplayName, StringComparison.Ordinal) ? null : item.DisplayName;
        }

        /// <summary>Names AutoTranslator answered with something that is not a translation: not asked again this session
        /// (asking again would only get the same answer and rebuild the view every time).</summary>
        private readonly HashSet<string> _translateRejected = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Stores an answer; true when the cache changed (the view then needs a rebuild).</summary>
        private bool TakeTranslation(string source, string result)
        {
            _translateQueued.Remove(source);
            if (_translations.Put(source, result)) return true;
            if (!TranslationCache.IsUsable(source, result)) _translateRejected.Add(source);
            return false;
        }

        private void EnqueueTranslation(string s)
        {
            if (!TranslateEnabled || string.IsNullOrEmpty(s) || !TranslationCache.HasCjk(s)) return;
            if (_translations.TryGet(s, out _) || _translateRejected.Contains(s)) return;
            if (_translateQueued.Add(s)) _translateQueue.Enqueue(s);
        }

        // ≤ 20 new XUA requests per second; results arrive through TranslationsUpdated.
        private void TranslationPump(float now)
        {
            if (!TranslateEnabled) return;
            bool changed = false;
            if (_xuaUpdated)
            {
                _xuaUpdated = false;
                foreach (var s in _translateQueued.ToList())
                    if (StudioAutoTranslation.TryGetCached(s, out var t) && !string.Equals(s, t, StringComparison.Ordinal))
                        changed |= TakeTranslation(s, t);
            }
            while (_translateQueue.Count > 0 && now >= _nextTranslateAt)
            {
                _nextTranslateAt = now + 0.05f;
                string s = _translateQueue.Dequeue();
                if (!StudioAutoTranslation.IsAvailable)
                {
                    _translateQueue.Clear();
                    _translateQueued.Clear();
                    break;
                }
                string r = StudioAutoTranslation.Resolve(s); // sync when XUA has it cached, else queued async
                if (!string.Equals(r, s, StringComparison.Ordinal))
                    changed |= TakeTranslation(s, r);
            }
            if (changed)
            {
                ViewVersion++;
                if (_rebuildFacetsAt < 0) _rebuildFacetsAt = now + 3f; // search also matches translated names
                ScheduleSuggestionsIfWordsPending();
            }
        }

        private void ScheduleSuggestionsIfWordsPending()
        {
            if (Suggestions != null && Suggestions.UntranslatedWords.Any(w => _translations.TryGet(w, out _))) ScheduleSuggestions();
        }

        /// <summary>Lower-case search text of a pose: its name plus the cached translation.</summary>
        private string SearchName(PoseGridItem it)
        {
            string n = it.DisplayName ?? "";
            if (TranslationCache.HasCjk(n) && _translations.TryGet(n, out var t)) n += " " + t;
            return n.ToLowerInvariant();
        }

        // ------------------------------------------------------------------ keep rejections with moved files

        private void RemapSuggestPose(string oldRel, string newRel)
        {
            _suggestStore.RemapPose(oldRel, newRel);
        }

        private void RemapSuggestFolder(string oldRel, string newRel)
        {
            _suggestStore.RemapFolder(oldRel, newRel);
        }
    }
}
