using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Optional group card images inside pose ZIP packs: entries <c>group_thumbs/&lt;groupId&gt;.png</c>.
    /// The pack reader ignores unknown entries, so older PoseBrowser versions still import these packs.</summary>
    internal static class GroupThumbZip
    {
        public const string Prefix = "group_thumbs/";

        public static void Append(string zipPath, IDictionary<string, string> groupIdToPng)
        {
            if (groupIdToPng.Count == 0 || !File.Exists(zipPath)) return;
            try
            {
                var all = MinimalStoredZip.ReadAll(zipPath);
                var parts = all.Select(kv => new ZipEntryPart(kv.Key, kv.Value)).ToList();
                foreach (var kv in groupIdToPng)
                    parts.Add(new ZipEntryPart(Prefix + kv.Key + ".png", File.ReadAllBytes(kv.Value)));
                MinimalStoredZip.Write(zipPath, parts);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: could not add group images to the pack: " + ex.Message);
            }
        }

        public static Dictionary<string, byte[]> Read(string zipPath)
        {
            var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            try
            {
                foreach (var kv in MinimalStoredZip.ReadAll(zipPath))
                    if (kv.Key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && kv.Key.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        map[Path.GetFileNameWithoutExtension(kv.Key)] = kv.Value;
            }
            catch (Exception)
            {
                // no images
            }
            return map;
        }
    }
}
