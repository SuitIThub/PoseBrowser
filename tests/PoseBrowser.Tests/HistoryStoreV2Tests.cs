using System;
using System.IO;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class HistoryStoreV2Tests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "pbhist-" + Guid.NewGuid().ToString("N"));
        private string V2 => Path.Combine(_dir, "pose_browser_history.v2.gz");
        private string V1 => Path.Combine(_dir, "pose_browser_history.json");

        public HistoryStoreV2Tests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        [Fact]
        public void Imports_legacy_once()
        {
            File.WriteAllText(V1, "{\"version\":1,\"legacy\":true}");
            Assert.Equal("{\"version\":1,\"legacy\":true}", HistoryStoreV2.Load(V2, V1));
            HistoryStoreV2.Save(V2, "{\"version\":1,\"new\":true}");
            Assert.Equal("{\"version\":1,\"new\":true}", HistoryStoreV2.Load(V2, V1));
            Assert.Equal("{\"version\":1,\"legacy\":true}", File.ReadAllText(V1));
        }

        [Fact]
        public void Roundtrip_gzip_is_smaller_for_repetitive_data()
        {
            string json = "{\"entries\":[" + string.Join(",", System.Linq.Enumerable.Repeat("{\"pose\":\"AAAAAAAAAAABAAAAvWY9QAABAQEBAQ0AAAAAAAAA\"}", 500)) + "]}";
            HistoryStoreV2.Save(V2, json);
            Assert.Equal(json, HistoryStoreV2.Load(V2, V1));
            Assert.True(new FileInfo(V2).Length < json.Length / 4);
        }

        [Fact]
        public void Missing_files_returns_null()
        {
            Assert.Null(HistoryStoreV2.Load(V2, V1));
        }

        [Fact]
        public void Corrupt_v2_falls_back_to_legacy()
        {
            File.WriteAllBytes(V2, new byte[] { 1, 2, 3 });
            File.WriteAllText(V1, "{\"legacy\":1}");
            Assert.Equal("{\"legacy\":1}", HistoryStoreV2.Load(V2, V1));
        }
    }
}
