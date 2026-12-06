#if HS2 || AI
using System;
using System.Collections.Generic;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Approach A (spec §3/§5): joints of the real character as spheres, radii relative to the
    /// head–pelvis distance. Bones are looked up once per character and cached.</summary>
    internal static class CharacterMeasure
    {
        /// <summary>(bone name, radius as a share of |head − pelvis|).</summary>
        internal static readonly (string Bone, float R)[] Table =
        {
            ("cf_J_Head", 0.45f), ("cf_J_Neck", 0.35f), ("cf_J_Spine03", 0.35f), ("cf_J_Kosi01", 0.35f),
            ("cf_J_ArmUp00_L", 0.2f), ("cf_J_ArmUp00_R", 0.2f),
            ("cf_J_ArmLow01_L", 0.12f), ("cf_J_ArmLow01_R", 0.12f),
            ("cf_J_Hand_L", 0.15f), ("cf_J_Hand_R", 0.15f),
            ("cf_J_Hand_Middle03_L", 0.08f), ("cf_J_Hand_Middle03_R", 0.08f),
            ("cf_J_LegUp00_L", 0.2f), ("cf_J_LegUp00_R", 0.2f),
            ("cf_J_LegLow01_L", 0.12f), ("cf_J_LegLow01_R", 0.12f),
            ("cf_J_Foot01_L", 0.15f), ("cf_J_Foot01_R", 0.15f),
            ("cf_J_Toes01_L", 0.08f), ("cf_J_Toes01_R", 0.08f),
        };

        private static readonly Dictionary<OCIChar, Transform?[]> Cache = new Dictionary<OCIChar, Transform?[]>();

        public static void ClearCache() => Cache.Clear();

        private static Transform?[] Bones(OCIChar oci)
        {
            if (Cache.TryGetValue(oci, out var cached) && cached[0] != null) return cached;
            var root = oci.charInfo != null ? oci.charInfo.transform : null;
            var byName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            if (root != null)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var b = new Transform?[Table.Length];
            for (int i = 0; i < Table.Length; i++) b[i] = byName.TryGetValue(Table[i].Bone, out var t) ? t : null;
            Cache[oci] = b;
            return b;
        }

        private static V3 V(Vector3 v) => new V3(v.x, v.y, v.z);

        /// <summary>Size unit: |head − pelvis| (fallback 0.5).</summary>
        private static float Unit(Transform?[] b)
        {
            if (b[0] == null || b[3] == null) return 0.5f;
            float u = Vector3.Distance(b[0]!.position, b[3]!.position);
            return u > 0.05f ? u : 0.5f;
        }

        public static List<Sphere> Spheres(OCIChar oci)
        {
            var b = Bones(oci);
            float u = Unit(b);
            var list = new List<Sphere>(Table.Length);
            for (int i = 0; i < Table.Length; i++)
                if (b[i] != null) list.Add(new Sphere(V(b[i]!.position), Table[i].R * u));
            if (list.Count == 0 && oci.charInfo != null)
                list.Add(new Sphere(V(oci.charInfo.transform.position) + new V3(0, 0.8f, 0), 0.9f));
            return list;
        }

        /// <summary>Index in <see cref="Table"/> of the anchor's bone.</summary>
        private static int AnchorBone(CaptureAnchor a) => a == CaptureAnchor.Chest ? 2 : a == CaptureAnchor.Hips ? 3 : 0;

        /// <summary>The anchor's measured sphere; null when the bone is missing.</summary>
        public static Sphere? AnchorSphere(OCIChar oci, CaptureAnchor anchor)
        {
            var b = Bones(oci);
            int i = AnchorBone(anchor);
            return b[i] != null ? new Sphere(V(b[i]!.position), Table[i].R * Unit(b)) : (Sphere?)null;
        }

        /// <param name="anchor">Whose axes give the facing (head = where the face looks).</param>
        public static FigureView View(OCIChar oci, float weight, CaptureAnchor anchor = CaptureAnchor.Head)
        {
            var b = Bones(oci);
            Transform? head = b[0], pelvis = b[3], facing = b[AnchorBone(anchor)] ?? head;
            Transform? body = oci.charInfo != null ? oci.charInfo.transform : null;
            Vector3 basePos = body != null ? body.position : Vector3.zero;
            return new FigureView
            {
                Head = V(head != null ? head.position : basePos + Vector3.up * 1.5f),
                HeadForward = V(facing != null ? facing.forward : body != null ? body.forward : Vector3.forward),
                HeadUp = V(facing != null ? facing.up : Vector3.up),
                Pelvis = V(pelvis != null ? pelvis.position : basePos + Vector3.up * 0.9f),
                Weight = weight
            };
        }

        public static Sphere FromBounds(Bounds bounds) => new Sphere(V(bounds.center), bounds.extents.magnitude);

        /// <summary>Sphere around all enabled renderers under an item; null when there are none.</summary>
        public static Sphere? ItemSphere(GameObject? go)
        {
            if (go == null) return null;
            bool any = false;
            var all = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                if (!any) { all = r.bounds; any = true; }
                else all.Encapsulate(r.bounds);
            }
            return any ? FromBounds(all) : (Sphere?)null;
        }
    }
}
#endif
