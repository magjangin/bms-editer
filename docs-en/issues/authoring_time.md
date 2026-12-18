[한국어](../../docs/issues/authoring_time.md) · [English](../../docs-en/issues/authoring_time.md) · [日本語](../../docs-ja/issues/authoring_time.md) · [简体中文](../../docs-zh-CN/issues/authoring_time.md)

> This is a translation of the Korean document.

# ⏱️ Chart Authoring Time — Warning & Improvement Tasks

> [!NOTE]
> **Added in v0.1.4:** To cut down "time spent verifying whether notes were placed right" (which took over half of total authoring time),
> **profile-based hold auto-detection, body rendering, and the pair linter** were implemented.
> However, no full chart has been authored from scratch and timed **since then**; the actual speedup awaits the next timed run.
> (*Note: *Muse Dash*, which took 4 hours for 340 notes, was excluded from official support due to authoring difficulty.*)

This document exists for one reason: **"capable of making it" and "practical to use" are two different things.**
Reading guides alone only shows the former; the latter only became clear after spending 4 hours authoring a real chart.
We keep that fact right beside the guides.

---

## 📊 Measured Records

Actual timed chart-authoring sessions:

| Date | Game | Scale | Time Spent | Notes |
|:---|:---|:---|:---|:---|
| 2026-09-05 | ~~**Muse Dash**~~ | ~340 notes | **~4 hours** | **Excluded from support** after this record (excessive difficulty). Only `Playtested` profile verified in-game |

> Per-game lanes, key widths, hold detection, and **verification status** are managed centrally in [🎮 game_profiles.md](../specifications/game_profiles.md).
> The 2026-09-16 run on real charts from STARTRAIL, STARGAZER, GUNVOLT, and DEFLATE (*MARENOIA* 392 notes, *Discotic Night* 555 notes, *shut up* 361 notes,
> *どりーむもーど* 552 notes, etc.) **did not time new charting**, but verified that the editor's pairings matched
> each game mod's code; see the "Real Game Chart Comparison" table in that doc.

### Estimated Time Breakdown

| Phase | Estimate | Notes |
|:---|:---:|:---|
| Syncing audio, BPM, and offset | 20–30 min | First real use of ⚡ Auto-fit Offset |
| Preparing & registering `#WAV` UID filenames | 20–30 min | Separate file needed per object kind |
| **Placing 340 notes** | **50–70 min** | 8–12s per note including brush switches |
| **Long-note & sandbag pairing and debugging** | **40–60 min** | |
| **In-game testing → root-cause hunting → returning** | **50–70 min** | 385 log lines on battle entry |
| Rework due to lack of Undo | 20–30 min | |

**Placement itself took roughly an hour; the remaining two-plus hours went to "checking whether it was placed right."**
Before making note placement faster, **making what you placed visible on screen** comes first.

---

## 🔍 Where the Time Goes

### 1. Note Kinds Are Invisible on Screen

Several games **encode note types inside `#WAV`, not on the note itself.**

There are only three places: **slot code value** / **`#WAV` filename** / **order of appearance in the same channel**.
All 7 built-in profiles use one of these; the full mapping lives in [🎮 game_profiles.md](../specifications/game_profiles.md).

At the time of measurement, the editor knew none of those rules.
[`BmsParser`](../../bms%20editer/Services/BmsParser.cs) read every note on keyboard channels as `NoteType.Normal`, and
[`NoteGridControl`](../../bms%20editer/Views/Controls/NoteGridControl.cs) colored **only the lane (red/blue/white)**.
(→ v0.1.4: notes remain `Normal`, but picking a profile draws paired holds as **bodies** and broken pairs with **orange dashed outlines**.)

> **Result: All 340 notes looked like identical dots.**
> Which dot starts a hold, which ends it, which is an obstacle, and which is a heart
> **never appeared on screen**—authors had to track everything in memory and filenames.

### 2. Mismatches Only Surface After Launching the Game

