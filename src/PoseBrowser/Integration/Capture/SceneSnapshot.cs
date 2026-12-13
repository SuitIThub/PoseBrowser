#if HS2 || AI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Capture;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.PoseBrowserNext.Integration.Capture
{
    /// <summary>Everything a smart-capture run may change, so it can be put back exactly (spec §4.3 / anti-goals):
    /// character visibility, pose, position/rotation, mono-colour; the Studio camera.</summary>
    internal sealed class SceneSnapshot
    {
        private sealed class CharState
        {
            public OCIChar Oci = null!;
            public bool Visible;
            public Vector3 Pos, Rot;
            public string? PoseFile;
            public bool Touched, SimpleColour;
            public HeelzOverride Heels;
            public EyeTarget.State Eyes;
        }

        private readonly List<CharState> _chars = new List<CharState>();
        private string _tempDir = "";
        private Vector3 _camPos;
        private Quaternion _camRot;
        private float _camFov;
        private bool _hasCam;

        /// <summary>Characters that were made mono-colour (turned back first on restore).</summary>
        public readonly HashSet<OCIChar> MonoColoured = new HashSet<OCIChar>();

        /// <summary>Called for <see cref="RestoreStep.DeleteSpawnedItems"/>.</summary>
        public Action? DeleteSpawned;

        public static SceneSnapshot Take(IEnumerable<OCIChar> all, ICollection<OCIChar> touched, string tempDir, PoseDataService ds)
        {
            var s = new SceneSnapshot { _tempDir = tempDir };
            Directory.CreateDirectory(tempDir);
            int n = 0;
            foreach (var oci in all)
            {
                if (oci == null) continue;
                var st = new CharState
                {
                    Oci = oci,
                    Visible = oci.treeNodeObject == null || oci.treeNodeObject.visible,
                    Pos = oci.oiCharInfo.changeAmount.pos,
                    Rot = oci.oiCharInfo.changeAmount.rot
                };
                if (touched.Contains(oci))
                {
                    st.Touched = true;
                    try { st.SimpleColour = oci.oiCharInfo.visibleSimple; } catch (Exception) { }
                    st.Eyes = EyeTarget.Read(oci);
                    try { if (oci.charInfo != null) st.Heels = HeelzControlService.GetOverride(oci.charInfo); } catch (Exception) { }
                    string file = Path.Combine(tempDir, "restore_" + n++ + ".dat");
                    if (ds.SavePose(file, "restore", new byte[0], oci)) st.PoseFile = file;
                    else SandboxServices.Log.LogWarning("SmartCapture: could not save a character's pose for restoring it");
                }
                s._chars.Add(st);
            }
            var cam = Camera.main;
            if (cam != null)
            {
                s._hasCam = true;
                s._camPos = cam.transform.position;
                s._camRot = cam.transform.rotation;
                s._camFov = cam.fieldOfView;
            }
            return s;
        }

        public IEnumerable<OCIChar> Characters => _chars.Select(c => c.Oci);

        /// <summary>Puts one character's eye mode and look target back to the snapshot (eyes-to-camera off).</summary>
        public void RestoreEyesOf(OCIChar oci)
        {
            foreach (var c in _chars)
                if (c.Touched && ReferenceEquals(c.Oci, oci)) EyeTarget.Restore(oci, c.Eyes);
        }

        public static void SetVisible(OCIChar oci, bool visible)
        {
            try { oci.treeNodeObject?.SetVisible(visible); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: visibility: " + ex.Message); }
        }

        public void SetMono(OCIChar oci, bool mono)
        {
            PoseBrowserCharacterSimpleColor.SetMonocolor(oci, mono);
            if (mono) MonoColoured.Add(oci);
            else MonoColoured.Remove(oci);
        }

        /// <summary>Puts the scene back; never throws (each step is isolated).</summary>
        public void Restore(PoseDataService ds)
        {
            foreach (var step in RestorePlan.Order())
            {
                try { Run(step, ds); }
                catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: restore " + step + " failed: " + ex.Message); }
            }
            try { Directory.Delete(_tempDir, true); }
            catch (Exception) { }
        }

        private void Run(RestoreStep step, PoseDataService ds)
        {
            switch (step)
            {
                case RestoreStep.MonoColourOff:
                    // back to each character's own Studio simple-colour state (not just "off")
                    foreach (var c in _chars)
                        if (c.Touched || MonoColoured.Contains(c.Oci))
                            Safe(() =>
                            {
                                PoseBrowserCharacterSimpleColor.RestoreNormal(c.Oci); // also puts the own colour back
                                if (c.SimpleColour) c.Oci.SetVisibleSimple(true);
                            });
                    MonoColoured.Clear();
                    break;
                case RestoreStep.RestoreEyes:
                    foreach (var c in _chars)
                        if (c.Touched) Safe(() => EyeTarget.Restore(c.Oci, c.Eyes));
                    break;
                case RestoreStep.RestoreHeels:
                    foreach (var c in _chars)
                        if (c.Touched && c.Oci.charInfo != null && HeelzControlService.GetOverride(c.Oci.charInfo) != c.Heels)
                            Safe(() => HeelzControlService.SetOverride(c.Oci.charInfo, c.Heels));
                    break;
                case RestoreStep.DeleteSpawnedItems:
                    DeleteSpawned?.Invoke();
                    break;
                case RestoreStep.ApplySavedPoses:
                    foreach (var c in _chars)
                        if (c.PoseFile != null)
                            Safe(() => ds.ApplyPose(new PoseGridItem { FilePath = c.PoseFile, IsPng = false, DataPosition = 0 }, c.Oci, usePartFilter: false));
                    break;
                case RestoreStep.RestoreTransforms:
                    foreach (var c in _chars)
                        Safe(() =>
                        {
                            c.Oci.oiCharInfo.changeAmount.pos = c.Pos;
                            c.Oci.oiCharInfo.changeAmount.rot = c.Rot;
                        });
                    break;
                case RestoreStep.RestoreVisibility:
                    foreach (var c in _chars) SetVisible(c.Oci, c.Visible);
                    break;
                case RestoreStep.RestoreCamera:
                    var cam = Camera.main;
                    if (_hasCam && cam != null)
                    {
                        cam.transform.position = _camPos;
                        cam.transform.rotation = _camRot;
                        cam.fieldOfView = _camFov;
                    }
                    break;
            }
        }

        private static void Safe(Action a)
        {
            try { a(); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("SmartCapture: restore: " + ex.Message); }
        }
    }
}
#endif
