using System;
using System.IO;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    /// <summary>The smart-capture mark (spec §6): a PNG <c>tEXt</c> chunk <c>PBNextAutoCapture\0v1;gen=&lt;n&gt;</c> placed
    /// before <c>IEND</c>. It travels with the file on rename/move; a mark counts only for the current generation, so
    /// "reset" is just a generation bump in the config.</summary>
    public static class CaptureMarker
    {
        public const string Keyword = "PBNextAutoCapture";
        private const string Prefix = "v1;gen=";
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly uint[] CrcTable = BuildTable();

        public static bool IsValid(int markerGen, int currentGen) => markerGen > 0 && markerGen == currentGen;

        /// <summary>Returns a copy of <paramref name="png"/> carrying the mark (an existing mark is replaced).
        /// Bytes after <c>IEND</c> are kept.</summary>
        public static byte[] Add(byte[] png, int generation)
        {
            if (!HasSignature(png, png.Length)) throw new ArgumentException("not a PNG", nameof(png));
            var outp = new MemoryStream(png.Length + 64);
            outp.Write(png, 0, 8);
            int p = 8;
            bool wrote = false;
            while (p + 12 <= png.Length)
            {
                int len = ReadInt(png, p);
                if (len < 0 || p + 12L + len > png.Length) throw new ArgumentException("truncated PNG", nameof(png));
                string type = Encoding.ASCII.GetString(png, p + 4, 4);
                if (type == "IEND")
                {
                    WriteMarker(outp, generation);
                    wrote = true;
                    outp.Write(png, p, png.Length - p); // IEND + anything after it (pose data)
                    break;
                }
                if (!(type == "tEXt" && IsOurs(png, p + 8, len))) outp.Write(png, p, 12 + len);
                p += 12 + len;
            }
            if (!wrote) throw new ArgumentException("PNG without IEND", nameof(png));
            return outp.ToArray();
        }

        public static int Read(byte[] png)
        {
            try { return Read(new MemoryStream(png, false)); }
            catch (Exception) { return 0; }
        }

        /// <summary>Generation of the mark, 0 when there is none or the PNG is malformed. Skips chunk data by length
        /// (image data is never read). The stream position afterwards is undefined.</summary>
        public static int Read(Stream st)
        {
            try
            {
                var head = new byte[8];
                if (!ReadFully(st, head, 8) || !HasSignature(head, 8)) return 0;
                var hdr = new byte[8];
                while (ReadFully(st, hdr, 8))
                {
                    int len = ReadInt(hdr, 0);
                    if (len < 0) return 0;
                    string type = Encoding.ASCII.GetString(hdr, 4, 4);
                    if (type == "IEND") return 0;
                    if (type == "tEXt" && len < 4096)
                    {
                        var data = new byte[len + 4];
                        if (!ReadFully(st, data, len + 4)) return 0;
                        if (IsOurs(data, 0, len)) return ParseGen(data, len);
                        continue;
                    }
                    if (st.CanSeek)
                    {
                        if (st.Position + len + 4L > st.Length) return 0;
                        st.Seek(len + 4L, SeekOrigin.Current);
                    }
                    else
                    {
                        var skip = new byte[Math.Min(len + 4, 65536)];
                        long left = len + 4L;
                        while (left > 0)
                        {
                            int n = st.Read(skip, 0, (int)Math.Min(left, skip.Length));
                            if (n <= 0) return 0;
                            left -= n;
                        }
                    }
                }
                return 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>Generation from the data of one <c>tEXt</c> chunk (0 when it is not ours).</summary>
        internal static int FromTextChunk(byte[] data, int len) => IsOurs(data, 0, len) ? ParseGen(data, len) : 0;

        // ---------------------------------------------------------------- helpers

        private static bool IsOurs(byte[] b, int off, int len)
        {
            int k = Keyword.Length;
            if (len <= k || b[off + k] != 0) return false;
            for (int i = 0; i < k; i++)
                if (b[off + i] != (byte)Keyword[i]) return false;
            return true;
        }

        private static int ParseGen(byte[] data, int len)
        {
            int start = Keyword.Length + 1;
            string text = Encoding.ASCII.GetString(data, start, len - start);
            if (!text.StartsWith(Prefix, StringComparison.Ordinal)) return 0;
            return int.TryParse(text.Substring(Prefix.Length), out int g) && g > 0 ? g : 0;
        }

        private static void WriteMarker(Stream outp, int generation)
        {
            byte[] data = Encoding.ASCII.GetBytes(Keyword + "\0" + Prefix + generation);
            byte[] typeAndData = new byte[4 + data.Length];
            Encoding.ASCII.GetBytes("tEXt", 0, 4, typeAndData, 0);
            Array.Copy(data, 0, typeAndData, 4, data.Length);
            WriteInt(outp, data.Length);
            outp.Write(typeAndData, 0, typeAndData.Length);
            WriteInt(outp, (int)Crc(typeAndData));
        }

        private static bool HasSignature(byte[] b, int len)
        {
            if (len < 8) return false;
            for (int i = 0; i < 8; i++)
                if (b[i] != Signature[i]) return false;
            return true;
        }

        private static bool ReadFully(Stream st, byte[] buf, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = st.Read(buf, got, count - got);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        private static int ReadInt(byte[] b, int p) => (b[p] << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3];

        private static void WriteInt(Stream s, int v)
        {
            s.WriteByte((byte)(v >> 24));
            s.WriteByte((byte)(v >> 16));
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)v);
        }

        private static uint[] BuildTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        private static uint Crc(byte[] bytes)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in bytes) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFF;
        }
    }
}
