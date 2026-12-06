# Smart Capture v3 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Volle Winkel, Anker, festes Format, Zoom um den Anker, „Nur diese aufnehmen“ und eine manuelle Aufnahme-Oberfläche für Smart Capture.

**Architecture:** Reine Rechnungen (Seitenwinkel mit Vorzeichen, festes Format, Zoom-Ausschnitt, Rahmen-Geometrie der
manuellen Oberfläche, Umrechnung Ausschnitt → Kamera) liegen in `Model/Capture` und sind unit-getestet. Ein Ausschnitt
wird als **gezielte Kamera** gerendert (gleiche Position, Blick auf die Ausschnittsmitte, engeres FOV) — kein
Off-Center-Projektionsmatrix, weil PPv2 in `OnPreCull` die Projektionsmatrix zurücksetzt. Damit läuft jeder Shot (auto,
gezoomt, manuell) über das unveränderte `CameraShot.Render`. Die manuelle Oberfläche ist ein Zustand des Controllers,
den das Fenster statt seines Inhalts zeichnet (wie der Fortschritts-Panel im Lauf); das Modal bleibt offen im Hintergrund.

**Tech Stack:** C# (net46, Unity 2018 IMGUI, BepInEx/KKAPI), xunit-Tests (net472) über verlinkte `Model/**`.

**Spec:** `docs/superpowers/specs/2026-12-06-smart-capture-v3-design.md`

## Global Constraints
- Zoom 1,0× = heutiges Ergebnis, bitgenau gleicher Rahmen (FrameResult unverändert).
- Anker-Körperteil bleibt bei jedem Zoom vollständig im Bild.
- Manuelle Bilder: kein Marker (`generation` 0). „Nur diese“: Marker der aktuellen Generation.
- Smart Capture nur `#if HS2 || AI`; KKS baut weiter (Stubs).
- Build + Tests: `powershell -File build.ps1` (baut HS2/AI/KKS, führt Tests aus).

## Review Focus
- Seitenwinkel 0 und ±180 mit Figur von hinten: Kamera-Yaw deterministisch, kein NaN.
- Neigung −90/90 und Lieg-Fallback (+25°): Pitch bleibt in (−90, 90).
- Zoom bei Anker am Bildrand (Kopf oben): Kopf bleibt drin, Zoom nicht auf ~1,3× gedeckelt.
- Manueller Rahmen größer als der Bildschirm / Ecke über die gegenüberliegende Ecke gezogen: Rahmen bleibt gültig (min. Größe, im Bildschirm).
- Manuelle Oberfläche: Ziehen an einer Ecke dreht nicht zusätzlich die Studio-Kamera.

---

### Task 1: Seitenwinkel mit Vorzeichen, voller Bereich

**Files:** Modify `src/PoseBrowser/Model/Capture/ViewDirection.cs`; Test `tests/PoseBrowser.Tests/ViewDirectionTests.cs`

**Interfaces:** `ViewDirection.Choose(figs, focus, sideAngleDeg ∈ [−180,180], basePitchDeg ∈ [−90,90])` — Signatur bleibt.
Positiv = die Seite, die das Fokus-Gesicht der Kamera zudreht (heutiges Verhalten), negativ = die andere Seite.
Ergebnis-Pitch auf [−89, 89] begrenzt.

- [ ] Tests: `Negative_side_angle_goes_to_other_side` (Einzelfigur +Z, side −30 → ToCamera um −30° statt +30° gedreht, d. h. `Choose(...,30)` und `Choose(...,-30)` liefern Yaws symmetrisch um 180); `Side_180_is_from_behind` (Figur +Z, side 180 → ToCamera.Z < −0,99); `Pitch_is_clamped` (Prone, pitch 80 → PitchDeg ≤ 89; pitch −90 → ≥ −89).
- [ ] Laufen lassen → FAIL.
- [ ] Implementieren: bevorzugte Seite mit |side| bestimmen (`pref = ±1`), `camPos = bestYaw + pref * side`; Pitch clampen.
- [ ] Tests grün (alle bestehenden ViewDirection-Tests inklusive).
- [ ] Commit `feat(capture): signed full-range side angle and pitch`.

