using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration
{
    /// <summary>Spec §7: when NextGen Workspace is installed, its Poses side-bar button opens this Pose Browser
    /// instead of Global Search. NGW is not modified: a Harmony prefix on NGW's
    /// <c>NextGenWorkspace.GlobalSearchBridge.OpenTab(string)</c> (present since the public NGW 1.1.3) takes the
    /// "Poses" call when the setting is on. Anything missing → one warning, nothing patched.</summary>
    internal static class NgwPoseButtonPatch
    {
        public const string NgwGuid = "zolteq.nextgenworkspace";

        public static bool Applied { get; private set; }

        public static bool IsNgwLoaded
        {
            get { try { return Chainloader.PluginInfos.ContainsKey(NgwGuid); } catch { return false; } }
        }

        public static void TryApply(Harmony harmony)
        {
            if (Applied) return;
            try
            {
                if (!Chainloader.PluginInfos.ContainsKey(NgwGuid)) return;
                var type = AccessTools.TypeByName("NextGenWorkspace.GlobalSearchBridge");
                var method = type == null ? null : AccessTools.Method(type, "OpenTab", new[] { typeof(string) });
                if (method == null)
                {
                    SandboxServices.Log.LogWarning("PoseBrowser: NextGen Workspace found, but its Poses button hook (GlobalSearchBridge.OpenTab) is missing — redirect disabled.");
                    return;
                }
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(NgwPoseButtonPatch).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)));
                Applied = true;
                SandboxServices.Log.LogInfo("PoseBrowser: NextGen Workspace Poses button redirect active.");
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("PoseBrowser: could not hook NextGen Workspace's Poses button: " + ex.Message);
            }
        }

        private static bool Prefix(string tab)
        {
            if (!string.Equals(tab, "Poses", StringComparison.Ordinal)) return true;
            if (PoseBrowserNextConfig.NgwPoseButtonRedirect is { Value: false }) return true;
            if (!PoseBrowserNextApi.IsAvailable) return true;
            PoseBrowserNextApi.ToggleVisible();
            return false;
        }
    }
}
