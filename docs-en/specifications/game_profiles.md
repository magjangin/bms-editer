[한국어](../../docs/specifications/game_profiles.md) · [English](../../docs-en/specifications/game_profiles.md) · [日本語](../../docs-ja/specifications/game_profiles.md) · [简体中文](../../docs-zh-CN/specifications/game_profiles.md)

> This is a translation of the Korean document.

# 🎮 Game Profiles — Single Per-Game Values Table

> [!NOTE]
> **This is the single table collecting only values that differ by game.** Which lanes are used, how holds are identified,
> and how far each profile has been verified are managed here in one place.
>
> Game-agnostic pairing **rules and algorithms** live in [🔗 Hold Pairing Specification](hold_pairing_spec.md).
> Authoring **time** logs and improvement candidates live in [⏱️ authoring_time.md](../issues/authoring_time.md).

> [!IMPORTANT]
> **The source of truth is the profile JSONs (`bms editer/Profiles/*.json`).** This table is a human-readable mirror of those files.
> When changing values, update the JSON first and then sync this table. If they differ, the JSON is right.
>
> Adding a game touches three places: one row in the table below + one profile JSON + one guide in `guides/`.
> Other documents link here instead of keeping separate game tables.

---

## 📋 1. Profile Table

| Game | Profile ID | Edit Lanes | Key Width | Head/Tail Detection | Pairing Policy | Verification | Guide |
|:---|:---|:---|:---:|:---|:---|:---:|:---|
| **STARTRAIL** | `startrail` | `16` `11`~`15` `18` | 2 | KeyValue | ReplacePending (channel-agnostic for gates) | 🔶 Source | [sixtar_gate_startrail.md](../guides/sixtar_gate_startrail.md) |
| **STARGAZER** | `stargazer` | `16` `12` `13` `11` | 2 | FileNameKeyword | NearestUnconsumedTail (assumed) | ⚠️ Assumed | [sixtar_gate_stargazer.md](../guides/sixtar_gate_stargazer.md) |
| **GUNVOLT** | `gunvolt` | `16` `11` `12` / `14` `15` `18` | 2 | KeyValue (N:M for fairy) | Hold: NearestTailShared · Fairy: FifoQueue | 🔶 Source | [gunvolt_records_cychronicle.md](../guides/gunvolt_records_cychronicle.md) |
| **DEFLATE** | `deflate` | `16` `11` `12` `13` + `14` (drop) | 3 | FileNameKeyword | NearestUnconsumedTail | 🔶 Source | [deflate.md](../guides/deflate.md) |
| **UNBEATABLE** | `unbeatable` | `16` `11`~`15` | 2 | FileNameBase | Alternate (order of appearance) | 🔶 Source | *(guide pending)* |
| **PUMP IT UP RISE** | `pump_it_up_rise` | `16` `11`~`14` (5-key) | 2 / 3 | FileNameKeyword | ReplacePending | 🔶 Source | [pump_it_up_rise.md](../guides/pump_it_up_rise.md) |
| **Muse Dash** | `muse_dash` | `13` `14` `15` `18` | 2 | FileNameUid | Alternate (order of appearance) | ✅ Playtested · **Unsupported** | [muse_dash.md](../guides/muse_dash.md) |

### Verification Status — JSON `verification` Values

| Badge | JSON Value | Meaning | On-screen Notice |
|:---:|:---|:---|:---|
| ✅ Playtested | `Playtested` | Authored an actual chart and verified in-game | "Rules verified by authoring and playing a real chart in-game." |
| 🔶 Source | `Source` | Verified rules from the game mod's parser source, not yet playtested | "Rules verified from game mod code; not yet playtested in-game." |
| ⚠️ Assumed | `Assumed` | Pairing rules could not be confirmed in game code; approximated visually | **Orange** warning: "Do not blindly trust the hold bodies shown on screen." |

> [!NOTE]
> **Why Muse Dash is the only `Playtested` profile:** Muse Dash is the only game where a full 340-note chart was authored end-to-end (~4 hours).
> That very authoring burden is why it was **excluded from official chart authoring support** ([authoring_time.md](../issues/authoring_time.md)).
> Its profile remains built into the exe and selectable in the dropdown, and the `ParityBreak` linter works for it.

### Real Game Chart Comparison (2026-09-22, on this dev PC)

`RealGameChartTests` locates charts in installed game folders (`<game>\hwa\<song>\*.bms`) and compares the editor's pairings one-by-one against
**oracles transcribed directly from each game mod's pairing code** (`GameOracles`).
Because this does not launch the games, it supports `Source` verification—not `Playtested`.
On PCs without the games installed (such as CI), this test logs one line and skips.

