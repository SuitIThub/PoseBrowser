namespace HS2SandboxPlugin.PoseBrowserNext.Layout
{
    /// <summary>Engine-free rectangle for layout logic (UnityEngine types cannot run outside the game).
    /// Converted to <c>UnityEngine.Rect</c> only in the Ui layer.</summary>
    public readonly struct Box
    {
        public readonly float X, Y, W, H;

        public Box(float x, float y, float w, float h)
        {
            X = x; Y = y; W = w; H = h;
        }

        public float XMax => X + W;
        public float YMax => Y + H;

        public bool Contains(float px, float py) => px >= X && px < X + W && py >= Y && py < Y + H;

        public override string ToString() => $"({X}, {Y}, {W}, {H})";
    }
}
