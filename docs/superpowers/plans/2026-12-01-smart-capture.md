# Smart Capture Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fully automatic thumbnail capture for everything the gallery shows: the camera frames the whole body from the face side, the format (16:9 / 1:1 / 9:16) fits the pose, groups get a group image plus member images with mono-colour partners.

**Architecture:**
- Engine-free core in `src/PoseBrowser/Model/Capture/`:
  - PNG marker chunk;
  - frame solver (spheres → camera pose + format);
  - view-direction chooser;
  - capture planner (gallery view + selection → jobs, skip reasons).
- Studio-bound glue in `src/PoseBrowser/Integration/Capture/`:
  - bone measurement;
  - scene snapshot/restore;
  - direct camera render.
- A coroutine runner in a new controller partial, plus UI: filter-column button, start dialog, progress panel.

**Tech Stack:** C# (net46 HS2/AI, KKS build must still compile), Unity IMGUI, BepInEx, xUnit net472.

**Spec:** `docs/superpowers/specs/2026-12-01-smart-capture-design.md` (read it; this plan argues from it).

## Global Constraints

**Engine-free code and tests**
- `Model/Capture/**` must be engine-free (no `UnityEngine`). Reuse `V3`/`Q` from `Model/Suggest/MathTypes.cs`. The test project already links `Model/**`.

**Platforms and existing code**
- Smart capture exists on HS2 and AI only. All Studio-bound code and the UI button are guarded with `#if HS2 || AI`. KKS and KK must still build.
- Do not modify `src/Core/ThumbnailCaptureSession.cs`. Manual capture and "Save new pose" stay unchanged.

**Output image and marker**
- Formats are exactly 16:9, 1:1 and 9:16. The long side is 256 px (16:9 → 456×256, 9:16 → 256×456, 1:1 → 256×256).
- Marker: PNG `tEXt` chunk, keyword `PBNextAutoCapture`, text `v1;gen=<n>`. It is valid only when `n == SmartCaptureGeneration` (config, default 1). "Reset auto-capture marks" increments the generation and touches no file.

**Settings defaults**
- Side angle 30° (0–90).
- Pitch 15° (0–45).
- Margin 5 % (0–20).
- Load main item: on.
- Wait time: the existing `PoseBrowserConfig.AutoCaptureDelaySeconds`.

**Run behaviour**
- After a run, including cancel or an exception, the scene is restored:
  - camera;
  - visibility of every character;
  - mono-colour;
  - pose plus world position and rotation of every touched character;
  - spawned main items deleted.
- A failing entry is skipped and logged. The run continues.
- A chosen group is always captured completely: the group image plus every member.

**Build and process**
- Builds: `dotnet build targets/HS2/PoseBrowser -c Release` (and the AI and KKS targets) must report 0 errors.
- Tests: `dotnet test tests/PoseBrowser.Tests -c Release`.
- Commit: `.superpowers/commit.sh "msg"`. Never commit `.superpowers/`. No push.

## Review Focus

1. **A run is cancelled with Esc mid-group, or a job throws.** Expect the scene to be exactly as before: camera, hidden characters visible again, no mono-colour, original poses and positions. Pinned by the Task 7 `RestorePlan_*` tests and reviewer reading of the `try/finally` in Task 8.
2. **The gallery shows only one member of a group.** Expect the whole group (image plus all members) in the plan, counted once. Test: Task 5 `Group_with_one_visible_member_is_planned_whole`.
3. **More characters are selected than a group has members, or a selection mixes sexes for single poses.** Expect the group to be planned, and each single pose to go to its matching character. Tests: Task 5 `Extra_characters_allowed_for_group` and `Single_pose_skip_reason_from_assigner`.
4. **Prone or supine pose (face straight down or up), or a pose near the floor.** Expect the camera to come from the head side and above, and never below the lowest point. Tests: Task 4 `Prone_uses_pelvis_to_head_and_steeper_pitch` and Task 3 `Camera_never_below_floor`.
5. **Very wide or very tall poses (splits, arms spread, lying).** Expect every sphere inside the frame and the right format. Test: Task 3 `Random_poses_fit_inside_frustum` (property test, 200 seeded random sphere sets).

---

### Task 1: PNG auto-capture marker

