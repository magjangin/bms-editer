[한국어](../../docs/specifications/hold_pairing_spec.md) · [English](../../docs-en/specifications/hold_pairing_spec.md) · [日本語](../../docs-ja/specifications/hold_pairing_spec.md) · [简体中文](../../docs-zh-CN/specifications/hold_pairing_spec.md)

> This is a translation of the Korean document.

# 🔗 Hold Pairing — Detection · Linting · Rendering Specification

> [!NOTE]
> Specification for the feature where the editor **reads the "role" carried by each keysound to pair hold starts and ends**, draws connecting bodies on the grid,
> and highlights mismatched pairs while editing.
>
> **No game names appear in this document.** Per-game values (which keysounds start holds, which keywords apply)
> all live in the table and profile files of [🎮 Game Profiles](game_profiles.md).
> Adding new games never changes this document—that is why it is kept separate.
>
> Background & measured records: [⏱️ Chart Authoring Time — Warning & Improvement Tasks](../issues/authoring_time.md)

> [!IMPORTANT]
> **Implementation Status (v0.1.4):** Pairing engine, linter, and body rendering (§11 P1–P3) are implemented.
> **Palette role badges (P0) landed in v0.2.50; drag-to-place holds (P4) is not yet implemented.**
> Code locations: [`HoldPairingEngine`](../../bms%20editer/Services/Holds/HoldPairingEngine.cs) ·
> [`HoldRoleClassifier`](../../bms%20editer/Services/Holds/HoldRoleClassifier.cs) ·
> [`HoldPolicies`](../../bms%20editer/Services/Holds/HoldPolicies.cs) ·
> [`GameProfileCatalog`](../../bms%20editer/Services/Holds/GameProfileCatalog.cs) ·
> Models [`GameProfile`](../../bms%20editer/Models/GameProfile.cs) · [`HoldModels`](../../bms%20editer/Models/HoldModels.cs)

---

## 1. Scope

### In Scope

* Pair hold heads and tails that are **authored as two tap notes** on keyboard channels.
* Render paired spans on the grid as a connecting **Body**.
* Run linting **on every edit** and list mismatched pairs without needing to launch the game.
* Handle **all start-and-end paired objects** (sandbags, multi-hits, gates, arcs) with the same engine.

### Non-Goals

| Out of Scope | Reason |
|:---|:---|
| Standard LN channels `51–59` · `#LNOBJ` | [`BmsParser`](../../bms%20editer/Services/BmsParser.cs) only edits `16,11,12,13,14,15,18`; `5x` lines pass through via `PreservedLines`. Will be handled separately if they become editable |
| **Converting** files to a "canonical format" | Preserving original text comes first. This feature **only reads and visualizes** (→ §3) |
| Cross-branch pairing in conditional blocks (`#RANDOM`/`#IF`) | Only one branch plays at a time. The engine never pairs notes with different `BranchId`s |
| Onset-based auto-placement | Onsets only detect volume spikes and cannot detect holds. [🅿️ item in authoring_time.md](../issues/authoring_time.md) |

---

## 2. Four Role Sources, Five Pairing Policies

In BMS, there are only a few physical places to encode "this note starts/ends a hold."
A profile's `role.type` picks one of them:

| `role.type` | What It Reads | What Decides Head/Tail |
|:---|:---|:---|
| **`KeyValue`** | Slot code **value** itself (`headKeys` / `tailKeys`) | Value |
| **`FileNameKeyword`** | Keywords in the **`#WAV` filename** referenced by the code | Keyword |
| **`FileNameBase`** | **Base name** after stripping end markers (`stripSuffixes`) to identify kind only | **Order of appearance** |
| **`FileNameUid`** | Leading **UID** in filename (`uidTable`) to identify kind only | **Order of appearance** |

In the bottom two, filenames only determine object kind (hold vs. sandbag), while Head/Tail is decided by **how many times that kind has appeared in the same lane**.
Thus those two can only be used with the `Alternate` pairing policy, and the other two only with non-`Alternate` policies.
Invalid combinations are rejected when loading profiles (`GameProfileCatalog.Validate`).

There are five pairing policies (`policy`) detailed in §5—all lifted directly from real game mod code.

> Virtually any new game fits one of these combinations, making per-game integration cost `code +0 / data +1`.
> Known possible exception: encoding hold duration directly in the keysound (`hold_4beat.wav` with no tail note) has
> no counterpart to pair with and would require a new mechanism; no such case has appeared yet.

