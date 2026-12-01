using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    public sealed class PoseEntry
    {
        public string FullPath = "";
        public string RelPath = "";
        public string Name = "";
        public bool IsPng;
        public int DataPosition;
        public int ThumbWidth, ThumbHeight;
        public long ModifiedTicks, CreatedTicks, Size;
        /// <summary>Sex the pose was saved from (0 male, 1 female), -1 unknown.</summary>
        public int Sex = -1;
        /// <summary>Base animation (Studio group/category/no); AnimGroup = -1 when the pose data is unreadable.</summary>
        public int AnimGroup = -1, AnimCategory, AnimNo;
        public PoseFeatures? Features;
        /// <summary>Smart-capture mark generation in the thumbnail (0 = none).</summary>
        public int CaptureGen;

        /// <summary>Thumbnail aspect (w/h); 1 when unknown.</summary>
        public float Aspect => ThumbWidth > 0 && ThumbHeight > 0 ? ThumbWidth / (float)ThumbHeight : 1f;
    }

    /// <summary>Library scan on a worker thread with a persistent cache (spec §8): unchanged files (size + mtime)
    /// are not reopened. Results reach the main thread through <see cref="Poll"/>.</summary>
    public sealed class LibraryIndex
    {
        public const string BackupFolder = "!_AutoBackup";
        private const string CacheMagic = "PBIDX";
        private const int CacheVersion = 4;

        private readonly string _root;
        private readonly string _cachePath;
        private readonly object _lock = new object();
        private List<PoseEntry> _snapshot = new List<PoseEntry>();
        private List<PoseEntry>? _pending;

        public LibraryIndex(string root, string cachePath)
        {
            _root = Path.GetFullPath(root);
            _cachePath = cachePath;
        }

        public string Root => _root;

        /// <summary>Computes posture features from parsed pose data on the scan worker (null = none). Set before scanning.</summary>
        public Func<PoseData, int, PoseFeatures?>? FeatureExtractor { get; set; }

        /// <summary>Version of the feature computation (skeleton tables, key mapping, formulas). Cached entries written with
        /// another version are re-read. Bump <see cref="PoseFeatureExtractor.Version"/> whenever features change.</summary>
        public int FeatureVersion { get; set; }

        public IReadOnlyList<PoseEntry> Snapshot => _snapshot;

        /// <summary>Incremented every time the snapshot changes.</summary>
        public int Version { get; private set; }

        public bool Scanning { get; private set; }

        public int LastScanHeaderReads { get; private set; }

        /// <summary>Raised from <see cref="Poll"/> / Notify* on the caller's (main) thread.</summary>
        public event Action? Changed;

        public Task<IReadOnlyList<PoseEntry>> ScanAsync(CancellationToken ct)
        {
            Scanning = true;
            return Task.Run(() =>
            {
                try
                {
                    var list = ScanNow(ct);
                    lock (_lock) _pending = list;
                    return (IReadOnlyList<PoseEntry>)list;
                }
                finally
                {
                    Scanning = false;
                }
            }, ct);
        }

        // Paths this window changed since the last scan was adopted: a scan enumerated before the change must not undo it.
        private readonly HashSet<string> _touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Main thread: adopt a finished background scan (re-applying changes made while it ran).</summary>
        public void Poll()
        {
            List<PoseEntry>? p;
            lock (_lock)
            {
                p = _pending;
                _pending = null;
            }
            if (p == null) return;
            if (_touched.Count > 0)
            {
                p.RemoveAll(x => _touched.Contains(x.FullPath));
                foreach (var path in _touched)
                {
                    var e = ReadEntry(path);
                    if (e != null) p.Add(e);
                }
                if (!Scanning) _touched.Clear();
                SaveCache(p);
            }
            _snapshot = p;
            Version++;
            Changed?.Invoke();
        }

        public void NotifyChanged(string fullPath) => NotifyBatch(new string[0], new[] { fullPath });

        public void NotifyRemoved(string fullPath) => NotifyBatch(new[] { fullPath }, new string[0]);

        public void NotifyMoved(string oldFull, string newFull) => NotifyBatch(new[] { oldFull }, new[] { newFull });

        /// <summary>Applies several file changes at once (one snapshot copy, one cache write).</summary>
        public void NotifyBatch(IEnumerable<string> removed, IEnumerable<string> changed)
        {
            var gone = new HashSet<string>(removed.Select(Full), StringComparer.OrdinalIgnoreCase);
            var upd = new HashSet<string>(changed.Select(Full), StringComparer.OrdinalIgnoreCase);
            if (gone.Count == 0 && upd.Count == 0) return;
            var list = new List<PoseEntry>(_snapshot.Count + upd.Count);
            foreach (var e in _snapshot)
                if (!gone.Contains(e.FullPath) && !upd.Contains(e.FullPath)) list.Add(e);
            foreach (var path in upd)
            {
                var e = ReadEntry(path);
                if (e != null) list.Add(e);
            }
            bool pendingScan;
            lock (_lock) pendingScan = Scanning || _pending != null;
            if (pendingScan)
            {
                _touched.UnionWith(gone);
                _touched.UnionWith(upd);
            }
            Replace(list);
        }

        private static string Full(string path)
        {
            try { return Path.GetFullPath(path); }
            catch (Exception) { return path; }
        }

        /// <summary>A folder was renamed/moved: re-read everything below it (cheap, cached headers).</summary>
        public void NotifyFolderChanged()
        {
            Replace(ScanNow(CancellationToken.None));
        }

        private void Replace(List<PoseEntry> list)
        {
            _snapshot = list;
            Version++;
            SaveCache(list);
            Changed?.Invoke();
        }

        private List<PoseEntry> ScanNow(CancellationToken ct)
        {
            var cache = LoadCache();
            var result = new List<PoseEntry>();
            int reads = 0;
            if (Directory.Exists(_root))
            {
                foreach (var file in EnumerateFiles(_root))
                {
                    ct.ThrowIfCancellationRequested();
                    FileInfo fi;
                    try { fi = new FileInfo(file); } catch (Exception) { continue; }
                    string rel = Rel(fi.FullName);
                    if (cache.TryGetValue(rel, out var cached) && cached.Size == fi.Length && cached.ModifiedTicks == fi.LastWriteTimeUtc.Ticks)
                    {
                        cached.FullPath = fi.FullName;
                        result.Add(cached);
                        continue;
                    }
                    reads++;
                    var e = ReadEntry(fi.FullName, fi);
                    if (e != null) result.Add(e);
                }
            }
            LastScanHeaderReads = reads;
            SaveCache(result);
            return result;
        }

        private IEnumerable<string> EnumerateFiles(string dir)
        {
            string[] files, dirs;
            try
            {
                files = Directory.GetFiles(dir);
                dirs = Directory.GetDirectories(dir);
            }
            catch (Exception)
            {
                yield break;
            }
            foreach (var f in files)
            {
                string ext = Path.GetExtension(f);
                if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase) || ext.Equals(".dat", StringComparison.OrdinalIgnoreCase))
                    yield return f;
            }
            foreach (var d in dirs)
            {
                if (string.Equals(Path.GetFileName(d), BackupFolder, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var f in EnumerateFiles(d)) yield return f;
            }
        }

        private PoseEntry? ReadEntry(string full, FileInfo? fi = null)
        {
            if (!File.Exists(full) || IsInBackup(full)) return null;
            var data = PoseData.TryReadFile(full, out var h);
            if (h.Name == null) return null; // header unreadable → not a pose file
            fi ??= new FileInfo(full);
            PoseFeatures? features = null;
            if (data != null && FeatureExtractor != null)
            {
                try { features = FeatureExtractor(data, h.Sex); }
                catch (Exception) { features = null; } // a bad pose must never break the scan
            }
            return new PoseEntry
            {
                Sex = h.Sex,
                CaptureGen = h.CaptureGen,
                AnimGroup = data != null ? data.Group : -1,
                AnimCategory = data?.Category ?? 0,
                AnimNo = data?.No ?? 0,
                Features = features,
                FullPath = fi.FullName,
                RelPath = Rel(fi.FullName),
                Name = h.Name ?? "",
                IsPng = h.IsPng,
                DataPosition = h.DataPosition,
                ThumbWidth = h.Width,
                ThumbHeight = h.Height,
                ModifiedTicks = fi.LastWriteTimeUtc.Ticks,
                CreatedTicks = fi.CreationTimeUtc.Ticks,
                Size = fi.Length
            };
        }

        private bool IsInBackup(string full) =>
            Rel(full).Split('/').Any(s => s.Equals(BackupFolder, StringComparison.OrdinalIgnoreCase));

        public string Rel(string full)
        {
            string f = Path.GetFullPath(full);
            if (f.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
                f = f.Substring(_root.Length);
            return f.Replace('\\', '/').TrimStart('/');
        }

        private Dictionary<string, PoseEntry> LoadCache()
        {
            var map = new Dictionary<string, PoseEntry>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(_cachePath)) return map;
                using var br = new BinaryReader(File.OpenRead(_cachePath), Encoding.UTF8);
                if (br.ReadString() != CacheMagic || br.ReadInt32() != CacheVersion || br.ReadInt32() != FeatureVersion) return map;
                int n = br.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var e = new PoseEntry
                    {
                        RelPath = br.ReadString(),
                        Name = br.ReadString(),
                        IsPng = br.ReadBoolean(),
                        DataPosition = br.ReadInt32(),
                        ThumbWidth = br.ReadInt32(),
                        ThumbHeight = br.ReadInt32(),
                        ModifiedTicks = br.ReadInt64(),
                        CreatedTicks = br.ReadInt64(),
                        Size = br.ReadInt64(),
                        Sex = br.ReadInt32(),
                        AnimGroup = br.ReadInt32(),
                        AnimCategory = br.ReadInt32(),
                        AnimNo = br.ReadInt32(),
                        CaptureGen = br.ReadInt32()
                    };
                    if (br.ReadBoolean()) e.Features = PoseFeatures.Deserialize(br);
                    map[e.RelPath] = e;
                }
            }
            catch (Exception)
            {
                map.Clear();
            }
            return map;
        }

        private void SaveCache(List<PoseEntry> list)
        {
            try
            {
                string tmp = _cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp"; // worker and main thread may both save
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_cachePath))!);
                using (var bw = new BinaryWriter(File.Create(tmp), Encoding.UTF8))
                {
                    bw.Write(CacheMagic);
                    bw.Write(CacheVersion);
                    bw.Write(FeatureVersion);
                    bw.Write(list.Count);
                    foreach (var e in list)
                    {
                        bw.Write(e.RelPath);
                        bw.Write(e.Name ?? "");
                        bw.Write(e.IsPng);
                        bw.Write(e.DataPosition);
                        bw.Write(e.ThumbWidth);
                        bw.Write(e.ThumbHeight);
                        bw.Write(e.ModifiedTicks);
                        bw.Write(e.CreatedTicks);
                        bw.Write(e.Size);
                        bw.Write(e.Sex);
                        bw.Write(e.AnimGroup);
                        bw.Write(e.AnimCategory);
                        bw.Write(e.AnimNo);
                        bw.Write(e.CaptureGen);
                        bw.Write(e.Features != null);
                        e.Features?.Serialize(bw);
                    }
                }
                if (File.Exists(_cachePath)) File.Delete(_cachePath);
                File.Move(tmp, _cachePath);
            }
            catch (Exception)
            {
                // cache is an optimisation only
            }
        }
    }
}