**Files:**
- Create: `src/PoseBrowser/Model/Capture/CaptureMarker.cs`
- Test: `tests/PoseBrowser.Tests/CaptureMarkerTests.cs`

**Interfaces:**
- Produces:
  - `public static class CaptureMarker`
  - `const string Keyword = "PBNextAutoCapture"`
  - `byte[] Add(byte[] png, int generation)`: inserts or replaces the chunk before `IEND`, with a correct CRC-32.
  - `int Read(Stream png)`: walks chunks by their length fields and never decodes image data. Returns the generation, or 0 when there is none or the PNG is malformed. On return the stream position is undefined.
  - `int Read(byte[] png)`
  - `bool IsValid(int markerGen, int currentGen) => markerGen > 0 && markerGen == currentGen`

- [ ] **Step 1: Write the failing tests** `CaptureMarkerTests`. Use `LibraryIndexTests.Png(w,h)` for the input PNG.
  - `Add_then_Read_roundtrips`: `Read(Add(png, 3)) == 3`.
  - `Add_twice_replaces`: `Read(Add(Add(png,1),2)) == 2`, and the keyword occurs exactly once in the bytes.
  - `Chunk_sits_before_IEND_with_valid_crc`: parse the chunks. The last one is `IEND`, the one before it is `tEXt`, and the CRC equals CRC-32 over type+data (implement a reference CRC in the test).
  - `Plain_png_reads_zero`; `Garbage_reads_zero` (`new byte[]{1,2,3}`); `Truncated_png_reads_zero`.
  - `Pose_data_after_IEND_is_ignored`: Read over `Add(png,4)` plus 100 trailing bytes is 4. Pose files store pose data after the PNG.
  - `IsValid_rules`: `(0,1)` false, `(1,1)` true, `(1,2)` false.
- [ ] **Step 2:** `dotnet test tests/PoseBrowser.Tests -c Release --filter CaptureMarkerTests`. Expected: compile failure.
- [ ] **Step 3:** Implement `CaptureMarker` (table-based CRC-32, polynomial 0xEDB88320).
- [ ] **Step 4:** Run the same filter. Expected: all pass.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): PNG auto-capture marker chunk"`

### Task 2: Marker in the library index

**Files:**
- Modify: `src/PoseBrowser/Model/PoseFileHeader.cs`: the chunk walk that finds the PNG end also reads the marker.
- Modify: `src/PoseBrowser/Model/LibraryIndex.cs`:
  - `PoseEntry.CaptureGen`;
  - `CacheVersion = 4`;
  - write and read `CaptureGen` after `AnimNo`.
- Test: `tests/PoseBrowser.Tests/LibraryIndexTests.cs`

**Interfaces:**
- Consumes: `CaptureMarker.Read`.
- Produces: `PoseEntry.CaptureGen` (int, 0 when none) and `PoseFileHeader.Info.CaptureGen`.

- [ ] **Step 1: Failing tests in `LibraryIndexTests`:**
  - `Scan_reads_capture_marker`: write a pose whose PNG is `CaptureMarker.Add(Png(64,36), 5)`. The entry has `CaptureGen == 5`, `ThumbWidth == 64` and `ThumbHeight == 36`.
  - `Cache_roundtrips_capture_gen`: second scan with 0 header reads, and `CaptureGen` is still 5.
  - `Renamed_file_keeps_marker`: `File.Move` the file, then `NotifyMoved`. The snapshot entry still has `CaptureGen == 5`.
  - `Dat_has_no_marker`: `CaptureGen == 0`.
- [ ] **Step 2:** Run with `--filter LibraryIndexTests`. Expected: compile failure or FAIL.
- [ ] **Step 3:** Implement. Reuse the existing chunk walk in `PoseFileHeader` (`GetPngSize`). Pick up `tEXt` chunks with the keyword there, so the image is not read twice.
- [ ] **Step 4:** Run the full suite. Expected: all pass. The old `Cache_v1…` and feature-version tests must still hold.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): index reads auto-capture marker (cache v4)"`

### Task 3: Frame solver

**Files:**
- Create: `src/PoseBrowser/Model/Capture/FrameSolver.cs`
- Test: `tests/PoseBrowser.Tests/FrameSolverTests.cs`

