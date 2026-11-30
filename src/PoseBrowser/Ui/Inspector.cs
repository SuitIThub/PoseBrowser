using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed class Inspector
    {
        private readonly PoseBrowserNextWindow _w;
        public Inspector(PoseBrowserNextWindow w) => _w = w;
        public bool FloatingStashOpen => false;
        public void Draw(Rect r) => Widgets.Empty(r, "sliders-horizontal", "Inspector");
        public void DrawFloatingStash() { }
        public void ToggleFloatingStash() { }
        public void ShowSelection() { }
    }
}
