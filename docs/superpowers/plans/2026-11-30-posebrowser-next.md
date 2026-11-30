# PoseBrowser Next Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rebuild the PoseBrowser UI as a three-column, performance-first IMGUI window (filter · justified gallery · inspector) with a categorized facet filter, per-character filters, group cards, three style presets, and an optional NGW quick-bar redirect that lives in the PoseBrowser.

**Architecture:** Existing data services in `src/PoseBrowser` (pose files, tags, groups, items, history, stash, apply, ZIP, repair, Heelz, PE) stay and are reused. New pure-logic layers (`Model/`, `Layout/`) are Unity-light and unit-tested; a new `Ui/` layer draws with Rect-based layout (no `GUILayout`) through a small component kit and style tokens. A `PoseBrowserController` owns state and operations; the window only draws and forwards input. The old window partials and `PoseBrowserGridLayout` are deleted at the end.

**Tech Stack:** C# latest, net472, Unity 2018.4 (HS2/AI) / 2019.4 (KKS) IMGUI, BepInEx 5, KKAPI, xUnit (net472 test project), SkiaSharp + Svg.Skia (offline icon-atlas tool only).

**Spec:** `docs/superpowers/specs/2026-11-30-posebrowser-next-design.md` (read it first; section numbers below refer to it).

## Global Constraints

- Repo: `H:/Dateien/Dokumente/Repos/HS2-Sandbox-PoseBrowserNext`; remote `upstream` = original repo — never push without explicit instruction.
- Targets: HS2, KKS, AI (net472). Remove the KK PoseBrowser target; no net35 rules for PoseBrowser code. Game-specific code via `#if HS2 / KKS / AI`.
- Plugin GUID stays `com.hs2.sandbox.posebrowser`; config dir `BepInEx/config/com.hs2.sandbox/`.
- Existing data files are read and written in their current format: `pose_tags.tsv`, `pose_groups.tsv`, `pose_items.tsv`, `pose_browser_character_config.json`, `pose_stash.json`, `pose_browser_filter_presets.json` (presets: new fields may be added, old fields kept). New data only in new files: `pose_tag_categories.tsv`, `pose_char_filters.json`, `pose_library_index.bin`, `pose_browser_history.v2.gz`, `pose_group_thumbs/<groupId>.png`, `pose_browser_next_options.json`.
- Old `pose_browser_history.json` is imported once into v2 and never modified or deleted.
- Pose file format unchanged (`【pose】`, version 101).
- No `GUILayout` anywhere in new UI code. No per-frame allocations while idle. Nothing runs in `OnGUI` while the window is hidden.
- Filter recompute over 10,000 poses < 10 ms (Release build, test machine).
- Removed: KK target, web module (`src/PoseBrowser.Web`, `src/WebCore` usage by PoseBrowser, `assets/pose-web`, `POSE_WEB`), all AI parts (`PoseBrowserWindow.Index.cs`, `.AiSearch.cs`, `.AiLinkFolder.cs`, `StudioAiInterop.cs`, `PoseLinkManifest.cs` + link items), List/Mini layouts, pagination, update check (`PoseBrowserUpdateCheck.cs`), minimize chip.
- Icons: Lucide, shipped as a prebuilt PNG atlas embedded in the PoseBrowser DLL (not loaded from NGW). No NGW code is copied into this repo.
- NGW is **not modified**: the quick-bar redirect is a Harmony patch inside the PoseBrowser, gated by a PoseBrowser setting (default on), so it works with the public NGW.
- **Before the first in-game test (Task 4) and before Task 19's install**: run `tools/backup-pb-data.ps1` (Task 0) — copies `D:/Honey Select/BepInEx/plugins/HS2-Sandbox/` (all DLLs), `D:/Honey Select/BepInEx/config/com.hs2.sandbox/` (12 MB) and `D:/Honey Select/UserData/studio/pose/` (366 MB) to `D:/Honey Select/BepInEx/_backup/pb-data-<yyyyMMdd-HHmm>/` and prints file counts per source and copy. No in-game test without a fresh backup.

## Review Focus

1. **Empty states** — empty library, folder without poses, filter with 0 hits, no character selected: each shows a short explanatory message instead of a blank area or exception.
2. **Very small window** (e.g. 360×300 at UI scale 1.5): nothing overlaps, header actions move into `⋯`, side columns collapse, gallery still scrolls.
3. **Library changes while open** (pose saved/moved/deleted by this window or externally, folder renamed): gallery, counts and selection stay consistent; no stale thumbnails of deleted files.
4. **Characters deleted or scene reloaded** while their filter tab is active: tabs drop the missing characters, active filter falls back without exception.
5. **Unusual thumbnails** — `.dat` without image, corrupt PNG, extremely wide/tall PNG (e.g. 10:1): placeholder or clamped aspect, never a zero-width card or a layout loop.

Each line has its test in the owning task (Tasks 6, 8, 9, 12, 13).

---

## File Structure

