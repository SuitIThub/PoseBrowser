# Browser Polish Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans.

**Goal:** New mannequin icon + floating logo, minimize with radial menu, prev/next buttons, more hotkeys, group preview
aspect, delay slider, and Smart Capture as the only capture path (selection-scoped).
**Spec:** `docs/superpowers/specs/2026-12-01-browser-polish-design.md`

## Global Constraints
- Engine-free logic in `Model/**` with tests; HS2/AI/KKS build 0 errors; tests `dotnet test tests/PoseBrowser.Tests -c Release`.
- New hotkeys: `KeyboardShortcut(KeyCode.None)` default. Commit via `.superpowers/commit.sh`, no push.

## Review Focus
1. Logo dragged off-screen or screen resolution changed → logo clamped back on screen.
2. Click vs drag on the logo: a short drag must not restore the window; a click must.
3. Selection scope: poses selected in a different folder than the one shown → only the selected ones still in view count.
4. "Save new pose" with two selected characters → two files, each captured; failure to capture still leaves the saved poses.
5. Hotkeys while typing in the search field must not fire; while minimized they must.

### Task 1: Icon assets — `assets/pose-icon.png` (new 32 px tile), `assets/pose-logo.png` (512 px white glyph), embedded in HS2/AI/KKS csproj.
### Task 2: `Model/Ui/RadialLayout` (engine-free): `Positions(int count, float radius, float startDeg)`; `ClampToScreen(rect, screen)`; `IsDrag(Vector delta, float threshold)`. Tests.
### Task 3: `Model/Capture/CaptureScope.Resolve(view, selectedPoses, selectedGroups, groupMembers)` → pose indices for the plan. Tests.
### Task 4: Minimize + floating logo + radial menu (window), options persisted (Minimized, LogoX, LogoY).
### Task 5: Prev/next buttons in the gallery bar; random pose; favourite of the current pose; hotkeys (new config entries + wiring, also while minimized).
### Task 6: Inspector group preview aspect from the image (shared cache with the gallery).
### Task 7: Capture dialog delay slider (default 1.5 s, label "recommended 1.5 s"); old capture removed from Pose Browser: all entry points → Smart Capture (scoped), Save new pose → save then direct smart capture.
### Task 8: Build, install, final review, report.
