[한국어](../../docs/issues/known_issues.md) · [English](../../docs-en/issues/known_issues.md) · [日本語](../../docs-ja/issues/known_issues.md) · [简体中文](../../docs-zh-CN/issues/known_issues.md)

> This is a translation of the Korean document.

# BMS Editor - Known Issues

This document tracks **suspicious behaviors and confirmed bugs** found during code reviews that **still remain**.
Items are verified hands-on one by one and logged in the [Verification Log](#-verification-log) below once checked.
Completed items and per-commit fix logs have moved to **[resolved_issues.md](resolved_issues.md)**.

* Baseline: 2026-09-22 full review · 2026-09-23 practical workflow review · 2026-09-24 playback review (on commit `55a0e0b`; findings were initially listed unedited, then S-1–S-5 and S-7 were fixed in `aa685e4`)
  * Places where work is lost or silently goes wrong → [🧨 Failure Points in Real-World Use](#-failure-points-in-real-world-use-2026-09-23-inspection)
  * Playback snags → [🎧 Playback Snags](#-playback-snags-2026-09-24-inspection)
  * Suspicious code found by inspection → [🔍 Findings from the 2026-09-22 Inspection](#-findings-from-the-2026-09-22-inspection-needs-confirmation)
* **7 code-confirmed fixes** from the 2026-09-28 full inspection were fixed immediately in `8058cef` and logged in [resolved_issues H](resolved_issues.md#-h-issues-found-and-fixed-in-the-2026-09-28-inspection); H-1–H-3 remain in the [Verification Log](#-verification-log) for manual testing.
* **10 small fixes** from the 2026-10-01 inspection (single measure-number line blocking open, Turkish culture key mismatch, search measure range & hidden filter, duplicated timeline-length formula, menu access keys, etc.) were fixed in `859db1b` → [resolved_issues I](resolved_issues.md#-i-small-issues-found-and-fixed-in-the-2026-10-01-inspection).
* **4 urgent playback/editing safety fixes** from the 2026-10-16 hotfix (P-1 stop-click note pollution, S-8 missing playback stop on chart open, S-9 lingering keysound tails on stop, P-8 Space at song end returning to start) plus **multi-threaded render brush concurrency** were fixed → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch).
* Severity badges:
  * 🔴 **Reproduced** — Confirmed via test code; corrupts data.
  * 🟠 **Confirmed in Code** — Verified by reading code; reproduces directly in UI.
  * 🟡 **Needs Confirmation** — Suspected issue requiring hands-on testing.

> ✅ **Resolved major tasks** (A conditional blocks · B keysound mixing · C Undo/Redo · D render allocations · F 🎛️ control panel · v0.1.4 hold auto-pairing · G 🛟 safeguards · J playback/editing safety · L frame drops & keysound latency · O full refactoring & Undo/Redo · P v0.1.7 update resilience · Q v0.1.8 lost-work & volume separation) are documented in **[resolved_issues.md](resolved_issues.md)**.
>
> Unit test count progressed 107 → … → 736 → 768 → 770 → **771**, all passing.
> `RealGameChartTests` and `WindowSmokeTests` real-chart smoke checks run when matching game charts exist on the PC and skip gracefully otherwise.

---

## 🎯 Remaining Work (Recommended Order)

| Priority | Item | Size | Why Here |
|------|------|------|-------------|
| ~~1~~ | ~~Palette role badges~~ ([spec §8](../specifications/hold_pairing_spec.md#8-rendering)) | Small | ✅ Resolved in v0.2.50. Adds `▶ 홀드 시작` / `■ 홀드 끝` badges to the keysound list and palette so inverted IDs aren't placed backward |
| **2** | [Drag to place holds (P4)](../specifications/hold_pairing_spec.md#13-placing-holds-by-dragging--input-conflicts-must-be-solved-first) | Medium | Hold auto-detection and Undo/Redo are done, unblocking implementation |
| **2.5** | Handle Dependabot PRs | Small | ✅ Avalonia 12.2.1 merged in v0.2.16 (`Bitmap.Save` → `PngBitmapEncoderOptions`, verified open/play/close in real app); test tools/WebView2/CommunityToolkit/Actions PRs merged in v0.2.17 (video preview verified) |

> ✅ **S-12 Unregistered `#WAV` grid marker**, **P-6 Charts longer than audio**, and **P-12 Conditional branch playback filtering** were resolved in 2026-11-27 v0.2.0 → [resolved_issues T](resolved_issues.md#-t-full-file-audit-feature-improvements--v020-release-2026-11-27)

> ✅ **S-8 · S-9 playback stop**, **P-1 stop click**, and **P-8 return-to-start on end** were resolved on 2026-10-16 → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch)

> ✅ Former #1 priority **S-3 autosave + S-1 global exception handler** shipped with S-2/S-4/S-5/S-7 in `aa685e4` → [resolved_issues G. Safeguards](resolved_issues.md#-g-safeguards)

---

## ✅ A. Conditional Block Save Order (Resolved, 2026-11-23)

On save, lines outside conditional blocks write first in measure order, while lines inside blocks and control directives write **in original line order**.
Fixed unconditional lines trailing a block falling into `#IF`, shuffled order when blocks sit at EOF, and comments inside blocks migrating to headers → [resolved_issues R](resolved_issues.md#-r-2026-11-23-separate-branch-audit-conditional-block-save-order-keysounds-extension-fallback-ci-merged-to-main-2026-11-25).

* Remaining issue where **headers** (`#WAV`, `#BMP`, `#BPM`, etc.) inside blocks moved to the header section was fixed in v0.2.44 (Inspection #3 below). Keysounds defined only inside a branch play the first branch's sound.

---

## ✅ C. Undo / Redo (Resolved)

Resolved. `MainWindowViewModel.UndoRedo.cs` supports 100-step Undo/Redo (`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`) with selection restoration across all 6 editing paths (`PlaceNote`, `RemoveNote`, `DeleteNotes`, `MoveSelectedNotes`, `ReplaceWavKey`, `CopyNotesByMeasureOffset`) → [resolved_issues O](resolved_issues.md#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14).

---

## 📉 D. Rendering Cost (Mostly Resolved)

Through L ([resolved_issues L](resolved_issues.md#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09)), O ([resolved_issues O](resolved_issues.md#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14)), and P ([resolved_issues P](resolved_issues.md#-p-full-file-audit-update-resilience--v017-release-2026-11-24)), we now have dedicated `PlaybackCursorLayer`, binary-search culling for grid/notes/hold errors, pre-cached hold brushes/pens, static `Immutable` pens, and O(1) `(LaneId, Measure)` bucket lookups for `PlaceNote`/`RemoveNote`.

| Item | Status |
|------|------|
| Measure/lane label `FormattedText` | ✅ Cached (`_measureLabelCache`, `_laneHeaderFormattedTextCache`) |
| `Notes`·`SelectedNotes` array copies | ✅ Rebuilt only on change |
| Onset marker pens (up to 20k) | ✅ Cached across 121 alpha levels |
| Pens/brushes allocated per render | ✅ Eliminated via static `Immutable` and `HoldRenderIndex` caches |
| Note lookup (`PlaceNote`/`RemoveNote`) | ✅ O(1) via lazy `(LaneId, Measure)` bucket cache (P) |
| Full Stats/Control Panel recount on every edit | Filename map cached (P). Counting is single-pass and fast, though background merging may help ultra-large charts |

---

## 🛟 Limits of the Safeguards

Cases not covered even by `aa685e4`'s safeguards (autosave, crash recovery, save history, error log; see [resolved_issues G](resolved_issues.md#-g-safeguards)):

* **1920-slot save resolution cap.** When the LCM of mixed splits in one measure/lane exceeds 1920 (e.g., 192-split + 7-split + 5-split = 6720), saving rounds to 1920 slots, shifting notes within 1/1920 measure (~0.1ms at 150 BPM). Colliding notes move to the nearest free slot (`BmsWriter.FillSlots`). This deliberate limit avoids multi-megabyte line lengths; raising it would require testing player compatibility. `EditUndoFuzzTests` verifies round-trips within this tolerance.
* Because autosave runs every 2 minutes, **edits within the last 2 minutes can be lost** if killed abruptly (e.g., Task Manager).
* Exceptions on background threads are logged only and cannot keep the app alive; recovery falls back to the last autosave.
* There is no snapshot picker UI; copy any `.bms` snapshot **into the song folder** and rename/open it (all `#WAV` paths are relative to the song folder).
* Untitled (never-saved) documents are autosaved and recovered, but saving afterward prompts for a path.

---

## ✅ Keysounds Lagging Behind BGM

Resolved. Scheduling keysounds ahead against the device playback clock eliminated queue latency, yielding ~1ms measured latency from start → [resolved_issues L](resolved_issues.md#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09).

---

## 🔍 Findings from the 2026-09-22 Inspection (Needs Confirmation)

Suspicious behaviors found while reading code against docs. **Left untouched** until verified hands-on.
(Fixes were briefly pushed to `main` and reverted in `1d994c9` as out of scope; commits `78f2eb3` · `01ba25d` remain in history for reference.)

| # | Item | Code Behavior | How to Verify | Code Location |
|:--:|:---|:---|:---|:---|
| 1 | ~~**Conditional block save order**~~ (✅ R-1) | Control lines sorted by "previous data line's measure," interleaving outer lines inside `#IF` or leaving `#IF` unclosed at EOF | Open/save a chart with `#00101` → `#RANDOM`/`#IF 1`/`#00211`/`#ENDIF`/`#ENDRANDOM` → `#00201` | `BmsWriter.Write`, `BmsParser.Parse` |
| 2 | ~~**Notes after `#SWITCH`**~~ (✅ `switchStack`) | Nested `#CASE`/`#DEF` branches isolate via `switchStack` and restore parent `branchId` on `#ENDSW` | — | `BmsParser.cs` |
| 3 | ~~**Headers inside conditional blocks**~~ (✅ v0.2.44) | Branch headers (`#WAV`, `#BMP`, `#BPM`, `#TITLE`, etc.) stay in place; display/playback prefers outer definitions, falling back to branch 1 | — | `BmsParser.Headers.cs`, `BmsWriter.Write` |
| 4 | ~~**Grid scrub offset**~~ (✅ K-1) | Middle-drag scrubbing and cursor auto-follow omitted audio offset | Scrub grid with +100ms offset | `MainWindow.Scrubbing`, `MainWindow.Viewport` |
| 5 | ~~**Opening folder without audio**~~ (✅ K-2) | Opening a folder without OGG kept previous song's audio | Open OGG folder, then non-OGG folder | `MainWindow.LoadFolderMediaAsync` |
| 6 | ~~**`(G)` / `(D)` labels**~~ (✅ K-3) | Checkbox labels showed `(G)` / `(D)` with no key handler | Press G / D on grid | `MainWindow.axaml`, `MainWindow.Input` |
| 7 | ~~**Inaccessible subfolders**~~ (✅ K-4) | `SearchOption.AllDirectories` failed open on restricted subfolders | Open chart next to restricted folder | `BmsParser.BuildFileNameIndex` |
| 8 | ~~**Keysound preloading**~~ (✅ K-5) | Enumerating live `WavTable.Values` threw if modified mid-preload | Add keysound right after opening | `MainWindowViewModel.LoadBms`, `KeySoundPlayer.PreloadAsync` |
| 9 | ~~**Test strings**~~ (✅ Resolved) | Fixed `\r\n` newlines in `AudioOffsetTests.cs` and added `IDisposable` temp cleanup | — | `bms editer.Tests/AudioOffsetTests.cs` |
| 10 | ~~**Stale comments**~~ (✅ K-6) | Outdated comments in `BmsChart`, `BmsParser.Patterns`, `NoteGridControl`, `OggPeakLoader` | — | Respective files |

---

## 🧨 Failure Points in Real-World Use (2026-09-23 Inspection)

Assuming a 4-hour charting workflow, only places where **work is lost or silently goes wrong**.
S-1–S-5 and S-7 were fixed in `aa685e4` and moved to [resolved_issues.md](resolved_issues.md#-original-notes-recorded-during-the-inspection).

### 🔴 Data-Loss Paths

| # | Symptom | Why | How to Verify | Fix Direction |
|:--:|:---|:---|:---|:---|
| S-6 | ~~**Single left-click immediately places in edit mode**~~ (✅ O Undo/Redo) | `Ctrl+Z` / `Ctrl+Y` (100 steps) immediately reverts accidental edits | — | — |

### 🟠 Silent-Failure Paths

| # | Symptom | Why | How to Verify | Fix Direction |
|:--:|:---|:---|:---|:---|
| S-8 | ~~**Playback keeps running after opening a file**~~ | ✅ Fixed via `StopPlayback(resetCursor: true)` in `ResetDocumentState` → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch) | — | — |
| S-9 | ~~**Long keysound tails keep ringing after stop**~~ | ✅ Fixed via `_keySoundPlayer.StopAll()` inside `StopPlayback(bool)` → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch) | — | — |
| S-10 | ~~**Missing keysounds have no visual cue**~~ | ✅ Marked `⚠️` in list and reported via `DocumentNotice` on open (N-4) | — | — |
| S-11 | ~~**Guessed keysound paths have no visual cue**~~ | ✅ Marked `🔍` (`IsPathGuessed`) in list | — | — |
| S-12 | ~~**Notes referencing missing `#WAV` IDs look normal on grid**~~ | ✅ Drawn with red border (`UnregisteredOutlinePen`) and X-hatch (`UnregisteredHatchPen`) in `NoteGridControl` (T) | — | — |

### 🕒 Time-Wasting Friction

| # | Symptom | Why | Fix Direction |
|:--:|:---|:---|:---|
| S-13 | ~~**Every window title just says `hwa2.bms`**~~ | ✅ `WindowTitle` now shows `<song_folder>/<filename>` (P) | — |
| S-14 | ~~**File dialogs forget last folder**~~ | ✅ `RememberFolder` + full-window drag & drop | — |
| S-15 | ~~**No volume controls**~~ | ✅ Separate BGM & keysound volume sliders | — |
| S-16 | ~~**Opening folder silently picks one chart**~~ | ✅ Picker dialog or `DocumentNotice` when multiple charts exist (N-4) | — |

### 🎧 Playback Snags (2026-09-24 Inspection)

Issues interrupting the play-listen-adjust workflow (`P` = Playback).
Items covered above (S-8, S-9, [grid scrub offset](#-findings-from-the-2026-09-22-inspection-needs-confirmation), [✅ keysound latency](resolved_issues.md#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09), speed locked during play, `#STOP`) are omitted here.
(P-1 and P-8 were fixed in the 2026-10-16 hotfix.)

| # | Symptom | Why | How to Verify | Fix Direction |
|:--:|:---|:---|:---|:---|
| P-1 | ~~**Clicking grid to stop during playback places/deletes notes**~~ | ✅ Fixed via tunnel `e.Handled = true` in `MainWindow.Scrubbing` + `PlaceNote`/`RemoveNote` guards → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch) | — | — |
| P-2 | ~~**Space re-triggers the last clicked button/checkbox instead of play/stop**~~ (✅ K-7) | `Focusable="False"` on toolbar/sidebar controls + top-priority Space outside `TextBox`/`NumericUpDown` | — | — |
| P-3 | ~~**Space ignored when a tool window has focus**~~ (✅ K-8) | Routed Space from tool windows to main window playback command | — | — |
| P-4 | ~~**Edited WAV files play stale cached audio until restart**~~ (✅ K-9) | `KeySoundPlayer.ClearCache()` called on `ResetDocumentState()` | — | — |
| P-5 | ~~**Edits during playback aren't reflected in active playback**~~ (✅ K-10) | Real-time `_playbackNotes` sync inside `NotifyNotesChanged` | — | — |
| P-6 | ~~**Charts longer than audio get cut off visually & audibly**~~ | ✅ `ComputeTimelineLength`, `TotalTimelineDurationSeconds`, `EffectivePlaybackDuration` (T) | — | — |
| P-7 | ~~**Silent playback failures**~~ | ✅ Error dialog on device error (L) + `DocumentNotice` when no BGM loaded (P) | — | — |
| P-8 | ~~**Pressing Space at song end fails to rewind to 0s**~~ | ✅ `Play()` restarts from 0s if cursor is within 0.05s of song end → [resolved_issues J](resolved_issues.md#-j-urgent-playback--editing-safety-patch) | — | — |
| P-9 | ~~**Keysound delay varies across dense vs. sparse sections**~~ (✅ L) | Keep device open during playback + sample-accurate scheduling | — | — |
| P-10 | ~~**Keysounds bunch up when playing right after opening**~~ (✅ L) | Skip uncached keysounds during playback; decode in background | — | — |
| P-11 | ~~**Overlapping keysounds clip harshly**~~ (✅ L) | Soft limiter after mixing | — | — |
| P-12 | ~~**Conditional block charts play all branches at once**~~ | ✅ `ActivePlaybackBranchId` filters to common + first valid branch (T) | — | — |

---

## ✅ 25-2. Video Overflowing Outside ScrollViewer (Resolved)

Fixed in [VideoPreviewControl.cs](../../bms%20editer/Views/Controls/VideoPreviewControl.cs) by subscribing to ancestor `ScrollViewer.ScrollChanged`, `TopLevel.ScalingChanged`, and `Window.PositionChanged`, cropping `_controller.Bounds` to the viewport/window intersection (and hiding when intersection is empty) → [resolved_issues P](resolved_issues.md#-p-full-file-audit-update-resilience--v017-release-2026-11-24).

---

## 💤 Consider Later: Top Lane-Selection Box in Panel

Regarding the top section of 🎛️ Control Panel ([background](resolved_issues.md#-f-control-panel-finding-notes-by-keysounds-from-statistics)):

The "per-lane note count + [Select Lane Notes]" box is **kept open for redesign**.
Currently only one lane can be selected at a time, making the Search window's column toggles better for multi-lane selection, and editable lanes are currently fixed to `16,11,12,13,14,15,18`.
**Its final layout will be decided later**; left as-is for now.

Future considerations: multi-lane selection, 1P/2P grouping, clearer role split with Search window.

---

## ✅ Verification Log

Items verified in code and automated tests, awaiting **final hands-on confirmation in the real desktop UI** (only items involving screen/audio/input remain):

| # | Item | What to Check | Result | Date |
|---|------|----------------|--------|------|
| 27 | Onset marker positions | Confirm markers align with actual hits (were 12–15ms early at song end) | | |
| 2 | Snap-to-grid off | Uncheck and click between grid lines; confirm note stays off-grid | | |
| 3 | Lock vertical position | With lock on, confirm arrow keys move lanes while blocking time shift | | |
| 4 | Tuplet movement | Move 12-split triplets under 16-split grid; confirm triplet spacing remains | | |
| 7-1 | Window shortcuts | Confirm Delete/arrows/Space still work after interacting with Palette | | |
| 13 | Close confirmation | Dirty close shows 3-choice prompt; clean close exits immediately | | |
| 14·35 | Meter/BPM changes | Confirm grid, notes, and keysounds match audio in variable charts | | |
| 24 | Scrubbing | Confirm middle-drag makes no clicking artifacts and plays from release spot | | |
| 25-2 | Video clipping | Scroll right panel and confirm video clips cleanly | | |
| 29 | Play/Stop | Confirm Playback menu & Space work | | |
| 31 | Horizontal zoom | Confirm grid width updates immediately with slider | | |
| 32 | Waveform scrub coords | Enlarge window, click waveform spot, confirm matching audio plays | | |
| 33 | OGG loading | Open 5-minute song and confirm UI stays responsive | | |
| 36 | Ctrl/Shift selection | Confirm Ctrl+drag selects and adds to selection in edit mode | | |
| 37 | Open folder | Confirm picking a folder without BMS changes nothing | | |
| 38 | Control Panel batch select | Pick lane/keysound in 🎛️, click Select, confirm grid scrolls and highlights red | | |
| 39 | Control Panel preview | Confirm clicking row plays audio and recounting during edits doesn't auto-play | | |
| 40 | Keysound latency | 0.9ms measured in [resolved_issues L](resolved_issues.md#-l-full-frame-drop--playback-bottleneck-audit-2026-11-09) | | |
| S-3 | Autosave & recovery | Edit chart, wait >2m, kill via Task Manager → confirm "Recover Work" restores edits, audio, video, and `*` title | | |
| S-1 | Error dialog | Trigger unhandled error → confirm Error dialog appears, Continue keeps editing, and `logs/` records entry | | |
| S-4 | Save history | Save twice, open autosave/logs folder → confirm two `before-save` snapshots exist | | |
| S-5 | Search confirm | Broad Delete / Batch Replace prompts with count when ≥20, executes directly when <20 | | |
| H-1 | Back-to-back folder open | Open a 5m folder then immediately another folder → confirm the second song's audio/video wins | | |
| H-2 | Click late in song | On variable-BPM/`#xxx02` chart with long audio, click near end → confirm note lands where clicked | | |
| H-3 | `#PLAYER 4`·`#RANK 4` | Confirm `4 - Battle` and `4 - VeryEasy` display and save as 4 | | |

---

## 🚫 Investigated & Confirmed Not a Bug

Items suspected during inspection that proved healthy in practice—kept here so we don't re-investigate them:

| Suspected Issue | Finding |
|-----------|------|
| Off-by-one `#PLAYER` round-trip (file 1–4 vs. combo index 0+) | **Healthy.** `PullHeaderFromChart` (`Player - 1`) and `BmsWriter` (`player + 1`) match (`1→0→1` .. `4→3→4`; `4` was added to the combo box on 2026-09-28 → [H-3](resolved_issues.md#-h-issues-found-and-fixed-in-the-2026-09-28-inspection)) |
| Truncation when data line length isn't divisible by chunk size | **True**, but only on malformed input (e.g., 9 chars → reads 4 pairs, drops 1 trailing char); low priority |
| Build warning `MSB3277` (`WindowsBase` 4.0 vs 5.0) | **Resolved (K-11).** Suppressed via `NoWarn`/`MSBuildWarningsAsMessages` in `.csproj`; 0 build warnings |
