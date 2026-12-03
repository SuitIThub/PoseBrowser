using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Budgeted thumbnail loading (spec §8): file bytes are read on worker threads (PNG part only), decoded on
    /// the main thread within a per-frame time budget, kept in an LRU of at most <see cref="Capacity"/> textures and
    /// <see cref="PixelBudget"/> pixels (large thumbnails from a higher capture resolution keep fewer in memory).
    /// Only paths requested for the visible area (plus look-ahead) are loaded.</summary>
    internal sealed class ThumbnailCache
    {
        public const int Capacity = 600;
        /// <summary>~48 M pixels (≈190 MB as RGBA). 600 thumbnails at 256 px fit well below it; at 512 px about 280 stay loaded.</summary>
        public const long PixelBudget = 48L * 1024 * 1024;
        private const int MaxInFlight = 3;

        private sealed class Node
        {
            public string Key = "";
            public Texture2D? Tex;
            public LinkedListNode<Node>? Lru;
        }

        private readonly Dictionary<string, Node> _loaded = new Dictionary<string, Node>(StringComparer.OrdinalIgnoreCase);
        private readonly LinkedList<Node> _lru = new LinkedList<Node>();
        private readonly HashSet<string> _wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _queue = new Queue<string>();
        private readonly HashSet<string> _queued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();
        private readonly Queue<KeyValuePair<string, byte[]?>> _done = new Queue<KeyValuePair<string, byte[]?>>();
        private int _inFlight;
        private long _pixels;
        private int _generation;
        // bumped when a key is invalidated: a read already in flight for the old file must not be stored
        private readonly Dictionary<string, int> _keyGen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<(string key, int gen)> _doneGen = new Queue<(string, int)>();

        public static string GroupKey(string groupId) => "group:" + groupId;

        public Texture2D? Get(string fullPath)
        {
            if (!_loaded.TryGetValue(fullPath, out var n)) return null;
            Touch(n);
            return n.Tex;
        }

        public Texture2D? GetGroup(string groupId) => Get(GroupKey(groupId));

        public bool Failed(string key) => _failed.Contains(key);

        /// <summary>Replaces the wanted set with these keys (visible first). Group keys use <see cref="GroupKey"/>.</summary>
        public void Request(IList<string> keysInPriorityOrder)
        {
            _wanted.Clear();
            foreach (var k in keysInPriorityOrder) _wanted.Add(k);
            foreach (var k in keysInPriorityOrder)
            {
                if (_loaded.ContainsKey(k) || _queued.Contains(k) || _failed.Contains(k)) continue;
                _queue.Enqueue(k);
                _queued.Add(k);
            }
        }

        public void TickMainThread(float budgetMs = 3f)
        {
            // start reads
            while (Volatile.Read(ref _inFlight) < MaxInFlight && _queue.Count > 0)
            {
                string key = _queue.Dequeue();
                if (!_wanted.Contains(key))
                {
                    _queued.Remove(key);
                    continue;
                }
                Interlocked.Increment(ref _inFlight);
                int gen = _generation;
                int kgen = _keyGen.TryGetValue(key, out int g) ? g : 0;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    byte[]? bytes = ReadPng(key);
                    lock (_lock)
                    {
                        if (gen == _generation)
                        {
                            _done.Enqueue(new KeyValuePair<string, byte[]?>(key, bytes));
                            _doneGen.Enqueue((key, kgen));
                        }
                    }
                    Interlocked.Decrement(ref _inFlight);
                });
            }
            // decode within budget
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalMilliseconds < budgetMs)
            {
                KeyValuePair<string, byte[]?> item;
                int itemGen;
                lock (_lock)
                {
                    if (_done.Count == 0) break;
                    item = _done.Dequeue();
                    itemGen = _doneGen.Dequeue().gen;
                }
                _queued.Remove(item.Key);
                if ((_keyGen.TryGetValue(item.Key, out int cur) ? cur : 0) != itemGen) continue; // file changed meanwhile
                if (item.Value == null)
                {
                    _failed.Add(item.Key);
                    continue;
                }
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                if (!tex.LoadImage(item.Value, true))
                {
                    UnityEngine.Object.Destroy(tex);
                    _failed.Add(item.Key);
                    continue;
                }
                Store(item.Key, tex);
            }
            Evict();
        }

        public void InvalidatePath(string fullPath) => Remove(fullPath);

        public void InvalidateGroup(string groupId) => Remove(GroupKey(groupId));

        public void ReleaseAll()
        {
            foreach (var n in _loaded.Values)
                if (n.Tex != null) UnityEngine.Object.Destroy(n.Tex);
            _loaded.Clear();
            _lru.Clear();
            _pixels = 0;
            _queue.Clear();
            _queued.Clear();
            _failed.Clear();
            _wanted.Clear();
            lock (_lock)
            {
                _done.Clear();
                _doneGen.Clear();
                _generation++;
            }
        }

        public int LoadedCount => _loaded.Count;

        private void Remove(string key)
        {
            _keyGen[key] = (_keyGen.TryGetValue(key, out int g) ? g : 0) + 1;
            if (_loaded.TryGetValue(key, out var n))
            {
                if (n.Tex != null)
                {
                    _pixels -= Pixels(n.Tex);
                    UnityEngine.Object.Destroy(n.Tex);
                }
                if (n.Lru != null) _lru.Remove(n.Lru);
                _loaded.Remove(key);
            }
            _failed.Remove(key);
            _queued.Remove(key);
        }

        private void Store(string key, Texture2D tex)
        {
            Remove(key);
            var n = new Node { Key = key, Tex = tex };
            n.Lru = _lru.AddFirst(n);
            _loaded[key] = n;
            _pixels += Pixels(tex);
        }

        private static long Pixels(Texture2D t) => (long)t.width * t.height;

        private void Touch(Node n)
        {
            if (n.Lru == null || n.Lru == _lru.First) return;
            _lru.Remove(n.Lru);
            _lru.AddFirst(n.Lru);
        }

        private void Evict()
        {
            while ((_loaded.Count > Capacity || _pixels > PixelBudget) && _lru.Last != null)
            {
                var n = _lru.Last.Value;
                if (_wanted.Contains(n.Key) && _loaded.Count <= Capacity * 2) break; // never evict what is on screen
                Remove(n.Key);
            }
        }

        private static byte[]? ReadPng(string key)
        {
            string path = key.StartsWith("group:", StringComparison.Ordinal)
                ? PoseBrowserController.GroupThumbPath(key.Substring(6))
                : key;
            try
            {
                if (!File.Exists(path)) return null;
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536);
                long size = PoseFileHeader.GetPngSize(fs);
                if (size <= 0 || size > 64L * 1024 * 1024) return null;
                var bytes = new byte[size];
                int read = 0;
                while (read < size)
                {
                    int r = fs.Read(bytes, read, (int)size - read);
                    if (r <= 0) return null;
                    read += r;
                }
                return bytes;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
