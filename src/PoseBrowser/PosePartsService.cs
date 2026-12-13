using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext;
using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin
{
    /// <summary>
    /// Studio side of <see cref="PoseParts"/> (which FK/IK parts a pose loads) and <see cref="PoseMirror"/>
    /// (mirror the current pose of a character left ↔ right).
    /// </summary>
    internal static class PosePartsService
    {
        // ------------------------------------------------------------------ parts filter

        /// <summary>Skip masks from the config (both 0 when everything loads).</summary>
        public static void GetSkipMasks(out int fkSkip, out int ikSkip) =>
            PoseParts.Parse(PoseBrowserNextConfig.SkippedPoseParts?.Value, out fkSkip, out ikSkip);

        public static void SetSkipMasks(int fkSkip, int ikSkip)
        {
            if (PoseBrowserNextConfig.SkippedPoseParts is { } e)
                e.Value = PoseParts.Format(fkSkip, ikSkip);
        }

        /// <summary>
        /// Makes a loaded pose leave the skipped parts as the character has them now: their on/off switch takes the
        /// character's current value and their bone values are removed from the pose. Call between
        /// <c>FileInfo.Load</c> and <c>FileInfo.Apply</c>.
        /// </summary>
        public static void ApplyLoadFilter(PauseCtrl.FileInfo fileInfo, OCIChar oci)
        {
            GetSkipMasks(out int fkSkip, out int ikSkip);
            if ((fkSkip | ikSkip) == 0 || fileInfo == null || oci?.oiCharInfo == null) return;
            var info = oci.oiCharInfo;

            if (fkSkip != 0)
            {
                var parts = FKCtrl.parts;
                for (int i = 0; i < parts.Length && i < fileInfo.activeFK.Length && i < info.activeFK.Length; i++)
                    if (PoseParts.IsSkipped((int)parts[i], fkSkip))
                        fileInfo.activeFK[i] = info.activeFK[i];
                RemoveKeys(fileInfo.dicFK, key => info.bones.TryGetValue(key, out var b) && PoseParts.IsSkipped((int)b.group, fkSkip));
            }

            if (ikSkip != 0)
            {
                for (int i = 0; i < fileInfo.activeIK.Length && i < info.activeIK.Length; i++)
                    if (PoseParts.IsSkipped(1 << i, ikSkip))
                        fileInfo.activeIK[i] = info.activeIK[i];
                RemoveKeys(fileInfo.dicIK, key => info.ikTarget.TryGetValue(key, out var t) && PoseParts.IsSkipped((int)t.group, ikSkip));
            }
        }

        private static void RemoveKeys(Dictionary<int, ChangeAmount> dic, Func<int, bool> skip)
        {
            if (dic == null) return;
            var remove = new List<int>();
            foreach (var kv in dic)
                if (skip(kv.Key)) remove.Add(kv.Key);
            foreach (int k in remove) dic.Remove(k);
        }

        // ------------------------------------------------------------------ mirror

        /// <summary>FK bones the mirror leaves alone: hair and skirt are not left/right named.</summary>
        private const int MirrorSkipFk = PoseParts.Hair | PoseParts.Skirt;

        /// <summary>
        /// Mirrors the character's FK and IK values left ↔ right (and the on/off switches of the left/right parts and
        /// the hand patterns). Returns false when the character has neither FK nor IK on: an animation cannot be
        /// mirrored.
        /// </summary>
        public static bool Mirror(OCIChar oci)
        {
            if (oci?.oiCharInfo == null) return false;
            var info = oci.oiCharInfo;
            if (!info.enableFK && !info.enableIK) return false;

            MirrorFk(oci);
            MirrorIk(oci);
            SwapSwitches(oci);
            SwapHandPatterns(oci);
            return true;
        }

        private static void MirrorFk(OCIChar oci)
        {
            var bones = oci.listBones;
            if (bones == null) return;
            var names = new List<KeyValuePair<int, string>>(bones.Count);
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                if (b?.boneInfo?.changeAmount == null || ((int)b.boneGroup & MirrorSkipFk) != 0) continue;
                string? name = TargetName(b.guideObject);
                if (name != null) names.Add(new KeyValuePair<int, string>(i, name));
            }
            var plan = PoseMirror.Plan(names);
            var newRot = new List<KeyValuePair<int, Vector3>>(plan.Count);
            foreach (var p in plan)
                newRot.Add(new KeyValuePair<int, Vector3>(p.Value, ToUnity(PoseMirror.MirrorRotation(FromUnity(bones[p.Key].boneInfo.changeAmount.rot)))));
            foreach (var r in newRot)
                bones[r.Key].boneInfo.changeAmount.rot = r.Value;
        }

        private static void MirrorIk(OCIChar oci)
        {
            var targets = oci.listIKTarget;
            if (targets == null) return;
            var names = new List<KeyValuePair<int, string>>(targets.Count);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t?.targetInfo?.changeAmount == null) continue;
                string? name = t.targetObject != null ? t.targetObject.name : TargetName(t.guideObject);
                if (name != null) names.Add(new KeyValuePair<int, string>(i, name));
            }
            var plan = PoseMirror.Plan(names);
            var values = new List<KeyValuePair<int, KeyValuePair<Vector3, Vector3>>>(plan.Count);
            foreach (var p in plan)
            {
                var ca = targets[p.Key].targetInfo.changeAmount;
                var pos = ToUnity(PoseMirror.MirrorPosition(FromUnity(ca.pos)));
                var rot = ToUnity(PoseMirror.MirrorRotation(FromUnity(ca.rot)));
                values.Add(new KeyValuePair<int, KeyValuePair<Vector3, Vector3>>(p.Value, new KeyValuePair<Vector3, Vector3>(pos, rot)));
            }
            foreach (var v in values)
            {
                var ca = targets[v.Key].targetInfo.changeAmount;
                ca.pos = v.Value.Key;
                ca.rot = v.Value.Value;
            }
        }

        /// <summary>Right/left FK hands and IK arms/legs swap their on/off switch.</summary>
        private static void SwapSwitches(OCIChar oci)
        {
            var info = oci.oiCharInfo;
            var parts = FKCtrl.parts;
            int ri = Array.IndexOf(parts, OIBoneInfo.BoneGroup.RightHand), li = Array.IndexOf(parts, OIBoneInfo.BoneGroup.LeftHand);
            if (ri >= 0 && li >= 0 && ri < info.activeFK.Length && li < info.activeFK.Length)
            {
                bool r = info.activeFK[ri], l = info.activeFK[li];
                if (r != l)
                {
                    oci.ActiveFK(OIBoneInfo.BoneGroup.RightHand, l);
                    oci.ActiveFK(OIBoneInfo.BoneGroup.LeftHand, r);
                }
            }
            SwapIk(oci, OIBoneInfo.BoneGroup.RightArm, OIBoneInfo.BoneGroup.LeftArm);
            SwapIk(oci, OIBoneInfo.BoneGroup.RightLeg, OIBoneInfo.BoneGroup.LeftLeg);
        }

        private static void SwapIk(OCIChar oci, OIBoneInfo.BoneGroup right, OIBoneInfo.BoneGroup left)
        {
            var a = oci.oiCharInfo.activeIK;
            int ri = BitIndex((int)right), li = BitIndex((int)left);
            if (ri < 0 || li < 0 || ri >= a.Length || li >= a.Length || a[ri] == a[li]) return;
            bool r = a[ri], l = a[li];
            oci.ActiveIK(right, l);
            oci.ActiveIK(left, r);
        }

        private static void SwapHandPatterns(OCIChar oci)
        {
            var h = oci.oiCharInfo.handPtn;
            if (h == null || h.Length < 2 || h[0] == h[1]) return;
            int a = h[0], b = h[1];
            try
            {
                oci.ChangeHandAnime(0, b);
                oci.ChangeHandAnime(1, a);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning($"PoseBrowser: Could not swap hand patterns: {ex.Message}");
            }
        }

        private static int BitIndex(int bit)
        {
            for (int i = 0; i < 31; i++)
                if (bit == 1 << i) return i;
            return -1;
        }

        private static string? TargetName(GuideObject? g)
        {
            if (g == null) return null;
            var t = g.transformTarget;
            return t != null ? t.name : null;
        }

        private static V3 FromUnity(Vector3 v) => new V3(v.x, v.y, v.z);
        private static Vector3 ToUnity(V3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
