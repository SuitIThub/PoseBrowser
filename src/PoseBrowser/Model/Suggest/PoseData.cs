using System;
using System.Collections.Generic;
using System.IO;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    public struct ChangeAmountData
    {
        public V3 Pos, Rot, Scale;
    }

    /// <summary>Engine-free copy of Studio <c>PauseCtrl.FileInfo</c> (spec §6.1). Rotations are Euler degrees, local.</summary>
    public sealed class PoseData
    {
        public int Group, Category, No;
        public float NormalizedTime;
        public bool EnableIK, EnableFK;
        public bool[] ActiveIK = new bool[5];
        public bool[] ActiveFK = new bool[7];
        public readonly Dictionary<int, ChangeAmountData> IK = new Dictionary<int, ChangeAmountData>();
        public readonly Dictionary<int, ChangeAmountData> FK = new Dictionary<int, ChangeAmountData>();

        /// <summary>Reads FileInfo from a reader positioned right after the header name. Null on truncated/corrupt data.</summary>
        public static PoseData? TryRead(BinaryReader r, int version)
        {
            try
            {
                var d = new PoseData
                {
                    Group = r.ReadInt32(),
                    Category = r.ReadInt32(),
                    No = r.ReadInt32()
                };
                if (version >= 101) d.NormalizedTime = r.ReadSingle();
                d.EnableIK = r.ReadBoolean();
                for (int i = 0; i < d.ActiveIK.Length; i++) d.ActiveIK[i] = r.ReadBoolean();
                if (!ReadMap(r, d.IK)) return null;
                d.EnableFK = r.ReadBoolean();
                for (int i = 0; i < d.ActiveFK.Length; i++) d.ActiveFK[i] = r.ReadBoolean();
                if (!ReadMap(r, d.FK)) return null;
                for (int i = 0; i < 4; i++) r.ReadBoolean(); // expression
                return d;
            }
            catch (Exception ex) when (PoseFileHeader.IsReadError(ex))
            {
                return null;
            }
        }

        private static bool ReadMap(BinaryReader r, Dictionary<int, ChangeAmountData> map)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > 4096) return false;
            for (int i = 0; i < n; i++)
            {
                int key = r.ReadInt32();
                var ca = new ChangeAmountData { Pos = V(r), Rot = V(r), Scale = V(r) };
                map[key] = ca; // Studio ignores duplicate IK keys; last-wins is harmless here
            }
            return true;
        }

        private static V3 V(BinaryReader r) => new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        /// <summary>Header + pose data in one file read. <paramref name="header"/> is filled whenever the header is readable,
        /// even when the data part is not (then null is returned).</summary>
        public static PoseData? TryReadFile(string path, out PoseFileHeader.Info header)
        {
            header = default;
            try
            {
                using var fs = PoseFileHeader.Open(path);
                if (fs == null) return null;
                if (!PoseFileHeader.TryRead(fs, path, out header, out var br) || br == null) return null;
                return TryRead(br, header.Version);
            }
            catch (Exception ex) when (PoseFileHeader.IsReadError(ex))
            {
                return null;
            }
        }
    }
}