| Game | Charts Found | Pairs (by Kind) | Mismatches vs Oracle | Notes |
|:---|:---:|:---|:---:|:---|
| STARTRAIL | 15 songs | 183 (Hold 163 · Gate 20) | 0 | MARENOIA 392 notes = 28 holds · 2 gates |
| GUNVOLT | 5 songs | 37 (Hold 32 · Fairy 5) | 0 | shut up 361 notes = 10 holds · 2 fairies |
| STARGAZER | 3 songs | 6 (Hold 6) | 0 | Oracle uses the same assumption (game engine pairs them) |
| Muse Dash | 4 songs | 44 (Hold 44) | 0 | |
| DEFLATE | 1 song | **0** | 0 | Chart contains no holds, so **hold rules are not verified against a real chart** |
| UNBEATABLE | 1 song (+1 copy) | **0** | 0 | Same as above |
| PUMP IT UP RISE | 0 songs (not installed/unverified) | — | 0 | Verified against `PIURiseCustom` oracle and unit tests (`HoldPairingTests`·`GameOracles`) |

---

## 🔧 2. Per-Profile Parameters

Values stored in the JSON files. See [hold_pairing_spec.md §2·§5](hold_pairing_spec.md) for definitions of detection methods and pairing policies.

### STARTRAIL (`startrail`) — KeyValue

| `kind` | Channels | Head Keys | Tail Keys | Policy | `scope` |
|:---|:---|:---:|:---:|:---|:---|
| `Hold` | `16` `11`~`15` `18` | `02` | `03` | `ReplacePending` | `Channel` — per lane |
| `Gate` | `16` `11`~`15` `18` | `04` | `05` | `ReplacePending` | `AllChannels` — single sequence across channels |

> The game parser has **only one pending slot per lane**, so another head before a tail discards the earlier head (`ReplacedHead` diagnostic).
> Gates (keysound `04`/`05`) converge onto game lane 9 regardless of which BMS channel they are placed on, hence `AllChannels`.
> Cross-channel pairs render as **connecting lines** instead of bodies on the grid.
>
> Channels `#xxx04`/`#xxx05` mentioned in the guide (gate lane effects) are outside editable lanes and pass through via `PreservedLines`.
> They are a separate layer from **keysound values** `04`/`05` placed on edit lanes.

### STARGAZER (`stargazer`) — FileNameKeyword

| Item | Value |
|:---|:---|
| Required keyword | **`hold` · `long` · `롱` · `홀드` · `长` · `長`** — any filename lacking this is a normal tap note |
| Head keywords | `시작` `start` `head` `开始` `開始` `起始` `起点` `头` `頭` |
| Tail keywords | `끝` `end` `tail` `结束` `終了` `终止` `终点` `尾` |
| `tailFirst` | **`false`** — mod checks head keywords first |
| Policy | `NearestUnconsumedTail` (**assumed**) |

> [!WARNING]
> The mod only attaches `StartPoint`/`EndPoint` markers per note; **the game engine performs pairing**, and its exact rule is unconfirmed.
> Therefore only this profile is `Assumed`, showing an orange warning on screen.
>
> Same detection scheme as DEFLATE, **except for the required keyword**: `synth_start.wav` is not a hold in either game.

### GUNVOLT (`gunvolt`) — KeyValue (N:M)

| `kind` | Head Keys | Tail Keys | Policy |
|:---|:---|:---|:---|
| `Hold` | `02` | `19` | `NearestTailShared` — does **not consume** the tail note |
| `Fairy` | `11` `12` `13` `14` `15` `16` `17` `18` (8 directions) | `1A` `1B` | `FifoQueue` — pairs with the oldest waiting head |

> [!IMPORTANT]
> * Holds do not consume tail notes, so **multiple heads can share one tail**. The game accepts this cleanly,
>   but the editor shows a `SharedTail` caution to confirm it was intentional.
> * Fairies are N:M (8 heads ↔ 2 tails). Heads queue in order, and at identical timestamps heads sort before tails.
>   If a tail does not follow a head, matching game code **drops both** (both become orphans).
> * 8-way flicks (`03`~`0A`) are unpaired single notes and ignored here. Channel `13` is not a note channel.

### DEFLATE (`deflate`) — FileNameKeyword

| Item | Value |
|:---|:---|
| Channels | `16` `11` `12` `13` `14` |
| Head keywords | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `hold_start` `ln start` `lnstart` |
| Tail keywords | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `hold_end` `ln end` `lnend` |
| Required keyword | None |
| `tailFirst` | **`true`** — a filename containing both counts as Tail |
| Policy | `NearestUnconsumedTail` — each head takes the nearest unused tail after it |

> [!CAUTION]
> **Hold pair keysound IDs are ordered opposite to their roles:** `00B`=Head / `00A`=Tail, `00D`=Head / `00C`=Tail …
> Picking by number alone easily flips them. Check the role badges (`▶ 홀드 시작` / `■ 홀드 끝`) in the keysound list and palette ([spec §8](hold_pairing_spec.md)).
> Placing them backward omits the body on the grid and triggers orphan warnings (orange dashed borders) right away.
>
> Notes placed in lanes `15` or `18` **silently vanish in-game without warning**. The drop lane (`14`) has no hold pairs.

### UNBEATABLE (`unbeatable`) — FileNameBase + Order of Appearance

| Item | Value |
|:---|:---|
| Channels | `16` `11` `12` `13` `14` `15` |
| `kind` | `Hold` · `Double` · `Spam` — determined by base filename |
| Stripped suffix | ` end` (including space) — base names are compared after stripping |
| Policy | `Alternate` — per lane & kind, odd occurrence = Head, even occurrence = Tail |

