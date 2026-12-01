using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Capture
{
    public enum RestoreStep { MonoColourOff, DeleteSpawnedItems, ApplySavedPoses, RestoreEyes, RestoreHeels, RestoreTransforms, RestoreVisibility, RestoreCamera }

    /// <summary>Order in which a smart-capture run puts the scene back (spec §4.3). Poses before transforms because
    /// applying a group moves characters; the camera last so nothing re-targets it afterwards.</summary>
    public static class RestorePlan
    {
        private static readonly RestoreStep[] Steps =
        {
            RestoreStep.MonoColourOff, RestoreStep.DeleteSpawnedItems, RestoreStep.ApplySavedPoses,
            RestoreStep.RestoreEyes, RestoreStep.RestoreHeels, RestoreStep.RestoreTransforms, RestoreStep.RestoreVisibility, RestoreStep.RestoreCamera
        };

        public static IReadOnlyList<RestoreStep> Order() => Steps;
    }
}
