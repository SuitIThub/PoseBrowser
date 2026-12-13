using System;
using System.Collections.Generic;
using System.Text;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;

namespace HS2SandboxPlugin.PoseBrowserNext.Model
{
    /// <summary>One FK or IK part of a Studio pose, as the FK &amp; IK panel shows it.</summary>
    public readonly struct PosePart
    {
        /// <summary><c>OIBoneInfo.BoneGroup</c> bit of the part.</summary>
        public readonly int Group;
        public readonly string Label;
        public readonly bool Ik;

        public PosePart(int group, string label, bool ik)
        {
            Group = group;
            Label = label;
            Ik = ik;
        }

        /// <summary>Config token, e.g. <c>FK:Chest</c> or <c>IK:Left arm</c>.</summary>
        public string Token => (Ik ? "IK:" : "FK:") + Label;
    }

    /// <summary>
    /// Which FK/IK parts a pose loads (engine-free). Skipped parts keep the character's current state:
    /// their on/off switch and their bone values are left as they are.
    /// </summary>
    public static class PoseParts
    {
        // OIBoneInfo.BoneGroup bits (identical in HS2, AI and KKS)
        public const int Body = 0x1, RightLeg = 0x2, LeftLeg = 0x4, RightArm = 0x8, LeftArm = 0x10,
            RightHand = 0x20, LeftHand = 0x40, Hair = 0x80, Neck = 0x100, Breast = 0x200, Skirt = 0x400;

        /// <summary>FK parts in the order of the FK &amp; IK panel.</summary>
        public static readonly PosePart[] Fk =
        {
            new PosePart(Body, "Body", false),
            new PosePart(Neck, "Neck", false),
            new PosePart(Breast, "Chest", false),
            new PosePart(RightHand, "Right hand", false),
            new PosePart(LeftHand, "Left hand", false),
            new PosePart(Hair, "Hair", false),
            new PosePart(Skirt, "Skirt", false),
        };

        /// <summary>IK parts; index i of <c>activeIK</c> is the group <c>1 &lt;&lt; i</c>.</summary>
        public static readonly PosePart[] Ik =
        {
            new PosePart(Body, "Body", true),
            new PosePart(RightArm, "Right arm", true),
            new PosePart(LeftArm, "Left arm", true),
            new PosePart(RightLeg, "Right leg", true),
            new PosePart(LeftLeg, "Left leg", true),
        };

        /// <summary>Parses a config value like <c>"FK:Chest, IK:Left arm"</c> into skip masks (case and spaces ignored,
        /// unknown tokens dropped).</summary>
        public static void Parse(string? value, out int fkSkip, out int ikSkip)
        {
            fkSkip = 0;
            ikSkip = 0;
            if (string.IsNullOrEmpty(value)) return;
            foreach (string raw in value!.Split(',', ';', '|'))
            {
                string t = Squash(raw);
                if (t.Length == 0) continue;
                foreach (var p in Fk)
                    if (t == Squash(p.Token)) fkSkip |= p.Group;
                foreach (var p in Ik)
                    if (t == Squash(p.Token)) ikSkip |= p.Group;
            }
        }

        /// <summary>Config value for the skip masks, in panel order; empty when everything loads.</summary>
        public static string Format(int fkSkip, int ikSkip)
        {
            var sb = new StringBuilder();
            foreach (var p in Fk)
                if ((fkSkip & p.Group) != 0) Append(sb, p.Token);
            foreach (var p in Ik)
                if ((ikSkip & p.Group) != 0) Append(sb, p.Token);
            return sb.ToString();
        }

        /// <summary>Short human summary of what is skipped, e.g. "FK Chest, IK Left arm"; null when nothing is.</summary>
        public static string? Summary(int fkSkip, int ikSkip)
        {
            string s = Format(fkSkip, ikSkip).Replace(":", " ");
            return s.Length == 0 ? null : s;
        }

        /// <summary>True when a bone of group <paramref name="boneGroup"/> belongs to a skipped part (same bit test
        /// Studio's <c>ActiveFK</c>/<c>ActiveIK</c> use).</summary>
        public static bool IsSkipped(int boneGroup, int skipMask) => (boneGroup & skipMask) != 0;

        private static void Append(StringBuilder sb, string token)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(token);
        }

        private static string Squash(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }

    /// <summary>
    /// Left/right mirroring of FK and IK values (engine-free). Studio's FK writes the full local rotation of a bone
    /// (<c>localRotation = Euler(rot)</c>) and all bones are aligned with the character root at zero rotation, so the
    /// mirror image across the character's YZ plane is <c>(x, −y, −z)</c> for rotations and <c>(−x, y, z)</c> for
    /// IK positions; left and right bones swap their values.
    /// </summary>
    public static class PoseMirror
    {
        /// <summary>Euler angles (degrees, Unity ZXY order) of the mirror image; result in [0, 360).</summary>
        public static V3 MirrorRotation(V3 euler) => new V3(Wrap(euler.X), Wrap(-euler.Y), Wrap(-euler.Z));

        /// <summary>Position mirrored across the character's YZ plane.</summary>
        public static V3 MirrorPosition(V3 p) => new V3(-p.X, p.Y, p.Z);

        /// <summary>The bone name of the other side (<c>cf_J_Hand_L</c> → <c>cf_J_Hand_R</c>), or null for a centre
        /// bone. The side marker is an upper-case L or R after '_' or '.', at the end or before a non-alphanumeric
        /// character (<c>f_t_arm_L(work)</c>).</summary>
        public static string? TwinName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = name.Length - 1; i >= 1; i--)
            {
                char c = name[i];
                if (c != 'L' && c != 'R') continue;
                char before = name[i - 1];
                if (before != '_' && before != '.') continue;
                if (i + 1 < name.Length && char.IsLetterOrDigit(name[i + 1])) continue;
                return name.Substring(0, i) + (c == 'L' ? 'R' : 'L') + name.Substring(i + 1);
            }
            return null;
        }

        /// <summary>
        /// Plans a mirror: each entry (source, target) means "target gets the mirrored value of source". Centre bones
        /// map onto themselves, left/right bones onto their twin. A side bone without a twin is left out (it keeps
        /// its value).
        /// </summary>
        public static List<KeyValuePair<int, int>> Plan(IEnumerable<KeyValuePair<int, string>> bones)
        {
            var byName = new Dictionary<string, int>(StringComparer.Ordinal);
            var list = new List<KeyValuePair<int, string>>();
            foreach (var b in bones)
            {
                if (b.Value == null) continue;
                list.Add(b);
                if (!byName.ContainsKey(b.Value)) byName[b.Value] = b.Key;
            }
            var plan = new List<KeyValuePair<int, int>>(list.Count);
            foreach (var b in list)
            {
                string? twin = TwinName(b.Value);
                if (twin == null)
                    plan.Add(new KeyValuePair<int, int>(b.Key, b.Key));
                else if (byName.TryGetValue(twin, out int other))
                    plan.Add(new KeyValuePair<int, int>(b.Key, other));
            }
            return plan;
        }

        private static float Wrap(float deg)
        {
            float r = deg % 360f;
            if (r < 0) r += 360f;
            if (r >= 360f) r -= 360f;
            return r;
        }
    }
}
