using System;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Engine-free 3-vector (Unity types throw outside the game).</summary>
    public readonly struct V3 : IEquatable<V3>
    {
        public readonly float X, Y, Z;

        public V3(float x, float y, float z)
        {
            X = x; Y = y; Z = z;
        }

        public bool Equals(V3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object? obj) => obj is V3 v && Equals(v);
        public override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }
}
