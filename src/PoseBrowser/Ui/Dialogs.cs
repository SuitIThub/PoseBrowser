using System.Collections.Generic;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed class Dialogs
    {
        private readonly PoseBrowserNextWindow _w;
        public Dialogs(PoseBrowserNextWindow w) => _w = w;
        public List<MenuItem> MainMenuItems(List<MenuItem> overflow)
        {
            var l = new List<MenuItem>(overflow);
            if (l.Count > 0) l.Add(MenuItem.Sep());
            l.Add(new MenuItem("Close", "x", () => _w.SetVisibleFromUi(false)));
            return l;
        }
        public void DrawWindowLevel(Rect all) { }
        public void DrawScreenLevel() { }
    }
}