```
src/PoseBrowser/
  Model/
    TagCategories.cs          tag→category map, category flags, TSV io, default seeding     (Task 5)
    FacetFilter.cs            FilterState + FacetIndex (bitsets), evaluate, counts, sort    (Task 6)
    CharacterFilters.cs       per-character FilterState store (dicKey + name), json io       (Task 7)
    PresetMigration.cs        old preset → FilterState                                      (Task 7)
    LibraryIndex.cs           background scan, PoseEntry records, persistent cache           (Task 8)
    HistoryStoreV2.cs         gzip history persistence + one-time import                     (Task 10)
  Layout/
    RectCut.cs                cut-left/right/top/bottom helpers                              (Task 3)
    OverflowRow.cs            fit items by priority, rest → overflow menu                    (Task 3)
    FlowWrap.cs               wrap chips into lines                                          (Task 3)
    JustifiedRows.cs          justified gallery rows, group expansion, row index for scroll (Task 9)
  Ui/
    Style/StyleTokens.cs, StylePresets.cs                                                     (Task 2)
    Kit/Icons.cs, Draw.cs, Widgets.cs, Menus.cs, ColorPicker.cs, VirtualScroll.cs, Tooltip.cs  (Tasks 1,2,4)
    Thumbs/ThumbnailCache.cs                                                                  (Task 11)
    PoseBrowserController.cs  state + operations (apply, multi, group, file ops, tags, groups) (Task 10)
    PoseBrowserNextWindow.cs  window shell, header, columns, input eating, hotkeys            (Task 12)
  Integration/NgwPoseButtonPatch.cs  Harmony redirect of NGW's Poses button                     (Task 18)
    FilterColumn.cs, GalleryView.cs, InspectorSelection.cs, InspectorTabs.cs, Dialogs.cs      (Tasks 13–17)
  (kept, reused) PoseDataService.cs, PoseTagDatabase.cs, PoseGroupDatabase.cs, PoseItemDatabase.cs,
    PoseBrowserItemService.cs, PoseItemTreeAttach.cs, PoseBrowserCharacterApply.cs, PoseBrowserHistory.cs,
    PoseBrowserStash.cs, PosePackExchange.cs, MinimalStoredZip.cs, PoseFileRepair.cs, HeelzControl*.cs,
    PePoseCompatService.cs, PoseThumbnailCapture.cs, PoseGroupNameSuggest.cs, PoseBrowserConfig.cs,
    PoseBrowserExternalApi.cs, PoseBrowserHostService.cs, PoseBrowserCharacterSimpleColor.cs, …
tools/IconAtlas/            offline SVG→PNG atlas generator                                  (Task 1)
assets/pb-icons.png, assets/pb-icons.json                                                    (Task 1)
tests/PoseBrowser.Tests/    xUnit net472, links Model/ and Layout/ sources                   (Task 0)
```

Namespace for new code: `HS2SandboxPlugin.PoseBrowserNext` (sub-namespaces `.Model`, `.Layout`, `.Ui`).

---

### Task 0: Repo preparation and test project

**Files:**
- Modify: `targets/HS2/PoseBrowser/HS2Sandbox.PoseBrowser.csproj`, `targets/KKS/PoseBrowser/KKSSandbox.PoseBrowser.csproj`, `targets/AI/PoseBrowser/AISandbox.PoseBrowser.csproj` (drop `POSE_WEB`, WebCore/PoseBrowser.Web compile items, pose-web resources; keep Core + PoseBrowser)
- Delete: `targets/KK/PoseBrowser/`, `src/PoseBrowser/PoseBrowserWindow.Index.cs`, `PoseBrowserWindow.AiSearch.cs`, `PoseBrowserWindow.AiLinkFolder.cs`, `StudioAiInterop.cs`; remove their call sites in the remaining window code so it still builds
- Modify: `HS2-Sandbox.sln` (remove KK PoseBrowser, add test project), `nuget.config` (map `xunit*`, `Microsoft.NET.Test.Sdk`, `SkiaSharp*`, `Svg.Skia`, `ShimSkiaSharp`, `Svg.*`, `ExCSS`, `Fizzler` to nuget.org)
- Create: `tests/PoseBrowser.Tests/PoseBrowser.Tests.csproj` (net472, xUnit 2.x, `UnityEngine.Modules 2018.4.30` compile-only, `<Compile Include="..\..\src\PoseBrowser\Model\**\*.cs;..\..\src\PoseBrowser\Layout\**\*.cs" />`), `tests/PoseBrowser.Tests/SmokeTests.cs`
- Create: `tools/backup-pb-data.ps1` (see Global Constraints; `robocopy /E` per source, then compare file counts, exit 1 on mismatch)
- Commit spec + plan already in `docs/superpowers/`.

- [ ] **Step 1:** Make the csproj/sln/nuget changes and deletions above; leave `PoseLinkManifest`/link items for Task 10 removal if they are entangled.
- [ ] **Step 2:** Write `SmokeTests.Rect_is_usable_in_tests` asserting `new Rect(0,0,10,5).width == 10`.
- [ ] **Step 2b:** Run `powershell -File tools/backup-pb-data.ps1` once → three sources copied, counts equal.
- [ ] **Step 3:** Run `dotnet build targets/HS2/PoseBrowser -c Release` and same for KKS, AI → `0 Fehler`/`0 Error(s)`. Run `dotnet test tests/PoseBrowser.Tests` → 1 passed.
- [ ] **Step 4:** Commit `chore: drop KK/web/AI from PoseBrowser, add test project`.

### Task 1: Icon atlas

**Files:** Create `tools/IconAtlas/IconAtlas.csproj` (net8.0 console, SkiaSharp + Svg.Skia), `tools/IconAtlas/Program.cs`, `tools/IconAtlas/icons.txt`, `tools/IconAtlas/svg/*.svg` (Lucide, ISC licence file included), `assets/pb-icons.png`, `assets/pb-icons.json`; Create `src/PoseBrowser/Ui/Kit/Icons.cs`; Modify the three target csprojs to embed both assets as `$(AssemblyName).pb-icons.png/.json`.

**Interfaces:**
- Produces: `static class Icons { static void Draw(Rect r, string name, Color tint); static bool Has(string name); }`