---

## 3. Core Decision ① — The Game Consumes, the Editor Preserves

A game's runtime parser **removes matched tail notes from its list** so no ghost tap spawns at the hold end. That works because a game **reads once and discards**.

**An editor must do the opposite.** [`BmsWriter`](../../bms%20editer/Services/BmsWriter.cs) writes **one slot per note** in `chart.Notes`, inspecting neither `Type` nor hold length. Removing tail notes from `Notes` would **erase them from the file on save**.

> [!CAUTION]
> Copying a game parser's "consume / remove from list" behavior into the editor corrupts charts.
> The game discards; the editor **must write them back out**.

### Therefore: Never Touch `Chart.Notes`

Holds are not stored by mutating notes—they are **derived metadata layered atop notes**:

```csharp
// Models/HoldModels.cs
// One paired hold: merely "points to" two notes.
// Kind is the rule-assigned label ("Hold", "Sandbag", "Gate", "Fairy" ...).
// Kept as string rather than an enum because object types vary across games.
public readonly record struct HoldLink(BmsNote Head, BmsNote Tail, string Kind);
```

Benefits:

* **Round-trip safety for free.** Not a single line of `BmsWriter` changes, introducing zero save risk.
* **No need to add** `EndMeasure`/`EndPosition` fields to `BmsNote`.
* When a profile is wrong, **only the display is wrong, never the file**. Turning it off restores everything.

This matches the repository's existing philosophy—`PreservedLines` (keep unknown lines verbatim) and `IsPathGuessed` (never bake guessed paths into saved files).

### Invariants

| # | Invariant | Verified By |
|:--:|:---|:---|
| **I-1** | Hold detection **never alters save output**. Path-inferred profiles are never written to disk, and saving/reloading preserves identical pairs | `HoldDocumentTests.경로로_추정한_프로파일은_…`, `RealGameChartTests.저장했다_다시_읽어도_…` |
| **I-2** | With no profile, 0 holds are detected and rendering/saving are **identical to before this feature** | `HoldPairingTests.프로파일이_없으면_아무것도_짝짓지_않는다` |
| **I-3** | The link table can be **discarded and rebuilt anytime**. The sole source of truth is `Chart.Notes` | `HoldPairingTests.짝_맞추기는_노트를_바꾸지_않는다` |

> The "Long" filter in the Search window checks the **link table**, not note type (`MainWindowViewModel.IsHoldNote`).
> If no holds are paired, the filter stays disabled with the hint "Select a game profile to read hold pairs."

---

## 4. Core Decision ② — The Engine Evaluates "Per-Lane Sequences"

A single-note function like `Resolve(wavKey, fileName) -> Role` **cannot express order-of-appearance rules**, because role depends not only on the keysound
but on **which occurrence it is in that lane**.
Hence the engine gathers notes per rule into **a chronological list per stream (lane or all channels)** and passes it to the policy:

```csharp
// Services/Holds/HoldPairingEngine.cs
HoldPairingResult Pair(IReadOnlyList<BmsNote> notes,
                       IReadOnlyDictionary<string, string> wavTexts,  // Key -> exact text from #WAV
                       GameProfile? profile);
```

For each rule (`holdRules[]`):

1. Keep only notes on channels in `channels` (or all editable channels if empty).
2. `HoldRoleClassifier` assigns each note's role: `Head` / `Tail` / `Member` (ordered sequence member) / irrelevant.
3. Group by **`BranchId` and lane** (`scope: "AllChannels"` merges all lanes into one stream).
4. Sort by timestamp (`Measure + Position`). At identical timestamps, only `FifoQueue` puts Heads before Tails; others preserve file order.
5. `HoldPolicies.Apply` produces pairs and diagnostics according to the policy.

### Normalize Keys Before Comparing

Profiles write keys like `"02"`, while charts may use 3-digit mode (`"002"`).
`NormalizeKey` **uppercases and strips leading zeros** before comparing so digit width never matters.
Since both 2-digit and 3-digit profiles exist, this is mandatory.

---

## 5. Pairing Policies (`policy`)

Even if policies look similar, they must not be merged. Given the exact same layout of **two Heads followed by one Tail**, each policy yields a different result.
If the editor pairs differently from the game, the rendered body will point to the wrong note.

