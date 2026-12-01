# Tag Suggestions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Suggest tags for poses and groups (posture, gender, path words, similarity), reviewed tag-by-tag in a thumbnail grid and accepted only by click; translate CJK names for display and tag derivation.

**Architecture:** An engine-free pipeline in `src/PoseBrowser/Model/Suggest/`:
- the pose data parser feeds a reference-skeleton forward-kinematics step;
- that step produces posture features and a fingerprint, cached in the `PBIDX` index;
- recognizers, the word analysis and kNN similarity produce scored suggestions;
- a background suggestion pass hands them to the main thread through `Poll`.

The UI (review view, inspector chips) sits on top of the existing kit. Translation reuses `src/Core/StudioAutoTranslation.cs` (XUnity AutoTranslator via reflection).

**Tech Stack:** C# (net46 HS2/AI, KKS), Unity IMGUI, BepInEx, xUnit net472 for the engine-free code.

**Spec:** `docs/superpowers/specs/2026-12-01-tag-suggestions-design.md` (read it; this plan argues from it). Base: `docs/superpowers/specs/2026-11-30-posebrowser-next-design.md`.

## Global Constraints

**Code and data**
- All new logic goes under `src/PoseBrowser/Model/Suggest/`. It must be engine-free: no `UnityEngine` types. Use own `V3`/`Q` structs, because the Unity stub DLLs throw outside the game. The test project already links `Model/**`.
- Standard tags stay in English, exactly as seeded in `TagCategories.Seed`:
  - Posture: `Standing`, `Sitting`, `Lying`, `Kneeling`.
  - Gender: `Male`, `Female`.
- Suggestions only add tags, and only on click. Existing tags are never changed or removed.
- Posture tags are not exclusive: a pose may get several suggestions.
- Effective tags are the pose's own tags plus its group's tags. A tag the pose already has effectively is never suggested.
- Gender is never suggested for groups.
- Gender is pre-selected only if header-vs-tag agreement is ≥ 90 % (measured in Task 5). Otherwise it is shown but not pre-selected.
- Rejected (pose|group, tag) pairs are persisted and never suggested again. A setting resets them.

**Translation**
- XUA online translation is ON by default when XUA is present.
- The dictionary is the primary source for tag derivation.
- Suggestions that come from translated words carry the reason "translated" and a lower score.

**Performance**
- No per-frame computation.
- Parsing and features run during the library scan, on the worker thread.
- The suggestion pass runs on a worker thread, debounced by 2 s after tag changes.

**Process**
- Builds: `dotnet build targets/HS2/PoseBrowser -c Release` (and the KKS and AI targets) must report 0 errors.
- Tests: `dotnet test tests/PoseBrowser.Tests -c Release`.
- Commit with `.superpowers/commit.sh "msg"`. Never push.
- Before any in-game test, run `scripts/backup-pb-data.ps1`.
- Bundle in-game work into exactly two sessions: Task 3 (dump) and Task 12 (test round).
- Ledger: `.superpowers/sdd/2026-12-01-tag-suggestions/progress.md`.

## Review Focus

1. **Pose files without FK/IK data or with an old version** (no `normalizedTime` below version 101, truncated files). The parser returns `null` and the pose simply gets no posture suggestion, with no exception on the worker. *Test in Task 1.*
2. **Mixed-sex group whose members already carry a group tag.** No member gets that tag suggested, and no Gender suggestion reaches the group. *Test in Task 8.*
3. **A library where nobody has any tag (cold start).** Posture, Gender and word candidates still appear. Similarity and correlation produce nothing and do not throw on empty training data. *Test in Task 8.*
4. **CJK or emoji names, very long paths, names made only of digits.** The tokenizer neither crashes nor emits digit or one-character tokens, and CJK words are segmented through the dictionary. *Test in Task 6.*
5. **Tags changing while a suggestion pass runs.** The stale result is discarded by generation number, so an accepted tag is not suggested again. *Test in Task 8.*

---

