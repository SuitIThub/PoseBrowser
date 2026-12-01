using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>Pose history persistence for PoseBrowser Next: the same JSON as before, gzip-compressed in
    /// <c>pose_browser_history.v2.gz</c>. The old <c>pose_browser_history.json</c> is read once when no v2 file
    /// exists and is never modified.</summary>
    public static class HistoryStoreV2
    {
        public const string FileName = "pose_browser_history.v2.gz";

        public static string? Load(string v2Path, string legacyV1Path)
        {
            if (File.Exists(v2Path))
            {
                try
                {
                    using var fs = File.OpenRead(v2Path);
                    using var gz = new GZipStream(fs, CompressionMode.Decompress);
                    using var sr = new StreamReader(gz, new UTF8Encoding(false));
                    return sr.ReadToEnd();
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
                {
                    // keep the broken file for inspection instead of overwriting it with an older legacy copy
                    try
                    {
                        string bad = v2Path + ".bad";
                        if (File.Exists(bad)) File.Delete(bad);
                        File.Move(v2Path, bad);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            try
            {
                return File.Exists(legacyV1Path) ? File.ReadAllText(legacyV1Path, Encoding.UTF8) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static void Save(string v2Path, string json)
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(v2Path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = v2Path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
            {
                var bytes = new UTF8Encoding(false).GetBytes(json ?? "");
                gz.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(v2Path)) File.Delete(v2Path);
            File.Move(tmp, v2Path);
        }
    }
}
