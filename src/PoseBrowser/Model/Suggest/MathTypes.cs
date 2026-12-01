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

        public static readonly V3 Zero = new V3(0, 0, 0);
        public static readonly V3 Up = new V3(0, 1, 0);
        public static readonly V3 Forward = new V3(0, 0, 1);
        public static readonly V3 Right = new V3(1, 0, 0);

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);

        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

        public V3 Normalized
        {
            get
            {
                float l = Length;
                return l > 1e-6f ? this * (1f / l) : Zero;
            }
        }

        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        /// <summary>Angle in degrees between two directions (0 when either is zero).</summary>
        public static float Angle(V3 a, V3 b)
        {
            float la = a.Length, lb = b.Length;
            if (la < 1e-6f || lb < 1e-6f) return 0f;
            double c = Dot(a, b) / (la * lb);
            return (float)(Math.Acos(Math.Max(-1.0, Math.Min(1.0, c))) * 180.0 / Math.PI);
        }

        public static V3 Mid(V3 a, V3 b) => (a + b) * 0.5f;

        public bool Equals(V3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object? obj) => obj is V3 v && Equals(v);
        public override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>Engine-free unit quaternion with Unity's conventions (Euler order: Z, then X, then Y).</summary>
    public readonly struct Q
    {
        public readonly float X, Y, Z, W;

        public Q(float x, float y, float z, float w)
        {
            X = x; Y = y; Z = z; W = w;
        }

        public static readonly Q Identity = new Q(0, 0, 0, 1);

        public static Q AxisAngle(V3 axis, float degrees)
        {
            var a = axis.Normalized;
            double h = degrees * Math.PI / 360.0;
            float s = (float)Math.Sin(h);
            return new Q(a.X * s, a.Y * s, a.Z * s, (float)Math.Cos(h));
        }

        /// <summary>Same as UnityEngine.Quaternion.Euler: q = qY · qX · qZ.</summary>
        public static Q FromEuler(V3 deg) =>
            AxisAngle(V3.Up, deg.Y) * AxisAngle(V3.Right, deg.X) * AxisAngle(V3.Forward, deg.Z);

        public static Q operator *(Q a, Q b) => new Q(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public V3 Rotate(V3 v)
        {
            var u = new V3(X, Y, Z);
            V3 t = V3.Cross(u, v) * 2f;
            return v + t * W + V3.Cross(u, t);
        }
    }
}
