using System;
using System.IO;
using System.Linq;
using System.Threading;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    /// <summary>Regression tests for findings of the final review (2026-12-01).</summary>
    public sealed class ReviewFixTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "pbfix-" + Guid.NewGuid().ToString("N"));
        private string Cache => _root + ".idx";

        public ReviewFixTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch { }
            try { File.Delete(Cache); } catch { }
        }

        // Review #2: Studio reuses dicKeys — a different character on the same key must not inherit (or overwrite) the old filter.
        [Fact]
        public void Reused_dicKey_with_other_name_gets_its_own_filter()
        {
            var cf = new CharacterFilters();
            cf.Get(0, "Alice").Include.Add("Standing");
            cf.Activate(0, "Alice");
            cf.PruneTo(new[] { (0, "Bob") });
            Assert.Null(cf.ActiveKey);
            var bob = cf.Get(0, "Bob");
            Assert.DoesNotContain("Standing", bob.Include);
            bob.Include.Add("Lying");
            var back = CharacterFilters.FromJson(cf.ToJson());
            Assert.Contains("Standing", back.Get(5, "Alice").Include);
            Assert.DoesNotContain("Lying", back.Get(5, "Alice").Include);
        }

        [Fact]
        public void ClearLive_forgets_session_keys_but_keeps_names()
        {
            var cf = new CharacterFilters();
            cf.Get(0, "Alice").Include.Add("Standing");
            cf.Activate(0, "Alice");
            cf.ClearLive();
            Assert.Null(cf.ActiveKey);
            Assert.Empty(cf.LiveKeys);
            Assert.Contains("Standing", cf.Get(3, "Alice").Include);
        }

        // Review #13: renaming a folder remaps every filter that points into it.
        [Fact]
        public void RemapFolder_updates_all_filters()
        {
            var cf = new CharacterFilters();
            cf.Get(0, "A").Folder = "old/sub";
            cf.Get(1, "B").Folder = "old";
            cf.Get(2, "C").Folder = "older";
            cf.Shared.Folder = "old";
            cf.RemapFolder("old", "new");
            Assert.Equal("new/sub", cf.Get(0, "A").Folder);
            Assert.Equal("new", cf.Get(1, "B").Folder);
            Assert.Equal("older", cf.Get(2, "C").Folder);
            Assert.Equal("new", cf.Shared.Folder);
        }

        // Review #6: a background scan adopted after this window changed files must not undo those changes.
        [Fact]
        public void Pending_scan_does_not_resurrect_deleted_pose()
        {
            string a = Path.Combine(_root, "a.png");
            LibraryIndexTests.WritePose(a, "A", LibraryIndexTests.Png(64, 64));
            LibraryIndexTests.WritePose(Path.Combine(_root, "b.png"), "B", LibraryIndexTests.Png(64, 64));
            var idx = new LibraryIndex(_root, Cache);
            idx.ScanAsync(CancellationToken.None).Wait();
            File.Delete(a);
            idx.NotifyRemoved(a);
            idx.Poll();
            Assert.Equal(new[] { "B" }, idx.Snapshot.Select(e => e.Name).ToArray());
        }

        [Fact]
        public void Pending_scan_keeps_moved_pose_at_new_path()
        {
            string a = Path.Combine(_root, "a.png");
            LibraryIndexTests.WritePose(a, "A", LibraryIndexTests.Png(64, 64));
            var idx = new LibraryIndex(_root, Cache);
            idx.ScanAsync(CancellationToken.None).Wait();
            string moved = Path.Combine(_root, "dest", "a.png");
            Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
            File.Move(a, moved);
            idx.NotifyMoved(a, moved);
            idx.Poll();
            Assert.Equal(new[] { "dest/a.png" }, idx.Snapshot.Select(e => e.RelPath).ToArray());
        }

        // Review #7: batch notifications for bulk operations.
        [Fact]
        public void NotifyBatch_applies_removals_and_changes_once()
        {
            string a = Path.Combine(_root, "a.png"), b = Path.Combine(_root, "b.png"), c = Path.Combine(_root, "c.png");
            LibraryIndexTests.WritePose(a, "A", LibraryIndexTests.Png(64, 64));
            LibraryIndexTests.WritePose(b, "B", LibraryIndexTests.Png(64, 64));
            var idx = new LibraryIndex(_root, Cache);
            idx.ScanAsync(CancellationToken.None).Wait();
            idx.Poll();
            int v = idx.Version;
            File.Delete(a);
            LibraryIndexTests.WritePose(c, "C", LibraryIndexTests.Png(64, 64));
            idx.NotifyBatch(removed: new[] { a }, changed: new[] { c });
            Assert.Equal(new[] { "B", "C" }, idx.Snapshot.Select(e => e.Name).OrderBy(n => n).ToArray());
            Assert.Equal(v + 1, idx.Version);
        }

        // Review #12: a corrupt v2 history is kept aside instead of being overwritten by an older legacy copy.
        [Fact]
        public void Corrupt_v2_history_is_renamed_to_bad()
        {
            string v2 = Path.Combine(_root, "h.v2.gz"), v1 = Path.Combine(_root, "h.json");
            File.WriteAllBytes(v2, new byte[] { 1, 2, 3 });
            File.WriteAllText(v1, "{\"legacy\":1}");
            Assert.Equal("{\"legacy\":1}", HistoryStoreV2.Load(v2, v1));
            Assert.False(File.Exists(v2));
            Assert.True(File.Exists(v2 + ".bad"));
        }
    }
}