### Task 2: Festes Format und Zoom um den Anker

**Files:** Modify `src/PoseBrowser/Model/Capture/FrameSolver.cs`; Test `tests/PoseBrowser.Tests/FrameSolverTests.cs`

**Interfaces (Produces):**
- `FrameSolver.Solve(IReadOnlyList<Sphere> s, float yawDeg, float pitchDeg, float vFovDeg, float margin, float floorY, CaptureFormat? format = null)` — `format` != null erzwingt das Format.
- `FrameSolver.Zoom(FrameResult f, IReadOnlyList<Sphere> anchor, float zoom, float margin) → FrameResult` — zoom ≤ 1 oder leerer Anker → `f` selbst.
- `FrameSolver.Aim(V3 pos, Q rot, float vFovDeg, float aspectFull, float cu, float cv, float halfV, CaptureFormat format) → FrameResult` — Ausschnitt mit Mitte (cu, cv) ∈ [−1,1] (normiert auf die halbe Breite/Höhe des vollen Bildes, v nach oben) und halber Höhe `halfV` (1 = volles Bild) als gezielte Kamera: gleiche Position, Yaw/Pitch aus der Richtung `fw + rt·cu·th + up·cv·tv` (Roll 0), `VFov = 2·atan(halfV·tv / |(cu·th, cv·tv, 1)|)`.

Zoom-Algorithmus (im Kamera-Raum des Zoom-1-Rahmens, normiert u = x/(z·th), v = y/(z·tv), Radius r/(z·th) bzw. r/(z·tv)):
Ankerbox [u0,u1]×[v0,v1]; Pivot p = Boxmitte; halbe Größe `s = max(1/zoom, sMin)`, `sMin = max(u1−u0, v1−v0)/(2·(1−2m))`, `s ≤ 1`;
Mitte `c = p·(1−s)`; dann c so verschieben, dass die Box (gepolstert um 2·s·m) drin ist, danach in [−(1−s), 1−s] clampen,
Anker hat Vorrang. Ergebnis über `Aim(..., halfV = s)`.

- [ ] Tests: `Fixed_format_is_used` (stehende Linie, format Landscape → Format Landscape, AssertInside); `Zoom_one_is_identity` (Zoom(f, anchor, 1, m) ist dasselbe Objekt/gleiche Werte); `Zoom_keeps_head_and_drops_feet` (stehende Linie 0..1,7 m, Anker = oberste Kugel, Zoom 3 → Anker-Kugel AssertInside mit neuem VFov, unterste Kugel nicht drin); `Zoom_chest_grows_both_ways` (Anker = mittlere Kugel, Zoom 2 → oberste und unterste Kugel beide draußen, Anker drin); `Zoom_is_not_capped_at_edge` (Kopf-Anker, Zoom 3 → VFov ≤ Zoom-1-VFov/2,5).
- [ ] FAIL → implementieren → grün.
- [ ] Commit `feat(capture): fixed format and zoom around the anchor`.

### Task 3: Rahmen-Geometrie der manuellen Oberfläche

**Files:** Create `src/PoseBrowser/Model/Capture/ManualFrame.cs`; Test `tests/PoseBrowser.Tests/ManualFrameTests.cs`