**Interfaces:**
- Produces:
  - `public readonly struct Sphere { V3 C; float R; }`
  - `public enum CaptureFormat { Landscape16x9, Square, Portrait9x16 }`, plus `static float Aspect(CaptureFormat)`, returning 16/9, 1 and 9/16.
  - `public sealed class FrameResult { V3 Position; Q Rotation; float PitchUsed; CaptureFormat Format; float Distance; }`
  - `public static FrameResult FrameSolver.Solve(IReadOnlyList<Sphere> s, float yawDeg, float pitchDeg, float vFovDeg, float margin, float floorY)`

Algorithm (spec §5):
1. **Basis.** Use Unity conventions: Y up, `Q.FromEuler(pitch, yaw, 0)`, and the camera looks along `rot * Forward`. Positive pitch looks down. The camera sits on the yaw side, so its forward vector points toward the subject.
2. **Target plane.** Project the sphere centres onto the right and up axes. The target point is the centre of the [min−R, max+R] box on both axes, placed at the mean depth.
3. **Tangents.** With margin m: `tanV = tan(vFov/2)·(1−2m)` and `tanH = aspect·tan(vFov/2)·(1−2m)`.
4. **Distance per format.** For each sphere with right/up offsets x, y from the target and depth z (along forward, relative to the target):

   ```
   d ≥ (|x| + R/cos(atan(tanH)))/tanH − z
   d ≥ (|y| + R/cos(atan(tanV)))/tanV − z
   ```

   d is the maximum over all spheres and both inequalities.
5. **Format.** Pick the format with the smallest frame area `d² · aspect` at the target plane.
6. **Floor.** If the camera's Y is below `floorY + 0.1·(height of the sphere box)`, raise the pitch in 5° steps, re-solve, and stop at 80°.

- [ ] **Step 1: Failing tests** in `FrameSolverTests`. Helper `InsideFrustum(result, spheres, vFov)`: every sphere is fully inside all four side planes, with 1e-3 tolerance.
  - `Standing_picks_portrait`: spheres on a vertical line from 0 to 1.7, R 0.1, yaw 0, pitch 0, fov 40. Expected: `Portrait9x16`, and inside.
  - `Lying_picks_landscape`: the same spheres along X at y 0.2. Expected: `Landscape16x9`.
  - `Compact_picks_square`: spheres on a 0.8×0.8 square in the XY plane. Expected: `Square`.
  - `Margin_shrinks_fill`: Distance with margin 0.1 is greater than with margin 0.
  - `Subject_is_centred`: the projected box centre is within 1e-3 of the image centre.
  - `Camera_never_below_floor`: spheres lying at y ≈ 0.1, pitch −20 (looking up), floorY 0. The camera's `Position.Y` is at least floorY, and `PitchUsed` is greater than −20.
  - `Random_poses_fit_inside_frustum`: 200 seeded random sets of 25 spheres, random yaw and pitch in [0,45]. All inside.
- [ ] **Step 2:** Run with `--filter FrameSolverTests`. Expected: compile failure.
- [ ] **Step 3:** Implement `FrameSolver`.
- [ ] **Step 4:** Run the same filter. Expected: all pass.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): frame solver (spheres -> camera + format)"`

### Task 4: View direction

**Files:**
- Create: `src/PoseBrowser/Model/Capture/ViewDirection.cs`
- Test: `tests/PoseBrowser.Tests/ViewDirectionTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class FigureView { V3 Head; V3 HeadForward; V3 Pelvis; float Weight; }`
  - `public readonly struct ViewChoice { float YawDeg; float PitchDeg; bool Steep; }`
  - `public static ViewChoice ViewDirection.Choose(IReadOnlyList<FigureView> figs, int focus, float sideAngleDeg, float basePitchDeg)`

Algorithm (spec §5):
1. **Facing vector per figure.** Take `HeadForward` with Y removed. If its length is below 0.35, the face points steeply up or down: use the horizontal part of `Head − Pelvis` instead and mark the figure as steep.
2. **Candidate yaws.** Try every 15°. The direction to the camera is `(sinψ, 0, cosψ)`.
3. **Score.** Score = Σ wᵢ·(dotᵢ ≥ 0 ? 1 + 0.25·dotᵢ : 0). The weight is 3 for the `focus` figure and 1 for the others.
4. **Visibility.** Candidates where the focus figure's dot is below 0 are invalid.
5. **Pick.** Take the highest score. Break ties by the smallest angle to the focus figure's facing.
6. **Offsets.**
   - The camera's view yaw is the picked yaw + 180, with `sideAngleDeg` added on the picked side.
   - Pitch = basePitch, + 25 when the focus figure is steep.