| Policy | Rule | Two Heads · One Tail |
|:---|:---|:---|
| **`NearestUnconsumedTail`** (default) | Each Head takes the nearest unused Tail **after** it; each Tail is consumed once | 1st Head takes the Tail; 2nd Head is an orphan |
| **`NearestTailShared`** | Each Head takes the nearest Tail after it; Tails are **not consumed** | Both Heads share the same Tail (`SharedTail` caution) |
| **`FifoQueue`** | Heads queue up; each Tail pairs with the oldest waiting Head. Any Tail without a prior Head **drops both** | Pairs with 1st Head; 2nd Head is an orphan |
| **`ReplacePending`** | **One pending slot** per stream; a new Head before a Tail discards the prior Head | 2nd Head takes the Tail; 1st Head is discarded (`ReplacedHead`) |
| **`Alternate`** | Ignores head/tail markers in filenames; per kind, odd = Head, even = Tail | 1st ↔ 2nd (even if labeled Head); Tail starts a new pair |

Common rules:

1. **Each stream (lane) is independent**—never pairs across lanes (except `AllChannels` rules).
2. **Measure boundaries do not matter**—cross-measure holds are normal.
3. A Tail at the exact same timestamp is not a valid match (`NearestUnconsumedTail` and `NearestTailShared` require strictly after Head).
4. Leftover Heads and unmatched Tails are **orphans**, surfaced as §7 diagnostics.

> [!IMPORTANT]
> When a game uses a **single pending slot** (`ReplacePending`), the editor mirrors it faithfully—except instead of silently dropping
> the overwritten Head, it flags it as `ReplacedHead`. In-game that Head silently disappears, which is exactly what the linter must catch.

---

## 6. Per-Detection-Method Specifications

### `KeyValue` — Match Slot Code Value

```json
"role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] }
```

* Set-to-set mapping. **Must allow N:M**—profiles exist where 8 head keys close with any of 2 tail keys.
* Zero heuristics: structurally free of false positives or false negatives.
* Multiple rules with different `kind` values can coexist in one profile (Hold / Gate / Arc).

### `FileNameKeyword` — Match Filename Keywords

```json
"role": {
  "type": "FileNameKeyword",
  "requiredKeyword": "hold",
  "headKeywords": [ "홀드 시작", "hold start", "hold_start", "ln start" ],
  "tailKeywords": [ "홀드 끝",   "hold end",   "hold_end",   "ln end" ],
  "tailFirst": true
}
```

Four mandatory rules, all derived from real game rules:

| Rule | Why |
|:---|:---|
| **Substring match**, case-insensitive. Never anchor end (`$`) | Real filenames include `hihat_1 홀드 시작.wav` (extension after keyword) or `hold_start_01.wav` |
| **Assume no delimiter** | Spaces, `_`, `-`, and no separator all occur in the wild; list all variants |
| **Include Korean keywords** (`홀드`/`시작`/`끝`) | Two real profiles use Korean keywords |
| **Explicit check order** (`tailFirst`) | Filenames containing both keywords exist, and games check in opposite orders |

When `requiredKeyword` is set, any filename without it is a normal tap note. Separate several words with `|` to accept any one of them (`"hold|홀드"`).

> [!CAUTION]
> **Never include single-letter or generic suffixes (`_s`, `_e`, `_in`, `_out`) in default keywords.**
> They falsely match `fade_out.wav`, `kick_in.wav`, and `intro_s.wav` as holds.
> Moreover, some profiles already use filename suffixes for **other meanings** (offset delta `_dt0.7`).

> [!NOTE]
> **BaseName symmetry is not enforced.** Real rules match "any tail in the same channel."
> Flagging `hihat_1 홀드 시작` ↔ `hihat_2 홀드 끝` as an orphan when the game pairs it cleanly would be a **false alarm**.

### `FileNameBase` — Kind by Base Name, Head/Tail by Order

```json
"role": { "type": "FileNameBase", "baseNames": [ "Hold" ], "stripSuffixes": [ " end" ] }
```

1. Stripping a suffix in `stripSuffixes` from the filename (excluding extension) marks its **label** as Tail.
2. The remaining base name must match `baseNames` (case-insensitive) to enter this rule's sequence.
3. `Alternate` decides Head/Tail **by order**. The label is used solely to detect §7 `ParityBreak`.

