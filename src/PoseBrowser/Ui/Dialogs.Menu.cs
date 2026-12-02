using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed partial class Dialogs
    {
        /// <summary>The header "⋯" menu: header items that did not fit, then the less frequent actions (spec §5).</summary>
        public List<MenuItem> MainMenuItems(List<MenuItem> overflow)
        {
            var l = new List<MenuItem>(overflow);
            if (l.Count > 0) l.Add(MenuItem.Sep());
            l.Add(new MenuItem("Save new pose…", "save", ShowSavePose));
            l.Add(new MenuItem("Import ZIP…", "download", ShowImport));
            l.Add(new MenuItem("Export library (ZIP)…", "upload", () => ExportBranch(C.PoseRoot)));
            l.Add(MenuItem.Sep());
            l.Add(new MenuItem("Tag categories…", "tags", ShowCategories));
            l.Add(new MenuItem("Repair pose files…", "wrench", ShowRepair));
            l.Add(new MenuItem("Rescan library", "refresh-cw", () => { C.StartScan(); _w.FilterView.InvalidateFolders(); }));
            l.Add(MenuItem.Sep());
            foreach (var a in PoseBrowserNextApi.AddonMenuItems)
            {
                var act = a.Action;
                l.Add(new MenuItem(a.Label, a.Icon, () =>
                {
                    try { act(); }
                    catch (System.Exception ex) { SandboxServices.Log.LogError("Pose Browser add-on menu entry '" + a.Label + "' failed: " + ex); }
                }));
            }
            if (PoseBrowserNextApi.AddonMenuItems.Count > 0) l.Add(MenuItem.Sep());
            l.Add(new MenuItem("Settings…", "settings", ShowSettings));
            l.Add(new MenuItem("Help", "circle-help", ShowHelp));
            return l;
        }
    }
}
