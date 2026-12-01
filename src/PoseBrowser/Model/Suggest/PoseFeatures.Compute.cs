using System;
using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Suggest
{
    public sealed partial class PoseFeatures
    {
        /// <summary>Joint positions in the character root frame (any unit; features are normalised by leg length).</summary>
        private struct Joints
        {
            public V3 LegUpL, LegUpR, KneeL, KneeR, AnkleL, AnkleR;
            public V3 Pelvis, Chest, Neck, Head;
            public V3 ShoulderL, ShoulderR, ElbowL, ElbowR, HandL, HandR;
            public V3 PelvisForward;
        }

        private static readonly string[] FkNames =
        {
            "cf_J_Hips", "cf_J_LegUp00_L", "cf_J_LegUp00_R", "cf_J_LegLow01_L", "cf_J_LegLow01_R", "cf_J_Foot01_L", "cf_J_Foot01_R",
            "cf_J_Spine02", "cf_J_Neck", "cf_J_Head", "cf_J_ArmUp00_L", "cf_J_ArmUp00_R", "cf_J_ArmLow01_L", "cf_J_ArmLow01_R",
            "cf_J_Hand_L", "cf_J_Hand_R"
        };

        private static readonly string[] IkNames =
        {
            "hips", "thigh_L", "thigh_R", "knee_L", "knee_R", "leg_L", "leg_R", "shoulder_L", "shoulder_R", "elbo_L", "elbo_R", "arm_L", "arm_R"
        };

        /// <summary>Posture features + fingerprint from the pose data and the reference skeleton (spec §6.2). FK is used when
        /// FK is on for the body, else IK when IK is on for body or legs; null when neither describes the body or the sex
        /// has no skeleton.</summary>
        public static PoseFeatures? Compute(PoseData d, int sex)
        {
            if (d == null) return null;
            var sk = Skeleton.ForSex(sex);
            if (sk == null) return null;
            bool fkBody = d.EnableFK && d.ActiveFK.Length > 3 && d.ActiveFK[3] && d.FK.Count > 0;
            bool ikBody = d.EnableIK && d.ActiveIK.Length > 2 && (d.ActiveIK[0] || d.ActiveIK[1] || d.ActiveIK[2]);
            Joints j;
            if (fkBody && TryFk(sk, d, out j)) return Build(j);
            if (ikBody && TryIk(sk, d, out j)) return Build(j);
            return null;
        }

        private static bool TryFk(Skeleton sk, PoseData d, out Joints j)
        {
            j = default;
            var w = sk.SolveFk(d, out var rot);
            foreach (var n in FkNames)
                if (!w.ContainsKey(n)) return false;
            j.LegUpL = w["cf_J_LegUp00_L"]; j.LegUpR = w["cf_J_LegUp00_R"];
            j.KneeL = w["cf_J_LegLow01_L"]; j.KneeR = w["cf_J_LegLow01_R"];
            j.AnkleL = w["cf_J_Foot01_L"]; j.AnkleR = w["cf_J_Foot01_R"];
            j.Pelvis = V3.Mid(j.LegUpL, j.LegUpR);
            j.Chest = w["cf_J_Spine02"];
            j.Neck = w["cf_J_Neck"];
            j.Head = w["cf_J_Head"];
            j.ShoulderL = w["cf_J_ArmUp00_L"]; j.ShoulderR = w["cf_J_ArmUp00_R"];
            j.ElbowL = w["cf_J_ArmLow01_L"]; j.ElbowR = w["cf_J_ArmLow01_R"];
            j.HandL = w["cf_J_Hand_L"]; j.HandR = w["cf_J_Hand_R"];
            j.PelvisForward = rot["cf_J_Hips"].Rotate(V3.Forward);
            return true;
        }

        private static bool TryIk(Skeleton sk, PoseData d, out Joints j)
        {
            j = default;
            var p = new Dictionary<string, ChangeAmountData>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in IkNames)
            {
                if (!sk.TryIk(n, out int key) || !d.IK.TryGetValue(key, out var ca)) return false;
                p[n] = ca;
            }
            j.LegUpL = p["thigh_L"].Pos; j.LegUpR = p["thigh_R"].Pos;
            j.KneeL = p["knee_L"].Pos; j.KneeR = p["knee_R"].Pos;
            j.AnkleL = p["leg_L"].Pos; j.AnkleR = p["leg_R"].Pos;
            j.Pelvis = V3.Mid(j.LegUpL, j.LegUpR);
            j.ShoulderL = p["shoulder_L"].Pos; j.ShoulderR = p["shoulder_R"].Pos;
            j.Neck = V3.Mid(j.ShoulderL, j.ShoulderR);
            j.Chest = V3.Mid(p["hips"].Pos, j.Neck);
            j.Head = j.Neck + (j.Neck - j.Chest) * 0.5f;
            j.ElbowL = p["elbo_L"].Pos; j.ElbowR = p["elbo_R"].Pos;
            j.HandL = p["arm_L"].Pos; j.HandR = p["arm_R"].Pos;
            j.PelvisForward = Q.FromEuler(p["hips"].Rot).Rotate(V3.Forward);
            return true;
        }

        private static PoseFeatures? Build(Joints j)
        {
            float leg = 0.5f * ((j.KneeL - j.LegUpL).Length + (j.AnkleL - j.KneeL).Length + (j.KneeR - j.LegUpR).Length + (j.AnkleR - j.KneeR).Length);
            if (leg < 1e-4f || float.IsNaN(leg)) return null;
            float inv = 1f / leg;
            float lowest = Math.Min(Math.Min(j.AnkleL.Y, j.AnkleR.Y), Math.Min(j.KneeL.Y, j.KneeR.Y));
            V3 trunk = j.Neck - j.Pelvis;

            var v = new float[Count];
            v[HipHeight] = (j.Pelvis.Y - lowest) * inv;
            v[TrunkTilt] = V3.Angle(trunk, V3.Up);
            v[KneeFloorL] = (j.KneeL.Y - lowest) * inv;
            v[KneeFloorR] = (j.KneeR.Y - lowest) * inv;
            v[KneeBendL] = V3.Angle(j.KneeL - j.LegUpL, j.AnkleL - j.KneeL);
            v[KneeBendR] = V3.Angle(j.KneeR - j.LegUpR, j.AnkleR - j.KneeR);
            v[HipBendL] = V3.Angle(-trunk, j.KneeL - j.LegUpL);
            v[HipBendR] = V3.Angle(-trunk, j.KneeR - j.LegUpR);
            v[HeadBelowHip] = j.Head.Y < j.Pelvis.Y ? 1f : 0f;
            foreach (var f in v)
                if (float.IsNaN(f) || float.IsInfinity(f)) return null;

            // fingerprint: 12 bone directions in a yaw-normalised frame (pelvis lateral axis → +X)
            V3 lat = j.LegUpR - j.LegUpL;
            var latXZ = new V3(lat.X, 0, lat.Z);
            if (latXZ.Length < 0.3f * lat.Length || latXZ.Length < 1e-6f)
            {
                V3 alt = V3.Cross(V3.Up, j.PelvisForward);
                latXZ = new V3(alt.X, 0, alt.Z);
            }
            Q yaw = latXZ.Length > 1e-6f ? Q.AxisAngle(V3.Up, (float)(Math.Atan2(latXZ.Z, latXZ.X) * 180.0 / Math.PI)) : Q.Identity;
            var fp = new float[36];
            int k = 0;
            void Dir(V3 a)
            {
                V3 u = yaw.Rotate(a).Normalized;
                fp[k++] = u.X;
                fp[k++] = u.Y;
                fp[k++] = u.Z;
            }
            Dir(j.ElbowL - j.ShoulderL);
            Dir(j.ElbowR - j.ShoulderR);
            Dir(j.HandL - j.ElbowL);
            Dir(j.HandR - j.ElbowR);
            Dir(j.KneeL - j.LegUpL);
            Dir(j.KneeR - j.LegUpR);
            Dir(j.AnkleL - j.KneeL);
            Dir(j.AnkleR - j.KneeR);
            Dir(j.Chest - j.Pelvis);
            Dir(j.Neck - j.Chest);
            Dir(j.Head - j.Neck);
            Dir(j.PelvisForward);
            return new PoseFeatures(v, fp);
        }
    }
}
