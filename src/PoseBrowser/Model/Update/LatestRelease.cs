using System;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Update
{
    /// <summary>"major.minor.patch" comparison; a leading "v" is ignored, missing parts count as 0, and a
    /// pre-release suffix ("-beta") sorts before the plain version. Unparsable text sorts lowest.</summary>
    public static class Semver
    {
        public static int Compare(string? a, string? b)
        {
            bool okA = TryParse(a, out var pa, out bool preA), okB = TryParse(b, out var pb, out bool preB);
            if (!okA || !okB) return okA == okB ? 0 : okA ? 1 : -1;
            for (int i = 0; i < 3; i++)
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            return preA == preB ? 0 : preA ? -1 : 1;
        }

        private static bool TryParse(string? s, out int[] parts, out bool pre)
        {
            parts = new int[3];
            pre = false;
            if (string.IsNullOrEmpty(s)) return false;
            string t = s!.Trim();
            if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t.Substring(1);
            int dash = t.IndexOfAny(new[] { '-', '+' });
            if (dash >= 0)
            {
                pre = t[dash] == '-';
                t = t.Substring(0, dash);
            }
            var bits = t.Split('.');
            if (bits.Length == 0 || bits.Length > 3) return false;
            for (int i = 0; i < bits.Length; i++)
                if (!int.TryParse(bits[i], out parts[i]) || parts[i] < 0) return false;
            return true;
        }
    }

    /// <summary>Reads GitHub's "latest release" answer (<c>/repos/{owner}/{repo}/releases/latest</c>).</summary>
    public static class LatestRelease
    {
        public static bool TryParse(string? json, out string version, out string pageUrl)
        {
            version = pageUrl = "";
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!, out var root) || !(MiniJson.Obj(root) is { } d)) return false;
            if (MiniJson.GetBool(d, "draft") || MiniJson.GetBool(d, "prerelease")) return false;
            string? tag = MiniJson.GetString(d, "tag_name");
            string? page = MiniJson.GetString(d, "html_url");
            if (string.IsNullOrEmpty(tag) || page == null || !page.StartsWith("https://github.com/", StringComparison.Ordinal)) return false;
            if (Semver.Compare(tag, "0.0.0") < 0) return false;
            version = tag!.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? tag.Substring(1) : tag;
            pageUrl = page;
            return true;
        }

        public static bool IsUpdate(string remote, string local) => Semver.Compare(remote, local) > 0;
    }
}
