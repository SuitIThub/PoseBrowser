using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

// Calibration of the tag-suggestion recognizers against the user's tagged library (plan Task 5).
// Population for posture: poses whose effective tags (own ∪ group) contain any posture tag; a missing posture tag there
// counts as "no". Gender: header sex vs. Male/Female tags.
internal static class Program
{
    private const char TagDelim = '\x1e', MemberDelim = '\x1f';

    private static int Main(string[] args)
    {
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length < 2)
        {
            Console.WriteLine("usage: TagCalibration <poseRoot> <configDir> [animNames.tsv] [-sweep] [-engine]");
            return 1;
        }
        string root = args[0], cfg = args[1];
        string? animFile = args.Skip(2).FirstOrDefault(a => !a.StartsWith("-"));
        bool sweep = args.Contains("-sweep"), engine = args.Contains("-engine");

        var sw = Stopwatch.StartNew();
        string cache = Path.Combine(Path.GetTempPath(), "pb-calib-index.bin");
        var index = new LibraryIndex(root, cache) { FeatureExtractor = PoseFeatureExtractor.Extract };
        var entries = index.ScanAsync(CancellationToken.None).Result;
        Console.WriteLine($"scan: {entries.Count} poses, {index.LastScanHeaderReads} read, {sw.ElapsedMilliseconds} ms, features on {entries.Count(e => e.Features != null)}");