**Interfaces (Produces)** — Bildschirm-Koordinaten in Pixeln, y nach unten:
- `public readonly struct Box { public readonly float X, Y, W, H; ctor; float CX, CY; }`
- `ManualFrame.AutoFormat(float w, float h) → CaptureFormat` (kleinste umschließende Fläche, wie FrameSolver).
- `ManualFrame.Fit(Box content, float aspect, float pad, float screenW, float screenH) → Box` (kleinster Rahmen mit Ratio um content + pad·Höhe, zentriert, geclampt).
- `ManualFrame.DragCorner(Box r, int corner /*0 TL,1 TR,2 BR,3 BL*/, float px, float py, float aspect, float minH, float screenW, float screenH) → Box` (Gegenecke fest, Größe = max der beiden Achsen, Ratio bleibt, Zeiger über die Gegenecke hinaus → minH).
- `ManualFrame.Move(Box r, float dx, float dy, float screenW, float screenH) → Box`.
- `ManualFrame.WithAspect(Box r, float aspect, float screenW, float screenH) → Box` (Mitte und Fläche bleiben).
- `ManualFrame.Clamp(Box r, float aspect, float screenW, float screenH) → Box` (verschieben, bei Übergröße verkleinern).
- `ManualFrame.ToFrame(V3 camPos, Q camRot, float vFovDeg, float screenW, float screenH, Box r, CaptureFormat f) → FrameResult` (über `FrameSolver.Aim`, cu = (CX − W/2)/(W/2), cv = (H/2 − CY)/(H/2), halfV = r.H/screenH).

- [ ] Tests: `AutoFormat_tall_is_portrait`, `AutoFormat_wide_is_landscape`, `AutoFormat_square_is_square`; `Fit_contains_content_and_keeps_ratio`; `DragCorner_keeps_opposite_corner_and_ratio`; `DragCorner_past_opposite_corner_gives_min_size`; `Clamp_oversize_shrinks_into_screen`; `ToFrame_full_screen_rect_equals_camera` (Rect = ganzer Bildschirm 16:9, Format Landscape → Rotation ≈ camRot, VFov ≈ vFov).
- [ ] FAIL → implementieren → grün.
- [ ] Commit `feat(capture): manual capture frame geometry`.

### Task 4: Konfiguration, Anker-Messung, Rahmenberechnung, Studio-Kamera

**Files:** Modify `src/PoseBrowser/PoseBrowserNextConfig.cs`, `src/PoseBrowser/Integration/Capture/CharacterMeasure.cs`, `src/PoseBrowser/Ui/Controller/PoseBrowserController.SmartCapture.cs`; Create `src/PoseBrowser/Integration/Capture/StudioCamera.cs`; Modify `src/PoseBrowser/Model/Capture/ViewDirection.cs` (enum)

**Interfaces (Produces):**
- `public enum CaptureAnchor { Head, Chest, Hips }` (in ViewDirection.cs).
- Config: `SmartCaptureAnchor : ConfigEntry<CaptureAnchor>` („Anchor“, Head), `SmartCaptureFormat : ConfigEntry<string>` („Format“, "Auto"; Werte Auto/16:9/1:1/9:16), `SmartCaptureZoom : ConfigEntry<float>` („Zoom“, 1, Bereich 1–4); Bereiche: Side angle −180…180, Look from above −90…90.
- `CharacterMeasure.View(OCIChar, float weight, CaptureAnchor anchor)` — `HeadForward/HeadUp` = Achsen des Anker-Knochens (Head `cf_J_Head`, Chest `cf_J_Spine03`, Hips `cf_J_Kosi01`).
- `CharacterMeasure.AnchorSphere(OCIChar, CaptureAnchor) → Sphere?`.
- `PoseBrowserController.ComputeFrame(chars, focus, extra, bool groupImage)` nutzt Anker, Format, Zoom: Gruppenbild → Anker aller Figuren, sonst der Fokus-Figur.
- `StudioCamera.Save() → object?`, `StudioCamera.Restore(object? saved)`, `StudioCamera.SetTo(FrameResult f)` (Studio `cameraCtrl` Export/Import: Ziel = Position + fw·Distance, Rotation = Euler, Distanz (0,0,−Distance); FOV bleibt).