- [ ] **Step 1:** `icons.txt` lists every icon name used by Tasks 12–17 (at least: search, x, chevron-down, chevron-right, chevron-left, more-horizontal, undo-2, redo-2, star, folder, folder-open, folder-plus, filter, tag, tags, users, user, history, clipboard, package, images, image, camera, download, upload, save, refresh-cw, trash-2, copy, move, pencil, check, plus, minus, settings, sliders-horizontal, layout-grid, panel-left, panel-right, group, ungroup, play, wand-2, eye, eye-off, help-circle, palette, zoom-in, zoom-out).
- [ ] **Step 2:** `Program.cs` renders each SVG at 64 px, white stroke, stroke-width 2, into a grid atlas (power-of-two size) and writes `pb-icons.json` = `{ "cell":64, "icons": { "name": [x,y] } }`. Run `dotnet run --project tools/IconAtlas` → both files written, PNG opens and shows all icons.
- [ ] **Step 3:** `Icons` loads the embedded PNG once (`Texture2D` with `filterMode = Bilinear`, mipmaps on), parses the json with a tiny hand parser, draws via `GUI.DrawTextureWithTexCoords` with `GUI.color = tint`. Missing name → draws nothing and logs once.
- [ ] **Step 4:** Build HS2 → 0 errors. Commit `feat(pb): embedded Lucide icon atlas`.

### Task 2: Style tokens, presets, draw primitives

**Files:** Create `Ui/Style/StyleTokens.cs`, `Ui/Style/StylePresets.cs`, `Ui/Kit/Draw.cs`; Test `tests/PoseBrowser.Tests/StylePresetsTests.cs` (StylePresets must not touch textures so it is testable; link `Ui/Style/**` into the test csproj).

**Interfaces:**
- Produces: `enum StylePreset { Graphite, Glass, Gallery }`; `sealed class StyleTokens` with fields `Color WindowBg, PanelBg, CardBg, CardBgHover, Border, Text, TextDim, Accent, AccentText, Danger, Selection; float RadiusWindow, RadiusPanel, RadiusCard, RadiusChip, BorderWidth, Gap, Pad; float PanelAlpha; bool CaptionOverlay;`; `static StyleTokens StylePresets.Build(StylePreset p, Color accent, float uiScale)`.
- `static class Draw { static void Rect(Rect r, Color c, float radius, float border = 0, Color borderColor = default); static void Text(Rect r, string s, GUIStyle st, Color c); }` — `Rect` uses the Unity ≥2018.3 overload `GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, borderWidth, borderRadius)`.

- [ ] **Step 1:** Tests: `Graphite_uses_given_accent` (Accent == input), `Glass_panels_are_translucent` (PanelAlpha < 1), `Gallery_uses_caption_overlay` (CaptionOverlay true, others false), `Radii_scale_with_ui_scale` (RadiusCard at scale 2 == 2× scale 1).
- [ ] **Step 2:** Run → fail. Implement. Defaults per spec §9: Graphite dark grey `#1B1D22`-family with default accent warm orange `#E0A040`; Glass translucent white-tinted panels, large radii, glow selection; Gallery near-black `#111214`, small radii (3 px), caption overlay. Run → pass.
- [ ] **Step 3:** Commit `feat(pb): style tokens and three presets`.

### Task 3: Layout primitives

**Files:** Create `Layout/RectCut.cs`, `Layout/OverflowRow.cs`, `Layout/FlowWrap.cs`; Test `tests/PoseBrowser.Tests/LayoutTests.cs`.

**Interfaces:**
- `static class RectCut { static Rect CutLeft(ref Rect r, float w); CutRight; CutTop(ref Rect r, float h); CutBottom; static Rect Inset(Rect r, float p); }` — cuts clamp at 0 (never negative sizes).
- `readonly struct OverflowItem(string Id, float Width, int Priority)`; `static OverflowResult OverflowRow.Fit(IReadOnlyList<OverflowItem> items, float available, float gap, float menuButtonWidth)` → `OverflowResult { int[] Visible /*indices in original order*/; int[] Overflow; }`. Lower Priority number = more important; items drop from the highest priority number first; the menu button is reserved only when something overflows.
- `static List<Rect> FlowWrap.Layout(IReadOnlyList<float> widths, float lineWidth, float itemHeight, float gap, out float totalHeight)`.

- [ ] **Step 1:** Tests: `CutLeft_never_negative` (cut 50 from width 30 → returned width 30, remainder width 0); `Overflow_keeps_all_when_fitting`; `Overflow_drops_lowest_priority_first_and_reserves_menu` (items A p0 w100, B p2 w100, C p1 w100, available 250, gap 0, menu 30 → Visible {A,C}, Overflow {B}); `Overflow_tiny_width_moves_everything_but_menu` (available 20 → Visible empty, Overflow all); `FlowWrap_wraps_and_reports_height` (widths 60,60,60, line 130, h 20, gap 4 → 2 lines, totalHeight 44; an item wider than the line occupies its own line, clamped to line width).
- [ ] **Step 2:** Run → fail; implement; run → pass. Commit `feat(pb): rect-cut, overflow row and flow wrap`.

### Task 4: Component kit

**Files:** Create `Ui/Kit/Widgets.cs`, `Ui/Kit/Menus.cs`, `Ui/Kit/Tooltip.cs`, `Ui/Kit/VirtualScroll.cs`, `Ui/Kit/ColorPicker.cs`; Create `Ui/KitPreviewWindow.cs` (debug window, opened by config entry `Debug/Show kit preview`, default off).