- [ ] **Step 1: Failing tests:**
  - `Single_figure_faces_camera`: HeadForward (0,0,1), side 0. The camera position direction is +Z (yaw of the camera-to-subject vector = 180 ± 1e-3), not steep.
  - `Side_angle_applied`: side 30. The yaw is offset by 30.
  - `Back_turned_figure_still_frontal`: HeadForward (0,0,−1). The camera ends up on −Z.
  - `Prone_uses_pelvis_to_head_and_steeper_pitch`: HeadForward (0,−1,0.05), Pelvis (0,0.2,0), Head (0,0.2,0.7). The camera is on the +Z side, `Steep` is true and the pitch is 40 (base 15 + 25).
  - `Facing_pair_gives_side_view`: figure A at x −0.4 facing +X, figure B at x +0.4 facing −X, focus A. The camera direction is ±Z (within 15°).
  - `Focus_face_always_visible`: three figures, two facing −Z and the focus facing +Z. The camera is on the focus figure's side.
- [ ] **Step 2:** Run with `--filter ViewDirectionTests`. Expected: compile failure.
- [ ] **Step 3:** Implement `ViewDirection`.
- [ ] **Step 4:** Run the same filter. Expected: all pass.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): face-based view direction"`

### Task 5: Capture planner

**Files:**
- Create: `src/PoseBrowser/Model/Capture/CapturePlanner.cs`
- Test: `tests/PoseBrowser.Tests/CapturePlannerTests.cs`

**Interfaces:**
- Produces:
  - `public enum CaptureClass { NoImage, OldImage, AutoCaptured }`
  - `public sealed class CapturePoseIn { int Index; string Name; bool IsPng; int CaptureGen; string? GroupId; }`
  - `public sealed class CaptureGroupIn { string Id; string Name; int[] Members; int ImageGen; }`. `ImageGen` is 0 when there is no image or no marker.
  - `public sealed class CaptureJob { bool IsGroup; int PoseIndex; string? GroupId; int[] Members; CaptureClass Class; int ImageCount; }`. ImageCount is 1 for a single pose and members + 1 for a group.
  - `public sealed class CaptureSkip { string Name; string Reason; }`
  - `public sealed class CapturePlan { List<CaptureJob> Jobs; List<CaptureSkip> Skipped; int Images(CaptureClass c); int Images(ISet<CaptureClass> chosen); IEnumerable<CaptureJob> Chosen(ISet<CaptureClass> chosen); }`
  - `public static CapturePlan CapturePlanner.Plan(IReadOnlyList<int> viewPoses, IReadOnlyList<CapturePoseIn> poses, IReadOnlyList<CaptureGroupIn> groups, int currentGen, Func<IReadOnlyList<int>, string?> assign)`. `assign` returns null when the given pose indices can be assigned to the selected characters, otherwise a human-readable reason.

Rules (spec §4.1 and §4.2):
- **Single-pose class.** `!IsPng` → NoImage. A valid marker → AutoCaptured. Otherwise OldImage.
- **Group class.** AutoCaptured when `ImageGen` and all members are valid. Otherwise OldImage. NoImage only if every member is `!IsPng` and `ImageGen == 0`.
- **Group in view.** A group counts when at least one of its members is in `viewPoses`. It yields one job with all members, emitted at the position of its first visible member.
- **Skips.** An unassignable entry becomes a `CaptureSkip`, with the group name as the name for groups. Members of a skipped group are not planned as singles.

- [ ] **Step 1: Failing tests:**
  - `Singles_classified`: one .dat, one plain PNG and one valid marker give NoImage, OldImage and AutoCaptured. One with a stale marker (gen 1 while current is 2) gives OldImage.
  - `Group_with_one_visible_member_is_planned_whole`: Members `{0,1,2}`, only 1 in view. The plan has one group job with Members `{0,1,2}` and ImageCount 4, and no single-pose jobs for 0, 1 or 2.
  - `Group_auto_only_when_image_and_all_members_marked`.
  - `Extra_characters_allowed_for_group`: assign is called with exactly the member list and returns null, so the job is planned. The planner itself does not compare counts.
  - `Single_pose_skip_reason_from_assigner`: assign returns "no matching character (Male)". The skip carries the pose name and that reason.
  - `Skipped_group_members_not_planned_as_singles`.
  - `Images_counts_by_chosen_classes`: a mixed plan with chosen {NoImage, OldImage} gives the correct image sum.
