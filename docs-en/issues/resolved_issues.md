[한국어](../../docs/issues/resolved_issues.md) · [English](../../docs-en/issues/resolved_issues.md) · [日本語](../../docs-ja/issues/resolved_issues.md) · [简体中文](../../docs-zh-CN/issues/resolved_issues.md)

> This is a translation of the Korean document.

# BMS Editor - Resolved Issues

This document archives **resolved tasks**, how they were fixed, and **per-commit fix logs** moved out of [known_issues.md](known_issues.md).
Remaining tasks and items awaiting confirmation live in [known_issues.md](known_issues.md).

> ✅ **Resolved Major Tasks**
> * **A. Conditional blocks (`#RANDOM`/`#IF`/`#SWITCH`)**: Tracks `BranchId` and original line order to save each branch separately. (The 2026-09-22 review found cases where line ordering mixed → [known_issues A](known_issues.md#-a-conditional-block-save-order-resolved-2026-11-23))
> * **B. Keysound mixing playback**: Pre-decodes WAV (8/16/24/32-bit PCM, IEEE Float, Extensible) & OGG (`WavDecoder`) and mixes polyphonically via `KeySoundPlayer` (`waveOut`), supporting chords and rapid hits. Latency resolved to 0.9ms in [L](#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09).
> * **D. Reducing rendering allocations**: Caches measure/lane labels (`FormattedText`), `Notes` arrays, and single-pass `NoteStats`. Viewport culling was attempted and **reverted due to rendering integrity bugs** (`10e1937`) → [known_issues D](known_issues.md#-d-rendering-cost-mostly-resolved).
> * **F. 🎛️ Control Panel**: Keeps 📊 Stats read-only and adds an interactive toolbox sharing the exact same counts to the toolbar → [F](#-f-control-panel-finding-notes-by-keysounds-from-statistics)
> * **v0.1.4 Game Profiles & Automatic Hold Pairing**: Reads hold/gate/fairy pairs from JSON profile rules, renders bodies on the grid, and lints pairs on every edit ([spec](../specifications/hold_pairing_spec.md)).
> * **G. Safeguards (S-1–S-5, S-7)**: Emergency save without crashing on unhandled UI exceptions, 2-minute autosave & crash recovery, 10-version save history, `%LocalAppData%` error logs, and confirmation prompts on large batch actions → [G](#-g-safeguards)
> * **H. 2026-09-28 Inspection**: 7 fixes including stale audio on back-to-back folder opens, late-song clicks past measure count, `#PLAYER 4`/`#RANK 4` truncation, song-folder profile misdetection, and `null` profile lists preventing launch → [H](#-h-issues-found-and-fixed-in-the-2026-09-28-inspection)
> * **I. 2026-10-01 Inspection Small Fixes**: 10 fixes including giant measure numbers blocking load, Turkish culture key casing, search measure range & hidden filter, duplicated timeline length formula, and menu access keys → [I](#-i-small-issues-found-and-fixed-in-the-2026-10-01-inspection)
> * **J. 2026-10-16 Urgent Playback & Editing Safety Patch**: Stop-click note pollution (P-1), missing playback stop on open (S-8), lingering keysound tails on stop (S-9), Space at song end returning to 0s (P-8), and thread-safe static render brushes → [J](#-j-urgent-playback--editing-safety-patch)
> * **K. 2026-11-07 Usability, Playback Stability & Build Fixes**: Grid scrub offset, leftover OGG cleanup, G/D shortcuts, Space focus independence, keysound cache clearing, 0 `MSB3277` warnings → [K](#-k-usability-playback-stability--build-improvements-2026-11-07)
> * **L. 2026-11-09 Full Frame-Drop & Playback Bottleneck Audit**: Dedicated playback cursor layer, grid/note culling, sample-accurate keysound scheduling (latency 37.4ms → 0.9ms), soft limiter → [L](#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09)
> * **M. 2026-11 `rhythm bms editer` Rebranding, App Icon & Full Audit Fixes**: Brand refresh, multi-size high-res icon, `#SWITCH`/`#CASE` branch isolation fix, missing keysound ⚠️ badge, BGM/keysound sliders, drag & drop & folder memory → [M](#-m-rhythm-bms-editer-rebranding-app-icon-redesign--full-audit-bug-fixes-2026-11)
> * **N. 2026-11-14 Full File Audit & Bottleneck Fixes**: Double-CR line ending normalization, single hold recompute on open, O(N²)→O(N) hold pairing, deduplicated keysound decode tasks, render-index marquee selection, `DocumentNotice` open warnings, timeline upper-bound guard → [N](#-n-full-file-audit--bottleneck-improvements-2026-11-14)
> * **O. 2026-11-14 Full Codebase Refactoring, Bottleneck Removal & Undo/Redo**: 3-way `NoteGridControl` split, `WinMmNative` & `ToolWindowInputHelper` unification, 100-step Undo/Redo (memory sharing & disabled while playing) → [O](#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14)
> * **P. 2026-11-24 Full File Audit, Update Resilience & v0.1.7 Release**: Post-BPM-change playback crash, `waveOut` error auto-recovery, WebView2 `ScrollViewer` clipping (25-2) & COM resilience, `PlaceNote`/`RemoveNote` bucket lookup, `BmsWavItem.IsMissing` caching, folder name in window title (S-13), missing-audio notice (P-7), PUMP IT UP RISE 5-key fix (**539** tests passing) → [P](#-p-full-file-audit-update-resilience--v017-release-2026-11-24)
> * **Q. 2026-11-25 Full File Audit, Update Resilience & v0.1.8 Release**: Folder drop dirty confirmation (lost work), `Ctrl+O` companion media sync, per-sample BGM volume (fixing keysound volume bleed), <1/1920 close-note preservation on save, keysound subfolder search depth cap (**547** tests passing) → [Q](#-q-full-file-audit-update-resilience--v018-release-2026-11-25)
> * **R. 2026-11-23 Separate-Branch Audit (merged to main 2026-11-25)**: Conditional block save order, `.wav`→`.ogg` keysound fallback, GitHub Actions CI & tag release automation, `CHANGELOG.md` → [R](#-r-2026-11-23-separate-branch-audit-conditional-block-save-order-keysounds-extension-fallback-ci-merged-to-main-2026-11-25)
> * **S. 2026-11-26 Full File Audit, Update Resilience & v0.1.9 Release**: Per-file exception resilience in keysound indexing, `#BMSEDITER_OFFSET` finite validation, `ChartTimeline` inverse numerical stability (**557** tests passing) → [S](#-s-full-file-audit-update-resilience--v019-release-2026-11-26)
> * **T. 2026-11-27 Full File Audit, Feature Improvements & v0.2.0 Release**: Charts longer than audio (P-6), unregistered keysound grid markers (S-12), `#RANDOM` branch playback filtering (P-12) (**561** tests passing) → [T](#-t-full-file-audit-feature-improvements--v020-release-2026-11-27)

---

## 🔧 A. Conditional Block Support

* **Initial Problem**: Note lines inside `#RANDOM`/`#IF`/`#SWITCH` conditional blocks were parsed as ordinary notes, collapsing onto a single line or migrating into the header section on save.
* **Initial Fix (`7ec07f1`)**: Tracked `BranchId` and original line order on `BmsNote` and `BmsRawLine`, writing lines per branch in `BmsWriter`.
* **Remaining Issue**: The 2026-09-22 inspection found cases where save order still mixed depending on line layout → [known_issues A](known_issues.md#-a-conditional-block-save-order-resolved-2026-11-23).

---

## 🔊 B. Multi-Channel Keysound Mixing Playback

* **Previous Problem**: Using Win32 `PlaySound(SND_ASYNC)` allowed only a single channel, cutting off prior notes on chords or fast streams and preventing audio review.
* **Solution**:
  - `WavDecoder` pre-decodes WAV (8/16/24/32-bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`) and OGG files in the background to 44100Hz 16-bit Stereo PCM and caches them in memory.
  - `KeySoundPlayer` drives Win32 `waveOut` native headers (`WAVEHDR`) directly as a streaming mixer with saturation clamping, supporting full polyphonic playback.

---

## 🎛 F. Control Panel: Finding Notes by Keysounds from Statistics

Previously added to the Stats window and **removed**; re-implemented cleanly as a separate **🎛️ Control Panel** window (`ControlPanelViewModel` · `ControlPanelWindow`).

### Why It Previously Failed

Three failed attempts, each for a different reason:

| Attempt | What Went Wrong |
|---------|----------------|
| 1 | Bound commands via `{Binding $parent[ItemsControl].((vm:NoteStatsViewModel)DataContext).…}`, which **silently failed** under compiled bindings (`Command` became null; built and ran without exceptions) |
| 2 | Button styles (`Background`·`BorderBrush`) were **hidden by Fluent theme's Button template**, leaving buttons invisible as clickable controls |
| 3 | Switching to `ListBox` worked, but off-screen notes gave no visual cue when selected; adding scroll and status messages pushed Stats beyond its read-only scope |

### What Changed This Time

| Previous Trap | New Approach |
|---------------|--------------|
| Ancestor-binding commands inside list items | **Zero commands inside list items.** Rows bind only `SelectedItem` (`SelectedLaneStat`·`SelectedWavStat`); all buttons sit **outside** the list so `DataContext` binds directly to the window VM |
| Buttons masked by theme template | No buttons inside items to mask; selected rows highlight in the same blue (`#3B6FD4`) as Search and Palette |
| No feedback when selected notes are off-screen | Emits `NoteSelectionSource.Search` to **scroll the grid to the notes** (`ScrollToRatioRequested`) and prints a one-line result (`StatusMessage`) at the bottom |
| Broken UI wiring invisible to VM tests | Added `WindowSmokeTests` opening the real window to **verify all 6 action buttons have non-null `Command`s** |

Role split with Search: **"act right from 'how many of this ID exist'"** belongs to Control Panel, while **"combine conditions"** (measure range, note type, multiple lanes) remains with Search. Control Panel actions always target **one selected row**.

> 📊 The Statistics window stays **strictly read-only** so checking numbers never risks modifying hundreds of notes,
> and shares the single counting logic in `NoteStatsViewModel` so numbers never diverge.

> (Since Undo did not exist yet at implementation time) Control Panel's **batch delete always asks first** (now also supports `Ctrl+Z` → [O](#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14)).
> (Search's Delete / Batch Replace prompts at ≥20 items — S-5, `aa685e4`.)
> If no confirmation handler exists (`ConfirmAsync` is null), nothing is deleted.

> The top lane-selection box in the panel remains open for redesign → [known_issues 💤](known_issues.md#-consider-later-top-lane-selection-box-in-panel).

---

## 🛟 G. Safeguards

In `aa685e4`, S-1–S-5 and S-7 from the 2026-09-23 inspection were fixed together ([original notes](#-original-notes-recorded-during-the-inspection)). S-6 (single-click immediate placement) was later solved by Undo/Redo in [O](#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14).

**All files live under `%LocalAppData%\rhythm bms editer\`** (legacy `bms editer` folders migrate automatically), accessible directly via **File → [Open Autosave & Error Log Folder]**.

| Folder | Contents |
|--------|----------|
| `recovery\snapshots\<song>_<file>_<hash>\` | One folder per document: `…_auto.bms` (autosave) and `…_before-save.bms` (pre-overwrite copy). Keeps **10 recent copies** per kind and prunes unused folders after a month; companion `.json` stores original path & encoding |
| `recovery\sessions\` | One file per running instance; removed on clean exit |
| `logs\` | Error logs `error-*.log` (keeps 30 most recent) |

**How It Works**

| Situation | Behavior |
|-----------|----------|
| While editing | **Autosaves every 2 minutes** when dirty (skips writing if unchanged since last autosave) |
| `[Save]` | Archives the pre-overwrite file to save history (song folder `.bak` remains a single copy); skips duplicates identical to previous history entry |
| Unexpected exception (UI thread) | App stays open: stops playback, **emergency-saves in place**, logs error, and asks `[Continue] / [Quit]`. Reports clearly if emergency save fails ([H-7](#-h-issues-found-and-fixed-in-the-2026-09-28-inspection)). `[Quit]` still runs the usual "Save before closing?" prompt if dirty |
| Crash (killed / power loss) | Prompts **"Recover Work"** on next launch: `[Recover]` restores the last autosave as an unsaved (`*`) document at its original path with audio/video re-linked; original file updates only on `[Save]` |
| Crash with no unsaved edits | Cleans up session file silently without prompting |
| Multiple windows | Never mistake another live instance's session for crashed (distinguished by PID + start timestamp) |

**Limitations** remain documented in [known_issues.md — Limits of the Safeguards](known_issues.md#-limits-of-the-safeguards).

### 🧨 Original Notes Recorded During the Inspection

Rows moved verbatim from [🧨 Failure Points in Real-World Use](known_issues.md#-failure-points-in-real-world-use-2026-09-23-inspection) after fixing:

| # | Symptom | Why | How to Verify | Fix |
|:--:|:---|:---|:---|:---|
| S-1 | ✅ **Resolved** — **Single unhandled exception kills the app**, losing all unsaved work | No global `Dispatcher.UIThread.UnhandledException` handler; 11 `async void` handlers leaked exceptions (`FindBestFile`, file dialogs, WebView2) | Open restricted folder or network drive | **Fixed**: `App` catches `Dispatcher.UIThread.UnhandledException`, emergency-saves, and prompts `[Continue] / [Quit]` (`MainWindow.Safety`) |
| S-2 | ✅ **Resolved** — **Crash leaves no log** | `Program.cs` wrote `crash.log` next to exe (failing in Program Files) | Trigger error → check `logs` folder | **Fixed**: `ErrorLog` writes one file per error under `%LocalAppData%\rhythm bms editer\logs` and never throws; `Program.Main` catches background/unobserved task exceptions |
| S-3 | ✅ **Resolved** — **No autosave** | Saves happened only manually | Edit, wait >2m, kill in Task Manager, relaunch | **Fixed**: 2-min autosave when dirty (last 10) + crash recovery prompt → [G](#-g-safeguards) |
| S-4 | ✅ **Resolved** — **Saving twice overwrites `.bak`** | `SafeFileWriter` kept only one `.bak` (none over `Move`) | Save twice and inspect `recovery\snapshots` | **Fixed**: Pre-overwrite copies saved to `recovery\snapshots` (last 10) |
| S-5 | ✅ **Resolved** — **Search `[Delete]` / `[Batch Replace]` runs with no confirmation** | Modified hundreds of notes at once | Search broadly and click Delete | **Fixed**: Prompts with count when ≥20 items (never executes if confirm UI unavailable); Undo also added in [C](known_issues.md#-c-undo--redo-resolved) |
| S-7 | ✅ **Resolved** — 🟡 **Potential crash on exit** | `KeySoundPlayer.Dispose` waited only 300ms before freeing native buffers | Close while keysounds ring | **Fixed**: Waits up to 2s for mixer thread exit and only frees buffers if exited |

---

## 🔎 H. Issues Found and Fixed in the 2026-09-28 Inspection

**7 code-confirmed issues** fixed in `8058cef` (never added to `known_issues`, kept here for history), with 21 new tests (334 → **355**), plus 3 doc fixes below:

| # | Symptom | Why | Fix | Test |
|:--:|:---|:---|:---|:---|
| H-1 | **Back-to-back folder opens attach previous song's audio/video**, with no loading indicator | `LoadOggAsync` attached audio in completion order without checking if another document opened meanwhile | Added `DocumentGeneration` + request IDs; stale loads drop as `OggLoadResult.Superseded`; status bar shows `"⏳ Loading audio…"` | `OggLoadingTests` |
| H-2 | **Clicking late in a chart whose audio outlasts its measures places notes on the last measure's end** | Required measure count used `duration × firstBPM / 240`, undercounting faster BPMs / short `#xxx02` measures | Queries `ChartTimeline` for audio end measure; clicks beyond measure count are ignored | `NoteEditingTests` (3) |
| H-3 | **`#PLAYER 4` · `#RANK 4` downgraded to 3 on open/save** | Combo boxes only listed 0–3 | Added `4 - Battle` and `4 - VeryEasy` | `RoundTripCleanlinessTests` |
| H-4 | **Song folder named after another game misidentified the profile** | `DetectFromPath` checked innermost folder first (`DEFLATE\hwa\Stargazer\` matched `stargazer`) | Checks the immediate song folder last | `GameProfileCatalogTests` |
| H-5 | **One `null` array in `profiles\*.json` prevented app startup** | Validator assumed non-null lists; `Lazy` cached startup `NullReferenceException` | Coerces `null` lists to empty, rejects bad rules cleanly, isolates per-file errors into `LoadErrors` | `GameProfileCatalogTests` |
| H-6 | **Search "Long" filter stayed locked after holds appeared** | `NoteSearchViewModel` did not observe main VM | Derived from `OwnerObservingViewModel` and refreshes lock on hold recompute | `HoldDocumentTests` |
| H-7 | **Error dialog claimed "no unsaved changes" when emergency save failed** | `AutoSave` returned `null` for both clean and failed | Tracks dirty state prior to emergency save and warns user to save manually on failure | `SafetyWindowTests` |

**Doc Fixes Included**

* Fixed 8 GitHub anchor links broken by invisible `U+FE0F` variation selectors on heading emojis (`C. Undo / Redo`, `Consider Later`, `F. Control Panel`).
* Updated [docs-en/README.md](../README.md) from "3 strategies" → 4 detection methods · 5 pairing policies.
* Clarified ⚡ Auto-fit Offset in [beat_sync_workflow.md](../guides/beat_sync_workflow.md#-note-audio-offset-applies-only-to-the-editor-screen) (matches all song onsets against a single-BPM grid, so variable-BPM charts should be measured manually).

---

## 🧹 I. Small Issues Found and Fixed in the 2026-10-01 Inspection

**10 small issues** fixed in `859db1b`, adding 14 tests (355 → **369**; 4 new tests verified failing prior to fix):

| # | Symptom | Why | Fix | Test |
|:--:|:---|:---|:---|:---|
| I-1 | **Single huge measure number blocks opening chart** (`#99999999999911:01`) | `int.Parse` threw overflow | Lines >9999 or outside `int` keep raw text in `PreservedLines` | `BmsRoundTripTests` |
| I-2 | **Turkish culture turned `0i` key into `0İ`** | Culture-sensitive `ToUpper()` | `ToUpperInvariant()` | `BmsRoundTripTests` |
| I-3 | **Search window capped measure range at 999** | Default & max were 999 despite 4-digit parser support | Raised both to 9999 | `HoldDocumentTests` |
| I-4 | **"Hidden" filter unlocked with holds but always matched 0** | Shared lock with "Long" despite no invisible note creator | Added separate `IsHiddenFilterUsable` | `HoldDocumentTests` |
| I-5 | **Timeline length formula copied in 3 places** | Control, window scroll/scrub, and tests diverged | Unified on `TimelineControlBase.ComputeTimelineLength` | `GridLineTests` |
| I-6 | **`.ogv` missing from video file dialog** | Hardcoded duplicate extension lists | Built dialog filter from folder scanner's list | — |
| I-7 | **Save & Close skipped UTF-8 lossy encoding warning** | Warning checked only on manual Save | Shows warning before closing | — |
| I-8 | `Dispose` did not stop playback-speed debounce timer | One of three timers missed | Stopped in `Dispose` | — |
| I-9 | **Menu `File (F)` didn't respond to `Alt+F`** | Avalonia uses `_` mnemonics | `파일(_F)` · `편집(_E)` · `재생(_P)` · `미디어(_M)` | `WindowSmokeTests` |
| I-10 | Case-only duplicate `pathHints` in `muse_dash.json` | Case-insensitive matching | Kept one entry | `GameProfileCatalogTests` |

---

## 🗒️ Per-Commit Fix Log

| Commit | Item | Details |
|--------|------|---------|
| `f86a58c` | — | Accumulated timeline drift from waveform peak bucket truncation (53ms at 2m) |
| `15a867f` | — | BGM, measure lengths, BPM changes, and extra headers lost on save (23/36 lines → 1 line) |
| `e19c25b` | — | Playback cursor using wall clock drifted ahead of actual audio (~12ms + drift) |
| `80c26b6` | — | **"No test project"** — added parser/writer round-trip & grid-line tests |
| `3a026fe` | 10 | New documents saved as `#PLAYER 2` (Couple) |
| `3a026fe` | — | Unified 4 scattered grid-line calculators into `TimelineControlBase.EnumerateGridLines` |
| `3a026fe` | — | Unified tool-window unsubscription into `OwnerObservingViewModel` |
| `6e8fcf8` | **20** | Non-atomic saves → `SafeFileWriter` (write `.tmp`, replace, keep `.bak`) |
| `6e8fcf8` | **8·9·19** | Encoding detection: single byte read, BOM → strict UTF-8 → CP932/CP949 using `#WAV` disk existence; preserved on save |
| `6e8fcf8` | **11·1** | 3-digit keys: `keyWidth` inferred from both table & notes; `GetNextWavKey` matches chart width |
| `6e8fcf8` | **16** | Guessed `#WAV` paths overwriting source text → restore `SourceText` when guessed |
| `6e8fcf8` | **18** | `#RANDOM`/`#IF` corruption → blocked save initially (later solved in [A](#-a-conditional-block-support)) |
| `c910519` | **27** | Onset markers using `i/(count-1)` drifted 12–15ms early at song end → unified in `OggPeakLoader.GetBucketRatio` |
| `c910519` | **21** | Exceptions during playback crashing the app |
| `c910519` | **22** | Failed OGG load clearing previously loaded audio |
| `c910519` | **24** | Reopening audio device on every scrub mouse-move → preview cursor only, commit on release |
| `c910519` | **29** | Missing play/stop buttons |
| `c910519` | **7-1** | Delete/arrows only working when grid had focus; unified Ctrl+S/O/N, Esc, Space |
| `c910519` | **37** | Folder without BMS leaving old chart with new audio |
| `14b1fc8` | **13** | Closing with X silently discarding unsaved work |
| `14b1fc8` | **26-6** | `ConfirmWindow` expanded from 2-choice to 3-choice Save/Don't Save/Cancel |
| `14b1fc8` | — | Dirty tracking + title bar `*` |
| `b48cc23` | **12·7-2·30** | Added measure count input with max(audio, chart) floor |
| `b48cc23` | **4** | Arrow-key move forcing snap to current grid |
| `b48cc23` | **5·6** | Group move partially moving/colliding → all-or-nothing atomic move |
| `b48cc23` | **23** | Deleting keysound used by notes → confirm first |
| `b48cc23` | **7-4** | `[Add Keysound]` failing silently |
| `f2a4ec5` | **14·35** | Unified time signature & BPM changes into `ChartTimeline` |
| `f2a4ec5` | **31** | Horizontal zoom missing `AffectsMeasure` |
| `7d02c36` | **2·3** | "Snap to Grid" and "Lock Vertical Position" checkboxes wired up |
| `7d02c36` | **15** | "Long" / "Hidden" filters locked until matching notes exist |
| `7d02c36` | **7-3** | Right-click delete tolerance 50x wider than placement → closest within half-cell |
| `7d02c36` | **7-6** | Comments lost on save |
| `7d02c36` | **26-1** | Duplicate `#WAV` expanding to two lines |
| `7d02c36` | **26-2** | Blank headers added even when absent in original |
| `7d02c36` | **26-3** | Measure ≥1000 lines sorted into header block |
| `7d02c36` | **26-4** | Search window key width stuck at open time |
| `7d02c36` | **26-5** | Illegal filename characters in song title breaking Save dialog |
| `f33007e` | **33** | Decoding OGG twice on UI thread → single decode in `OggDecoder` via `Task.Run` |
| `f33007e` | **17** | Decoder emitting more than `TotalSamples` failing load |
| `f33007e` | **28** | Stats/Palette recounting once per keysound on open (301x → 2x) |
| `4106152` | **36·26-7** | Selection & Ctrl/Shift multi-select in edit mode |
| `4106152` | **25-1** | Video IPC throttled from 30/s → every 0.2s |
| `4106152` | **25-3** | WebView2 controller leak if detached mid-init |
| `4106152` | **32** | Unified `Bounds` branch of timeline length formula |
| `4106152` | **34** | Fixed README overclaiming mixing playback |
| `4106152` | **7-5** | Save confirmation shown by clearing `*` in title bar |
| `4106152` | — | Wired placeholder menus, removed dead members, fixed `.gitignore` typo |
| `d297291` | — | Shared pens/brushes instead of per-render allocation |
| `8b44887` | **D** | Viewport culling & render/collection allocation optimizations |
| `594d4f5` | **B** | Pre-decoded WAV/OGG PCM + polyphonic `KeySoundPlayer` mixer |
| `7ec07f1` | **A** | Conditional block `BranchId` preservation & per-branch save |
| `10e1937` | **D** | Reverted unstable manual viewport culling to restore 100% render integrity |
| `ea93c56` | — | Removed redundant play/stop buttons from toolbar |
| `f8756bd` | **B** | Direct native `WAVEHDR` pointers + `WAVE_FORMAT_EXTENSIBLE` support |
| `b784684` | **F** | Added **🎛️ Control Panel** (batch select/scroll, keysound preview, batch replace, confirmed delete) |
| `b784684` | — | Separated channel ID vs. display header on `LaneNoteStat` |
| `b784684` | — | Centralized base-36 keysound rules in `Services/WavKey` |
| `b784684` | — | Changed selected-note highlight from yellow → **red** |
| `57940eb` | **v0.1.2** | Unified waveform bucket↔time mapping & fixed transient peak drop |
| `48d334a` | **v0.1.3** | Added Audio Offset & `[⚡ Auto-fit Offset]` |
| `cd9c26a` | **v0.1.3** | Widened measure-offset copy box in Search window (fixed 3-digit clipping) |
| `7eceeee` | — | Split `MainWindow` code-behind into 6 partial files |
| `74a3d93` | — | Split `BmsParser` into 5 partial files |
| `aaea4d7` | **v0.1.4** | Profile-based hold/gate/fairy auto-pairing & body rendering; 306 tests |
| `aa685e4` | **S-1–S-5, S-7** | Safeguards suite (global UI exception emergency save, `ErrorLog`, 2m autosave, 10-version history, search confirm, 2s mixer dispose) + 28 tests (**334**) |
| `8058cef` | **H-1–H-7** | 7 fixes from 2026-09-28 inspection + 21 tests (**355**) |
| `859db1b` | **I-1–I-10** | 10 fixes from 2026-10-01 inspection + 14 tests (**369**) |
| `13f33bf` | **P-1, S-8, S-9, P-8** | Urgent safety patch (stop-click guard, open stops playback, stop clears keysound tails, end-of-song Space restarts from 0s) + 7 tests (**376**, incl. 30 real-chart smoke tests) |
| — | **K-1–K-11** | Scrub offset, OGG clear, G/D keys, inaccessible folder resilience, preload snapshot, comment sync, `Focusable="False"` Space fix, tool-window Space forwarding, `ClearCache()`, live playback note refresh, 0 `MSB3277` warnings (**443** tests) |

---

## 🎧 J. Urgent Playback & Editing Safety Patch

* **P-1 (Data Pollution Prevention)**:
  - **Symptom**: Clicking the screen during playback in Edit mode to stop playback propagated into `NoteGridControl`, accidentally placing or right-click deleting notes.
  - **Fix**: Set `e.Handled = true` in `MainWindow.Scrubbing.cs` (`OnWindowPointerPressedTunnel`) when stopping playback, plus early returns when `IsPlaying` in `PlaceNote`/`RemoveNote`. Verified via headless `WindowSmokeTests`.
* **S-8 (Playback Not Stopped on Open)**:
  - **Symptom**: Opening another BMS via `Ctrl+O` or creating a new document mid-playback left previous BGM/keysounds playing.
  - **Fix**: Called `StopPlayback(resetCursor: true)` on entry to `ResetDocumentState()`.
* **S-9 (Lingering Keysound Tails)**:
  - **Symptom**: Stopping playback or scrubbing silenced BGM while already-triggered long keysounds kept ringing.
  - **Fix**: Called `_keySoundPlayer.StopAll()` inside `StopPlayback(bool)` and verified with synthetic WAV tests in `PlaybackSpeedAndKeySoundTests`.
* **P-8 (Space at Song End Fails to Rewind)**:
  - **Symptom**: Pressing Space after playing to the end stopped immediately on the first tick instead of restarting.
  - **Fix**: `Play()` resets to 0s when cursor is within 0.05s of song end; covered by `PlaybackSpeedAndKeySoundTests`.
* **Multi-Threaded Render Brush Concurrency (Avalonia Thread Affinity)**:
  - **Symptom**: Initializing static `SolidColorBrush` fields from a background xUnit thread caused cross-thread access exceptions during headless UI rendering.
  - **Fix**: Called `.ToImmutable()` on all `static readonly` brushes and pens in `NoteGridControl.cs` and `OggWaveformControl.cs` (376/376 tests passing).
* **30 Real Game Charts E2E Load & Render Verification**:
  - Verified loading into `MainWindowViewModel.LoadBms` and headless `MainWindow` rendering (`ShowAndDraw`) across 30 installed charts (STARTRAIL 15, GUNVOLT 5, STARGAZER 3, Muse Dash 4, DEFLATE 1, UNBEATABLE/ADOFAI 2) in `WindowSmokeTests.cs`.

---

## 🔧 K. Usability, Playback Stability & Build Improvements (2026-11-07)

* **4 (Grid Scrub & Cursor Follow Audio Offset)**: Applied `AudioOffsetSeconds` / `vm.PlaybackCursorRatio` consistently to `ScrubFromEditorSurface` and `FollowPlaybackCursorIfNeeded`.
* **5 (Stale OGG on Folder Without Audio)**: Added `vm.ClearOgg()` when opening a BMS-only folder, plus `Media → Remove OGG`.
* **6 (`(G)` / `(D)` Shortcut Binding)**: Wired `Key.G` (`SnapToGrid`) and `Key.D` (`LockVerticalPosition`) in `HandleEditorKey`.
* **7 (Inaccessible Subfolder Resilience)**: Switched `BmsParser.BuildFileNameIndex` to `EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }`.
* **8 (Keysound Async Preload Thread Safety)**: Copied `Chart.WavTable.Values.ToArray()` before background preload to prevent `Collection was modified`.
* **10 (Outdated Comment Sync)**: Updated stale comments in `BmsChart`, `BmsParser.Patterns`, `NoteGridControl`, and `OggPeakLoader`.
* **P-2 (Space Focus Interference)**: Applied `Focusable="False"` to toolbar/sidebar controls and prioritized Space for play/stop outside text inputs.
* **P-3 (Tool Window Space Forwarding)**: Forwarded Space from Palette, Search, Control Panel, and Stats windows to `vm.Owner.TogglePlaybackCommand`.
* **P-4 (Keysound Cache Clearing)**: Added `KeySoundPlayer.ClearCache()`, invoked automatically in `ResetDocumentState()`.
* **P-5 (Live Playback Note Refresh)**: Updated `_playbackNotes` live inside `NotifyNotesChanged()` when `IsPlaying`.
* **K-11 (`MSB3277` Suppression)**: Suppressed via `<NoWarn>` and `<MSBuildWarningsAsMessages>` in both `.csproj` files (0 build warnings; **443** tests passing).

---

## 🚀 L. Full Frame-Drop & Playback Bottleneck Audit (2026-11-09)

Single playback cursor frame (~10,000 notes, Debug build, headless render): **11.06ms → 1.13ms** (reproducible via `PerformanceBenchmarkTests`).

**Rendering**
* **Dedicated cursor layer**: Moving the cursor previously triggered `AffectsRender` across notes, grid, waveform, and labels; now `TimelineControlBase.PlaybackCursorLayer` renders once and translates cheaply.
* **Viewport-only grid enumeration**: Starts at the first visible step and stops once past the viewport instead of scanning from step 0 to song end.
* **Binary search over time-sorted note index**: Replaced linear scans + string lane lookups with `NoteRenderIndex` rebuilt only on note/timeline changes.
* **Skip redundant re-renders during scroll**: Skips re-drawing when the visible window stays inside the cached viewport + buffer.
* Reduced onset traversal range, eliminated per-frame pen/brush allocations, switched `ChartTimeline.MeasurePositionAt` to binary search, and gated WebView2 bounds updates on value changes.

**Playback & Audio**
* **Render-priority playback timer**: Raised timer from `Background` to 16ms `Render` priority and moved cursor updates to `RequestAnimationFrame` (keeping timer fallback when occluded).
* **P-10**: Eliminated UI-thread decoding; skips uncached keysounds during playback (`ScheduleIfDecoded`), decodes previews async, drops missed notes if tick lags >0.25s, preloads in parallel, and cancels on document switch.
* **P-9**: Kept device open during playback + **sample-accurate scheduling** 0.25s ahead of `waveOutGetPosition` (earlier `d7775f9` worsened latency 37ms → 111ms due to 3 empty 40ms buffers; fixed and verified by loopback measurement). Prepends 0.2s silence when notes start immediately at 0s so the first note schedules cleanly.
* **Fixed up to 40ms keysound tail truncation**: When idle, closes device only after the final sound finishes; fixed <40ms previews being silent; preserves final tail at song end without firing post-end notes.
* **P-11**: Added soft limiter after mixing (samples below ~85% stay untouched).
* **P-7**: Displays error dialog if device fails to start playback.
* **End-of-song stuck playing state**: Checks device playback-completion flag alongside position to avoid float/driver rounding stalls.
* Raised mixer thread priority, blocked post-stop stray cues, and opened files with `FileShare.ReadWrite` during decoding.

**Loading & Editing**
* Moved `LoadOggAsync` waveform peak computation to background thread; removed per-frame 64-bit divisions.
* Batch delete O(N²) → O(N); moved autosave disk writes to background thread (stopping 2-minute stutters).
* Cached hold roles per keysound key; skipped header regexes on data lines; built subfolder index lazily only when needed.
* Fixed `RemoveWavAsync` deleting wrong item if selection changed while confirm dialog was open.

Added 30 tests (**476** passing), including integration tests driving the real window + audio device.

**Measurements** (real desktop window recorded via process loopback; delta between left-channel BGM click and right-channel keysound click):

| Metric | Before (`05003e5`) | Now |
|---|---|---|
| Keysound latency mean / std dev | 37.4ms / 9.6ms | **0.9ms / 0.1ms** |
| Keysound latency at 0.5x speed | Not measured | 0.9ms |
| Actual duration of 300ms preview tone | 268.5ms | 300.0ms |
| Real song playback tick interval (median) | 45.9ms | 9.6ms |
| Dropped cursor frames | 1097 / 1539 | 5 / 1970 |
| Real song frame interval p99 | 30.5ms | 11.1ms |
| Seek 4s before end → stop | 4.051s | 4.016s |
| Single keysound / BGM volume ratio | 1.0 | 1.0 |

Measured on STARTRAIL *シルエット* (1,082 notes + video; 100–170Hz display).
At boundary starts (5 positions × 10 runs, first 3 notes = 30 samples): before silence lead-in, 6 first notes missed and 4 were 39–79ms late; after 0.2s lead-in, 0 missed, -0.1ms mean, 1.7ms max. Sounds already in the 120ms mixer queue on stop play out.

---

## 🎨 M. rhythm bms editer Rebranding, App Icon Redesign & Full Audit Bug Fixes (2026-11)

480/480 unit and smoke tests passing.

### 1. Brand & Visual Identity Refresh
* **Rebranding**: Unified product name, window title, error logs, safeguard messages, and `%LocalAppData%\rhythm bms editer` storage path.
* **High-Res Multi-Size App Icon**: Generated 1024×1024 `Assets/icon.png` and multi-size ICO (`16`–`256`px) in `Assets/icon.ico`.
* **Automatic AppData Migration**: Migrates legacy `%LocalAppData%\bms editer` settings, recovery snapshots, and logs on first run (`AppDataPaths.cs`).

### 2. Audit Bug Fixes & Safety Hardening
* **M-1: `#SWITCH`/`#CASE`/`#DEF` Branch Isolation & End Restoration (Critical 🔴)** — Fixed missing pop on `#ENDSW` contaminating subsequent notes with the last case's `BranchId`, using `switchStack` (`Stack<bool>`).
* **M-2: Missing (`⚠️`) & Guessed (`🔍`) Keysound Badges** — Visual badges in keysound list + missing count notice (moved to `DocumentNotice` in N-4).
* **M-3: Independent BGM & Keysound Volume Sliders** — Added 0–100% sliders (note: `waveOutSetVolume` proved session-wide and was replaced with `ScalePcm16` in Q-3).
* **M-4: Remember Last Folder (`RememberFolder`) & Drag-and-Drop** — Persisted last folder in dialogs and added Avalonia 12 `IDataTransfer` drag-and-drop for charts, folders, audio, and video.

---

## 🔍 N. Full File Audit & Bottleneck Improvements (2026-11-14)

507 unit & smoke tests passing (18 new regression tests in `AuditRegressionTests`).

### 1. Repository Hygiene
* **N-1: Double-CR line endings**: Fixed 7 files stored with `\r\r\n` and enforced `.gitattributes` (`* text=auto`).
* **N-2: `MainWindow` partial class indentation**: Normalized whitespace to match file-scoped namespaces.

### 2. Bottlenecks
* **N-3**: Added `DeferHoldRecompute` so opening a chart recomputes holds once instead of 4–5 times.
* **N-5**: Eliminated O(N²) scans in `NearestUnconsumedTail`/`NearestTailShared` using chronological two-pointer traversal (5s → instant at 20k/20k notes).
* **N-6**: Deduplicated concurrent background keysound decodes per file via `_decodesInFlight`.
* **N-7**: Marquee selection reuses `NoteRenderIndex` binary search over visible bounds instead of scanning all notes.
* **N-8**: Replaced culture-sensitive `line.StartsWith("#")` and repeated control-flow regexes with char overloads and `ControlFlowRegex` dispatch.
* **N-9**: Wrote `short` samples directly during OGG PCM conversion.

### 3. Bugs
* **N-4**: Surfaced open warnings (missing keysound count, multiple charts in folder) in status-bar `DocumentNotice`.
* **N-10**: Capped `ChartTimeline.SecondsAt` bounds and guarded `Infinity`/`NaN`.
* **N-11**: Closed `VorbisReader` stream on constructor failure so non-OGG files are never left locked.
* **N-12**: Reset video disposal state on re-attach and skipped per-frame JS strings when no video is loaded.

### 4. Cleanup
* Unified folder discovery (`FindFilesInFolder`, `PickByFolderName`, `HasExtension`) and removed dead `ComputeNoteTPos`/`FindLaneIndex`.

---

## 🔧 O. Full Codebase Refactoring, Bottleneck Removal & Undo/Redo Implementation (2026-11-14)

511 unit & smoke tests passing (4 new regression tests, 0 warnings).

### 1. Refactoring & Deduplication
* **O-1**: Split `NoteGridControl.cs` (943 lines) into `NoteGridControl.cs`, `NoteGridControl.Indexing.cs`, and `NoteGridControl.Input.cs`; added `HoldProblemRenderIndex` and `FindFirstVisible`.
* **O-2**: Consolidated Win32 `winmm.dll` constants, structs, and `[LibraryImport]` signatures into `bms editer/Services/WinMmNative.cs`.
* **O-3**: Unified scrub offset math in `TimelineControlBase.PositionToAudioRatio` and shared tool-window shortcut/focus helpers in `ToolWindowInputHelper.cs`.

### 2. Bottleneck Improvements
* **O-4**: Fast-pathed `#WAV` header checks in `BmsParser`, added `IsZeroSlot` to skip `"00"`/`"000"` allocations, replaced `Buffer.BlockCopy` with `MemoryMarshal.Cast<byte, short>`, and cached `_wavTextsCache` in `MainWindowViewModel.Holds`.

### 3. Charting Features & Test Hygiene
* **O-5**: Added `MainWindowViewModel.UndoRedo.cs` with 100-step `NoteSnapshot[]` Undo/Redo + selection restoration across all 6 editing paths (`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`), plus Edit menu items and `ToolWindowInputHelper` support.
* **O-6**: Added `IDisposable` cleanup for `%TEMP%\bms-editer-tests` in `AudioOffsetTests` and `WindowSmokeTests`.

### 4. Follow-Up Audit (2026-11-14)
* **O-7**: Halved Undo memory by sharing identical before/after `NoteSnapshot[]` arrays across consecutive edits (~95MB → half for 10k notes × 100 steps).
* **O-8**: Disabled `CanUndo`/`CanRedo` while `IsPlaying`, notifying on `OnIsPlayingChanged` (+2 regression tests, **513** passing).

---

## 🧱 P. Full File Audit, Update Resilience & v0.1.7 Release (2026-11-24)

**539** unit & smoke tests 100% passing (+10 regression tests, 0 build warnings).

### 1. Critical Bugs & Audio/Recovery/UI Resilience
* **P-1 (Critical)**: Fixed `IndexOutOfRangeException` crash when playing after a BPM change (`InvalidateTimeline()` cleared `_sortedNoteSecondsCache` without clearing `_sortedNotesCache`; also rebuilds both live if BPM changes while playing).
* **P-2**: Prevented `KeySoundPlayer` mixer deadlock on `WaveOutPrepareHeader`/`WaveOutWrite` errors by closing and reopening `waveOut` on the next loop.
* **P-3**: Registered `CodePagesEncodingProvider` in `SnapshotInfo.GetEncoding()` so CP932/CP949 recoveries never lose encoding, and hardened `WriteAtomically` (`Flush(flushToDisk: true)` + `CopyBeforeOverwrite` IO guards).
* **P-4**: Implemented WebView2 `ScrollViewer` intersection clipping (25-2), COM exception guards, `ProcessFailed` handling, unobserved `ExecuteScriptAsync` exception protection, and local-coordinate `Render()`.
* **P-5**: Hardened `WavDecoder` (OGG remainder index, data-first WAVs, `stream.Seek` skipping unknown chunks, `NaN`/overflow guards), `OggDecoder`/`OggAudioPlayer` (`long` offsets, 0-channel guard), `BmsParser`/`ChartTimeline` (`IsFinite`/`NaN`/path guards), `BmsWriter` (`01`/`001` dedup), `UidTypeResolver` (case comparison & regex timeout), `AppDataPaths` (`Lazy` once-only migration), `ErrorLog` (`FileMode.CreateNew`), and `WavKey.Format`.

### 2. Bottlenecks & UX Improvements
* **P-6**: O(1) `(LaneId, Measure)` lazy bucket lookup for `PlaceNote`/`RemoveNote`; prevented dirty flag on same-keysound re-click.
* **P-7**: Cached `BmsWavItem.IsMissing`, pre-cached `HoldRenderIndex` pens/brushes, and cached `NoteStatsViewModel` filename map.
* **P-8**: Ignored stale OGG loads after `ClearOgg()`/`Dispose()`, restored `MeasureCount` on Undo/Redo, clamped numeric VM properties (`IsFinite` + `Math.Clamp`), and moved `AutoSaveInBackgroundAsync` session writes off UI thread.
* **P-9**: Added folder name to `WindowTitle` (S-13), missing-audio `DocumentNotice` (P-7), auto `"ZZZ"` `WavKeyTo` for 3-digit charts, `PointerCaptureLost` recovery, modifier guards in `HandleEditorKey`, `WavPaletteWindow` folder memory, and unified `Focusable="False"` on sliders.
* **P-10**: Corrected PUMP IT UP RISE 5-key channel map (`16, 11~14`) and synced all docs/links.

---

## 🧭 Q. Full File Audit, Update Resilience & v0.1.8 Release (2026-11-25)

**547** unit & smoke tests 100% passing (+8 `ReleaseAuditRegressionTests`, 0 warnings).

### 1. Lost-Work & Stale-Media Paths
* **Q-1 (🔴 Lost work)**: Dragging a folder onto the window skipped the unsaved-changes confirmation (`LoadBms` bypassed `[Open Folder]` check). Moved confirmation into `MainWindow.LoadFolderMediaAsync` after verifying a chart exists.
* **Q-2**: Opening another song via `Ctrl+O` left prior audio/waveform/video active; routed through `LoadCompanionMediaAsync`, with `MainWindowViewModel.IsSameOggLoaded` (path + size + mtime) skipping redundant re-decodes within the same song folder.

### 2. Audio
* **Q-3**: Fixed BGM volume lowering keysounds too (`waveOutSetVolume` is process-session-wide since Vista). `OggAudioPlayer` now scales PCM samples via `ScalePcm16` without touching session volume (resets legacy session volume once to 100% on first play).

### 3. Save / Open Resilience
* **Q-4**: Preserved distinct notes closer than 1/1920 measure on save (re-divides up to 1920 and nudges colliding distinct notes to nearest free slot via `BmsWriter.FillSlots` instead of overwriting).
* **Q-5 (Bottleneck)**: Capped keysound subfolder indexing recursion at depth 4 and 20,000 files (`BmsParser.MediaIndexMaxDepth`/`MediaIndexMaxFiles`) so charts on Desktop/Downloads don't scan the entire drive.

### 4. Cleanup
* Updated outdated "cannot undo" tooltips/comments, merged playback-restart debounce timer, and added `InternalsVisibleTo` for headless folder-open tests.

---

## 🧩 R. 2026-11-23 Separate-Branch Audit: Conditional Block Save Order, Keysounds Extension Fallback, CI (Merged to main 2026-11-25)

518 tests (+5 `ConditionalAndMediaFallbackTests`), reaching **552** passing on main after merge, verified on Windows GitHub Actions.

* **R-1**: Fixed conditional block save order (`BmsWriter.Write` writes outer lines by measure first, then block/control lines in original order; new branch notes insert right after the branch's last original line; comments stay inside blocks).
* **R-2**: `#WAV` `.wav` entries fall back to same-name `.ogg` files (LR2/beatoraja convention), flagged `🔍` while preserving original text on save.
* **R-3**: Subfolder index depth cap (unified to depth 4 / 20,000 files on merge).
* **R-4**: `AppDataPaths.Root` computed once via `Lazy`.
* **R-5**: Added `.github/workflows/ci.yml`, `release.yml`, and `CHANGELOG.md`.

---

## 🛡️ S. Full File Audit, Update Resilience & v0.1.9 Release (2026-11-26)

**557** unit & smoke tests 100% passing (+5 `AuditRegressionTests`, 0 warnings).

* **S-1**: Added per-file exception guards inside `BmsParser.MediaPaths.cs` so malformed paths or permission errors never abort directory indexing.
* **S-2**: Enforced `double.IsFinite` on `#BMSEDITER_OFFSET` parse/write to block `NaN`/`Infinity`.
* **S-3**: Clamped zero denominators and `NaN` in `ChartTimeline.MeasurePositionAt`.
* **S-4**: Added 3 unit tests for extreme timestamps and `NaN` offsets.

---

## 🚀 T. Full File Audit, Feature Improvements & v0.2.0 Release (2026-11-27)

**561** unit & smoke tests 100% passing (+4 `AuditRegressionTests`, 0 warnings).

* **T-1 (P-6)**: Extended timeline length, waveform/grid rendering, and post-audio keysound playback (`EffectivePlaybackDuration`) for charts longer than audio.
* **T-2 (S-12)**: Rendered unregistered `#WAV` notes with red outline (`UnregisteredOutlinePen`) and X-hatch (`UnregisteredHatchPen`) on the grid.
* **T-3 (P-12)**: Added `ActivePlaybackBranchId` so `#RANDOM` charts play common + first valid branch notes instead of all branches simultaneously.
* **T-4**: Added 4 regression unit tests covering all three features.

---

## 🔁 U. 15-Round Audit, Update Resilience & Releases v0.2.1 – v0.2.15 (2026-12-10)

15 rounds of audit → improve → 0-warning build → full test → merge to main → tag release (572 → **590+** tests passing). Full safeguard table: [update-resilience.md](../../docs/handover/update-resilience.md).

* **U-1 (v0.2.1)** 44.1kHz 16-bit WAV lossless `CopyPcm16` fast path (eliminates float intermediate array and 1 LSB round-trip loss).
* **U-2 (v0.2.2)** Streaming WAV `uint` data size clamped to remaining bytes (`0xFFFFFFFF` allowed); empty decode returns null.
* **U-3 (v0.2.3)** `KeySoundPlayer.MaxVoices = 96` polyphony cap dropping oldest voice to prevent mixer underruns.
* **U-4 (v0.2.4)** `SafeFileWriter.RemoveStaleTempFiles` cleans `<name>.<32hex>.tmp` older than 10 minutes.
* **U-5 (v0.2.5)** `DocumentSnapshotStore.PruneOldDocuments` cleans stale `.tmp` files first.
* **U-6 (v0.2.6)** `VideoPreviewControl.TryGetVideoFolder` + `ErrorLog` capture in `async void` catch blocks.
* **U-7 (v0.2.7)** Single-source `$(Version)` + `VersionConsistencyTests`.
* **U-8 (v0.2.8)** `global.json` pinning .NET 10 SDK (`latestFeature`, no prereleases).
* **U-9 (v0.2.9)** Dependabot Avalonia group + major exclusion + `AvaloniaPackageVersionTests`.
* **U-10 (v0.2.10)** CI NuGet cache & concurrency cancellation on non-main branches.
* **U-11 (v0.2.11)** Idempotent `release.yml` (`upload --clobber`/`edit`, exe `FileVersion` check).
* **U-12 (v0.2.12)** `scripts/bump-version.ps1` syncing csproj + CHANGELOG template and rejecting downgrades.
* **U-13 (v0.2.13)** Added `docs/handover/update-resilience.md` and updated AGENTS routing table.
* **U-14 (v0.2.14)** Synced `code_explanation.md` entries and this log.
* **U-15 (v0.2.15)** Fixed 3 tests for `xunit 2.9.3` analyzers (`xUnit1031`, `xUnit2029`) under `-warnaserror`; cleaned local `publish/` and merged branches.

---

## 🔁 V. 5-Round Audit, Performance Optimization & Releases v0.2.19 – v0.2.23 (2026-12-10)

5 rounds under Avalonia 12.2.1 covering `async void` safety, LINQ allocation removal, render caching, and doc/test sync (590 → **597** tests passing, 0 warnings):

* **V-1 (v0.2.19)** Hardened `async void` handlers (`MainWindow.OnWindowClosing`, `OnPlaybackFailed`, `WavPaletteWindow.OnAddWavClick` reentrancy guard + `ErrorLog.Write`, `_isWindowClosed` autosave guard; +1 test).
* **V-2 (v0.2.20)** Removed `GroupBy`/`OrderBy`/`ToList`/`Where` LINQ allocations in `BmsWriter` (#WAV dedup/sort and note grouping/sorting; +1 test).
* **V-3 (v0.2.21)** Pre-cached `GetLaneBrushes`, unified `DrawSingleNote`, and capped measure-label `FormattedText` cache at 512 entries (+4 tests).
* **V-4 (v0.2.22)** Removed `ChartTimeline` constructor LINQ (sharing an empty dictionary for ordinary charts), unified `ListSnapshotsInDirectory`, and added early exit to `Prune` (+1 test).
* **V-5 (v0.2.23)** Re-verified `CompiledBindings` and 0 warnings; synced `AGENTS.md`, `known_issues.md`, `resolved_issues.md`, and `CHANGELOG.md`.

---

## 🔁 W. 15-Round Audit, Bottleneck Fixes, Update Resilience & Releases v0.2.24 – v0.2.38 (2026-12-12)

15 rounds across audio mixer/playback sorting/hold pairing allocations, runtime environment resilience, release safeguards, and doc integrity (597 → **619** tests passing, 0 warnings):

* **W-1 (v0.2.24)** `KeySoundPlayer.MixVoice` integer summation at 100% volume / skip at 0% (+1 test).
* **W-2 (v0.2.25)** Replaced `OrderBy` in `GetSortedNotes` with `SortByTimeStable` (+1).
* **W-3 (v0.2.26)** Replaced `GroupBy`/`OrderBy`/`ThenBy` in `HoldPairingEngine` with case-insensitive lane dictionary + `List.Sort` (+1).
* **W-4 (v0.2.27)** Single-pass `SplitHeadsAndTails`, index-array tracking, and `ToUpperInvariant` removal in `HoldPolicies` (+1).
* **W-5 (v0.2.28)** `AppDataPaths.ResolveRoot` fallback to temp/app directory when `%LocalAppData%` is empty/relative (`ResilienceTests`, +6).
* **W-6 (v0.2.29)** Added `ReleaseConsistencyTests` checking csproj↔CHANGELOG, ordering/duplicates, empty templates, and SDK/workflow/TFM major versions (+4).
* **W-7 (v0.2.30)** Blocked unfilled `- ` `CHANGELOG.md` entries in `release.yml` and `bump-version.ps1`.
* **W-8 (v0.2.31)** Scoped `main` CI concurrency group by `github.sha` so back-to-back merges aren't canceled (+1).
* **W-9 (v0.2.32)** `ErrorLog.MaxExceptionChars` (256K) truncation, `Prune` early exit, `Array.Sort` (+1).
* **W-10 (v0.2.33)** Isolated unreadable profile override folders in `ListOverrideFiles` (+1).
* **W-11 (v0.2.34)** `FromOggPcm` `CopyPcm16` lossless fast path for 44.1kHz mono/stereo OGGs (+2).
* **W-12 (v0.2.35)** `GetNextWavKey` base-36 collision check preventing `01`/`001` and `0a`/`00A` overlaps ([dead-ends.md](../../docs/handover/dead-ends.md)) (+1).
* **W-13 (v0.2.36)** Synced `code_explanation.md` and added `DocumentationLinkTests` checking all repo `.md` relative links and `AGENTS.md` routing table (+2).
* **W-14 (v0.2.37)** Expanded `update-resilience.md`, added 3 dead-ends to `dead-ends.md`, updated `AGENTS.md`.
* **W-15 (v0.2.38)** Synced counts (619 tests) and cleaned merged branches/temp tools.

Pending check: physical device `VAD\Process_Loopback` measurements for W-1 & W-11 per `AGENTS.md` Rule 3 (unit tests verified sample identity & losslessness).

---

## 🔁 X. 15-Round Audit, Save Integrity, Playback/Video Recovery & Releases v0.2.39 – v0.2.53 (2026-12-12)

Full source re-audit targeting silent corruption (619 → **672** tests passing, 0 warnings):

* **X-1 (v0.2.39)** Single directory listing (`MediaLookup`) replacing per-`#WAV` `File.Exists` (+1).
* **X-2 (v0.2.40)** Bit-exact waveform peak regression tests (+3); integer "optimization" discarded as slower ([dead-ends.md](../../docs/handover/dead-ends.md)).
* **X-3 (v0.2.41)** Fixed v0.2.25 playback sorting to beat `OrderBy` with primitive-key `Array.Sort` (+1).
* **X-4 (v0.2.42)** Created [performance_measurements.md](../architecture/performance_measurements.md).
* **X-5 (v0.2.43)** Passed parser's file-existence result via `SetFilePath` (real chart open 21–25ms → 13.5–16.5ms; +1).
* **X-6 (v0.2.44)** Preserved `#WAV`/`#BMP`/`#TITLE` headers inside conditional branches via `BmsParser.Headers.cs` (+5).
* **X-7 (v0.2.45)** Preserved original `sounds/kick.wav` slash style on save (+2).
* **X-8 (v0.2.46)** Unified scrub & auto-scroll coordinates against total timeline duration on charts longer than audio (+7).
* **X-9 (v0.2.47)** Continued wall-clock timing after audio ends so trailing keysounds play (+2).
* **X-10 (v0.2.48)** Branch-aware note moves & copies (`OccupiedSlots`, +4).
* **X-11 (v0.2.49)** `StableSort` for >16 coincident notes on save + `#BASE 62` rejection with reason (+7).
* **X-12 (v0.2.50)** Keysound list & palette role badges (`▶ 홀드 시작`/`■ 홀드 끝`, +5).
* **X-13 (v0.2.51)** `ClockId` filtering stale queued keysounds after audio device reconnect (+4).
* **X-14 (v0.2.52)** Rejected invalid search key ranges, fixed duplicate-key removal breaking playback, surfaced profile load errors (+6).
* **X-15 (v0.2.53)** Automatic WebView2 recovery on GPU/renderer/browser process failure (+5).

Followed by v0.2.54 fixes (672 → **682** tests):

* **X-16 (v0.2.54)** Two save bugs caught by `ChartFuzzTests`: 3-digit lines with undefined keys truncated to 2 digits (`DetermineChunkSize`), and branch `02` measure-length ordering (`BmsWriter`).
* **X-17 (v0.2.54)** `StallDetector` recovering from silent `waveOut` stalls (1s keysound / 3s BGM).
* **X-18 (v0.2.54)** Included hidden/system keysound files in X-1 directory listing.

Pending check: `VAD\Process_Loopback` measurements for X-9 trailing keysounds and X-13.

---

## 🔁 Y. 3rd Audit, Expanded Fuzz Testing & Releases v0.2.55 – v0.2.68 (2026-12-12)

Focused on property-based fuzzing to break invariants with random inputs (691 → **729** tests passing, 0 warnings):

* **Y-1 (v0.2.55)** Preserved explicit `0` offset outside conditional blocks when a branch defines `#BMSEDITER_OFFSET` (+4).
* **Y-2 (v0.2.56)** Disambiguated short Korean/Japanese titles (e.g. `"카"` in CP949 accidentally valid UTF-8) against legacy encodings + keysound hits (`EncodingFuzzTests`, +4).
* **Y-3 (v0.2.57)** Edit Undo/Redo fuzz tests verifying exact 1-step rollback & state restoration (+1).
* **Y-4 (v0.2.58)** Hold pairing property tests across all 7 built-in profiles (+7).
* **Y-5 (v0.2.59)** `ChartTimeline` verified against independent integration (1e-9 rel tol), monotonicity, and measure↔seconds round-trip (+1).
* **Y-6 (v0.2.60)** Bounded OGG allocation via `OggDecoder.MaxExpansionRatio` (file size × 128) against corrupt granule headers (+1).
* **Y-7 (v0.2.61)** Preserved trailing garbage/non-alphanumeric data lines raw instead of turning them into phantom notes (+5).
* **Y-8 (v0.2.62)** Edit-then-save round-trip fuzzing; documented 1920-slot limit in [known_issues.md](known_issues.md) (+1).
* **Y-9 (v0.2.63)** Documented .NET 10 SDK recovery procedure in [update-resilience.md](../../docs/handover/update-resilience.md) §1-1 after external installer removed SDK.
* **Y-10 (v0.2.64)** Guarded `offset + length` integer overflow in `GameProfileCatalog` (`ProfileFuzzTests`, +5).
* **Y-11 (v0.2.65)** Fuzz-tested corrupt/NUL/mixed-newline files across 25,000 rounds (0 new defects, +1).
* **Y-12 (v0.2.66)** Rejected <1kHz corrupt WAV sample rates (`WavDecoder.MinSourceSampleRate`, +7).
* **Y-13 (v0.2.67)** Fuzz-tested corrupt session/metadata JSON recovery files across 2,000 rounds (0 new defects, +1).
* **Y-14 (v0.2.68)** Updated `AGENTS.md` test count, fuzz usage notes, and this section.

Stopped here because the final rounds (Y-11, Y-13) found zero new defects; next focus areas are physical `VAD\Process_Loopback` audio checks and UI interaction tests.