**Interfaces (all draw with `StyleTokens` and never call `GUILayout`):**
- `Widgets.Button(Rect, string label, string? icon, Kind kind /*Primary,Normal,Ghost,Danger*/) → bool`
- `Widgets.IconButton(Rect, string icon, string tooltip, bool active = false) → bool`
- `Widgets.Chip(Rect, string label, int? count, ChipState state /*Neutral,Include,Exclude,Disabled*/) → ChipClick /*None,Left,Right*/`
- `Widgets.Toggle(Rect, string label, bool value) → bool` (returns new value)
- `Widgets.Slider(Rect, string id, float value, float min, float max) → float`
- `Widgets.TextField(Rect, string id, string value, string? placeholder) → string`
- `Widgets.Tabs(Rect, string[] labels, int selected) → int`
- `Menus.Open(string id, Vector2 at, IReadOnlyList<MenuItem> items)`; `Menus.DrawActive()` (call last in window); `record MenuItem(string Label, string? Icon, Action? Run, bool Enabled = true, bool Separator = false)`
- `Tooltip.Set(Rect, string)`; `Tooltip.DrawActive()`
- `VirtualScroll.Begin(Rect view, string id, float contentHeight) → (float scrollY, Rect content)`; `VirtualScroll.End()` (wheel + draggable thumb, no `GUI.BeginScrollView`).
- `ColorPicker.Draw(Rect, string id, ref Color c) → bool changed` (HSV square + hue bar + hex field).

- [ ] **Step 1:** Implement; text styles come from one cached `GUIStyle` per (size, bold) created once.
- [ ] **Step 2:** `KitPreviewWindow` shows every widget in all three presets side by side (preset switcher + accent picker at top).
- [ ] **Step 3:** Run `tools/backup-pb-data.ps1` (fresh backup), then build HS2, copy DLL to the game, enable `Show kit preview`, verify visually: every widget renders in all three presets, hover/press states visible, menu closes on outside click, tooltip follows mouse, scroll thumb drags. Note results in the commit message.
- [ ] **Step 4:** Commit `feat(pb): component kit and kit preview window`.

### Task 5: Tag categories

**Files:** Create `Model/TagCategories.cs`; Test `TagCategoriesTests.cs`.

**Interfaces:**
- `sealed class TagCategory { string Id; string Name; int Order; bool MissingMeansAny; }`
- `sealed class TagCategories { IReadOnlyList<TagCategory> Categories; string CategoryOf(string tag) /*unknown → "other"*/; void Assign(string tag, string categoryId); TagCategory Add(string name); void Rename(string id, string name); void Move(string id, int newOrder); void SetMissingMeansAny(string id, bool v); static TagCategories Seed(IEnumerable<string> knownTags); string Serialize(); static TagCategories Parse(string tsv); }`
- File `pose_tag_categories.tsv`: header `PB_TAG_CATEGORIES\t1`, lines `cat\t<id>\t<name>\t<order>\t<missingMeansAny 0/1>` and `tag\t<tag>\t<catId>`. Tag matching case-insensitive.
- Seed per spec §6.1: `posture` Haltung {Standing, Sitting, Lying, Kneeling, Leaning, Hanging}; `place` Ort {Floor, Bed, Sofa, Chair, Table, Pole} MissingMeansAny; `activity` Tätigkeit {Posing, Dancing, Combat, Sport, Yoga, Bathing, Hug, Carrying, Walking, Talking, Kissing, Sex, Oral, Penetration, Masturbation, Fingering}; `prop` Requisit {Phone, Dildo}; `gender` Geschlecht {Male, Female} MissingMeansAny; `other` Sonstige (everything else). Category display names in English in UI copy: Posture, Place, Activity, Prop, Gender, Other.

- [ ] **Step 1:** Tests: `Seed_places_known_tags` (Chair→place, Male→gender, "Foo"→other); `Place_and_gender_missing_means_any`; `Roundtrip_preserves_everything`; `Parse_ignores_unknown_lines_and_bad_rows`; `CategoryOf_is_case_insensitive`.
- [ ] **Step 2:** Fail → implement → pass. Commit `feat(pb): tag categories model`.

### Task 6: Facet filter engine

**Files:** Create `Model/FacetFilter.cs`; Test `FacetFilterTests.cs`, `FacetFilterPerfTests.cs`.

**Interfaces:**
- `sealed class FilterState { string Search = ""; bool Regex; HashSet<string> Include, Exclude /*tags, case-insensitive*/; HashSet<string> ShowUniversal /*category ids where universal poses are shown; default contains every MissingMeansAny category*/; string? Folder /*library-relative, null = all*/; bool FolderRecursive = true; TriState Thumbs, Groups /*Any, Only, Without*/; SortMode Sort /*LastUsed, Modified, Created, Name*/; bool Ascending; FilterState Clone(); }`
- `sealed class FacetItem { int Index; string RelPath; string NameLower; string[] Tags /*effective = pose ∪ group tags*/; bool HasThumb; string? GroupId; long LastUsedTicks, ModifiedTicks, CreatedTicks; }`
- `sealed class FacetIndex { FacetIndex(IReadOnlyList<FacetItem> items, TagCategories cats); FacetResult Evaluate(FilterState s); }`
- `sealed class FacetResult { int[] Matches /*sorted*/; BitArray Universal /*matched only through MissingMeansAny*/; Dictionary<string,int> CountIfToggled /*tag → hit count if that tag were additionally included*/; string? RegexError; }`
- Semantics (spec §6.2): within a category OR, across categories AND; excluded tags remove; for a `MissingMeansAny` category with includes, an item having **no** tag of that category matches and is flagged universal; if that category id is not in `ShowUniversal`, such items are dropped. Groups: a group is visible if its own tags or any member matches; members are emitted with the group (dimming handled in UI). Text search matches `NameLower` or `RelPath` (regex case-insensitive when `Regex`).