- [ ] **Step 2:** Run with `--filter CapturePlannerTests`. Expected: compile failure.
- [ ] **Step 3:** Implement `CapturePlanner`.
- [ ] **Step 4:** Run the same filter. Expected: all pass.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): capture planner (jobs, classes, skip reasons)"`

### Task 6: Settings

**Files:**
- Modify: `src/PoseBrowser/PoseBrowserNextConfig.cs`: add `SmartCaptureSideAngle` (float 30), `SmartCapturePitch` (float 15), `SmartCaptureMargin` (float 0.05), `SmartCaptureLoadMainItem` (bool true) and `SmartCaptureGeneration` (int 1, browsable false).
- Modify: `src/PoseBrowser/Ui/Dialogs.Views.cs`: add a "SMART CAPTURE" section after "TAG SUGGESTIONS", following the existing slider and button pattern.
  - Labels: "Side angle: N°", "Look from above: N°", "Margin: N %", the toggle "Load the pose's main item (single poses)", and the button "Reset auto-capture marks", which increments the generation.
  - Section and button are shown only on `#if HS2 || AI`.

- [ ] **Step 1:** Implement both files. No unit test: this is pure config binding and IMGUI. Ruling: covered by the builds and the in-game round.
- [ ] **Step 2:** Build HS2, AI and KKS. Expected: 0 errors each.
- [ ] **Step 3:** `.superpowers/commit.sh "feat(capture): smart capture settings"`

### Task 7: Studio glue (measure, snapshot, render)

**Files** (all under `#if HS2 || AI`):
- Create: `src/PoseBrowser/Integration/Capture/CharacterMeasure.cs`
- Create: `src/PoseBrowser/Integration/Capture/SceneSnapshot.cs`
- Create: `src/PoseBrowser/Integration/Capture/CameraShot.cs`
- Create (engine-free, testable): `src/PoseBrowser/Model/Capture/RestorePlan.cs`
- Test: `tests/PoseBrowser.Tests/RestorePlanTests.cs`

**Interfaces:**
- Consumes: `Sphere`, `FigureView`, `FrameResult`, `PoseDataService`, `PoseBrowserCharacterSimpleColor`.
- Produces:
  - **`CharacterMeasure`**
    - `List<Sphere> Spheres(OCIChar oci)` and `FigureView View(OCIChar oci, float weight)`.
    - Uses HS2/AI bone names from a static table: `cf_J_Head`, `cf_J_Neck`, `cf_J_Spine03`, `cf_J_Kosi01`, `cf_J_ArmUp00_L/R`, `cf_J_ArmLow01_L/R`, `cf_J_Hand_L/R`, `cf_J_Hand_Middle03_L/R`, `cf_J_LegUp00_L/R`, `cf_J_LegLow01_L/R`, `cf_J_Foot01_L/R`, `cf_J_Toes01_L/R`.
    - Radii are relative to s = |head − pelvis|: head 0.45 s (hair), neck, spine and pelvis 0.35 s, upper arms and thighs 0.2 s, elbows and knees 0.12 s, hands and feet 0.15 s, fingertips and toes 0.08 s.
    - HeadForward = `cf_J_Head` `transform.forward`.
    - Bones are found once per character via `transform.FindLoop` / a recursive name search and cached by `OCIChar`.
    - `static Sphere FromBounds(Bounds b)` gives the main-item sphere.
  - **`SceneSnapshot`**
    - `static SceneSnapshot Take(IEnumerable<OCIChar> all, string tempDir)` records, for every character: `treeNodeObject.visible`, the `objectInfo.changeAmount` pos/rot, and the pose saved to `tempDir/<n>.png` via `PoseDataService.SavePose`. It also records the camera transform, FOV and the Studio `cameraCtrl` data (Export).
    - `void Restore(PoseDataService ds)` follows the order from `RestorePlan`, deletes the temp files, and must not throw (each step is wrapped).
  - **`RestorePlan`** (engine-free): `static IReadOnlyList<RestoreStep> Order()` returns `MonoColourOff`, `DeleteSpawnedItems`, `ApplySavedPoses`, `RestoreTransforms`, `RestoreVisibility`, `RestoreCamera`.
  - **`CameraShot`**: `static byte[] Render(Camera cam, FrameResult f, int generation)`.
    - Saves the transform, aspect and targetTexture, sets the position and rotation from `f`, and sets `cam.aspect`.
    - Renders into a temporary RT with long side 1024 and AA 8, ReadPixels, then `PoseDataService.ResizeTexture` to long side 256.
    - Restores the camera in a `finally`, then returns `CaptureMarker.Add(EncodeToPNG, generation)`.
    - It moves the camera transform for this single render only, so `CameraControl` never sees the change.