- [ ] Implementieren; `group image` wird über `sj.MemberOf(shot) < 0` an ShotRoutine/ComputeFrame weitergereicht.
- [ ] Build HS2/AI/KKS grün (`dotnet build PoseBrowser.sln -c Release`).
- [ ] Commit `feat(capture): anchor, format and zoom settings drive the frame`.

### Task 5: Modal: neue Regler, „Nur diese“, „Manuell“

**Files:** Modify `src/PoseBrowser/Ui/Dialogs.SmartCapture.cs`, `PoseBrowserController.SmartCapture.cs`

**Interfaces:**
- Produces `PoseBrowserController.CapturePreviewShot()` — nimmt den Vorschau-Shot mit aktuellen Einstellungen auf (Marker), committet, springt zum nächsten Shot; während der Aufnahme `SmartPreviewBusy`.
- Produces `PoseBrowserController.BeginManualCapture()` (Task 6).
- Modal: Tabs „Anchor: Head | Chest | Hips“, „Format: Auto | 16:9 | 1:1 | 9:16“, Slider „Side angle“ −180…180, „From above“ −90…90, „Zoom: {0:0.0}×“ 1…4 (Schritt 0,1); Buttons unten links neben Cancel: „Capture this“ (camera), „Manual…“ (hand). Modalhöhe so erhöhen, dass alles passt.
- [ ] Implementieren, Build grün, Commit `feat(capture): dialog settings, capture this, manual`.

### Task 6: Manuelle Aufnahme-Oberfläche

**Files:** Create `src/PoseBrowser/Ui/Controller/PoseBrowserController.ManualCapture.cs`, `src/PoseBrowser/Ui/ManualCaptureOverlay.cs`; Modify `PoseBrowserNextWindow.cs` (zeichnet Overlay statt Fenster, wenn `C.ManualCaptureActive`), `Dialogs.SmartCapture.cs` (Heartbeat), `PoseBrowserController.SmartCapture.cs` (Preview-Heartbeat-Ende während manuell aussetzen)

**Interfaces:** Controller: `ManualCaptureActive`, `ManualCaption` (Name · n/m), `ManualReady` (nach Wartezeit), `ManualShotChars`, `ManualCapture(Box rect, CaptureFormat f)`, `ManualSkip()`, `EndManualCapture()`. Ablauf nutzt die Preview-Jobs/Snapshot: Shot einrichten (SetupJob/SetupShot/Hauptitem) → Studio-Kamera auf berechneten Rahmen → Wartezeit → bereit. Aufnehmen: `ManualFrame.ToFrame` mit Live-Kamera → `CameraShot.Render(gen 0)` → Commit → nächster Shot; nach dem letzten oder bei Abbrechen: Studio-Kamera zurück, Vorschau auf aktuellem Shot neu rendern, Modal wieder sichtbar. Augen folgen der Live-Kamera, wenn die Option an ist.
Overlay: abgedunkelt außerhalb, 4 Ecken-Griffe, Rand verschiebt, Leiste (Caption, Tabs Auto|16:9|1:1|9:16, Toggle „Auto-scale“, Skip, Capture, Cancel), Esc = Cancel; Griffe/Leiste/aktive Drags fressen Input (`IMGUIUtils.EatInputInRect`). Auto-Ratio und Auto-Scale aus der Bildschirm-Projektion der Mess-Kugeln (+ Hauptitem).
- [ ] Implementieren, Build grün, Commit `feat(capture): manual capture overlay`.

### Task 7: Handbuch, Spec-Nachtrag, Gesamtprüfung

**Files:** `src/PoseBrowser/Help/handbook.md` (Capture-Abschnitt: Anchor, Format, Zoom, Capture this, Manual), Spec-Nachtrag (Seitenwinkel-Vorzeichen relativ zur Gesichtsseite; gezielte Kamera statt Off-Center).
- [ ] `powershell -File build.ps1` → Build + alle Tests grün (HandbookTests eingeschlossen).
- [ ] Commit `docs(capture): handbook for smart capture v3`.
