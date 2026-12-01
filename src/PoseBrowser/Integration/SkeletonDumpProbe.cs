#if HS2 || AI
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration
{
    /// <summary>One-time developer tool (tag suggestions, plan Task 3): dumps the reference skeleton of the selected Studio
    /// character and the base-animation name table to <c>config/com.hs2.sandbox/pb_dump/</c>. Active only with config
    /// "Pose Browser Next / Debug: skeleton dump"; hotkey Ctrl+Shift+P.
    ///
    /// skeleton_{female|male}.tsv rows: kind, key, name, parentKey, px, py, pz, qx, qy, qz, qw
    ///  - fk: parentKey = nearest ancestor that is itself an FK bone (-1 = none, then relative to the character root).
    ///        p = bone position in the parent FK bone's frame; q = rotation of the bone's direct transform parent
    ///        relative to the parent FK bone (bone world rot = parentWorld * q * Euler(fk.rot), since FK replaces localRotation).
    ///  - ik: parentKey = -1; p/q = the IK target's transform parent relative to the character root
    ///        (target position in root frame = q * changeAmount.pos + p).
    /// sample_{sex}.tsv: the same pose's FK euler values and every FK bone's / IK target's position in the root frame, for tests.</summary>
    internal sealed class SkeletonDumpProbe : MonoBehaviour
    {
        private bool _busy;

        private void Update()
        {
            if (PoseBrowserNextConfig.SkeletonDump == null || !PoseBrowserNextConfig.SkeletonDump.Value || _busy) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!ctrl || !shift || !Input.GetKeyDown(KeyCode.P)) return;
            var oci = StudioCharacterSelection.GetSelectedCharacters().FirstOrDefault();
            if (oci == null)
            {
                SandboxServices.Log.LogWarning("PB-DUMP: select a character first");
                return;
            }
            StartCoroutine(Dump(oci));
        }

        private IEnumerator Dump(OCIChar oci)
        {
            _busy = true;
            string dir = Path.Combine(Path.Combine(Paths.ConfigPath, "com.hs2.sandbox"), "pb_dump");
            Directory.CreateDirectory(dir);
            // FK on: Studio copies the current animated bone rotations into the FK change amounts.
            oci.ActiveKinematicMode(OICharInfo.KinematicMode.FK, true, true);
            yield return null;
            yield return null;
            try
            {
                bool female = oci.oiCharInfo.sex == 1;
                string sex = female ? "female" : "male";
                Transform root = oci.charInfo.transform;
                var fk = new Dictionary<Transform, int>();
                foreach (var b in oci.listBones)
                    if (b?.guideObject?.transformTarget != null) fk[b.guideObject.transformTarget] = b.boneInfo.dicKey;

                var sk = new StringBuilder("# kind\tkey\tname\tparentKey\tpx\tpy\tpz\tqx\tqy\tqz\tqw\n");
                var sample = new StringBuilder("# kind\tkey\tname\trx\try\trz\twx\twy\twz\n");
                foreach (var b in oci.listBones)
                {
                    Transform t = b?.guideObject?.transformTarget!;
                    if (t == null) continue;
                    Transform? p = t.parent;
                    while (p != null && p != root && !fk.ContainsKey(p)) p = p.parent;
                    Transform frame = p != null && fk.ContainsKey(p) ? p : root;
                    int parentKey = p != null && fk.TryGetValue(p, out int pk) ? pk : -1;
                    Vector3 lp = frame.InverseTransformPoint(t.position);
                    Quaternion q = Quaternion.Inverse(frame.rotation) * (t.parent != null ? t.parent.rotation : frame.rotation);
                    sk.Append(Row("fk", b.boneInfo.dicKey, t.name, parentKey, lp, q));
                    Vector3 rot = b.guideObject.changeAmount.rot;
                    sample.Append(Sample("fk", b.boneInfo.dicKey, t.name, rot, root.InverseTransformPoint(t.position)));
                }
                foreach (var ik in oci.listIKTarget)
                {
                    Transform t = ik?.targetObject!;
                    if (t == null) continue;
                    Transform parent = t.parent != null ? t.parent : root;
                    Vector3 lp = root.InverseTransformPoint(parent.position);
                    Quaternion q = Quaternion.Inverse(root.rotation) * parent.rotation;
                    sk.Append(Row("ik", ik.targetInfo.dicKey, t.name, -1, lp, q));
                    sample.Append(Sample("ik", ik.targetInfo.dicKey, t.name, ik.guideObject.changeAmount.pos, root.InverseTransformPoint(t.position)));
                }
                File.WriteAllText(Path.Combine(dir, "skeleton_hs2_" + sex + ".tsv"), sk.ToString(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(dir, "sample_hs2_" + sex + ".tsv"), sample.ToString(), new UTF8Encoding(false));

                var an = new StringBuilder("# group\tcategory\tno\tgroupName\tcategoryName\tname\n");
                var info = Singleton<Info>.Instance;
                foreach (var g in info.dicAnimeLoadInfo)
                    foreach (var c in g.Value)
                        foreach (var n in c.Value)
                        {
                            string gName = info.dicAGroupCategory.TryGetValue(g.Key, out var gi) ? gi.name : "";
                            string cName = gi != null && gi.dicCategory.TryGetValue(c.Key, out var ci) ? ci.name : "";
                            an.Append(g.Key).Append('\t').Append(c.Key).Append('\t').Append(n.Key).Append('\t')
                              .Append(Clean(gName)).Append('\t').Append(Clean(cName)).Append('\t').Append(Clean(n.Value.name)).Append('\n');
                        }
                File.WriteAllText(Path.Combine(dir, "anim_names_hs2.tsv"), an.ToString(), new UTF8Encoding(false));
                SandboxServices.Log.LogMessage($"PB-DUMP: wrote {sex} skeleton ({oci.listBones.Count} FK, {oci.listIKTarget.Count} IK) to {dir}");
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogError("PB-DUMP failed: " + ex);
            }
            finally
            {
                _busy = false;
            }
        }

        private static string Clean(string? s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        private static string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);

        private static string Row(string kind, int key, string name, int parent, Vector3 p, Quaternion q) =>
            string.Join("\t", new[] { kind, key.ToString(CultureInfo.InvariantCulture), Clean(name), parent.ToString(CultureInfo.InvariantCulture),
                F(p.x), F(p.y), F(p.z), F(q.x), F(q.y), F(q.z), F(q.w) }) + "\n";

        private static string Sample(string kind, int key, string name, Vector3 r, Vector3 w) =>
            string.Join("\t", new[] { kind, key.ToString(CultureInfo.InvariantCulture), Clean(name), F(r.x), F(r.y), F(r.z), F(w.x), F(w.y), F(w.z) }) + "\n";
    }
}
#endif
