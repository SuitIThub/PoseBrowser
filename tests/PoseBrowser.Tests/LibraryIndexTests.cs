using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class LibraryIndexTests : IDisposable
    {
        private readonly string _root;
        private readonly string _cache;

        public LibraryIndexTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pbnext-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _cache = Path.Combine(_root, "..", Path.GetFileName(_root) + ".idx");
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
            try { File.Delete(_cache); } catch { }
        }

        internal static byte[] Png(int w, int h)
        {
            var ms = new MemoryStream();
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            void Chunk(string type, byte[] data)
            {
                var len = BitConverter.GetBytes(data.Length);
                Array.Reverse(len);
                ms.Write(len, 0, 4);
                ms.Write(Encoding.ASCII.GetBytes(type), 0, 4);
                ms.Write(data, 0, data.Length);
                ms.Write(new byte[4], 0, 4); // crc (not checked)
            }
            var ihdr = new byte[13];
            var wb = BitConverter.GetBytes(w); Array.Reverse(wb); Array.Copy(wb, 0, ihdr, 0, 4);
            var hb = BitConverter.GetBytes(h); Array.Reverse(hb); Array.Copy(hb, 0, ihdr, 4, 4);
            ihdr[8] = 8; ihdr[9] = 6;
            Chunk("IHDR", ihdr);
            Chunk("IEND", new byte[0]);
            return ms.ToArray();
        }

        internal static void WritePose(string path, string name, byte[]? png)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var fs = File.Create(path);
            using var bw = new BinaryWriter(fs);
            if (png != null) bw.Write(png);
            bw.Write("【pose】");
            bw.Write(101);
            bw.Write(1);
            bw.Write(name);
            bw.Write(new byte[16]);
        }

        private LibraryIndex Scan(out System.Collections.Generic.IReadOnlyList<PoseEntry> list)
        {
            var idx = new LibraryIndex(_root, _cache);
            list = idx.ScanAsync(CancellationToken.None).Result;
            return idx;
        }

        [Fact]
        public void Scan_reads_name_and_png_size()
        {
            WritePose(Path.Combine(_root, "f", "a.png"), "Pose A", Png(300, 200));
            Scan(out var list);
            var e = Assert.Single(list);
            Assert.Equal("Pose A", e.Name);
            Assert.Equal("f/a.png", e.RelPath);
            Assert.True(e.IsPng);
            Assert.Equal(300, e.ThumbWidth);
            Assert.Equal(200, e.ThumbHeight);
            Assert.True(e.DataPosition > 0);
        }

        [Fact]
        public void Dat_has_zero_thumb_size()
        {
            WritePose(Path.Combine(_root, "b.dat"), "Dat", null);
            Scan(out var list);
            var e = Assert.Single(list);
            Assert.False(e.IsPng);
            Assert.Equal(0, e.ThumbWidth);
            Assert.Equal(0, e.DataPosition);
        }

        [Fact]
        public void Corrupt_png_is_skipped_not_thrown()
        {
            File.WriteAllBytes(Path.Combine(_root, "bad.png"), new byte[] { 1, 2, 3, 4, 5 });
            File.WriteAllBytes(Path.Combine(_root, "plain.png"), Png(10, 10));
            WritePose(Path.Combine(_root, "good.png"), "Good", Png(64, 64));
            Scan(out var list);
            Assert.Equal(new[] { "Good" }, list.Select(e => e.Name).ToArray());
        }

        [Fact]
        public void Cache_reused_when_unchanged()
        {
            WritePose(Path.Combine(_root, "a.png"), "A", Png(64, 64));
            WritePose(Path.Combine(_root, "b.png"), "B", Png(64, 64));
            var first = Scan(out _);
            Assert.Equal(2, first.LastScanHeaderReads);
            var second = Scan(out var list);
            Assert.Equal(0, second.LastScanHeaderReads);
            Assert.Equal(2, list.Count);
        }

        [Fact]
        public void Changed_file_rescanned()
        {
            string p = Path.Combine(_root, "a.png");
            WritePose(p, "Old", Png(64, 64));
            Scan(out _);
            WritePose(p, "New name", Png(64, 64));
            File.SetLastWriteTimeUtc(p, DateTime.UtcNow.AddMinutes(5));
            var idx = Scan(out var list);
            Assert.Equal(1, idx.LastScanHeaderReads);
            Assert.Equal("New name", list[0].Name);
        }

        [Fact]
        public void Backup_folder_ignored()
        {
            WritePose(Path.Combine(_root, "!_AutoBackup", "x", "a.png"), "Backup", Png(64, 64));
            WritePose(Path.Combine(_root, "keep.png"), "Keep", Png(64, 64));
            Scan(out var list);
            Assert.Equal(new[] { "Keep" }, list.Select(e => e.Name).ToArray());
        }

        [Fact]
        public void Notify_changed_and_removed_update_snapshot()
        {
            string a = Path.Combine(_root, "a.png");
            WritePose(a, "A", Png(64, 64));
            var idx = Scan(out _);
            idx.Poll();
            string b = Path.Combine(_root, "sub", "b.png");
            WritePose(b, "B", Png(32, 64));
            idx.NotifyChanged(b);
            Assert.Contains(idx.Snapshot, e => e.Name == "B" && e.RelPath == "sub/b.png");
            idx.NotifyRemoved(a);
            Assert.DoesNotContain(idx.Snapshot, e => e.Name == "A");
        }

        [Fact]
        public void Notify_moved_keeps_entry_under_new_path()
        {
            string a = Path.Combine(_root, "a.png");
            WritePose(a, "A", Png(64, 64));
            var idx = Scan(out _);
            idx.Poll();
            string moved = Path.Combine(_root, "dest", "a.png");
            Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
            File.Move(a, moved);
            idx.NotifyMoved(a, moved);
            var e = Assert.Single(idx.Snapshot);
            Assert.Equal("dest/a.png", e.RelPath);
        }

        [Fact]
        public void Cache_v1_is_discarded_and_rescanned()
        {
            string p = Path.Combine(_root, "a.png");
            WritePose(p, "A", Png(64, 64));
            var fi = new FileInfo(p);
            using (var bw = new BinaryWriter(File.Create(_cache), Encoding.UTF8))
            {
                bw.Write("PBIDX"); bw.Write(1); bw.Write(1);
                bw.Write("a.png"); bw.Write("A"); bw.Write(true); bw.Write(0); bw.Write(64); bw.Write(64);
                bw.Write(fi.LastWriteTimeUtc.Ticks); bw.Write(fi.CreationTimeUtc.Ticks); bw.Write(fi.Length);
            }
            var idx = Scan(out var list);
            Assert.Equal(1, idx.LastScanHeaderReads);
            Assert.Single(list);
        }

        [Fact]
        public void Cache_roundtrips_sex_anim_features()
        {
            var spec = new PoseDataTests.Spec { Sex = 0, Group = 7, Category = 8, No = 9 };
            spec.FK[1] = PoseDataTests.CA(0, 0, 0, 1, 2, 3);
            File.WriteAllBytes(Path.Combine(_root, "a.png"), PoseDataTests.Build(spec, "A", Png(64, 64)));
            WritePose(Path.Combine(_root, "junk.png"), "Junk", Png(64, 64)); // header ok, data unreadable
            Func<HS2SandboxPlugin.PoseBrowserNext.Model.Suggest.PoseData, int, HS2SandboxPlugin.PoseBrowserNext.Model.Suggest.PoseFeatures?> fx =
                (d, sex) => new HS2SandboxPlugin.PoseBrowserNext.Model.Suggest.PoseFeatures(new[] { d.FK[1].Rot.Z, sex }, new[] { 0.5f });

            var first = new LibraryIndex(_root, _cache) { FeatureExtractor = fx };
            var l1 = first.ScanAsync(CancellationToken.None).Result;
            Assert.Equal(2, first.LastScanHeaderReads);
            var second = new LibraryIndex(_root, _cache) { FeatureExtractor = fx };
            var l2 = second.ScanAsync(CancellationToken.None).Result;
            Assert.Equal(0, second.LastScanHeaderReads);

            var a = l2.Single(e => e.Name == "A");
            Assert.Equal(0, a.Sex);
            Assert.Equal(7, a.AnimGroup); Assert.Equal(8, a.AnimCategory); Assert.Equal(9, a.AnimNo);
            Assert.Equal(new[] { 3f, 0f }, a.Features!.Values);
            Assert.Equal(new[] { 0.5f }, a.Features.Fingerprint);
            var j = l2.Single(e => e.Name == "Junk");
            Assert.Equal(1, j.Sex);
            Assert.Equal(-1, j.AnimGroup);
            Assert.Null(j.Features);
        }

        [Fact]
        public void Cache_with_other_feature_version_is_reread()
        {
            WritePose(Path.Combine(_root, "a.png"), "A", Png(64, 64));
            WritePose(Path.Combine(_root, "b.png"), "B", Png(64, 64));
            var first = new LibraryIndex(_root, _cache) { FeatureVersion = 1 };
            first.ScanAsync(CancellationToken.None).Wait();
            var same = new LibraryIndex(_root, _cache) { FeatureVersion = 1 };
            same.ScanAsync(CancellationToken.None).Wait();
            Assert.Equal(0, same.LastScanHeaderReads);
            var newer = new LibraryIndex(_root, _cache) { FeatureVersion = 2 };
            newer.ScanAsync(CancellationToken.None).Wait();
            Assert.Equal(2, newer.LastScanHeaderReads);
        }

        [Fact]
        public void Scan_reads_capture_marker()
        {
            WritePose(Path.Combine(_root, "a.png"), "A", HS2SandboxPlugin.PoseBrowserNext.Model.Capture.CaptureMarker.Add(Png(64, 36), 5));
            Scan(out var list);
            var e = Assert.Single(list);
            Assert.Equal(5, e.CaptureGen);
            Assert.Equal(64, e.ThumbWidth);
            Assert.Equal(36, e.ThumbHeight);
            Assert.Equal("A", e.Name);
        }

        [Fact]
        public void Cache_roundtrips_capture_gen()
        {
            WritePose(Path.Combine(_root, "a.png"), "A", HS2SandboxPlugin.PoseBrowserNext.Model.Capture.CaptureMarker.Add(Png(64, 36), 5));
            Scan(out _);
            var second = Scan(out var list);
            Assert.Equal(0, second.LastScanHeaderReads);
            Assert.Equal(5, Assert.Single(list).CaptureGen);
        }

        [Fact]
        public void Renamed_file_keeps_marker()
        {
            string a = Path.Combine(_root, "a.png");
            WritePose(a, "A", HS2SandboxPlugin.PoseBrowserNext.Model.Capture.CaptureMarker.Add(Png(64, 36), 5));
            var idx = Scan(out _);
            idx.Poll();
            string moved = Path.Combine(_root, "dest", "b.png");
            Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
            File.Move(a, moved);
            idx.NotifyMoved(a, moved);
            Assert.Equal(5, Assert.Single(idx.Snapshot).CaptureGen);
        }

        [Fact]
        public void Dat_has_no_marker()
        {
            WritePose(Path.Combine(_root, "b.dat"), "Dat", null);
            Scan(out var list);
            Assert.Equal(0, Assert.Single(list).CaptureGen);
        }

        [Fact]
        public void Empty_or_missing_root_gives_empty_list()
        {
            var idx = new LibraryIndex(Path.Combine(_root, "nope"), _cache);
            Assert.Empty(idx.ScanAsync(CancellationToken.None).Result);
        }
    }
}