In Muse Dash, holds and sandbags pair by **odd occurrence = start, even occurrence = end on the same channel**
(mod's `BmsNoteMatcher`).

> [!CAUTION]
> **Inserting a single hold mid-chart flips start↔end for every hold after it.**
> Editing measure 47 breaks measure 60 onward—cause and symptom are far apart.

And the only place reporting this was **one line in the game log**—and only the last unpaired note per channel:

```
[BmsMatcher.Bug] 홀드 매칭 경고: 채널 13의 Tick ... 짝(종료 노트)을 찾지 못했습니다.
```

Because the editor didn't know the rule, **it stayed silent until save.**
All verification was pushed onto "launch the game," burning several minutes per round-trip.
(→ v0.1.4: the pair linter flags the **first site where the sequence breaks** as `ParityBreak`.)

### 3. ~~No Undo~~ (✅ Resolved)

See [known_issues.md](known_issues.md) and [resolved_issues.md §O](resolved_issues.md#-o-full-codebase-refactoring-bottleneck-removal--undoredo-implementation-2026-11-14).
`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z` now supports up to 100 steps of Undo/Redo (with selection restoration) across note placement, deletion, movement, keysound replacement, and measure copying.

---

## 🎮 Pain Points by Game

**Only Muse Dash has been playtested.** The rest have their pairing rules ported from game mod code and checked against real charts,
and this table will be updated as new charts are authored from scratch:

| Game | Verification | Watch-Out Area |
|:---|:---:|:---|
| ~~**Muse Dash**~~ | ✅ Playtested · ❌ **Unsupported** | 6-digit UIDs and order-of-appearance cascade (inserting one flips everything after). Linter catches the first break, but authoring burden remains |
| **STARTRAIL** | 🔶 Source | One pending slot per lane; placing two heads discards the first **silently** in-game (editor flags `ReplacedHead`) |
| **STARGAZER** | ⚠️ Assumed | Game engine pairs holds, so **exact pairing rule is unconfirmed**; do not blindly trust on-screen bodies |
| **GUNVOLT** | 🔶 Source | Multiple heads can share one tail (`SharedTail`); 8 fairy head kinds are distinguishable only by ID |
| **DEFLATE** | 🔶 Source | Hold pair IDs are **reversed** (`00B`=Head/`00A`=Tail); real chart lacked holds so **hold rules are not verified against a real chart** |
| **UNBEATABLE** | 🔶 Source | Order-of-appearance cascade applies; real chart lacked holds so **unverified against a real chart** |
| **PUMP IT UP RISE** | 🔶 Source | 5-key (channels `16, 11~14`) only, 1 pending slot per lane (`ReplacePending`), supports mixed 2/3-digit keysounds |

> [!NOTE]
> Per-game note-type rules were unified into **a single JSON Game Profile structure**.
> Picking a profile immediately shows **hold bodies, connecting lines, and pair diagnostics** on screen.
> → [hold_pairing_spec.md](../specifications/hold_pairing_spec.md) · [game_profiles.md](../specifications/game_profiles.md)

---

## 🛠️ Improvement Progress

### A. Game Profiles — Teaching the Editor Game Semantics

Keysound → note-type rules live in **JSON profile files** read by the editor; adding a game only adds a profile.

| # | Item | Status | Summary |
|:---:|:---|:---:|:---|
| **A-1** | **Pair Linter** | **✅ Done in v0.1.4** | Automatically checks hold/gate/arc pairs on every edit and flags orphan notes |
| **A-2** | **Per-Kind Body Rendering** | **✅ Done in v0.1.4** | Connects hold heads/tails with **semi-transparent bodies and lines**, color-coded for gates/fairies |
| **A-3** | **Drag to Place Holds** | 🚧 Planned | Dragging start→end creates both notes automatically (unblocked now that Undo/Redo is done) |
| **A-4** | **Lane & Palette Profiles** | 🚧 Planned | Hide unused lanes per game and group palette items by **role** instead of filename |

A-1 and A-2 target verification round-trips (actual savings to be measured next). Remaining work targets placement ergonomics and editing speed.

### B. Editing Speed Itself

| # | Item | Why |
|:---:|:---|:---|
| **B-1** | **✅ Done — Undo / Redo** | 100-step `Ctrl+Z` / `Ctrl+Y` snapshots + selection restore (`MainWindowViewModel.UndoRedo.cs`) |
| **B-2** | **🔶 Mostly Done — Clipboard (`Ctrl+C/X/V`) · Mirror (`M`) · Quantize (`Q`)** | Added 2026-12-14. Paste inserts at the playback cursor; **lane rotation is not yet implemented** |
| **B-3** | **✅ Done — A-B Loop Playback** | Added 2026-12-16. `[`·`]`·`L`, Playback menu & right panel. Reaching B jumps back to A seamlessly (`MainWindowViewModel.Loop.cs`); a 0.2s keysound lead-in gap may occur on wrap |
| **B-4** | **Drag Notes with Mouse** | Currently notes move only via selection + arrow keys |
| **B-5** | **Keyboard Entry & Real-Time Recording** | 0.1–1.0x playback speed is already available to build on |

### 🅿️ Deferred: Onset Auto-Charting

Automatic note placement from waveform onsets is **shelved**.
Onsets only detect "when a sound hits" and **cannot detect long notes**,
yet long notes were precisely what consumed the most time above—missing the core bottleneck.

---

## 🚧 Tips in the Meantime

Ways to minimize wasted time today:

* **Complete long notes head→tail one pair at a time; never insert mid-stream.** If you must insert later,
  **re-check every pair after that measure**.
* Author dense hold sections **last**, so earlier edits don't disrupt downstream pairs.
* Save before major batch edits: `Ctrl+Z` (100-step Undo), pre-overwrite **save history (last 10 copies)**, and 2-minute autosave protect you together.
* Keep game logs on **summary only**, turning on Verbose only when needed.
  (Muse Dash mod `0.10.5`+ cut battle-entry logs from 385 lines → 5 lines.)

---

Related docs: [known_issues.md](known_issues.md) (all remaining items) · [beat_sync_workflow.md](../guides/beat_sync_workflow.md) (beat syncing) · [🔗 hold_pairing_spec.md](../specifications/hold_pairing_spec.md) (hold pairing spec) · [🎮 game_profiles.md](../specifications/game_profiles.md) (single game values table)
