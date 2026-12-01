using Studio;
using UnityEngine;

namespace HS2SandboxPlugin
{
    /// <summary>Studio simple-color (monocolor) rendering on <see cref="OCIChar"/>.</summary>
    internal static class PoseBrowserCharacterSimpleColor
    {
        /// <summary>The character's own simple colour before it was made see-through (Studio stores the colour in
        /// the character, so it is put back when the ghost look ends).</summary>
        private static readonly System.Collections.Generic.Dictionary<OCIChar, Color> _original =
            new System.Collections.Generic.Dictionary<OCIChar, Color>();

        public static void SetMonocolor(OCIChar oci, bool enabled)
        {
            if (oci == null) return;
            if (enabled)
            {
                Color color = GetSimpleColor(oci);
                if (!_original.ContainsKey(oci)) _original[oci] = color;
                else color = _original[oci];
                color.a = PoseBrowserNext.Model.Capture.CaptureColors.GhostAlpha(color.a); // see-through partners
                oci.SetSimpleColor(color);
                oci.SetVisibleSimple(true);
#if KKS || KK
                ApplyChaControlSimpleDraw(oci, color, drawSimple: true);
#endif
            }
            else
            {
                oci.SetVisibleSimple(false);
#if KKS || KK
                ApplyChaControlSimpleDraw(oci, color: default, drawSimple: false);
#endif
                PutBackColour(oci);
            }
        }

        private static void PutBackColour(OCIChar oci)
        {
            if (!_original.TryGetValue(oci, out var c)) return;
            _original.Remove(oci);
            try { oci.SetSimpleColor(c); }
            catch { /* best effort */ }
        }

        public static void RestoreNormal(OCIChar oci)
        {
            if (oci == null) return;
            oci.SetVisibleSimple(false);
#if KKS || KK
            ApplyChaControlSimpleDraw(oci, color: default, drawSimple: false);
#endif
            PutBackColour(oci);
        }

        private static Color GetSimpleColor(OCIChar oci)
        {
            try
            {
                if (oci.oiCharInfo != null)
                    return oci.oiCharInfo.simpleColor;
            }
            catch
            {
                // ignore
            }

            return new Color(0.55f, 0.55f, 0.55f, 1f);
        }

#if KKS || KK
        /// <summary>KK/KKS female bodies need <see cref="ChaControl.ChangeSimpleBodyDraw"/>; OCIChar alone is not enough.</summary>
        private static void ApplyChaControlSimpleDraw(OCIChar oci, Color color, bool drawSimple)
        {
            try
            {
                ChaControl? cha = oci.charInfo;
                if (cha == null)
                    return;

                if (drawSimple)
                    cha.ChangeSimpleBodyColor(color);
                cha.ChangeSimpleBodyDraw(drawSimple);
            }
            catch
            {
                // ignore — monocolor is best-effort for thumbnails
            }
        }
#endif

        public static void ApplyGroupThumbnailFocus(
            System.Collections.Generic.IList<PoseOciPair> assignments,
            int focusIndex)
        {
            for (int i = 0; i < assignments.Count; i++)
                SetMonocolor(assignments[i].Character, i != focusIndex);
        }

        public static void RestoreAll(
            System.Collections.Generic.IList<PoseOciPair> assignments)
        {
            for (int i = 0; i < assignments.Count; i++)
                RestoreNormal(assignments[i].Character);
        }
    }
}
