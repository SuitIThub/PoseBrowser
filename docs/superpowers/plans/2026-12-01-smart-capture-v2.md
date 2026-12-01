# Smart Capture Round 2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Fix the group-card format, the opaque mono partners and stored non-translations, and add camera controls
with a live preview plus eyes-to-capture-camera to the smart-capture start dialog.

**Spec:** `docs/superpowers/specs/2026-12-01-smart-capture-v2-design.md` (base: `2026-12-01-smart-capture-design.md`).

## Global Constraints
- Engine-free logic in `Model/**` with xUnit tests; Studio code under `#if HS2 || AI`; KK/KKS must build.
- Tests: `dotnet test tests/PoseBrowser.Tests -c Release`. Builds: HS2, AI, KKS `dotnet build targets/<T>/PoseBrowser -c Release` → 0 errors.
- Commit via `.superpowers/commit.sh`, no push. Never commit `.superpowers/`.
- Eyes only, never head/neck. Mono opacity ≤ 50 %. Preview and run share one scene snapshot; Cancel restores it.

## Review Focus
1. Preview open, then Cancel / Esc / dialog closed some other way → scene exactly as before (poses, visibility, mono, eyes).
2. Preview open, then Start → the run must restore to the state *before the preview*, not the previewed state.
3. Eyes option on, run cancelled mid-group → every character's eye mode and target restored.
4. AutoTranslator returns the source with spaces added, or a mixed CJK/latin string → not cached; old bad entries dropped on load.
5. Group image rewritten while the gallery shows that group → card takes the new format at once.

---

### Task 1: Translation cache rejects non-translations
- Test (`TranslationCacheTests`): `Whitespace_only_change_not_stored` (`Put("01_おいで","01_ おいで")` → Count 0);
  `Result_still_cjk_not_stored` (`Put("寝る","寝る pose")` → 0); `Latin_translation_stored` (`Put("寝る","Sleep")` → 1);
  `Bad_entries_dropped_on_load` (file with one identity-ish and one good line → Count 1).
- Implement `TranslationCache.IsUsable(string source, string translated)`: false when empty, equal after removing
  whitespace, or `Words.HasCjk(translated)`. `Put` and `Load` use it.

### Task 2: Ghost opacity
- Test (`CaptureColorTests`): `GhostAlpha_caps_at_half` (1 → 0.5, 0.3 → 0.3, 0 → 0).
- Implement `Model/Capture/CaptureColors.GhostAlpha(float)`; `PoseBrowserCharacterSimpleColor.SetMonocolor` uses it.

### Task 3: Restore eyes
- Test (`RestorePlanTests`): `Eyes_restored_after_poses`.
- Add `RestoreStep.RestoreEyes` after `ApplySavedPoses`; `SceneSnapshot` records eye pattern + look target for touched
  characters and restores them.

### Task 4: Group card format refresh
- Controller raises `GroupImageChanged(string id)` wherever a group image is written/removed (manual capture, smart
  capture, group delete/pack import); `GalleryView` subscribes and calls `ForgetGroupImage`. UI only — ruling, no test.

### Task 5: Eyes to the capture camera
- Config `SmartCaptureEyesToCamera` (default true). After the frame is solved and before the render: every visible job
  character gets eye pattern "Adjust" with its look target at the camera position; wait ~0.35 s; render.

### Task 6: Start dialog with camera sliders and live preview
- Controller preview session: `BeginSmartPreview(chosen)`, `SmartPreviewStep(int delta)`, `SmartPreviewDirty()`,
  `EndSmartPreview(bool restore)`; exposes `SmartPreviewImage`, `SmartPreviewCaption`, `SmartPreviewBusy`.
  The preview takes the snapshot; `StartSmartCapture` reuses it.
- Dialog: wider, sliders (side angle, pitch, margin), eyes toggle, preview image with ◀ ▶ and caption.

### Task 7: Camera after a run
- Investigate; fix only if a cause is found in code. Ledger the result.

### Task 8: Build, install, final review, report.
