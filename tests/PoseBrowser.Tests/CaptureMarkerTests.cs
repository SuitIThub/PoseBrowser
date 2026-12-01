using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class CaptureMarkerTests
    {
        private static byte[] Png() => LibraryIndexTests.Png(64, 36);

        private static List<(string Type, byte[] Data, uint Crc)> Chunks(byte[] png)
        {
            var list = new List<(string, byte[], uint)>();
            int p = 8;
            while (p + 12 <= png.Length)
            {
                int len = (png[p] << 24) | (png[p + 1] << 16) | (png[p + 2] << 8) | png[p + 3];
                string type = Encoding.ASCII.GetString(png, p + 4, 4);
                var data = new byte[len];
                Array.Copy(png, p + 8, data, 0, len);
                uint crc = (uint)((png[p + 8 + len] << 24) | (png[p + 9 + len] << 16) | (png[p + 10 + len] << 8) | png[p + 11 + len]);
                list.Add((type, data, crc));
                p += 12 + len;
                if (type == "IEND") break;
            }
            return list;
        }

        private static uint RefCrc(byte[] bytes)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in bytes)
            {
                c ^= b;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }
            return c ^ 0xFFFFFFFF;
        }

        [Fact]
        public void Add_then_Read_roundtrips() => Assert.Equal(3, CaptureMarker.Read(CaptureMarker.Add(Png(), 3)));

        [Fact]
        public void Add_twice_replaces()
        {
            var b = CaptureMarker.Add(CaptureMarker.Add(Png(), 1), 2);
            Assert.Equal(2, CaptureMarker.Read(b));
            string s = Encoding.ASCII.GetString(b);
            Assert.Equal(1, s.Split(new[] { CaptureMarker.Keyword }, StringSplitOptions.None).Length - 1);
        }

        [Fact]
        public void Chunk_sits_before_IEND_with_valid_crc()
        {
            var ch = Chunks(CaptureMarker.Add(Png(), 7));
            Assert.Equal("IEND", ch[ch.Count - 1].Type);
            var t = ch[ch.Count - 2];
            Assert.Equal("tEXt", t.Type);
            var typeAndData = Encoding.ASCII.GetBytes("tEXt").Concat(t.Data).ToArray();
            Assert.Equal(RefCrc(typeAndData), t.Crc);
            Assert.Equal(CaptureMarker.Keyword + "\0v1;gen=7", Encoding.ASCII.GetString(t.Data));
        }

        [Fact]
        public void Plain_png_reads_zero() => Assert.Equal(0, CaptureMarker.Read(Png()));

        [Fact]
        public void Garbage_reads_zero() => Assert.Equal(0, CaptureMarker.Read(new byte[] { 1, 2, 3 }));

        [Fact]
        public void Truncated_png_reads_zero()
        {
            var b = CaptureMarker.Add(Png(), 5);
            Assert.Equal(0, CaptureMarker.Read(b.Take(b.Length - 30).ToArray()));
        }

        [Fact]
        public void Pose_data_after_IEND_is_ignored()
        {
            var b = CaptureMarker.Add(Png(), 4).Concat(Enumerable.Repeat((byte)0x74, 100)).ToArray();
            Assert.Equal(4, CaptureMarker.Read(b));
            Assert.Equal(4, CaptureMarker.Read(new MemoryStream(b)));
        }

        [Fact]
        public void IsValid_rules()
        {
            Assert.False(CaptureMarker.IsValid(0, 1));
            Assert.True(CaptureMarker.IsValid(1, 1));
            Assert.False(CaptureMarker.IsValid(1, 2));
        }
    }
}