### Task 1: Pose data parser + header sex

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/PoseData.cs`
- Modify: `src/PoseBrowser/Model/PoseFileHeader.cs` (`Info.Sex`, read instead of discarding the 2nd Int32; keep `Version`)
- Test: `tests/PoseBrowser.Tests/PoseDataTests.cs`

**Interfaces:**
- Produces:
  - `PoseFileHeader.Info.Version : int`, `.Sex : int` (0 = male, 1 = female, as in Studio).
  - `struct ChangeAmountData { V3 Pos, Rot, Scale; }`
  - `sealed class PoseData { int Group, Category, No; float NormalizedTime; bool EnableIK, EnableFK; bool[] ActiveIK /*5*/, ActiveFK /*7*/; Dictionary<int,ChangeAmountData> IK, FK; }`
  - `static PoseData? PoseData.TryRead(Stream s, int version)`: the stream is positioned right after the name string.
  - `static PoseData? PoseData.TryReadFile(string path, out PoseFileHeader.Info header)`.
  - `struct V3 { float X, Y, Z; }` in `Model/Suggest/MathTypes.cs` (Task 4 extends this file).

- [ ] **Step 1: Write failing tests**
  - Build the byte layout with a `BinaryWriter` helper `WritePose(version, sex, name, …)`:
    - `【pose】`, version, sex, name;
    - then group, category, no, (normalizedTime if version ≥ 101), enableIK, 5 bools, IK count + (key, 9 floats)*, enableFK, 7 bools, FK count + entries, 4 bools.
  - `Reads_v101_full`: all fields round-trip. `FK[3].Rot == (10,20,30)`, `header.Sex == 1`.
  - `Reads_v100_without_normalizedTime`: `NormalizedTime == 0`, the rest correct.
  - `Truncated_returns_null`: cut the bytes in the middle of the FK list → `null`, no throw.
  - `Png_prefixed_file`: an 8-byte PNG signature plus a minimal IHDR/IEND chunk before the data → parses. Reuse the PNG helper from `LibraryIndexTests` if one exists.
- [ ] **Step 2:** `dotnet test tests/PoseBrowser.Tests -c Release --filter PoseDataTests` → fails to compile / FAIL.
- [ ] **Step 3:** Implement the parser.
  - Mirror `PauseCtrl.FileInfo.Load` exactly (spec §6.1).
  - Catch `EndOfStreamException`, `IOException` and `ArgumentException` → `null`.
- [ ] **Step 4:** The same command → PASS. The full suite stays green.
- [ ] **Step 5:** Commit `feat(suggest): engine-free pose data parser`.

### Task 2: Index cache carries sex, anim id and features

**Files:**
- Modify: `src/PoseBrowser/Model/LibraryIndex.cs` (`PoseEntry` fields, `ReadEntry`, `LoadCache`/`SaveCache`, `CacheVersion = 2`)
- Test: `tests/PoseBrowser.Tests/LibraryIndexTests.cs` (add)

**Interfaces:**
- Consumes: `PoseData.TryReadFile`, `PoseFeatures.Compute` (Task 4).
  - Until Task 4 lands, use a delegate `LibraryIndex.FeatureExtractor : Func<PoseData,int,PoseFeatures?>?`. It is static and settable, and null means no features.
- Produces on `PoseEntry`:
  - `int Sex = -1`
  - `int AnimGroup = -1, AnimCategory, AnimNo`
  - `PoseFeatures? Features`

  The `PoseFeatures` class is defined in Task 4. Create it here as an empty sealed class with `float[] Values` and `float[] Fingerprint` (both may be empty) and `Serialize(BinaryWriter)`/`Deserialize(BinaryReader)`, so the cache format is fixed now.

- [ ] **Step 1: Failing tests**
  - `Cache_v1_is_discarded_and_rescanned`: a v1 cache file present → every file is read again (`LastScanHeaderReads == n`).
  - `Cache_roundtrips_sex_anim_features`: scan twice; the second scan reads 0 headers and the entries carry the same Sex, Anim and Features values.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement the change.
  - `ReadEntry` calls `PoseData.TryReadFile` once; the header parse is folded into it.
  - Features are computed when `FeatureExtractor != null`.
  - Cache layout: write a bool "has features", then `Features.Serialize`.
- [ ] **Step 4:** Run → PASS, full suite green.
- [ ] **Step 5:** Commit `feat(suggest): pose index caches sex, base animation and features`.

### Task 3: Reference skeleton dump (in-game session 1)

**Files:**
- Create: `src/PoseBrowser/Integration/SkeletonDumpProbe.cs`
  - HS2/AI builds only; guard with `#if !KKS` or the existing game defines.
  - Active only when config `Pose Browser Next / Debug: skeleton dump` is true (default false).
  - Hotkey Ctrl+Shift+P: dumps the selected Studio character.