> The ` end` marker itself is not used by the game to pair notes. The editor uses it solely to report the **first site**
> where markers and parity diverge as `ParityBreak`. Channel `18` controls camera/direction effects, not notes.

### PUMP IT UP RISE (`pump_it_up_rise`) — FileNameKeyword + ReplacePending

| Item | Value |
|:---|:---|
| Channels | `16` `11` `12` `13` `14` (editor left→right 5-key: `↙ ↖ ◎ ↗ ↘`) |
| Key width | **Auto 2-digit / 3-digit** (`#WAV01`~`ZZ` default; switches to 3-digit when `#WAV001`~`ZZZ` is detected) |
| Head keywords | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `long start` `longstart` `ln start` `lnstart` (incl. space/`_`/`-` variants) |
| Tail keywords | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `long end` `longend` `ln end` `lnend` (incl. space/`_`/`-` variants) |
| `tailFirst` | **`false`** — mod checks head keywords first |
| Policy | `ReplacePending` — one pending slot per lane; a new head overwrites the prior head |

> Channels `15` and `18` are ignored.
> Orphan heads are ignored without producing steps in-game; orphan tails downgrade to normal taps (`X`) if the slot is empty.

### Muse Dash (`muse_dash`) — FileNameUid + Order of Appearance · **Unsupported**

> [!WARNING]
> Excluded from **official chart authoring support** because the 6-digit UID system and order-of-appearance cascade made authoring too slow (~4 hours for 340 notes).
> Values below reflect the built-in profile.

| Item | Value |
|:---|:---|
| UID | First 6 digits of filename (`^([0-9]{6})`) |
| First 4 digits (priority) | `0002`=Heart · `0003`=Score · `0004`=Scene switch → not paired |
| Type digits | 0-based `offset 2`, `length 2` — `02`=Hold, `04`=Sandbag, `03`/`09`=Obstacle, `17`=Ghost |
| Fallback keywords | Only when UID does not match: `heart`, `score`, `sandbag`, `hold`, etc. |
| Policy | `Alternate` — `Hold` and `Sandbag` count **separate sequences** (verified in game code) |

> [!CAUTION]
> **Only order-of-appearance schemes cascade.** Inserting one hold mid-sequence **flips every subsequent hold**.
> The linter flags only the **first mismatch** as `ParityBreak`. Trailing `_dt[sec]` is an offset delta,
> so suffixes must not be used as hold keywords in this game.

---

## 🚫 3. Rules Common to All Profiles

* **Only channels `16,11,12,13,14,15,18` are editable** ([`BmsParser`](../../bms%20editer/Services/BmsParser.cs)). A profile's channel list narrows **which of these are inspected**; it cannot add new channels.
* **Standard LN channels `51~59` and `#LNOBJ` are not used by any profile.** They pass through as preserved lines.
* **When no profile is active, all hold detection is disabled.** Standard BMS files behave exactly as before.
* Profile selection precedence ([spec §10](hold_pairing_spec.md)):
  1. `#BMSEDITER_PROFILE <id>` in the file — written when saved after picking from the dropdown.
  2. Otherwise inferred from folder names in the chart path (`pathHints`) — **shown on screen only, never written to file**.
     The song folder directly containing the chart is checked **last**, because song titles often match game names (`DEFLATE\hwa\Stargazer\`) and would otherwise misidentify the game.
* JSONs in `profiles\` next to the exe may be edited by hand. Unreadable files are skipped **individually**, with reasons recorded in `LoadErrors`.
  `null` lists are treated as empty; empty rules/roles, unknown policy names, or invalid `uidTable.pattern` regexes are rejected on load.
* Branches of conditional blocks (`#RANDOM`/`#IF`) are never paired across one another.

---

## ➕ 4. Procedure for Adding a Game

1. Read the game mod's parser source and write one **guide document** in `guides/`.
2. Add `bms editer/Profiles/<id>.json`. **Do not modify code.** Pick an existing detection method (`role.type`) and
   pairing policy (`policy`). If none fits, document it in [spec §2·§5](hold_pairing_spec.md) first and then implement it.
   `FileNameUid`/`FileNameBase` pair only with `Alternate`, and the others only with non-`Alternate` policies (validated on load).
3. Start `verification` as `Source` if confirmed from game code, or `Assumed` otherwise.
4. Add **one row to §1** and a parameter section to §2 of this document.
5. To add real-chart comparison, port the game code into `GameOracles` and register the game folder in `GameChartCorpus`.
6. Once a chart has been authored and verified in-game, promote `verification` to `Playtested`.

> Placing a JSON with the same `id` inside `profiles\` next to the exe overrides the built-in profile for testing without rebuilding.

---

Related docs: [🔗 hold_pairing_spec.md](hold_pairing_spec.md) (pairing rules) · [⏱️ authoring_time.md](../issues/authoring_time.md) (authoring time & improvements) · [grid_specification.md](grid_specification.md) (grid split rules)
