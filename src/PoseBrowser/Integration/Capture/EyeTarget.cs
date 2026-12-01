#if HS2 || AI
using System;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Eyes only (spec round 2 §6): Studio's eye mode "Adjust" (4) with its look target moved to a world
    /// position — the capture camera, not the game camera. The head is part of the pose and is never touched.</summary>
    internal static class EyeTarget
    {
        public const int AdjustPattern = 4;

        public struct State
        {
            public int Pattern;
            public Vector3 TargetLocal;
            public bool Valid;
        }

        public static State Read(OCIChar oci)
        {
            var s = new State();
            try
            {
                s.Pattern = oci.charFileStatus.eyesLookPtn;
                s.TargetLocal = oci.oiCharInfo.lookAtTarget.changeAmount.pos;
                s.Valid = true;
            }
            catch (Exception) { s.Valid = false; }
            return s;
        }

        public static void Restore(OCIChar oci, State s)
        {
            if (!s.Valid) return;
            oci.oiCharInfo.lookAtTarget.changeAmount.pos = s.TargetLocal;
            if (oci.charFileStatus.eyesLookPtn != s.Pattern) oci.ChangeLookEyesPtn(s.Pattern);
        }

        /// <summary>Points the eyes at <paramref name="world"/>. False when the character has no look target.</summary>
        public static bool LookAt(OCIChar oci, Vector3 world)
        {
            var target = oci.lookAtInfo?.target;
            if (target == null) return false;
            if (oci.charFileStatus.eyesLookPtn != AdjustPattern) oci.ChangeLookEyesPtn(AdjustPattern);
            Transform t = target.transform;
            Vector3 local = t.parent != null ? t.parent.InverseTransformPoint(world) : world;
            oci.oiCharInfo.lookAtTarget.changeAmount.pos = local; // ChangeAmount notifies the guide object, which moves the target
            t.localPosition = local;
            return true;
        }
    }
}
#endif
