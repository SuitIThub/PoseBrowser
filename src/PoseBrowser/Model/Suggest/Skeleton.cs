using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Reference skeleton of a standard HS2 body (dumped once in game, plan Task 3). FK rows give each FK bone's
    /// offset in its FK parent's frame and the rotation of its direct transform parent relative to that FK parent; Studio
    /// FK replaces a bone's localRotation, so bone world rotation = parentWorld · q · Euler(fk.rot). IK rows name the
    /// IK target keys (targets live in the character root frame).</summary>
    public sealed class Skeleton
    {
        public sealed class Bone
        {
            public int Key, ParentKey;
            public string Name = "";
            public V3 Offset;
            public Q ParentRot;
        }

        private readonly Dictionary<int, Bone> _fk = new Dictionary<int, Bone>();
        private readonly List<Bone> _order = new List<Bone>(); // parents before children
        private readonly Dictionary<string, int> _ikByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _fkByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, int> FkKeys => _fkByName;

        /// <summary>IK target key by a short name: hips, shoulder_L, elbo_L, arm_L, thigh_L, knee_L, leg_L (and _R).</summary>
        public bool TryIk(string shortName, out int key) => _ikByName.TryGetValue(shortName, out key);

        public bool TryFk(string boneName, out int key) => _fkByName.TryGetValue(boneName, out key);

        /// <summary>The dump stored Studio object dicKeys. Pose files key FK bones by bone number: for the main body + fingers
        /// (dicKeys 1–52, created in bone-number order) that is dicKey − 1 — verified against 50 real poses applied in
        /// game. Other bones (breasts, skirt, toes) are not needed and map to −1.</summary>
        public static int FkFileKey(int dicKey) => dicKey >= 1 && dicKey <= 52 ? dicKey - 1 : -1;

        public static Skeleton Parse(string tsv)
        {
            var ikRows = new List<(int dicKey, string name)>();
            var s = new Skeleton();
            var inv = CultureInfo.InvariantCulture;
            foreach (var raw in (tsv ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                var c = line.Split('\t');
                if (c.Length < 11) continue;
                float F(int i) => float.Parse(c[i], NumberStyles.Float, inv);
                int key = int.Parse(c[1], inv);
                if (c[0] == "ik")
                {
                    // "f_t_knee_L(work)" → "knee_L"
                    string n = c[2];
                    int p = n.IndexOf('(');
                    if (p >= 0) n = n.Substring(0, p);
                    if (n.StartsWith("f_t_", StringComparison.OrdinalIgnoreCase) || n.StartsWith("m_t_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(4);
                    ikRows.Add((key, n)); // file IK keys = target index (0–12) = order of the dicKeys
                    continue;
                }
                if (c[0] != "fk") continue;
                int fileKey = FkFileKey(key);
                if (fileKey < 0) continue;
                int parent = int.Parse(c[3], inv);
                var b = new Bone
                {
                    Key = fileKey,
                    Name = c[2],
                    ParentKey = parent < 0 ? -1 : FkFileKey(parent),
                    Offset = new V3(F(4), F(5), F(6)),
                    ParentRot = new Q(F(7), F(8), F(9), F(10))
                };
                s._fk[fileKey] = b;
                s._fkByName[b.Name] = key;
            }
            ikRows.Sort((x, y) => x.dicKey.CompareTo(y.dicKey));
            for (int i = 0; i < ikRows.Count; i++) s._ikByName[ikRows[i].name] = i;
            // topological order (parents first)
            var done = new HashSet<int>();
            void Visit(Bone b, int depth)
            {
                if (done.Contains(b.Key) || depth > 256) return;
                if (b.ParentKey >= 0 && s._fk.TryGetValue(b.ParentKey, out var p)) Visit(p, depth + 1);
                if (done.Add(b.Key)) s._order.Add(b);
            }
            foreach (var b in s._fk.Values) Visit(b, 0);
            return s;
        }

        private static readonly object Gate = new object();
        private static readonly Dictionary<int, Skeleton?> Cache = new Dictionary<int, Skeleton?>();

        /// <summary>Embedded reference skeleton for Studio sex 0 (male) / 1 (female); null when unknown or missing.</summary>
        public static Skeleton? ForSex(int sex)
        {
            if (sex != 0 && sex != 1) return null;
            lock (Gate)
            {
                if (Cache.TryGetValue(sex, out var s)) return s;
                string res = "PoseBrowserNext.Suggest.skeleton_hs2_" + (sex == 1 ? "female" : "male") + ".tsv";
                try
                {
                    using var st = typeof(Skeleton).Assembly.GetManifestResourceStream(res);
                    if (st != null)
                        using (var r = new StreamReader(st, Encoding.UTF8))
                            s = Parse(r.ReadToEnd());
                }
                catch (Exception)
                {
                    s = null;
                }
                Cache[sex] = s;
                return s;
            }
        }

        /// <summary>World (character-root frame, unscaled body units) positions of every FK bone, by name.
        /// Missing FK values count as zero rotation.</summary>
        public Dictionary<string, V3> SolveFk(PoseData d) => SolveFk(d, out _);

        public Dictionary<string, V3> SolveFk(PoseData d, out Dictionary<string, Q> rotations)
        {
            var pos = new Dictionary<int, V3>(_order.Count);
            var rot = new Dictionary<int, Q>(_order.Count);
            var byName = new Dictionary<string, V3>(_order.Count, StringComparer.OrdinalIgnoreCase);
            rotations = new Dictionary<string, Q>(_order.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var b in _order)
            {
                V3 pPos = V3.Zero;
                Q pRot = Q.Identity;
                if (b.ParentKey >= 0 && pos.TryGetValue(b.ParentKey, out var pp))
                {
                    pPos = pp;
                    pRot = rot[b.ParentKey];
                }
                V3 p = pPos + pRot.Rotate(b.Offset);
                Q local = d.FK.TryGetValue(b.Key, out var ca) ? Q.FromEuler(ca.Rot) : Q.Identity;
                Q r = pRot * b.ParentRot * local;
                pos[b.Key] = p;
                rot[b.Key] = r;
                byName[b.Name] = p;
                rotations[b.Name] = r;
            }
            return byName;
        }
    }
}
