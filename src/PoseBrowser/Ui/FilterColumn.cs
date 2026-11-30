using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    internal sealed class FilterColumn
    {
        private readonly PoseBrowserNextWindow _w;
        public FilterColumn(PoseBrowserNextWindow w) => _w = w;
        public void Draw(Rect r) => Widgets.Empty(r, "filter", "Filters");
    }
}
