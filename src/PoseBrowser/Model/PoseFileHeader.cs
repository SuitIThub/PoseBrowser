using System;
using System.IO;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Reads the cheap parts of a Studio pose file without loading the image or the pose:
    /// optional leading PNG (size + IHDR dimensions), then <c>【pose】</c>, version, sex, name.</summary>
    public static class PoseFileHeader
    {
        public const string Magic = "【pose】";
        private static readonly byte[] PngSig = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <summary>Byte length of the PNG at the stream's position (0 when there is none). Position is restored.</summary>
        public static long GetPngSize(Stream st) => GetPngSize(st, out _);

        /// <summary>As <see cref="GetPngSize(Stream)"/>; the same chunk walk also picks up the smart-capture mark.</summary>
        internal static long GetPngSize(Stream st, out int captureGen)
        {
            captureGen = 0;
            if (st == null) return 0;
            long start = st.Position;
            try
            {
                var head = new byte[8];
                if (st.Read(head, 0, 8) != 8) return 0;
                for (int i = 0; i < 8; i++)
                    if (head[i] != PngSig[i]) return 0;
                var buf = new byte[8];
                while (true)
                {
                    if (st.Read(buf, 0, 8) != 8) return 0;
                    int len = (buf[0] << 24) | (buf[1] << 16) | (buf[2] << 8) | buf[3];
                    bool iend = buf[4] == 'I' && buf[5] == 'E' && buf[6] == 'N' && buf[7] == 'D';
                    if (len < 0 || len + 4L > st.Length - st.Position) return 0;
                    if (buf[4] == 't' && buf[5] == 'E' && buf[6] == 'X' && buf[7] == 't' && len < 4096)
                    {
                        var data = new byte[len];
                        if (st.Read(data, 0, len) != len) return 0;
                        int g = Capture.CaptureMarker.FromTextChunk(data, len);
                        if (g > 0) captureGen = g;
                        st.Seek(4, SeekOrigin.Current);
                        continue;
                    }
                    st.Seek(len + 4, SeekOrigin.Current);
                    if (iend) return st.Position - start;
                }
            }
            catch (IOException)
            {
                return 0;
            }
            finally
            {
                st.Seek(start, SeekOrigin.Begin);
            }
        }

        public struct Info
        {
            public string Name;
            public bool IsPng;
            public int DataPosition;
            public int Width, Height;
            /// <summary>Pose file version (101 = has normalizedTime).</summary>
            public int Version;
            /// <summary>Sex the pose was saved from (Studio: 0 = male, 1 = female).</summary>
            public int Sex;
            /// <summary>Smart-capture mark generation (0 = none).</summary>
            public int CaptureGen;
        }

        /// <summary>False when the file is not a readable pose file (e.g. plain PNG, corrupt).</summary>
        public static bool TryRead(string path, out Info info)
        {
            info = default;
            try
            {
                using var fs = Open(path);
                if (fs == null) return false;
                return TryRead(fs, path, out info, out _);
            }
            catch (Exception ex) when (IsReadError(ex))
            {
                return false;
            }
        }

        internal static FileStream? Open(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".dat") return null;
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096);
        }

        internal static bool IsReadError(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is EndOfStreamException || ex is FormatException || ex is ArgumentException;

        /// <summary>Reads the header from an open stream; on success <paramref name="reader"/> is positioned right after the name.</summary>
        internal static bool TryRead(FileStream fs, string path, out Info info, out BinaryReader? reader)
        {
            info = default;
            reader = null;
            info.IsPng = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);
            if (info.IsPng)
            {
                long png = GetPngSize(fs, out info.CaptureGen);
                if (png <= 0) return false;
                var ihdr = new byte[24];
                if (fs.Read(ihdr, 0, 24) == 24)
                {
                    info.Width = (ihdr[16] << 24) | (ihdr[17] << 16) | (ihdr[18] << 8) | ihdr[19];
                    info.Height = (ihdr[20] << 24) | (ihdr[21] << 16) | (ihdr[22] << 8) | ihdr[23];
                }
                fs.Seek(png, SeekOrigin.Begin);
                info.DataPosition = (int)png;
            }
            var br = new BinaryReader(fs);
            if (!string.Equals(br.ReadString(), Magic, StringComparison.Ordinal)) return false;
            info.Version = br.ReadInt32();
            info.Sex = br.ReadInt32();
            info.Name = br.ReadString();
            reader = br;
            return true;
        }
    }
}