- [ ] **Step 1: Failing tests** `RestorePlanTests`:
  - `MonoColour_off_before_poses`.
  - `Poses_before_transforms`: `ApplyGroup` moves characters, so transforms are restored after the poses.
  - `Camera_last`.
  - `Every_step_once`.
- [ ] **Step 2:** Run with `--filter RestorePlanTests`. Expected: compile failure.
- [ ] **Step 3:** Implement `RestorePlan`, then the three Studio files. Check every Studio API name (`treeNodeObject.SetVisible`, `cameraCtrl.Export/Import`, `objectInfo.changeAmount`) with `scripts/inspect-game-assemblies.ps1` before use. Ledger any substitution as a ruling.
- [ ] **Step 4:** Run the full suite, then build HS2, AI and KKS. Expected: all tests pass, 0 errors each.
- [ ] **Step 5:** `.superpowers/commit.sh "feat(capture): studio glue (measure, snapshot/restore, camera shot)"`

### Task 8: Runner and controller

**Files:**
- Create: `src/PoseBrowser/Ui/Controller/PoseBrowserController.SmartCapture.cs` (`#if HS2 || AI` for the body; the public members exist on all targets and return "unavailable" on KK/KKS)
- Modify: `src/PoseBrowser/Ui/Controller/PoseBrowserController.cs`: `Tick` calls `SmartCaptureTick`.
- Modify: `src/PoseBrowser/PoseBrowserCharacterApply.cs`: add `TryAssignSubset(config, poses, selection, out List<PoseOciPair>?)`.
  - It uses `BuildPlannedPoseAssignments` with the whole selection.
  - It succeeds when every pose got a distinct character.
  - It allows more selected characters than poses.

**Interfaces:**
- Consumes: Tasks 1–7, `ApplyPose`, `ApplyGroup`, `GroupMemberItems`, `CommitThumbnail`, `LoadItems`, `CleanupCaptureItems`, `GroupThumbPath`, `_thumbs.InvalidateGroup`, `Result.Matches`.
- Produces (used by Task 9):
  - `CapturePlan? SmartPlan`, recomputed only when `ViewVersion`, the Studio selection hash (checked every 0.5 s in `SmartCaptureTick`) or the groups change.
  - `CaptureGroupIn.ImageGen` comes from `CaptureMarker.Read` on `GroupThumbPath(id)`, cached in memory by path + mtime (spec §6).
  - `bool SmartCaptureAvailable`
  - `bool SmartCaptureActive`
  - `bool SmartCapturePaused`
  - `string SmartProgressText`
  - `Texture2D? SmartLastImage`
  - `void StartSmartCapture(ISet<CaptureClass> chosen, bool loadMainItem)`
  - `void PauseSmartCapture(bool)`
  - `void CancelSmartCapture()`
  - `SmartSummary? LastSmartSummary`, holding the captured, failed and skipped counts and a list.
- The `assign` delegate:
  - For a single pose: `TryAssignSubset` with one pose. On failure the reason reads "no matching character (" + Male/Female/any + ")".
  - For a group: if the selection count is below the member count, "needs N characters (M selected)". Otherwise `TryAssignSubset` with the members, and on failure "characters don't match the group's Male/Female tags".