### `FileNameUid` — Kind by UID, Head/Tail by Order

A profile's `uidTable` mirrors the game parser's branching order directly. **Order is the rule.**

1. Extract the leading UID via `pattern` (specify positions as 0-based `offset`/`length`—phrases like "Nth digit" are ambiguous).
2. Resolve kind in order: `finalPrefixes` → `blockingKeywords` → `prefixTypes` → `typeCodes`.
   Prefix types take **precedence** over type digits; overlapping UIDs actually occur.
3. Use `nameFallbacks` (filename keywords) only when the UID does not match.
4. Notes whose kind matches the rule's `kind` enter the sequence. **Different kinds count separately.**
5. `headLabels`/`tailLabels` in filenames (e.g., `` `시작` ``/`` `끝` ``) do not decide pairing—they only detect `ParityBreak`.

> [!CAUTION]
> **Only order-of-appearance schemes cascade.** Inserting a single hold mid-sequence
> **flips every subsequent pair's start↔end**. That causes the "edited measure 47, broke measure 60 onward" failure.
> Hence the linter flags **"the first mismatched spot" rather than "every flipped note"** (§7 `ParityBreak`).

---

## 7. Pair Linter

### Diagnostics (`HoldDiagnosticKind`)

| Diagnostic | Meaning | Severity | Emitted By |
|:---|:---|:---:|:---|
| `OrphanHead` | Head with no matching Tail | 🔴 | All |
| `OrphanTail` | Tail with no matching Head | 🔴 | All except `Alternate` |
| `ReplacedHead` | Another Head appeared before Tail, discarding prior Head | 🔴 | `ReplacePending` |
| `ParityBreak` | **First** spot where filename label and order diverge (once per rule/lane) | 🔴 | `Alternate` |
| `SharedTail` | Multiple Heads share one Tail | 🟡 | `NearestTailShared` |
| `ZeroLength` | Head and Tail sit at the exact same position | 🟡 | `ReplacePending` · `Alternate` |

> Moving a Tail before its Head (a hypothetical `ReversedPair`) is not a separate kind; since policies only search forward from Head,
> that case surfaces naturally as `OrphanHead` / `OrphanTail`.

### Display Rules

* Diagnostic messages describe **"what will happen in-game," not "what the editor failed to do,"** appending the profile's
  `orphanHeadOutcome` / `orphanTailOutcome` text so authors don't need to inspect game logs.
* Listed in the right panel as `🔴 012마디 · 11 · <message>` (Measure 012 · Lane 11). Selecting an item selects that note and
  **scrolls the grid to it** (`SetNoteSelection(..., NoteSelectionSource.Search)`).
* 🔴 notes get an **orange dashed outline** on the grid; 🟡 notes appear in the list only (preventing warning clutter).
* Status bar shows `홀드 짝 N개 · 🔴 문제 n · 🟡 주의 m` (N pairs · n errors · m cautions). **Never blocks saving**—incomplete pairs are expected mid-authoring.

### When It Recomputes

* Note edits: **one single place**—[`NotifyNotesChanged()`](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs), called by every edit path.
* When `WavList` changes (for filename-based rules).
* When switching profiles, opening, or creating a document.

Always performs a **full recompute**. Cost is O(n log n) in note count and negligible at real-world sizes (hundreds–thousands of notes).
Incremental updates risk cache desync, so full recompute stays unless it becomes a bottleneck.

---

## 8. Rendering

### Hold Bodies ([`NoteGridControl.DrawHoldBodies`](../../bms%20editer/Views/Controls/NoteGridControl.cs))

* Screen coordinates for both Head and Tail are computed **independently** using the same `NoteAxis.Position` (`= ChartTimeline.SecondsAt(measure + position)`).
* **Never stretch bodies via per-measure linear interpolation**, which misaligns hold ends across BPM changes (`#xxx03`/`#xxx08`) or meter changes (`#xxx02`).
  [`bpm_sync_principles.md`](../architecture/bpm_sync_principles.md) exists for the same reason.
* Rendered in both vertical and horizontal views at 44% of lane width centered in the lane so other notes remain visible.
* Color-coded by `Kind`: Hold yellow · Sandbag pink · Gate sky blue · Fairy purple · Double green · Spam orange.
* Cross-channel pairs (`AllChannels`) draw a **connecting line between the two notes** instead of a body.
* Bodies draw before notes so start/end note heads sit crisply on top.

