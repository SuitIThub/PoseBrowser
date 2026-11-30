using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed class GalleryView
    {
        private readonly PoseBrowserNextWindow _w;
        public GalleryView(PoseBrowserNextWindow w) => _w = w;
        public void Draw(Rect r) => Widgets.Empty(r, "images", _w.C.Result.Matches.Length + " poses");
        public void Step(int delta) { }
        public void Invalidate() { }
    }
}