- Create (output, committed): `src/PoseBrowser/Model/Suggest/Data/skeleton_hs2_female.tsv`, `skeleton_hs2_male.tsv`, `anim_names_hs2.tsv`
- Modify: `targets/HS2/PoseBrowser/*.csproj` and the AI csproj: embed `Model/Suggest/Data/*.tsv` as resources.
- Modify: `tests/PoseBrowser.Tests/PoseBrowser.Tests.csproj`: copy `Data/*.tsv` to the output directory.

**Interfaces:**
- Produces the TSV formats that Task 4 parses.

  `skeleton_*.tsv` has one row per FK bone and per IK target:

  ```
  kind(fk|ik) \t key(int, the dicFK/dicIK key) \t name \t parentKey(int, -1 root) \t restLocalPos x y z \t restLocalRot x y z w
  ```

  - Rest values are taken with the character in T-pose: FK on, all FK rotations zero.
  - `restLocalPos` is relative to the parent row's bone.
  - The root is `cf_J_Root`, or its equivalent body root, at the origin.

  `anim_names_hs2.tsv` has one row per base animation: `group \t category \t no \t name`, read from `Info.Instance.dicAnimeLoadInfo`.

- [ ] **Step 1:** Implement the probe. It finds the key→bone mapping from the Studio `OCIChar` FK/IK lists and walks parents up to the nearest bone that is itself in the table. Write the TSV files to `BepInEx/config/com.hs2.sandbox/pb_dump/`.
- [ ] **Step 2:** Build HS2 → 0 errors.
- [ ] **Step 3 (user, in-game):**
  1. Back up the data.
  2. Install the DLL and enable the dump option.
  3. Load a default female and press Ctrl+Shift+P.
  4. Load a default male and press Ctrl+Shift+P.
  5. Close the game.
- [ ] **Step 4:** Copy the dumps into `Model/Suggest/Data/` and sanity-check them:
  - FK and IK keys line up with the keys found in ≥ 95 % of library files;
  - the hip-to-foot distance is ≈ 0.85–1.0 m in game units.

  Disable the option by default.
