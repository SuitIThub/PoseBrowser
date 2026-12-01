using System.IO;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Posture features + similarity fingerprint of one pose (computed on the scan worker, cached in PBIDX).</summary>
    public sealed partial class PoseFeatures
    {
        public readonly float[] Values;
        public readonly float[] Fingerprint;

        public PoseFeatures(float[] values, float[] fingerprint)
        {
            Values = values ?? new float[0];
            Fingerprint = fingerprint ?? new float[0];
        }

        public void Serialize(BinaryWriter w)
        {
            Write(w, Values);
            Write(w, Fingerprint);
        }

        public static PoseFeatures Deserialize(BinaryReader r) => new PoseFeatures(Read(r), Read(r));

        private static void Write(BinaryWriter w, float[] a)
        {
            w.Write(a.Length);
            foreach (var f in a) w.Write(f);
        }

        private static float[] Read(BinaryReader r)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > 1024) throw new InvalidDataException("feature length");
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = r.ReadSingle();
            return a;
        }
    }
}
