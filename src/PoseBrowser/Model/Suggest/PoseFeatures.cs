using System.IO;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    /// <summary>Posture features + similarity fingerprint of one pose (computed on the scan worker, cached in PBIDX).</summary>
    public sealed partial class PoseFeatures
    {
        // Indices into Values (spec §4.1, plan Task 4). Heights in metres, angles in degrees.
        public const int HipHeight = 0;     // hip Y minus the lowest foot/knee Y
        public const int TrunkTilt = 1;     // angle between pelvis→neck and world up
        public const int KneeFloorL = 2;    // knee Y minus the lowest foot Y
        public const int KneeFloorR = 3;
        public const int KneeBendL = 4;
        public const int KneeBendR = 5;
        public const int HipBendL = 6;      // thigh vs. trunk axis (0 = straight)
        public const int HipBendR = 7;
        public const int HeadBelowHip = 8;  // 1 when the head is lower than the hips
        public const int Count = 9;

        public float this[int i] => i >= 0 && i < Values.Length ? Values[i] : 0f;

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