### Keysound List & Palette Role Badges — ✅ v0.2.50

[`BmsWavItem.DisplayText`](../../bms%20editer/Models/BmsWavItem.cs) and the 🎨 Palette display role badges (`▶ 홀드 시작` / `■ 홀드 끝` using the rule's `Kind`) next to keysound IDs.
Roles come from `HoldRoleClassifier.DescribeKey` using the exact same `Classify` logic, refreshed via `RefreshWavRoleBadges` only when profile or `WavList` changes; the palette search box matches role text too.

> Some profiles put **Head as the second letter and Tail as the first** (`00B`=Head / `00A`=Tail).
> Picking by ID alone flips them; role badges stop that mistake **before you place a note**.
> Order-of-appearance profiles (`FileNameUid`/`FileNameBase`) omit badges since keysounds alone do not determine Head/Tail.
> If per-channel rules make one keysound act as both Head and Tail, no badge is shown rather than showing a wrong one.

---

## 9. How Existing Editing Features Can Break Pairs

Actual paths the linter must catch—all **currently present** features:

| Feature | How It Breaks Pairs | Linter Diagnostic |
|:---|:---|:---|
| [`ReplaceWavKey`](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) | Batch-replacing keysounds turns a Head into a Tail keysound | `OrphanHead` + `OrphanTail` |
| `CopyNotesByMeasureOffset` | Copying **only one half** of a pair | Copied half becomes an orphan |
| `MoveSelectedNotes` | Moving a Tail earlier than its Head | Orphan (`OrphanHead`/`OrphanTail` per policy) |
| `DeleteNotes` | Deleting only one half | Remaining half becomes an orphan |
| `PlaceNote` | Placing on an occupied cell **overwrites the existing note's keysound** | Unpaired half becomes an orphan |
| **Inserting** under order-of-appearance | Flips every subsequent pair | `ParityBreak` (first site only) |

> [!NOTE]
> This table is not a "list of actions to forbid." **Allowing batch edits while surfacing breaks immediately** is a deliberate design choice:
> blocking pair-breaking edits would slow down authoring, and slowness is already the main problem.

---

## 10. Where Profiles Live & How One Is Chosen

### Storage — Never Break the Single-Exe Promise

[README.en.md](../../README.en.md) promises *"copying this exe alone is enough to run it."* Relying solely on an external JSON folder would break that promise.

| Location | Usage |
|:---|:---|
| **Embedded** `bms editer/Profiles/*.json` | Embedded into exe via `<EmbeddedResource Include="Profiles\*.json" LogicalName="profiles/…" />` (instead of `AvaloniaResource` so unit tests read them directly without starting Avalonia) |
| **Override** `profiles\*.json` beside exe | Replaces the matching built-in `id` if present, letting users **add games without rebuilding** |

Unreadable profiles are excluded with reasons logged in `GameProfileCatalog.LoadErrors`. Profiles missing rules or mixing incompatible detection/policy types are rejected on load to avoid silent "zero holds detected" failures.

### Selection — Always Exactly One

Applying multiple profiles simultaneously guarantees **false positives** (`02` means hold start in one game and tap keysound #2 in another).

Each chart carries its own profile via a non-standard header (following `#BMSEDITER_OFFSET`'s precedent):

```bms
#BMSEDITER_PROFILE deflate
```

| Origin (`HoldProfileOrigin`) | When | Written to File? |
|:---|:---|:---:|
| `Header` | File has `#BMSEDITER_PROFILE` with a known id | Preserved |
| `UnknownHeader` | Header present with unknown id; pairs are not read | Preserved verbatim |
| `Path` | No header; folder name in chart path matches `pathHints` (immediate song folder checked last, nearest parent first, longest hint first) | **Not written** |
| `User` | User picked from the dropdown | Written |
| `None` | None of the above → all hold detection off (Invariant I-2) | — |

Game parsers ignore unknown headers, so chart injection is unaffected.

---

## 11. Milestones & Acceptance Criteria

| Stage | Scope | Status |
|:---:|:---|:---:|
| **P0** | Palette **role badges** (§8) | ✅ v0.2.50 |
| **P1** | `KeyValue` + pairing engine + linter + body render | ✅ v0.1.4 |
| **P2** | `FileNameKeyword` | ✅ v0.1.4 |
| **P3** | Order-of-appearance (`FileNameBase`·`FileNameUid` + `Alternate`) + `ParityBreak` | ✅ v0.1.4 |
| **P4** | Drag-to-place holds (§13) | ⬜ Planned (unblocked by Undo/Redo) |

P0–P3 are **read-and-visualize only**; P4 edits files directly ([B-1 Undo/Redo](../issues/authoring_time.md) complete).

### Acceptance Criteria

| # | Criterion | Verification | Status |
|:--:|:---|:---|:---:|
| **A-1** | Opening/saving with a profile active leaves **save output independent of profile** | `RealGameChartTests.저장했다_다시_읽어도_홀드_짝이_그대로다`, `HoldDocumentTests` | ✅ |
| **A-2** | Plain BMS without a profile produces **0 detections** | `HoldPairingTests.프로파일이_없으면_…` | ✅ |
| **A-3** | On real charts, editor pairs match **game mod code identically** | `RealGameChartTests` vs game-code oracles ([results](game_profiles.md)) | ✅ (code-verified) |
| **A-4** | **Intentionally inserting** one hold mid-sequence makes linter flag **that exact spot** | `HoldPairingTests` (`끼워 넣은 홀드는 그 자리를 지목한다`) | ✅ |
| **A-5** | Hold **body ends meet tail notes accurately** across BPM/meter changes | `HoldRenderingTests.BPM이_바뀌는_구간을_지나도_…` | ✅ |
| **A-6** | In-game holds match **on-screen bodies** | Author chart & run game | `Playtested` profile only |

---

## 12. Handling Confidence Levels

> [!WARNING]
> Once connecting bodies appear on screen, users trust them.
> When a profile is wrong, **"a confident wrong body" is worse than "showing nothing."**

* Every profile carries `verification`: `Playtested` / `Source` / `Assumed`.
* One-line status appears under the profile dropdown; **`Assumed` shows an orange warning** ("Do not blindly trust the hold bodies shown on screen").
* Full table is in [game_profiles.md](game_profiles.md), mirrored from JSON (**JSON is the source of truth**).

### Open Questions (Update Profile & This Doc Once Confirmed)

| # | Question | Status |
|:--:|:---|:---|
| **Q1** | Under order-of-appearance, do distinct object kinds (Hold vs. Sandbag) count **separately**? | Confirmed from game code — counted separately |
| **Q2** | **Which exact digits** identify type in UID-based games? | Pinned as 0-based `offset`/`length` in profile & playtested |
| **Q3** | In N:M end keys (arcs), **which head pairs with which tail**? | Confirmed from game code — `FifoQueue` |
| **Q4** | How do games handle zero-length holds (spawn, ignore, crash)? | ⬜ Unconfirmed — currently emits `ZeroLength` caution |
| **Q5** | Exact engine pairing rules for `Assumed` profiles | ⬜ Unconfirmed |

---

## 13. Placing Holds by Dragging — Input Conflicts Must Be Solved First

"Drag from start to end to auto-create both ends" is the best way to prevent structural breaks, **but conflicts head-on with current input:**

* Left-click in edit mode **places immediately on press** ([`NoteGridControl`](../../bms%20editer/Views/Controls/NoteGridControl.cs) `OnPointerPressed`).
* `Ctrl`/`Shift` + drag is **already bound to range selection**.

| Option | Pros | Cons |
|:---|:---|:---|
| (a) Separate hold-tool toggle | Leaves existing tap feel untouched | Adds mode-switching friction |
| **(b) 2-click "place head → place tail"** | Zero new input gestures; lightest to implement | Must display pending half-placed state |
| (c) Change edit left-click to press-drag-release | Most intuitive | **Changes tap placement feel**—a big shift when placing 340+ notes |

Current leaning is **(b)**—preserving existing input completely and reusing the orphan outline for the pending state.
Order-of-appearance profiles cannot use this feature since order, not the user, determines Head/Tail.

---

Related docs: [🎮 game_profiles.md](game_profiles.md) (per-game values & status) · [⏱️ authoring_time.md](../issues/authoring_time.md) (timings & improvements) · [known_issues.md](../issues/known_issues.md) (remaining work) · [bpm_sync_principles.md](../architecture/bpm_sync_principles.md) (time conversion rules)
