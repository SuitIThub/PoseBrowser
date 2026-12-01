using System;
using System.Collections.Generic;
using System.IO;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class PoseDataTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "pbpd-" + Guid.NewGuid().ToString("N"));

        public PoseDataTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        internal sealed class Spec
        {
            public int Version = 101, Sex = 1, Group = 2, Category = 3, No = 4;
            public float Time = 0.5f;
            public bool EnableIK = true, EnableFK = true;
            public Dictionary<int, float[]> IK = new Dictionary<int, float[]>();
            public Dictionary<int, float[]> FK = new Dictionary<int, float[]>();
        }

        /// <summary>Writes the exact PauseCtrl layout (header + FileInfo).</summary>
        internal static byte[] Build(Spec s, string name = "Pose", byte[]? png = null)
        {
            var ms = new MemoryStream();
            var bw = new BinaryWriter(ms);
            if (png != null) bw.Write(png);
            bw.Write("【pose】");
            bw.Write(s.Version);
            bw.Write(s.Sex);
            bw.Write(name);
            bw.Write(s.Group); bw.Write(s.Category); bw.Write(s.No);
            if (s.Version >= 101) bw.Write(s.Time);
            bw.Write(s.EnableIK);
            for (int i = 0; i < 5; i++) bw.Write(i % 2 == 0);
            bw.Write(s.IK.Count);
            foreach (var kv in s.IK) { bw.Write(kv.Key); foreach (var f in kv.Value) bw.Write(f); }
            bw.Write(s.EnableFK);
            for (int i = 0; i < 7; i++) bw.Write(true);
            bw.Write(s.FK.Count);
            foreach (var kv in s.FK) { bw.Write(kv.Key); foreach (var f in kv.Value) bw.Write(f); }
            for (int i = 0; i < 4; i++) bw.Write(false);
            bw.Flush();
            return ms.ToArray();
        }

        internal static float[] CA(float px, float py, float pz, float rx, float ry, float rz) =>
            new[] { px, py, pz, rx, ry, rz, 1f, 1f, 1f };

        private string Save(byte[] bytes, string ext = ".png")
        {
            string p = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ext);
            File.WriteAllBytes(p, bytes);
            return p;
        }

        private static Spec Full()
        {
            var s = new Spec();
            s.IK[0] = CA(0, 1, 0, 0, 0, 0);
            s.IK[4] = CA(0.1f, 0.05f, 0.2f, 0, 0, 0);
            s.FK[3] = CA(0, 0, 0, 10, 20, 30);
            s.FK[7] = CA(0, 0, 0, -5, 0, 90);
            return s;
        }

        [Fact]
        public void Reads_v101_full()
        {
            string p = Save(Build(Full()), ".dat");
            var d = PoseData.TryReadFile(p, out var h);
            Assert.NotNull(d);
            Assert.Equal(1, h.Sex);
            Assert.Equal(101, h.Version);
            Assert.Equal("Pose", h.Name);
            Assert.Equal(2, d!.Group); Assert.Equal(3, d.Category); Assert.Equal(4, d.No);
            Assert.Equal(0.5f, d.NormalizedTime);
            Assert.True(d.EnableIK); Assert.True(d.EnableFK);
            Assert.Equal(5, d.ActiveIK.Length); Assert.True(d.ActiveIK[0]); Assert.False(d.ActiveIK[1]);
            Assert.Equal(7, d.ActiveFK.Length);
            Assert.Equal(2, d.IK.Count); Assert.Equal(1f, d.IK[0].Pos.Y);
            Assert.Equal(new V3(10, 20, 30), d.FK[3].Rot);
            Assert.Equal(new V3(1, 1, 1), d.FK[7].Scale);
        }

        [Fact]
        public void Reads_v100_without_normalizedTime()
        {
            var s = Full();
            s.Version = 100;
            var d = PoseData.TryReadFile(Save(Build(s), ".dat"), out var h);
            Assert.NotNull(d);
            Assert.Equal(100, h.Version);
            Assert.Equal(0f, d!.NormalizedTime);
            Assert.Equal(new V3(-5, 0, 90), d.FK[7].Rot);
        }

        [Fact]
        public void Truncated_returns_null()
        {
            var bytes = Build(Full(), "Cut");
            var cut = new byte[bytes.Length - 30];
            Array.Copy(bytes, cut, cut.Length);
            Assert.Null(PoseData.TryReadFile(Save(cut, ".dat"), out _));
        }

        [Fact]
        public void Png_prefixed_file()
        {
            var d = PoseData.TryReadFile(Save(Build(Full(), "P", LibraryIndexTests.Png(64, 32))), out var h);
            Assert.NotNull(d);
            Assert.True(h.IsPng);
            Assert.Equal(64, h.Width);
            Assert.Equal(2, d!.FK.Count);
        }

        [Fact]
        public void Header_only_file_reads_header_but_no_data()
        {
            string p = Path.Combine(_dir, "h.png");
            LibraryIndexTests.WritePose(p, "Junk", LibraryIndexTests.Png(8, 8));
            Assert.Null(PoseData.TryReadFile(p, out var h));
            Assert.Equal("Junk", h.Name);
            Assert.Equal(1, h.Sex);
        }
    }
}
