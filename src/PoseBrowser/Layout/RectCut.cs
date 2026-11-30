namespace HS2SandboxPlugin.PoseBrowserNext.Layout
{
    /// <summary>Rect-cut layout: each call removes a strip from an edge of <c>r</c> and returns it.
    /// Sizes clamp at zero, so nested cuts can never overlap or go negative.</summary>
    public static class RectCut
    {
        public static Box CutLeft(ref Box r, float w)
        {
            w = Clamp(w, r.W);
            var cut = new Box(r.X, r.Y, w, r.H);
            r = new Box(r.X + w, r.Y, r.W - w, r.H);
            return cut;
        }

        public static Box CutRight(ref Box r, float w)
        {
            w = Clamp(w, r.W);
            var cut = new Box(r.XMax - w, r.Y, w, r.H);
            r = new Box(r.X, r.Y, r.W - w, r.H);
            return cut;
        }

        public static Box CutTop(ref Box r, float h)
        {
            h = Clamp(h, r.H);
            var cut = new Box(r.X, r.Y, r.W, h);
            r = new Box(r.X, r.Y + h, r.W, r.H - h);
            return cut;
        }

        public static Box CutBottom(ref Box r, float h)
        {
            h = Clamp(h, r.H);
            var cut = new Box(r.X, r.YMax - h, r.W, h);
            r = new Box(r.X, r.Y, r.W, r.H - h);
            return cut;
        }

        public static Box Inset(Box r, float p)
        {
            float w = r.W - 2 * p, h = r.H - 2 * p;
            return new Box(r.X + p, r.Y + p, w < 0 ? 0 : w, h < 0 ? 0 : h);
        }

        public static Box Inset(Box r, float px, float py)
        {
            float w = r.W - 2 * px, h = r.H - 2 * py;
            return new Box(r.X + px, r.Y + py, w < 0 ? 0 : w, h < 0 ? 0 : h);
        }

        private static float Clamp(float v, float max) => v < 0 ? 0 : v > max ? max : v;
    }
}