- [ ] **Step 5:** Commit `feat(suggest): HS2 reference skeleton + base animation names`. Ruling for the KKS skeleton: no dump; posture recognition is off on KKS (spec §6.2, builder's call).

### Task 4: Kinematics, features and fingerprint

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/MathTypes.cs` (`V3`, `Q`: `FromEuler(V3 deg)` in Unity ZXY order, `*`, `Rotate(V3)`)
- Create: `src/PoseBrowser/Model/Suggest/Skeleton.cs`
- Create: `src/PoseBrowser/Model/Suggest/PoseFeatures.cs`
- Test: `tests/PoseBrowser.Tests/KinematicsTests.cs`

**Interfaces:**
- `static Skeleton Skeleton.Parse(string tsv)`.
- `static Skeleton? Skeleton.ForSex(int sex)`. It loads the embedded resource, falls back to the file next to the test DLL, and is cached.
- `Dictionary<string,V3> Skeleton.Solve(PoseData d)`. World positions per bone name. The root is at the origin, yaw is removed (facing +Z), and Y is up.
  - FK path: rest local rot × `Q.FromEuler(FK[key].Rot)` down the chain. Studio FK `changeAmount.rot` replaces the local rotation, so verify against the dump; the rest rotation is in the TSV.
  - IK path, when `EnableIK` and the hip, knee and foot targets are present: use the IK target positions for the hip and feet directly.
- `sealed class PoseFeatures { float[] Values; float[] Fingerprint; }` with named indices:
  - `HipHeight` (hip Y minus min(foot Y, knee Y), in m)
  - `TrunkTilt` (deg between the pelvis→neck vector and +Y)
  - `KneeFloorL/R` (knee Y minus min foot Y)
  - `KneeBendL/R`, `HipBendL/R` (deg)
  - `HeadBelowHip` (bool as 0/1)
- `Fingerprint`: unit direction vectors in the yaw-normalised frame for 12 bones:
  - upper arm, forearm, thigh and shin, each left and right (8);
  - spine, neck, head (3);
  - pelvis-forward (1).

  That gives 36 floats.
- `static PoseFeatures? PoseFeatures.Compute(PoseData d, int sex)`. Returns `null` when there is no skeleton or neither FK nor IK is usable.

- [ ] **Step 1: Failing tests** (using the real skeleton TSV from Task 3)
  - `Rest_pose_is_standing`:
    - `HipHeight` is 0.8–1.05;
    - `TrunkTilt` < 10;
    - `KneeBend` < 10.
  - `Euler_order_matches_unity`: `Q.FromEuler((90,0,0)).Rotate((0,0,1)) ≈ (0,-1,0)`, and `Q.FromEuler((0,90,0)).Rotate((0,0,1)) ≈ (1,0,0)`.
  - `Synthetic_sit`: thighs rotated 90° forward and shins −90° → `HipHeight` < 0.6 and `KneeBend` ≈ 90 ± 10.
  - `Synthetic_lying`: root pitched 90° → `TrunkTilt` > 70.
  - `Fingerprint_is_yaw_invariant`: the same pose with root yaw 0 and 120 → fingerprint distance < 1e-3.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement. Wire `LibraryIndex.FeatureExtractor = PoseFeatures.Compute` in the controller constructor.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5:** Commit `feat(suggest): reference-skeleton kinematics, posture features, fingerprint`.

### Task 5: Posture/gender recognizers + calibration tool

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/Recognizers.cs`
- Create: `scripts/TagCalibration/TagCalibration.csproj` (net472 console, links `../../src/PoseBrowser/Model/**`) and `Program.cs`
- Test: `tests/PoseBrowser.Tests/RecognizerTests.cs`

**Interfaces:**
- `readonly struct Scored { string Tag; float Score /*0..1*/; string Reason; }`
- `static class Recognizers`:
  - `IEnumerable<Scored> Posture(PoseFeatures? f, string? animName)`. Multiple tags are allowed; reasons are short English strings, e.g. "hip low", "base animation: sit".
  - `Scored? Gender(int sex)`. Gives `Male`/`Female`, score 1, reason "saved as female".
  - `PostureThresholds Thresholds` (public, set from the calibration results; defaults are written into the code).
- `static AnimNames AnimNames.Load()`: maps (group, category, no) to a name, then through the dictionary from Task 6 to posture tags. Until Task 6 exists, use a keyword table inside `Recognizers`; Task 6 moves it into the dictionary.

**Calibration tool**
- Run: `dotnet run --project scripts/TagCalibration -- "D:/Honey Select/UserData/studio/pose" "D:/Honey Select/BepInEx/config/com.hs2.sandbox"`.
- Reads `pose_tags.tsv` (`rel \t fav \t tags(space- or comma-separated; check the PoseTagDatabase format) \t ticks`) and `pose_groups.tsv` (`group \t id \t ? \t tags \t members (tab-separated rel paths)`; confirm both against `PoseTagDatabase`/`PoseGroupDatabase`).
- Builds effective tags.
- Population: only poses that have any effective posture tag.
- Prints per posture tag: TP, FP, FN, precision and recall at the current thresholds.
- Prints gender agreement: header sex vs. the `Male`/`Female` tag on the ~481 tagged poses.
- Option `--sweep` grid-searches the thresholds so that precision ≥ 0.90 at maximal recall per tag.

**Steps**
- [ ] **Step 1: Failing tests**
  - `Standing_features_give_Standing_only`
  - `Sit_features_give_Sitting`
  - `Kneel_features_give_Kneeling` (`KneeFloor` < 0.08 and `HipHeight` 0.3–0.7)
  - `Borderline_gives_two_postures`
  - `Null_features_with_sit_anim_gives_Sitting_from_anim`
  - `Gender_maps_sex`
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement the recognizers and the tool.
- [ ] **Step 4:** Tests PASS.
- [ ] **Step 5:** Run the calibration and `--sweep`, then put the swept thresholds into the defaults.
  - Record the report in the ledger: per-tag precision/recall and gender agreement %.
  - `Leaning`/`Hanging` are only added if they reach ≥ 0.90 precision at ≥ 0.3 recall; otherwise they are dropped (spec §10).
  - Set `Recognizers.GenderPreselect = agreement >= 0.90`.
- [ ] **Step 6:** Commit `feat(suggest): posture/gender recognizers calibrated on user library`.

### Task 6: Tokenizer, dictionary, word candidates

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/Data/dictionary.tsv` (embedded)
  - Rows: `term \t tag-or-empty \t category-or-empty \t display-en`.
  - A few hundred terms. Japanese (kana and kanji), simplified and traditional Chinese, and English synonyms.
  - Cover all seed tags in `TagCategories.Seed`, plus common pose-pack vocabulary (yoga, dance, fight, couple, hug, kiss, bed, chair, sofa, wall, floor …).
- Create: `src/PoseBrowser/Model/Suggest/Words.cs`
- Test: `tests/PoseBrowser.Tests/WordsTests.cs`

**Interfaces:**
- `static Dictionary Dictionary.Load()`, `Dictionary.Parse(string)`.
  - `bool TryTag(string term, out string tag)`
  - `string? DisplayEn(string term)`
  - `IEnumerable<string> SegmentCjk(string s)`: greedy longest match against dictionary terms; unmatched CJK runs are kept whole.
- `static IEnumerable<string> Words.Tokenize(string relPath, string name)`
  - Split on `/ \ _ - . space ( ) [ ]` and CamelCase; lower-case.
  - Drop digits-only tokens and tokens shorter than 2 (ASCII) or 1 (CJK).
  - Drop stopwords (`pose, poses, new, copy, final, test, v, ver, png, dat, f, m` + numbers).
  - Segment CJK.
- `static ISet<string> Words.PackNames(IEnumerable<string> relPaths)`. A token counts as a pack name when:
  - it occurs in ≥ 90 % of the files of exactly one top-level folder;
  - it occurs in < 2 % of the files elsewhere;
  - the folder has ≥ 10 files.
- `sealed class WordCandidate { string Word; string SuggestedTag; string? Category; int[] PoseIndices; bool Translated; }`
- `static List<WordCandidate> Words.Candidates(IReadOnlyList<(string rel,string name)> poses, Dictionary dict, Func<string,string?> translate, ISet<string> existingTags)`
  - Known words map to their tag.
  - Unknown words occurring in ≥ 8 poses and not a pack name become a new-tag candidate. `SuggestedTag` is the title-cased English word, or the translation if the word is CJK; `Translated = true` in that case.

**Steps**
- [ ] **Step 1: Failing tests**
  - `Tokenize_splits_camel_and_separators`: `"Yoga/WarriorPose_02.png"` → `yoga, warrior`.
  - `Tokenize_drops_digits_and_single_chars`.
  - `Cjk_segmented_by_dictionary`: `"座る_ポーズ01"` → contains `座る`, and `TryTag("座る") == Sitting`.
  - `Chinese_sit_maps`: `坐` → `Sitting`, `沙发` → `Sofa`.
  - `Long_path_and_emoji_do_not_throw`.
  - `PackName_detected`: 20 files under `ABCPack/` all containing `abc` → `abc` is in `PackNames`.
  - `Unknown_frequent_word_becomes_candidate` (≥ 8) and `Rare_word_does_not` (7).
  - `Translated_candidate_flagged`.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement. Move the anim-name keyword table from Task 5 into the dictionary.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5:** Commit `feat(suggest): tokenizer, JA/ZH dictionary, word tag candidates`.

### Task 7: Similarity (kNN) + word→tag correlation

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/Similarity.cs`
- Test: `tests/PoseBrowser.Tests/SimilarityTests.cs`

**Interfaces:**
- `static IEnumerable<Scored> Similarity.Knn(float[] fp, IReadOnlyList<(float[] fp, string[] tags)> labelled, int k = 9)`
  - Euclidean distance.
  - A tag is suggested when ≥ 5 of the k neighbours carry it and the nearest of those is within distance 0.8.
  - Score = share × (1 − dmin/0.8 × 0.5).
  - Reason: `"like {n} poses tagged {tag}"`.
  - Empty `labelled` → empty result.
- `static Dictionary<string, List<(string tag, float share)>> Similarity.WordCorrelation(IReadOnlyList<(string[] words, string[] tags)> labelled, int minCount = 6, float minShare = 0.7f)`
- Performance: brute force over ≤ 10k × 36 floats is acceptable on the worker. Test 10k × 10k is not needed; the pass only queries unlabelled-or-incomplete poses.

**Steps**
- [ ] **Step 1: Failing tests**
  - `Knn_suggests_majority_tag`
  - `Knn_far_neighbours_ignored`
  - `Knn_empty_training_returns_nothing`
  - `Correlation_requires_min_count_and_share`
  - `Perf_3500_labelled_x_6500_queries_under_3s` (`Stopwatch`; worker budget)
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5:** Commit `feat(suggest): fingerprint kNN and word correlation`.

### Task 8: Suggestion engine (merge, groups, rejections, background pass)

**Files:**
- Create: `src/PoseBrowser/Model/Suggest/SuggestionEngine.cs`
- Create: `src/PoseBrowser/Model/Suggest/SuggestionStore.cs` (rejections file `pose_tag_suggest.tsv` in the config dir: header `HS2SANDBOX_POSE_SUGGEST\t1`, rows `p|g \t relPath-or-groupId \t tag`)
- Modify: `scripts/backup-pb-data.ps1` (already covers the config dir; verify the new file is included and add it if not)
- Test: `tests/PoseBrowser.Tests/SuggestionEngineTests.cs`

**Interfaces:**
- Input snapshot (built on the main thread, immutable):

  ```csharp
  sealed class SuggestInput {
      List<PoseIn> Poses;   // PoseIn { int Index; string Rel, Name; int Sex; string? GroupId; PoseFeatures? F; string? AnimName; string[] OwnTags; }
      List<GroupIn> Groups; // GroupIn { string Id; string Name; int[] Members; string[] Tags; }
      Func<string,string?> Translate;
      int Generation;
  }
  ```

- Output:
  - `sealed class Suggestion { Target T /*Pose|Group*/; int PoseIndex; string? GroupId; string Tag; float Score; string[] Reasons; bool IsNewTag; string? NewTagCategory; bool Preselected; }`
  - `sealed class SuggestionSet { int Generation; List<Suggestion> All; IReadOnlyList<TagBucket> ByTag; }`
  - `TagBucket { string Tag; bool IsNewTag; List<Suggestion> Items /*score desc*/; }`
- `static SuggestionSet SuggestionEngine.Run(SuggestInput input, SuggestionStore rejected, float minScore = 0.55f)`
- Rules (spec §4.4/4.5):
  - effective tags = own ∪ group tags;
  - skip a tag that is effective or rejected;
  - per (target, tag) score = 1 − Π(1 − sᵢ) over the sources, keeping the top 3 reasons;
  - group target: a tag is suggested to the group when ≥ ⌈members/2⌉ members got it, or when a word or similarity source fires on the group name;
  - **Gender never goes to a group**;
  - member suggestions that the group target covers are dropped;
  - `Preselected = Score ≥ 0.75`, and for Gender `Recognizers.GenderPreselect`.
- `SuggestionStore`: `Load(path)`, `Save()` (unique tmp + rename, like `LibraryIndex`), `Reject(Target,string key,string tag)`, `IsRejected(...)`, `Clear()`, `RemapPose(oldRel,newRel)`, `RemapFolder(old,new)`.
- `SuggestionRunner` in the same file:
  - `Request(SuggestInput)` starts `Task.Run`;
  - `Poll() → SuggestionSet?` returns the newest finished set only if its `Generation ==` the latest requested generation;
  - `Busy`.

**Steps**
- [ ] **Step 1: Failing tests**
  - `Cold_start_suggests_posture_gender_and_words` (no tags anywhere).
  - `Effective_group_tag_not_suggested_to_member` (group has `Hug`, member features look like hugging via kNN → no `Hug` on the member).
  - `Majority_member_tag_lifts_to_group`.
  - `Gender_never_on_group`, including a mixed-sex group.
  - `Rejected_pair_not_suggested_again`.
  - `Store_roundtrip_and_remap_folder`.
  - `Stale_generation_discarded`: request gen 1, then gen 2; poll returns only gen 2.
  - `Multiple_postures_allowed`.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5:** Commit `feat(suggest): suggestion engine with group rules, rejections, background runner`.

### Task 9: Controller wiring + translation

**Files:**
- Create: `src/PoseBrowser/Ui/Controller/PoseBrowserController.Suggest.cs`
- Create: `src/PoseBrowser/Model/Suggest/TranslationCache.cs` (engine-free; file `pose_name_translations.tsv`: `source \t translated`)
- Modify:
  - `src/PoseBrowser/Ui/Controller/PoseBrowserController.cs`: the `Update` loop polls the runner; requests after scan adoption and after a 2 s debounce on tag/group changes; `FacetItem.NameLower` also contains the translated name.
  - `src/PoseBrowser/PoseBrowserNextConfig.cs`: entries `Suggestions / Enabled` (true), `Suggestions / Min score` (0.55, range 0.3–0.9), `Translation / Translate CJK names (XUnity AutoTranslator)` (true), `Translation / Show translated names` (true).
  - `src/PoseBrowser/Ui/GalleryView.cs`, `Inspector.cs` and `FilterColumn.cs` (folder tree): display names through `C.DisplayNameOf(item)` / `C.DisplayFolderName(seg)`. The original name appears in the tile tooltip and as a second line in the inspector when it differs.
- Test: `tests/PoseBrowser.Tests/TranslationCacheTests.cs`

**Interfaces:**
- Controller:
  - `SuggestionSet? Suggestions`
  - `IEnumerable<Suggestion> SuggestionsFor(int poseIndex)`
  - `IEnumerable<Suggestion> SuggestionsForGroup(string id)`
  - `void AcceptSuggestions(IEnumerable<Suggestion> accept, IEnumerable<Suggestion> rejectRest)`. This writes through `SetTag`/`SetGroupTag`. A new tag gets `Categories.Assign(tag, category)` (use the existing category API; check `TagCategories` for the setter name), followed by `RebuildFacets` and `SaveCategories`.
  - `void RejectSuggestion(Suggestion s)`
  - `void ResetRejections()`
  - `string DisplayNameOf(PoseGridItem it)`
  - `string DisplayFolderName(string folder)`
- `TranslationCache`:
  - `Load(path)`, `TryGet(string src, out string tr)`, `Put(src, tr)`, `SaveIfDirty()`;
  - `static bool HasCjk(string s)`, covering U+3040–30FF, U+3400–9FFF and U+F900–FAFF.
- Translation flow:
  1. Check `TranslationCache` first.
  2. Otherwise call `StudioAutoTranslation.Resolve(src)`, but only when the setting is on and `HasCjk`.
  3. On `StudioAutoTranslation.TranslationsUpdated`, copy results into the cache and bump `ViewVersion`.
  4. Prefetch only the names of visible tiles and folder-tree nodes, at most 20 new requests per second.

**Steps**
- [ ] **Step 1: Failing tests**
  - `HasCjk_detects_ranges`
  - `Cache_roundtrip_with_tabs_and_newlines_escaped`
  - `Missing_file_is_empty_cache`
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement `TranslationCache` and run → PASS.
- [ ] **Step 4:** Implement the controller partial, config and display names. Build HS2/KKS/AI → 0 errors. Full test suite green.
- [ ] **Step 5:** Commit `feat(suggest): controller wiring, CJK name translation with cache`.

### Task 10: Review view (tag by tag)

**Files:**
- Create: `src/PoseBrowser/Ui/SuggestionReviewView.cs`
- Modify:
  - `src/PoseBrowser/Ui/PoseBrowserNextWindow.cs`: a mode flag `ReviewMode`; while it is on, the centre column draws the review view instead of `_gallery`.
  - `src/PoseBrowser/Ui/FilterColumn.cs`: a "Suggestions (n)" button at the top of the tag section, using icon `sparkles` if it is in the atlas, else `tag`; it toggles `ReviewMode`.

**Behaviour (spec §7.1)**
- Header row: the tag name, `[New]` badge for new tags, and the count.
  - Primary button `Apply (k)`.
  - `‹ ›` arrows plus a dropdown listing all buckets, each shown as "Tag (n)", new ones marked.
- Bucket scope: suggestions whose pose or group is in the current filter result (`C.Result.Matches`). Group targets show as group cards.
- Grid: reuse the `JustifiedRows` layout and `ThumbnailCache`, like `GalleryView`.
  - Each tile shows a check overlay: ✓ for selected, ✗ dimmed for deselected.
  - Click toggles the tile. Hovering shows a tooltip with the reasons.
  - Initial selection = `Preselected`.
- Apply = `C.AcceptSuggestions(selected, deselected)`, then advance to the next bucket.
- New tag: Apply opens `Dialogs.Prompt`-style fields for the editable tag name and a category dropdown, before accepting.
- Control IDs must stay stable: no IDs depending on state (review #3/#11 lessons).
- No allocations per frame: cache the bucket tile list per `(Generation, bucketIndex, ViewVersion)`.

**Steps**
- [ ] **Step 1:** Implement.
- [ ] **Step 2:** Build HS2/KKS/AI → 0 errors. Tests green.
- [ ] **Step 3:** Commit `feat(suggest): tag-by-tag review view`.

### Task 11: Inspector chips + settings

**Files:**
- Modify: `src/PoseBrowser/Ui/Inspector.cs`
  - Below `TagEditor` for a single pose (around line 183) and for a single group (around line 290), add a "SUGGESTED" section.
  - Chips show `tag +`, the reasons as tooltip, and a small `×` icon that rejects.
  - Multi-selection (around line 227): show tags that are suggested for more than half of the selection; `+` adds them to the ones it is suggested for.
- Modify: the settings dialog in `Dialogs.Views.cs` or wherever the options page lives.
  - Toggles and the slider bound to the Task 9 config entries.
  - Button "Reset rejected suggestions" behind a confirm dialog.

**Steps**
- [ ] **Step 1:** Implement.
- [ ] **Step 2:** Build HS2/KKS/AI → 0 errors. Tests green.
- [ ] **Step 3:** Commit `feat(suggest): inspector suggestion chips and settings`.

### Task 12: Final review, install, in-game test round (session 2)

- [ ] **Step 1:** Run the whole-branch review (requesting-code-review) and fix what it finds.
- [ ] **Step 2:** Run `scripts/backup-pb-data.ps1` and check the file counts.
  - Back up the installed DLL to `_backup/HS2Sandbox.PoseBrowser.dll.pre-suggest-2026-12-01`.
  - Install the HS2 Release DLL and `cmp` it against the build output.
- [ ] **Step 3 (user):** Test round:
  - first scan time, compared with before;
  - the review view on a subfolder;
  - accepting and rejecting;
  - inspector chips;
  - a group card;
  - CJK folder names shown in English;
  - frame time while scrolling, unchanged.
- [ ] **Step 4:** Record the results and rulings in the ledger. Commit.