        var ownTags = ReadPoseTags(Path.Combine(cfg, "pose_tags.tsv"));
        var groups = ReadGroups(Path.Combine(cfg, "pose_groups.tsv"));
        var groupOf = new Dictionary<string, (string id, string[] tags)>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in groups)
            foreach (var m in g.members) groupOf[m] = (g.id, g.tags);
        var anim = animFile != null && File.Exists(animFile) ? ReadAnim(animFile) : new Dictionary<(int, int, int), string>();
        var dict = TagDictionary.Load();

        string[] Eff(PoseEntry e)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ownTags.TryGetValue(e.RelPath, out var t)) set.UnionWith(t);
            if (groupOf.TryGetValue(e.RelPath, out var g)) set.UnionWith(g.tags);
            return set.ToArray();
        }

        // ---- gender agreement
        int gTotal = 0, gAgree = 0, gUnknown = 0;
        foreach (var e in entries)
        {
            var eff = Eff(e);
            bool m = eff.Contains("Male", StringComparer.OrdinalIgnoreCase), f = eff.Contains("Female", StringComparer.OrdinalIgnoreCase);
            if (m == f) continue; // none or both
            gTotal++;
            if (e.Sex < 0) { gUnknown++; continue; }
            if ((e.Sex == 0 && m) || (e.Sex == 1 && f)) gAgree++;
        }
        double gRate = gTotal - gUnknown > 0 ? gAgree / (double)(gTotal - gUnknown) : 0;
        Console.WriteLine($"gender: {gAgree}/{gTotal - gUnknown} agree ({gRate:P1}), {gUnknown} unknown sex → GenderPreselect = {gRate >= 0.9}");

        // ---- posture
        var pop = entries.Where(e => Eff(e).Any(t => Recognizers.PostureTags.Contains(t, StringComparer.OrdinalIgnoreCase))).ToList();
        Console.WriteLine($"posture population: {pop.Count} poses with a posture tag (features on {pop.Count(e => e.Features != null)}, anim names on {pop.Count(e => anim.ContainsKey((e.AnimGroup, e.AnimCategory, e.AnimNo)))})");
        string? AnimOf(PoseEntry e) => anim.TryGetValue((e.AnimGroup, e.AnimCategory, e.AnimNo), out var n) ? n : null;
        Report(pop, Eff, AnimOf, dict, 0.55f, 0.75f);

        if (args.Contains("-stats")) Stats(pop, Eff);
        if (args.Contains("-flags")) Flags(root, pop, Eff);
        int pr = Array.IndexOf(args, "-probe");
        if (pr >= 0 && pr + 1 < args.Length) ProbeCompare(args[pr + 1]);
        int pl = Array.IndexOf(args, "-probelist");
        if (pl >= 0 && pl + 1 < args.Length)
        {
            var rnd = new Random(7);
            var list = new List<string>();
            foreach (var (tag, n) in new[] { ("Sitting", 14), ("Lying", 14), ("Kneeling", 14), ("Standing", 8) })
                list.AddRange(pop.Where(e => e.Sex == 1 && e.Features != null && Eff(e).Count(t => Recognizers.PostureTags.Contains(t, StringComparer.OrdinalIgnoreCase)) == 1
                                             && Eff(e).Contains(tag, StringComparer.OrdinalIgnoreCase))
                                 .OrderBy(_ => rnd.Next()).Take(n).Select(e => e.RelPath));
            list.AddRange(entries.Where(e => e.Sex == 1 && e.Features != null).Select(e => (e, d: PoseData.TryReadFile(Path.Combine(root, e.RelPath), out _)))
                .Where(x => x.d != null && !(x.d.EnableFK && x.d.ActiveFK[3])).OrderBy(_ => rnd.Next()).Take(6).Select(x => x.e.RelPath));
            File.WriteAllLines(args[pl + 1], list);
            Console.WriteLine($"probe list: {list.Count} poses → {args[pl + 1]}");
        }
        if (args.Contains("-peek"))
        {
            var sk = Skeleton.ForSex(1)!;
            foreach (var e in pop.Where(e => e.Sex == 1 && Eff(e).Length > 0 && Eff(e).All(t => !t.Equals("Standing", StringComparison.OrdinalIgnoreCase)) && Eff(e).Contains("Sitting", StringComparer.OrdinalIgnoreCase)).Take(4))
            {
                var d = PoseData.TryReadFile(Path.Combine(root, e.RelPath), out _)!;
                Console.WriteLine($"{e.RelPath} tags {string.Join(",", Eff(e))} anim {e.AnimGroup}/{e.AnimCategory}/{e.AnimNo} t={d.NormalizedTime} fkKeys {d.FK.Count} min {d.FK.Keys.Min()} max {d.FK.Keys.Max()}");
                foreach (var n in new[] { "cf_J_Hips", "cf_J_Kosi01", "cf_J_LegUp00_L", "cf_J_LegLow01_L", "cf_J_Foot01_L", "cf_J_Spine01" })
                    if (sk.TryFk(n, out int k)) Console.WriteLine($"   {n} key {k}: {(d.FK.TryGetValue(k, out var ca) ? ca.Rot.ToString() : "missing")}");
                Console.WriteLine("   features " + string.Join(" ", e.Features!.Values.Select(v => v.ToString("0.00"))));
            }
        }
        if (sweep && pop.Any(e => e.Features != null)) Sweep(pop, Eff, AnimOf, dict);

        if (engine)
        {
            var input = new SuggestInput();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                input.Poses.Add(new PoseIn
                {
                    Index = i, Rel = e.RelPath, Name = e.Name, Sex = e.Sex, F = e.Features, AnimName = AnimOf(e),
                    OwnTags = ownTags.TryGetValue(e.RelPath, out var t) ? t : new string[0],
                    GroupId = groupOf.TryGetValue(e.RelPath, out var g) ? g.id : null
                });
            }
            var idxOf = input.Poses.ToDictionary(p => p.Rel, p => p.Index, StringComparer.OrdinalIgnoreCase);
            foreach (var g in groups)
                input.Groups.Add(new GroupIn { Id = g.id, Name = g.name, Tags = g.tags, Members = g.members.Where(idxOf.ContainsKey).Select(m => idxOf[m]).ToArray() });
            sw.Restart();
            var set = SuggestionEngine.Run(input, new SuggestionStore(Path.Combine(Path.GetTempPath(), "pb-calib-rej.tsv")), dict);
            Console.WriteLine($"engine: {set.All.Count} suggestions in {set.ByTag.Count} tags, {sw.ElapsedMilliseconds} ms; preselected {set.All.Count(s => s.Preselected)}; groups {set.All.Count(s => s.Target == SuggestTarget.Group)}");
            foreach (var b in set.ByTag.Take(40))
                Console.WriteLine($"  {b.Tag,-18} {(b.IsNewTag ? "new" : "   ")} {b.Items.Count,5}  pre {b.Items.Count(s => s.Preselected),5}  e.g. {string.Join(" · ", b.Items[0].Reasons)}");
            Console.WriteLine($"  untranslated CJK words: {set.UntranslatedWords.Count}");
        }
        return 0;
    }

    private static void Report(List<PoseEntry> pop, Func<PoseEntry, string[]> eff, Func<PoseEntry, string?> anim, TagDictionary dict, float minScore, float preScore)
    {
        foreach (var tag in Recognizers.PostureTags)
        {
            int tp = 0, fp = 0, fn = 0, ptp = 0, pfp = 0;
            foreach (var e in pop)
            {
                bool truth = eff(e).Contains(tag, StringComparer.OrdinalIgnoreCase);
                float s = Recognizers.Posture(e.Features, anim(e), dict).Where(x => x.Tag == tag).Select(x => x.Score).DefaultIfEmpty(0).First();
                bool pred = s >= minScore, pre = s >= preScore;
                if (pred && truth) tp++;
                else if (pred) fp++;
                else if (truth) fn++;
                if (pre && truth) ptp++;
                else if (pre) pfp++;
            }
            Console.WriteLine($"  {tag,-9} shown: P {Ratio(tp, tp + fp)} R {Ratio(tp, tp + fn)} (tp {tp} fp {fp} fn {fn}) | preselected: P {Ratio(ptp, ptp + pfp)} ({ptp}/{ptp + pfp})");
        }
    }

    // Feature percentiles (10/50/90) per pure posture class (exactly one posture tag) — guides the rules.
    private static void Stats(List<PoseEntry> pop, Func<PoseEntry, string[]> eff)
    {
        string[] names = { "HipH", "Tilt", "KneeFlL", "KneeFlR", "KneeBdL", "KneeBdR", "HipBdL", "HipBdR", "HeadLow" };
        foreach (var tag in Recognizers.PostureTags)
        {
            var rows = pop.Where(e => e.Features != null && eff(e).Count(t => Recognizers.PostureTags.Contains(t, StringComparer.OrdinalIgnoreCase)) == 1
                                      && eff(e).Contains(tag, StringComparer.OrdinalIgnoreCase)).Select(e => e.Features!).ToList();
            Console.WriteLine($"{tag} (pure, n={rows.Count})");
            for (int f = 0; f < names.Length; f++)
            {
                var vals = rows.Select(r => r[f]).OrderBy(x => x).ToList();
                if (vals.Count == 0) continue;
                float P(double q) => vals[(int)Math.Min(vals.Count - 1, Math.Max(0, q * (vals.Count - 1)))];
                Console.WriteLine($"   {names[f],-8} p10 {P(0.1),7:0.00}  p50 {P(0.5),7:0.00}  p90 {P(0.9),7:0.00}");
            }
        }
    }

    private static void Flags(string root, List<PoseEntry> pop, Func<PoseEntry, string[]> eff)
    {
        var combos = new Dictionary<string, (int n, List<float> kneeSit)>();
        foreach (var e in pop)
        {
            var d = PoseData.TryReadFile(Path.Combine(root, e.RelPath), out _);
            if (d == null) continue;
            string k = $"FK={(d.EnableFK ? 1 : 0)} body={(d.ActiveFK[3] ? 1 : 0)} IK={(d.EnableIK ? 1 : 0)} ikBody/legs={(d.ActiveIK[0] ? 1 : 0)}{(d.ActiveIK[1] ? 1 : 0)}{(d.ActiveIK[2] ? 1 : 0)}";
            if (!combos.TryGetValue(k, out var c)) combos[k] = c = (0, new List<float>());
            c.n++;
            if (e.Features != null && eff(e).Contains("Sitting", StringComparer.OrdinalIgnoreCase)) c.kneeSit.Add(Math.Max(e.Features[PoseFeatures.KneeBendL], e.Features[PoseFeatures.KneeBendR]));
            combos[k] = c;
        }
        foreach (var kv in combos.OrderByDescending(k => k.Value.n))
        {
            var l = kv.Value.kneeSit.OrderBy(x => x).ToList();
            Console.WriteLine($"  {kv.Key}: {kv.Value.n}  sitting kneeBend median {(l.Count > 0 ? l[l.Count / 2] : float.NaN):0} (n {l.Count})");
        }
    }

    private static void ProbeCompare(string file)
    {
        var sk = Skeleton.ForSex(1)!;
        var poses = new Dictionary<string, (PoseData d, Dictionary<string, V3> w)>();
        foreach (var line in File.ReadAllLines(file))
        {
            if (line.StartsWith("#")) continue;
            var c = line.Split('	');
            if (!poses.TryGetValue(c[0], out var p)) poses[c[0]] = p = (new PoseData(), new Dictionary<string, V3>());
            float F(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
            switch (c[1])
            {
                case "f":
                    p.d.EnableFK = c[2][0] == '1';
                    for (int i = 0; i < 7; i++) p.d.ActiveFK[i] = c[2][1 + i] == '1';
                    p.d.EnableIK = c[3][0] == '1';
                    for (int i = 0; i < 5; i++) p.d.ActiveIK[i] = c[3][1 + i] == '1';
                    break;
                case "fk": p.d.FK[int.Parse(c[2])] = new ChangeAmountData { Rot = new V3(F(3), F(4), F(5)) }; break;
                case "ik": p.d.IK[int.Parse(c[2])] = new ChangeAmountData { Pos = new V3(F(3), F(4), F(5)) }; break;
                case "w": p.w[c[2]] = new V3(F(3), F(4), F(5)); break;
            }
        }
        foreach (var kv in poses)
        {
            var (d, w) = kv.Value;
            var mine = sk.SolveFk(d);
            float scale = (w["cf_J_LegLow01_L"] - w["cf_J_LegUp00_L"]).Length / (mine["cf_J_LegLow01_L"] - mine["cf_J_LegUp00_L"]).Length;
            float leg = (w["cf_J_Foot01_L"] - w["cf_J_LegLow01_L"]).Length + (w["cf_J_LegLow01_L"] - w["cf_J_LegUp00_L"]).Length;
            float worst = 0; string wb = "";
            foreach (var b in w.Keys)
            {
                if (!mine.ContainsKey(b)) continue;
                float e = ((mine[b] - mine["cf_J_Hips"]) * scale - (w[b] - w["cf_J_Hips"])).Length / leg;
                if (e > worst) { worst = e; wb = b; }
            }
            var gameHip = w["cf_J_Hips"];
            Console.WriteLine($"{worst,6:0.00} {wb,-16} fk {(d.EnableFK ? 1 : 0)}{(d.ActiveFK[3] ? 1 : 0)} ik {(d.EnableIK ? 1 : 0)} gameHipsY {gameHip.Y:0.0}  {kv.Key}");
        }
    }

    private static string Ratio(int a, int b) => b == 0 ? "  -  " : (a / (double)b).ToString("P0").PadLeft(5);

    // Grid search per threshold pair, one tag at a time: maximise recall at precision ≥ 0.90 (pre-selected level).
    private static void Sweep(List<PoseEntry> pop, Func<PoseEntry, string[]> eff, Func<PoseEntry, string?> anim, TagDictionary dict)
    {
        var t = Recognizers.Thresholds;
        var knobs = new (string name, Func<float> get, Action<float> set, float lo, float hi, float step)[]
        {
            ("LyingTiltLo", () => t.LyingTiltLo, v => t.LyingTiltLo = v, 30, 70, 5), ("LyingTiltHi", () => t.LyingTiltHi, v => t.LyingTiltHi = v, 50, 85, 5),
            ("UprightTiltLo", () => t.UprightTiltLo, v => t.UprightTiltLo = v, 25, 60, 5), ("UprightTiltHi", () => t.UprightTiltHi, v => t.UprightTiltHi = v, 45, 80, 5),
            ("StandHipLo", () => t.StandHipLo, v => t.StandHipLo = v, 0.4f, 0.8f, 0.05f), ("StandHipHi", () => t.StandHipHi, v => t.StandHipHi = v, 0.6f, 1.0f, 0.05f),
            ("StandKneeBendLo", () => t.StandKneeBendLo, v => t.StandKneeBendLo = v, 20, 70, 5), ("StandKneeBendHi", () => t.StandKneeBendHi, v => t.StandKneeBendHi = v, 40, 100, 5),
            ("KneelKneeFloorLo", () => t.KneelKneeFloorLo, v => t.KneelKneeFloorLo = v, 0.02f, 0.15f, 0.01f), ("KneelKneeFloorHi", () => t.KneelKneeFloorHi, v => t.KneelKneeFloorHi = v, 0.08f, 0.3f, 0.02f),
            ("KneelHipLo", () => t.KneelHipLo, v => t.KneelHipLo = v, 0.0f, 0.3f, 0.03f), ("KneelHipHi", () => t.KneelHipHi, v => t.KneelHipHi = v, 0.15f, 0.5f, 0.05f),
            ("SitHipLo", () => t.SitHipLo, v => t.SitHipLo = v, 0.3f, 0.7f, 0.05f), ("SitHipHi", () => t.SitHipHi, v => t.SitHipHi = v, 0.5f, 0.9f, 0.05f),
            ("SitHipBendLo", () => t.SitHipBendLo, v => t.SitHipBendLo = v, 10, 60, 5), ("SitHipBendHi", () => t.SitHipBendHi, v => t.SitHipBendHi = v, 30, 90, 5),
        };
        double Objective()
        {
            double sum = 0;
            foreach (var tag in Recognizers.PostureTags)
            {
                int tp = 0, fp = 0, pos = 0;
                foreach (var e in pop)
                {
                    bool truth = eff(e).Contains(tag, StringComparer.OrdinalIgnoreCase);
                    if (truth) pos++;
                    float s = Recognizers.Posture(e.Features, anim(e), dict).Where(x => x.Tag == tag).Select(x => x.Score).DefaultIfEmpty(0).First();
                    if (s < 0.75f) continue;
                    if (truth) tp++; else fp++;
                }
                double p = tp + fp == 0 ? 1 : tp / (double)(tp + fp), r = pos == 0 ? 0 : tp / (double)pos;
                sum += p >= 0.9 ? r : r - (0.9 - p) * 5; // precision floor dominates
            }
            return sum;
        }
        double best = Objective();
        Console.WriteLine($"sweep start objective {best:0.000}");
        for (int pass = 0; pass < 3; pass++)
            foreach (var k in knobs)
            {
                float keep = k.get(), bestV = keep;
                for (float v = k.lo; v <= k.hi + 1e-4f; v += k.step)
                {
                    k.set(v);
                    double o = Objective();
                    if (o > best + 1e-6) { best = o; bestV = v; }
                }
                k.set(bestV);
            }
        Console.WriteLine($"sweep end objective {best:0.000}");
        foreach (var k in knobs) Console.WriteLine($"  {k.name} = {k.get():0.###}");
        Report(pop, eff, anim, dict, 0.55f, 0.75f);
    }

    private static Dictionary<string, string[]> ReadPoseTags(string path)
    {
        var map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(path).Skip(1))
        {
            var c = line.Split('\t');
            if (c.Length < 3) continue;
            var tags = c[2].Split(TagDelim).Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            if (tags.Length > 0) map[c[0].Replace('\\', '/')] = tags;
        }
        return map;
    }

    private static List<(string id, string name, string[] tags, string[] members)> ReadGroups(string path)
    {
        var list = new List<(string, string, string[], string[])>();
        foreach (var line in File.ReadAllLines(path))
        {
            var c = line.Split('\t');
            if (c.Length < 5 || c[0] != "group") continue;
            list.Add((c[1], c[2], c[3].Split(TagDelim).Where(x => x.Trim().Length > 0).Select(x => x.Trim()).ToArray(),
                c[4].Split(MemberDelim).Where(x => x.Trim().Length > 0).Select(x => x.Trim().Replace('\\', '/')).ToArray()));
        }
        return list;
    }

    private static Dictionary<(int, int, int), string> ReadAnim(string path)
    {
        var map = new Dictionary<(int, int, int), string>();
        foreach (var line in File.ReadAllLines(path))
        {
            if (line.StartsWith("#")) continue;
            var c = line.Split('\t');
            if (c.Length < 6) continue;
            if (int.TryParse(c[0], out int g) && int.TryParse(c[1], out int k) && int.TryParse(c[2], out int n)) map[(g, k, n)] = c[5];
        }
        return map;
    }
}