- [ ] **Step 1:** Tests: `Or_within_category` (Chair|Sofa); `And_across_categories` (Sitting & Chair); `Exclude_removes`; `Missing_place_tag_is_universal` (pose with only Sitting matches Sitting+Chair and is flagged Universal); `Hide_universal_drops_them`; `Missing_gender_matches_both_genders`; `Counts_reflect_adding_tag`; `Zero_count_tags_reported_as_zero`; `Invalid_regex_sets_error_and_matches_nothing_by_text_but_keeps_tags`; `Folder_non_recursive_limits_to_direct_children`; `Empty_library_returns_empty_result` (Review Focus 1).
- [ ] **Step 2:** `FacetFilterPerfTests.Evaluate_10k_under_10ms`: generate 10,000 items with 1–4 random tags from the seed vocabulary, warm up once, assert median of 20 `Evaluate` calls < 10 ms (Release). Mark with `[Trait("Category","Perf")]`.
- [ ] **Step 3:** Fail → implement (per-tag `BitArray` or `ulong[]` bitsets built in the constructor; category masks OR-ed then AND-ed; counts by popcount of intersections) → pass. Commit `feat(pb): facet filter engine`.

### Task 7: Per-character filters and preset migration

**Files:** Create `Model/CharacterFilters.cs`, `Model/PresetMigration.cs`; Test `CharacterFiltersTests.cs`, `PresetMigrationTests.cs`.

**Interfaces:**
- `enum FilterFollowMode { Automatic, Manual }`
- `sealed class CharacterFilters { FilterFollowMode Mode; FilterState Shared /*used when no character*/; FilterState Get(int dicKey, string name); void Set(int dicKey, string name, FilterState s); int? ActiveKey; void Activate(int dicKey, string name); void PruneTo(IEnumerable<int> existingKeys); string ToJson(); static CharacterFilters FromJson(string json); }` — `Get` order: live dicKey entry → remembered by name (copied into dicKey) → clone of `Shared`. Only name entries are persisted (`pose_char_filters.json`); dicKey entries are per session.
- `static FilterState PresetMigration.FromLegacy(LegacyPreset p, TagCategories cats)` where `LegacyPreset` mirrors `PoseBrowserFilterPreset` fields (search, regex, andMode, include, exclude, groupsMode, thumbnailMode). Rule: AND mode → copy as is; OR mode → keep includes as is (the category model already ORs within categories; across categories the result becomes AND — accepted behaviour change, documented in the UI tooltip of migrated presets).