**Runner** (coroutine on `Host`):
1. Take the snapshot of all scene characters.
2. For each chosen job:
   - **Single pose:**
     - hide every other character;
     - apply the pose to its assigned character;
     - load the main item (into `_captureSpawned`) if the option is on.
   - **Group:**
     - hide the non-assigned characters;
     - apply the group, then:
       1. Group image: all assigned figures in the frame, focus = the first member. Write it to `GroupThumbPath` with the marker, then `_thumbs.InvalidateGroup`.
       2. Member images, one per member: mono-colour on the other members, focus = that member, then `CommitThumbnail`.
   - **Before every image:** wait one frame plus `AutoCaptureDelaySeconds`, while honouring pause and cancel. Then:
     1. measure the spheres (plus the main item's bounds);
     2. `ViewDirection.Choose` with the settings;
     3. `FrameSolver.Solve(cam.fieldOfView, margin, floorY = the minimum sphere bottom)`;
     4. `CameraShot.Render`;
     5. commit.
   - Each job runs in try/catch: on failure, log it and count it as failed.
3. In a `finally`: `CleanupCaptureItems`, `snapshot.Restore`, `RefreshMetadata`, and set the summary.

- [ ] **Step 1:** Implement. No unit test for the coroutine: it is engine-bound, and its logic sits in Tasks 3–5 and 7. Ruling: covered by the Review Focus 1 reading and the in-game round.
- [ ] **Step 2:** Build HS2, AI and KKS, and run the full suite. Expected: 0 errors each, all tests pass.
- [ ] **Step 3:** `.superpowers/commit.sh "feat(capture): smart capture runner"`

### Task 9: UI (button, start dialog, progress)

**Files:**
- Modify: `src/PoseBrowser/Ui/FilterColumn.cs`: add a button below "Suggestions". It is shown only when `C.SmartCaptureAvailable`.
  - Label "Capture (n)", where n = `SmartPlan.Images(all classes)`; icon `camera` if it is in the atlas, else `image`.
  - Disabled when n == 0.
  - Tooltip: up to 8 skip lines "Name: reason", then "… and K more". With no skips: "Capture thumbnails for everything in view automatically".
- Create: `src/PoseBrowser/Ui/Dialogs.SmartCapture.cs`, with `ShowSmartCaptureStart()`.
  - Summary line, e.g. "120 images (98 poses, 4 groups with 22 members) · 7 skipped".
  - Three toggles with counts, shown only when their count is above 0:
    - "Poses without image (.dat)": on;
    - "Poses with an old or own image": on;
    - "Already auto-captured": off.
  - A "Load main item (single poses)" toggle with the default from the config.
  - An estimate "≈ N min" (images × (delay + 0.3 s)).
  - Buttons [Start] (disabled when the chosen count is 0) and [Cancel].
- Modify: `src/PoseBrowser/Ui/PoseBrowserNextWindow.cs`:
  - When `C.SmartCaptureActive`, the window steps aside, like `CaptureActive`, and draws a progress panel instead.
  - The panel sits at the bottom centre: `SmartProgressText`, a thumbnail of `SmartLastImage`, [Pause]/[Resume], [Cancel], and Esc = cancel.
  - After the run, show a message with the summary (captured / failed / skipped).

- [ ] **Step 1:** Implement. IMGUI, so no unit test.
- [ ] **Step 2:** Build HS2, AI and KKS, and run the full suite. Expected: 0 errors each, all tests pass.
- [ ] **Step 3:** `.superpowers/commit.sh "feat(capture): capture button, start dialog, progress panel"`

### Task 10: Install and in-game round

- [ ] **Step 1:**
  - Run `scripts/backup-pb-data.ps1`.
  - Copy the HS2 Release DLL to `D:/Honey Select/BepInEx/plugins/HS2-Sandbox/HS2Sandbox.PoseBrowser.dll`, keeping the previous one as `_backup/HS2Sandbox.PoseBrowser.dll.pre-smartcapture-<date>`, and verify with `cmp`.
- [ ] **Step 2:** Ask the user for one bundled round:
  - a folder with standing, sitting and lying poses: check the format and that nothing is cut off;
  - a prone pose;
  - a group of 2 and a group of 3, with one extra character selected;
  - the tooltip with too few characters;
  - "Only old" vs "Already auto-captured";
  - Esc in the middle of a group: the scene must be unchanged;
  - "Reset auto-capture marks".

  If heads, hands or feet are cut off, adjust the radii in `CharacterMeasure` (ledger a ruling). Approach C stays deferred.
- [ ] **Step 3:** Record the results in the ledger.
