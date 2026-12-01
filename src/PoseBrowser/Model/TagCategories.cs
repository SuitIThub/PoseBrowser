using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    public sealed class TagCategory
    {
        public string Id = "";
        public string Name = "";
        public int Order;

        /// <summary>A pose without any tag of this category counts as matching every tag of it
        /// ("no place tag = fits anywhere").</summary>
        public bool MissingMeansAny;
    }

    /// <summary>Tag → category map (spec §6.1), stored in <c>pose_tag_categories.tsv</c>. The tags themselves stay in
    /// the tag/group databases. Unknown tags belong to "other", which always exists.</summary>
    public sealed class TagCategories
    {
        public const string OtherId = "other";
        private const string Header = "PB_TAG_CATEGORIES";

        private readonly List<TagCategory> _cats = new List<TagCategory>();
        private readonly Dictionary<string, string> _tagToCat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<TagCategory> Categories => _cats;

        /// <summary>Incremented on every change (consumers rebuild caches when it moves).</summary>
        public int Version { get; private set; }

        public TagCategory? Get(string id) => _cats.Find(c => c.Id == id);

        public string CategoryOf(string tag) =>
            tag != null && _tagToCat.TryGetValue(tag, out var id) && Get(id) != null ? id : OtherId;

        public IEnumerable<string> TagsIn(string categoryId) =>
            _tagToCat.Where(kv => kv.Value == categoryId).Select(kv => kv.Key);

        public void Assign(string tag, string categoryId)
        {
            if (string.IsNullOrEmpty(tag)) return;
            if (Get(categoryId) == null || categoryId == OtherId) _tagToCat.Remove(tag);
            else _tagToCat[tag] = categoryId;
            Version++;
        }

        public TagCategory Add(string name)
        {
            string baseId = new string((name ?? "cat").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (baseId.Length == 0) baseId = "cat";
            string id = baseId;
            for (int i = 2; Get(id) != null; i++) id = baseId + i;
            var c = new TagCategory { Id = id, Name = string.IsNullOrEmpty(name) ? id : name!, Order = _cats.Count };
            _cats.Add(c);
            KeepOtherLast();
            Version++;
            return c;
        }

        public void Remove(string id)
        {
            if (id == OtherId) return;
            _cats.RemoveAll(c => c.Id == id);
            foreach (var k in _tagToCat.Where(kv => kv.Value == id).Select(kv => kv.Key).ToList()) _tagToCat.Remove(k);
            Renumber();
            Version++;
        }

        public void Rename(string id, string name)
        {
            var c = Get(id);
            if (c == null || string.IsNullOrEmpty(name)) return;
            c.Name = name;
            Version++;
        }

        public void Move(string id, int newOrder)
        {
            var c = Get(id);
            if (c == null || id == OtherId) return;
            _cats.Remove(c);
            _cats.Insert(Math.Max(0, Math.Min(newOrder, _cats.Count)), c);
            KeepOtherLast();
            Version++;
        }

        public void SetMissingMeansAny(string id, bool value)
        {
            var c = Get(id);
            if (c == null) return;
            c.MissingMeansAny = value;
            Version++;
        }

        public static TagCategories Seed(IEnumerable<string> knownTags)
        {
            var t = new TagCategories();
            void Cat(string id, string name, bool any, params string[] tags)
            {
                t._cats.Add(new TagCategory { Id = id, Name = name, MissingMeansAny = any });
                foreach (var tag in tags) t._tagToCat[tag] = id;
            }
            Cat("posture", "Posture", false, "Standing", "Sitting", "Lying", "Kneeling", "Leaning", "Hanging");
            Cat("place", "Place", false, "Floor", "Bed", "Sofa", "Chair", "Table", "Pole");
            Cat("activity", "Activity", false, "Posing", "Dancing", "Combat", "Sport", "Yoga", "Bathing", "Hug", "Carrying",
                "Walking", "Talking", "Kissing", "Sex", "Oral", "Penetration", "Masturbation", "Fingering");
            Cat("prop", "Prop", false, "Phone", "Dildo");
            Cat("gender", "Gender", false, "Male", "Female"); // user decision 2026-12-01: untagged ≠ both genders in the filter
            Cat(OtherId, "Other", false);
            t.Renumber();
            _ = knownTags; // unknown tags fall into "other" implicitly
            return t;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append("\t3\n");
            foreach (var c in _cats)
                sb.Append("cat\t").Append(Clean(c.Id)).Append('\t').Append(Clean(c.Name)).Append('\t')
                  .Append(c.Order.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(c.MissingMeansAny ? '1' : '0').Append('\n');
            foreach (var kv in _tagToCat.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                sb.Append("tag\t").Append(Clean(kv.Key)).Append('\t').Append(Clean(kv.Value)).Append('\n');
            return sb.ToString();
        }

        public static TagCategories Parse(string tsv)
        {
            var t = new TagCategories();
            var tags = new List<KeyValuePair<string, string>>();
            int version = 1;
            foreach (var raw in (tsv ?? "").Split('\n'))
            {
                var cols = raw.TrimEnd('\r').Split('\t');
                if (cols.Length >= 2 && cols[0] == Header) int.TryParse(cols[1], out version);
                if (cols.Length >= 5 && cols[0] == "cat" && cols[1].Length > 0 && t.Get(cols[1]) == null)
                {
                    int.TryParse(cols[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int order);
                    t._cats.Add(new TagCategory { Id = cols[1], Name = cols[2].Length > 0 ? cols[2] : cols[1], Order = order, MissingMeansAny = cols[4] == "1" });
                }
                else if (cols.Length >= 3 && cols[0] == "tag" && cols[1].Length > 0)
                {
                    tags.Add(new KeyValuePair<string, string>(cols[1], cols[2]));
                }
            }
            // Older files were seeded with "fits anywhere" for gender (v1) and place (v1, v2). User decision
            // 2026-12-01: filters are exclusive by default — switch both off once; the editor can turn them on again.
            if (version < 2 && t.Get("gender") is { } g) g.MissingMeansAny = false;
            if (version < 3 && t.Get("place") is { } pl) pl.MissingMeansAny = false;
            if (t.Get(OtherId) == null) t._cats.Add(new TagCategory { Id = OtherId, Name = "Other", Order = int.MaxValue });
            t._cats.Sort((a, b) => a.Order.CompareTo(b.Order));
            t.KeepOtherLast();
            foreach (var kv in tags)
                if (t.Get(kv.Value) != null && kv.Value != OtherId) t._tagToCat[kv.Key] = kv.Value;
            return t;
        }

        private void KeepOtherLast()
        {
            var other = Get(OtherId);
            if (other != null)
            {
                _cats.Remove(other);
                _cats.Add(other);
            }
            Renumber();
        }

        private void Renumber()
        {
            for (int i = 0; i < _cats.Count; i++) _cats[i].Order = i;
        }

        private static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