- [ ] **Step 1:** Tests: `New_character_gets_copy_of_shared`; `Remembered_by_name_across_scenes` (set for key 3 "Mia", new instance from json, Get(9,"Mia") returns Mia's state); `Prune_removes_deleted_characters_and_clears_active` (Review Focus 4); `Manual_mode_activate_only_via_call`; `Legacy_sitting_chair_preset_maps_to_categories` (OR {Chair,Sitting,Sofa}, exclude {Floor,Kneeling,Leaning,Lying} → Include same set, Exclude same set); `Legacy_and_preset_unchanged`.
- [ ] **Step 2:** Fail → implement → pass. Commit `feat(pb): per-character filters and preset migration`.

### Task 8: Library index (background scan + cache)

**Files:** Create `Model/LibraryIndex.cs`; Test `LibraryIndexTests.cs` (uses temp dirs with generated minimal pose files: PNG header + `【pose】` block written by a test helper).

**Interfaces:**
- `sealed record PoseEntry(string FullPath, string RelPath, string Name, bool IsPng, int DataPosition, int ThumbWidth, int ThumbHeight, long ModifiedTicks, long CreatedTicks, long Size)`
- `sealed class LibraryIndex { LibraryIndex(string root, string cachePath); Task<IReadOnlyList<PoseEntry>> ScanAsync(CancellationToken ct); IReadOnlyList<PoseEntry> Snapshot; event Action? Changed /*raised on main thread via Poll()*/; void Poll(); void NotifyChanged(string fullPath); void NotifyRemoved(string fullPath); void NotifyMoved(string oldFull, string newFull); }`
- Scan skips `!_AutoBackup`; reads PNG IHDR for width/height (no decode); reuses cached entries whose size+mtime are unchanged; writes `pose_library_index.bin` (BinaryWriter, header `PBIDX` + version 1). Header parsing reuses the logic of `PoseDataService.GetPngSize`/`ReadPoseNameFromBinary` (move them to a shared static `PoseFileHeader` class in this task; `PoseDataService` calls it).

- [ ] **Step 1:** Tests: `Scan_reads_name_and_png_size`; `Dat_has_zero_thumb_size`; `Corrupt_png_is_skipped_not_thrown` (Review Focus 5); `Cache_reused_when_unchanged` (second scan reads 0 headers — expose `LastScanHeaderReads`); `Changed_file_rescanned`; `Backup_folder_ignored`.
- [ ] **Step 2:** Fail → implement (scan on a worker thread; results marshalled by `Poll()` from `Update`) → pass. Commit `feat(pb): background library index with cache`.

### Task 9: Justified gallery layout

**Files:** Create `Layout/JustifiedRows.cs`; Test `JustifiedRowsTests.cs`.

**Interfaces:**
- `readonly struct GalleryTile(int Key, float Aspect, bool IsGroup, int ExpandedOf = -1)` (Aspect = w/h; ≤0 or NaN → 1; clamped to [0.25, 4])
- `sealed class GalleryLayout { IReadOnlyList<GalleryRow> Rows; float TotalHeight; (int first, int last) VisibleRows(float scrollY, float viewHeight, float buffer); Rect TileRect(int key); }`; `readonly struct GalleryRow(float Y, float Height, int Start, int Count, bool IsExpansion)`
- `static GalleryLayout JustifiedRows.Build(IReadOnlyList<GalleryTile> tiles, float width, float targetHeight, float gap, IReadOnlyCollection<int> expandedGroups, Func<int, IReadOnlyList<GalleryTile>> membersOf)` — greedy: add tiles until row height at full width ≤ targetHeight, then scale row to exactly fill width; last row keeps targetHeight (not stretched); a single tile wider than the width gets its own row scaled to width. Expanded group: its member tiles form expansion row(s) (same algorithm, `IsExpansion = true`) inserted directly after the row containing the group tile.

- [ ] **Step 1:** Tests: `Rows_fill_width_exactly` (sum widths + gaps == width ± 0.5 for non-last rows); `Last_row_not_stretched`; `Bad_aspect_treated_as_square` (0, NaN); `Extreme_aspect_clamped` (10:1 → 4) (Review Focus 5); `Expanded_group_inserts_rows_after_its_row`; `VisibleRows_returns_only_intersecting_plus_buffer`; `Width_smaller_than_tile_still_progresses` (width 10 → one tile per row, no infinite loop).
- [ ] **Step 2:** Fail → implement → pass. Commit `feat(pb): justified gallery layout`.

### Task 10: Controller, history v2, removal of link items

**Files:** Create `Ui/PoseBrowserController.cs`, `Model/HistoryStoreV2.cs`; Modify `PoseBrowserHistory.cs` (persistence goes through `HistoryStoreV2`), `PoseDataService.cs` (drop link items / `PoseLinkManifest`); Delete `PoseLinkManifest.cs`; Test `HistoryStoreV2Tests.cs`.

**Interfaces:**
- `HistoryStoreV2.Save(string path, string jsonV1)` writes gzip; `string? Load(string v2Path, string legacyV1Path)` → v2 if present, else legacy json (one-time import; the next save writes v2 only).
- `PoseBrowserController` (one instance, owned by the window) — state: `LibraryIndex Library`, `TagCategories Categories`, `CharacterFilters Filters`, `FacetResult Result`, `Selection Selection` (`HashSet<string> PoseRelPaths`, `HashSet<string> GroupIds`, `string? Anchor`), `IReadOnlyList<OCIChar> SelectedChars` (refreshed every 0.25 s via `StudioCharacterSelection`).
- Operations (each ports the logic of the named old method; behaviour identical unless the spec says otherwise):
  - `ApplyPose(PoseEntry)` ← `ApplyPoseToSelectedWithUsage` (history before/after, last-used, Heelz rules, freeze option)
  - `ApplyPosesToCharacters(IList<PoseEntry>)` ← `ApplyPosesToCharactersMulti`
  - `ApplyGroup(string groupId)` ← `ApplyGroupMembersToSelectedCharacters` incl. relative positions/heights/scales per options
  - `SaveNewPose(string name, string folderRel)` ← `DoSavePose`; `UpdatePose(PoseEntry, bool newThumb)` ← `DoUpdatePose`/`StartUpdateCapture`
  - `Rename`, `Move(IList<PoseEntry>, string destRel)`, `Copy`, `Duplicate`, `Delete` (backup) ← data-service calls + tag/group/item db path updates as in old window
  - `SetTags(IList<PoseEntry>, string tag, bool add)`, `SetGroupTags`, `ToggleFavorite`
  - `CreateGroup(IList<PoseEntry>, string name)` (name default via `PoseGroupNameSuggest`), `Ungroup`, `RenameGroup`, `SaveGroupPositions`, `ClearGroupPositions`
  - `Undo()`, `Redo()`, `JumpHistory(...)`, `Stash…`, `Items…` ← corresponding window partials
  - `Import(string zip)`, `ExportSelection(string zip)`, `ExportBranch(string folderRel, string zip)` ← old import/export flow (preview state exposed as `ImportPreview?`)
  - `Requery()` re-evaluates `FacetIndex` for the active `FilterState`; `RebuildFacets()` when library/tags/groups change.
- Every mutating operation calls `Library.Notify…` and `RebuildFacets()`.

- [ ] **Step 1:** Tests `HistoryStoreV2Tests`: `Imports_legacy_once`, `Roundtrip_gzip`, `Missing_files_returns_null`.
- [ ] **Step 2:** Fail → implement store → pass.
- [ ] **Step 3:** Implement controller by porting logic out of the old partials (old window still compiles and is still registered — the new window does not exist yet).
- [ ] **Step 4:** Build HS2/KKS/AI → 0 errors. Commit `feat(pb): controller and gzip history`.

### Task 11: Thumbnail cache and group thumbnails

**Files:** Create `Ui/Thumbs/ThumbnailCache.cs`.

**Interfaces:**
- `ThumbnailCache.Get(PoseEntry e) → Texture2D?` (null = not loaded yet → placeholder); `Request(IEnumerable<PoseEntry> visibleAndAhead)`; `TickMainThread(float budgetMs = 3f)`; `GetGroup(string groupId) → Texture2D?`; `InvalidatePath(string fullPath)`; `InvalidateGroup(string id)`; `ReleaseAll()`.
- File bytes read on a worker thread (PNG portion only, `PoseFileHeader.GetPngSize`); `Texture2D.LoadImage` on the main thread within the budget; LRU cap 600 textures; group thumbnails from `pose_group_thumbs/<groupId>.png`.

- [ ] **Step 1:** Implement. **Step 2:** Verified in Task 14's in-game check (scrolling 10k without hitches, memory stable after scrolling to the end and back). Commit `feat(pb): budgeted thumbnail cache`.

### Task 12: Window shell

**Files:** Create `Ui/PoseBrowserNextWindow.cs` (derives `SubWindow`, overrides `DrawWindow` to draw itself with `GUI.Window` + own chrome); Modify `targets/*/PoseBrowser/Plugin.cs` (register the new window instead of `PoseBrowserWindow`; old window class no longer registered); Create `pose_browser_next_options.json` handling inside the window (`NextOptions` class: preset, accent, uiScale, rowHeight, leftW, rightW, leftCollapsed, rightCollapsed, rect, followMode, inspectorTab, apply options).

**Behaviour:**
- Header via `OverflowRow`: title (p0), character tabs (p1, each tab its own item), undo/redo (p2), column toggles (p3), `⋯` always. Overflowed items appear in the `⋯` menu.
- Body via `RectCut`: left column (min 180, collapsible), right column (min 220, collapsible), gallery gets the rest; if gallery width < 240, auto-collapse right then left (spec §5, Review Focus 2). Column splitters draggable.
- Resize from any edge/corner; min window 360×300 × uiScale; window clamped to screen.
- `KKAPI.Utilities.IMGUIUtils.EatInputInRect(windowRect)` each `OnGUI` while visible.
- `Update`: hotkeys (existing `PoseBrowserConfig` entries), `Library.Poll()`, thumbnail tick only while visible. Hidden → `ReleaseAll()` after 10 s.
- Empty states (Review Focus 1): no characters → header shows "No character selected"; gallery messages from Task 14.

- [ ] **Step 1:** Implement with placeholder column contents.
- [ ] **Step 2:** In game: resize to 360×300 at UI scale 1.5 → nothing overlaps, header items move into `⋯`, columns auto-collapse; restore large → columns return. Camera does not move when dragging inside the window.
- [ ] **Step 3:** Commit `feat(pb): next window shell`.

### Task 13: Filter column

**Files:** Create `Ui/FilterColumn.cs`; Modify `PoseBrowserNextWindow.cs`.

**Behaviour (spec §6.1–6.3):** search field (+ regex toggle icon, red error line), presets list (apply / save current / update / delete; migrated presets show tooltip "converted from old OR/AND preset"), one section per category in `Categories.Order` with `FlowWrap` chips (`Chip` with `CountIfToggled`; 0 → Disabled; left click include/neutral, right click exclude/neutral), per-`MissingMeansAny` category toggle "Show universal (+N)", thumbs/groups tri-state, sort selector, follow-mode toggle Automatic/Manual, folder tree (All / Root only / folders; context menu new/rename/delete-empty/export branch). Every change → `Filters.Set(active…)` + `Requery()`.

- [ ] **Step 1:** Implement. **Step 2:** In game: "Sitting + Chair" shows chair poses plus universal ones (marked); hiding universal removes them; right-click Floor excludes; counts update; switching Mia↔John in Automatic mode swaps filters; in Manual only the tabs switch. Deleting John from the scene removes his tab without errors (Review Focus 4).
- [ ] **Step 3:** Commit `feat(pb): filter column`.

### Task 14: Gallery

**Files:** Create `Ui/GalleryView.cs`; Modify window.

**Behaviour (spec §6.4):** `JustifiedRows.Build` on result/width/zoom/expansion change only; draw only `VisibleRows` (buffer 1 row); `ThumbnailCache.Request` for visible + next 2 screens; placeholder (preset-styled, icon `image`) for missing thumbs; group card with badge (member count) and group thumbnail or placeholder; universal marker; favorite star; caption below or overlay per `StyleTokens.CaptionOverlay`; hover checkbox. Input: click = select + apply; right-click = apply only; Ctrl/Shift multi-select; click group = select group; double-click group = `ApplyGroup`; chevron on group = expand/collapse; Ctrl+wheel = zoom (`rowHeight` 80–400). Empty states: "No poses in this folder", "No pose matches — clear filters" button.

- [ ] **Step 1:** Implement. **Step 2:** In game with the real library (~10k): open "All poses", scroll top→bottom fast — no visible hitches, frame time while idle comparable to an NGW window (check with the in-game FPS before/after opening); expand two groups at once; `.dat` poses show placeholders. Save, move and delete a pose while the gallery shows it → it updates, no stale image (Review Focus 3).
- [ ] **Step 3:** Commit `feat(pb): justified gallery with group cards`.

### Task 15: Inspector — selection tab

**Files:** Create `Ui/InspectorSelection.cs`; Modify window.

**Behaviour (spec §5):** three modes (single pose / multiple poses / group) exactly as listed in the spec; primary button Apply / Apply to characters (multi, via Chars lists) / Apply group; secondary actions as buttons that wrap with `FlowWrap`; remaining actions in a `⋯` menu; destructive actions (Delete, Ungroup) require a second click within 3 s ("Click again"). Tag editing with chips + add field with autocomplete from known tags. Reserved empty area "Suggestions" hidden until Project 2.

- [ ] **Step 1:** Implement. **Step 2:** In game: rename, tag, update with new thumbnail, move/copy, delete (backup appears in `!_AutoBackup`), group two poses (suggested name), save group positions after applying the group, apply group restores layout. Commit `feat(pb): inspector selection tab`.

### Task 16: Inspector — History, Stash, Items, Chars tabs

**Files:** Create `Ui/InspectorTabs.cs`; Modify window.

**Behaviour:** same features as the old panes (wiki pages History/Stash/Items/Multi-Character-Apply), redrawn with the kit; Stash keeps its hotkey and a floating mode (small own `GUI.Window`, rect saved in `NextOptions`).

- [ ] **Step 1:** Implement. **Step 2:** In game: undo/redo across two characters, jump to entry; stash + apply + auto-delete; add item to pose and load it with/without position; reorder Chars lists and apply 2 poses to M+F. Commit `feat(pb): inspector tabs`.

### Task 17: Menus and dialogs

**Files:** Create `Ui/Dialogs.cs`; Modify window.

**Behaviour:** `⋯` menu entries per spec §5: Save new pose (name + target folder = selected folder or root), Import (file dialog → preview in gallery + footer "Into: …" Apply/Cancel), Export selection, Capture thumbnails (existing `PoseThumbnailCapture`, unchanged) incl. **Capture group thumbnail** → writes `pose_group_thumbs/<groupId>.png` and `ThumbnailCache.InvalidateGroup`; ZIP export adds `group_thumbs/<groupId>.png` entries when present and import reads them when present (no manifest version change; unknown entries are already ignored by older readers — verify in `PosePackExchange.TryReadPack`); File repair (progress); Tag categories editor; **Place-tag cleanup** (spec §6.2: list of poses carrying every place tag of the seed list, preview count, confirm → remove those place tags); Settings (preset, accent `ColorPicker`, UI scale, row height, apply options, auto-capture delay, history length, Heelz/PE compat blocks ported from `PoseBrowserWindow.PluginCompat.cs`, hotkey list read-only); Help (opens HS2Wiki page if available).

- [ ] **Step 1:** Implement. **Step 2:** In game: switch all three presets and two accents live; capture a group thumbnail and see it on the card; export the group to ZIP and import into a new folder — thumbnail survives; run cleanup preview (count shown, cancel changes nothing). Commit `feat(pb): menus, dialogs, settings`.

### Task 18: Public API and NGW quick-bar redirect (inside PoseBrowser)

**Files:** Modify `src/PoseBrowser/PoseBrowserExternalApi.cs` — add `public static bool IsVisible { get; }`, `public static void SetVisible(bool v)`, `public static void ToggleVisible()` (route through the plugin's `SandboxGUI` so the toolbar toggle stays in sync). Create `src/PoseBrowser/Integration/NgwPoseButtonPatch.cs`. Modify `PoseBrowserConfig.cs` (entry `Integration / NGW pose button opens PoseBrowser`, bool, default true; also shown in Settings, Task 17) and `targets/*/PoseBrowser/Plugin.cs` (call `NgwPoseButtonPatch.TryApply(harmony)` in `Start`, after other plugins loaded).

**Interfaces:**
- `static class NgwPoseButtonPatch { static bool Applied { get; } static void TryApply(Harmony h); }` — only if `BepInEx.Bootstrap.Chainloader.PluginInfos` contains `zolteq.nextgenworkspace`; target `AccessTools.TypeByName("NextGenWorkspace.GlobalSearchBridge")` method `OpenTab(string)`; prefix `static bool Prefix(string tab)`: if `tab == "Poses"` and config on → `PoseBrowserExternalApi.ToggleVisible()`; return false; otherwise return true. Missing type/method or patch exception → one warning log, `Applied = false`, no throw.
- NGW is not modified (spec §7).

- [ ] **Step 1:** Implement. **Step 2:** Run backup script; in game with the **public** NGW (`_backup/NextGenWorkspace.dll.orig-2026-11-18` temporarily installed) and with the current modified NGW: setting on → NGW Poses button toggles the PoseBrowser; setting off → Global Search Poses tab; other NGW buttons (Items, Maps, …) unaffected; log shows no errors. Restore the current NGW DLL afterwards and `cmp` it.
- [ ] **Step 3:** Commit `feat(pb): visibility API and NGW pose-button redirect`.

### Task 19: Remove old UI, final build and install

**Files:** Delete `PoseBrowserWindow*.cs` (all remaining partials), `PoseBrowserGridLayout.cs`, `PoseBrowserFilterPresets.cs` UI-only parts (keep its load/save if presets still use it), `PoseBrowserScale.cs`, `PoseBrowserUpdateCheck.cs`, `PoseBrowserVersionInfo` CI notes only if unused; update `wiki/pose-browser/*.md` overview page to describe the new layout (short; screenshots later).

- [ ] **Step 1:** Delete, fix references, build HS2/KKS/AI Release → 0 errors, 0 new warnings in new code. `dotnet test` → all green (perf trait included).
- [ ] **Step 2:** Run `tools/backup-pb-data.ps1`. Back up `D:/Honey Select/BepInEx/plugins/HS2-Sandbox/HS2Sandbox.PoseBrowser.dll` to `D:/Honey Select/BepInEx/_backup/HS2Sandbox.PoseBrowser.dll.pre-next-<date>`, install the new HS2 build, verify with `cmp`.
- [ ] **Step 3:** Full in-game pass of the Review Focus list and the spec §6 behaviours; old DLL swap-back test: install backup, confirm tags/groups/items still load, reinstall new.
- [ ] **Step 4:** Commit `refactor(pb): remove legacy window`.
