[한국어](../../docs/guides/deflate.md) · [English](../../docs-en/guides/deflate.md) · [日本語](../../docs-ja/guides/deflate.md) · [简体中文](../../docs-zh-CN/guides/deflate.md)

> This is a translation of the Korean document.

# DEFLATE BMS Authoring & Integration Guide

Based on `Core/Bms/BmsParser.cs`, `Core/Bms/BmsLaneMapper.cs`, and `docs/bms_mapping_spec.md` in the mod project `DEFLATE custom chart` (a separate repository), this guide explains **custom BMS chart authoring rules for injection into DEFLATE**.

> [!NOTE]
> **Supported in v0.1.4 · 🔶 Source**: Includes a dedicated `deflate` game profile so long notes pair automatically from `홀드 시작`/`끝` (`hold start`/`end`) keywords in `#WAV` filenames and render semi-transparent bodies on the grid.
> Pairing rules were ported from game mod code. Because the real DEFLATE chart on the dev PC (どりーむもーど, 552 notes) contains no holds, **hold rules are not yet verified against a real chart**, nor playtested.
> Add `#BMSEDITER_PROFILE deflate` at the top of the chart or pick the profile in the main window dropdown.
> Profile spec details → **[🎮 Single Game Profile Table](../specifications/game_profiles.md#deflate-deflate--filenamekeyword)**

---

## 🥁 1. Channel ↔ Lane Mapping (`BmsLaneMapper`)

**Channel equals lane.** Only the 5 channels below are recognized; notes on any other channel are ignored.

| BMS Editer Lane ID | BMS Channel | Lane Slot ID | HiHat Mode | KickSnare Mode |
|:---:|:---:|:---:|:---|:---|
| **16** | `#xxx16` | `lane_1` | **HiHat 1** | **Kick Left** |
| **11** | `#xxx11` | `lane_2` | **HiHat 2** | **Kick Right** |
| **12** | `#xxx12` | `lane_3` | **HiHat 3** | **Snare Left** |
| **13** | `#xxx13` | `lane_4` | **HiHat 4** | **Snare Right** |
| **14** | `#xxx14` | `drop` | **Drop-only lane** | — |

### Why There Are No Dedicated Kick/Snare Channels

DEFLATE has **only 4 play lanes**. Those 4 lanes switch between HiHat and Kick/Snare depending on the game's `DrumMode` (`HiHat` / `KickSnare`). Internally there are 8 controllers (`lane_hihat_1~4`, `lane_kick_left/right`, `lane_snare_left/right`), **sharing the same 4 physical lanes across two modes**. A note on channel `11` injects into both `lane_hihat_2` and `lane_kick_right`, and the game's mode determines which is shown.

> [!IMPORTANT]
> * **Lanes are determined solely by channel.** There is **no fallback** inferring lanes from `#WAV` filenames.
> * Therefore, use only the 5 lanes **`16, 11, 12, 13` (4 play lanes) and `14` (drop)** in BMS Editer. Notes on `15` or `18` disappear silently without warning.
> * Standard BMS LN channels (`51`–`69`) and `#LNOBJ` parsing code remain in the parser, **but 5x channels are absent from the lane map and are effectively ignored**. Author holds via keysound filenames as in Section 3 below.

---

## 🎵 2. `#WAV` Sample Definition Table

> [!NOTE]
> `#WAV` filenames **do not choose lanes**. Channels choose lanes; filenames do only two things: ① specify the keysound audio and ② **mark hold start/end**.

### 2.1 Tap Notes (`#WAV001` – `#WAV009`)

| `#WAV` ID | Sample Filename | Note Kind | `#WAV` ID | Sample Filename | Note Kind |
|:---:|:---|:---|:---:|:---|:---|
| `001` | `hihat_1.wav` | HiHat 1 | `006` | `kick_right.wav` | Kick Right |
| `002` | `hihat_2.wav` | HiHat 2 | `007` | `snare_left.wav` | Snare Left |
| `003` | `hihat_3.wav` | HiHat 3 | `008` | `snare_right.wav` | Snare Right |
| `004` | `hihat_4.wav` | HiHat 4 | `009` | `drop.wav` | Drop only |
| `005` | `kick_left.wav` | Kick Left | | | |

### 2.2 Hold Pairs (`#WAV00A` – `#WAV00P`)

| Target | Start (Head) | End (Tail) | Target | Start (Head) | End (Tail) |
|:---|:---:|:---:|:---|:---:|:---:|
| HiHat 1 | `00B` | `00A` | Kick Left | `00J` | `00I` |
| HiHat 2 | `00D` | `00C` | Kick Right | `00L` | `00K` |
| HiHat 3 | `00F` | `00E` | Snare Left | `00N` | `00M` |
| HiHat 4 | `00H` | `00G` | Snare Right | `00P` | `00O` |

Filenames follow `hihat_1 홀드 시작.wav` / `hihat_1 홀드 끝.wav`.

> [!CAUTION]
> **In each pair, Head comes second alphabetically and Tail comes first** (`00B`=Head / `00A`=Tail). Be careful not to flip them when picking by ID alone in the palette.
> The drop lane (`14`) has no hold pairs—use only tap `009`.

---

## 🎯 3. Long Note (Hold) Authoring Rules — `#WAV` Filename Based

The DEFLATE parser identifies hold heads and tails from **keywords in `#WAV` filenames** (`BmsParser.PairHoldNotesByKeysound`).

### 3.1 Recognized Keywords (Case-Insensitive · Substring Match)

| Role | Recognized Keywords |
|:---|:---|
| **Head (Hold start)** | `홀드 시작`, `홀드시작`, `hold 시작`, `hold시작`, `hold_시작`, `hold start`, `holdstart`, `hold_start`, `ln start`, `lnstart` |
| **Tail (Hold end)** | `홀드 끝`, `홀드끝`, `hold 끝`, `hold끝`, `hold_끝`, `hold end`, `holdend`, `hold_end`, `ln end`, `lnend` |
| Others | **Normal tap note** |

> [!IMPORTANT]
> * **Substring match**: matches anywhere in the filename (`hihat_1 홀드 시작.wav` → Head).
> * **Tail checked first**: if a filename contains both keywords, it is classified as Tail.

### 3.2 Pairing Rules

1. In the **same channel**, each Head pairs with the **nearest following Tail**, even across measure boundaries.
2. Once consumed, a Tail cannot be reused by another Head.
3. Paired Tails are **removed** from the game's note list (leaving them would spawn a ghost tap at the hold end).
4. Unpaired Heads **downgrade to taps**, and orphan Tails are removed; counts are logged (`HoldOrphanHeadCount` / `HoldOrphanTailCount`).

Place holds on the **exact same lane channels (`16`/`11`/`12`/`13`/`14`)** as tap notes.

---

## ⏱️ 4. Timing Formula & BPM

The DEFLATE parser sets 1 measure to **3840 ticks** (`TicksPerMeasure`):

$$\text{Time (s)} = \text{Tick} \times \frac{240}{\text{BPM} \times 3840}, \qquad \text{SamplePosition} = \text{Time} \times 44100$$

* **BPM changes**: Supports **both** channel `03` (direct hex) and `08` (`#BPMxx` table). BMS Editer has **no UI for inserting mid-song BPM changes**; add `#BPMxx` + `#xxx08:` lines in a text editor and the editor will reflect them on the grid/notes/keysounds and preserve them on save.
* **Meter changes**: Supports measure length multiplier `#xxx02`. Cumulative measure start ticks prevent notes after a meter change from drifting.
* Time is accumulated per BPM event segment so errors do not accumulate across multiple BPM changes.

---

## 📝 5. Sample BMS Text

In 3-digit keysound mode, **each slot is 3 characters** (data lines below have 4 slots/measure = 12 characters).

```bms
#TITLE My Custom DEFLATE Chart
#ARTIST Modder
#BPM 140
#PLAYER 1

* Tap keysounds
#WAV001 hihat_1.wav
#WAV002 hihat_2.wav
#WAV005 kick_left.wav
#WAV009 drop.wav

* Hold pair keysounds (Head is second letter, Tail is first letter)
#WAV00C hihat_2 홀드 끝.wav
#WAV00D hihat_2 홀드 시작.wav

*------------------ Measure 001: HiHat 1 & 2 off-beat taps
#00116:001000001000
#00111:000002000002

*------------------ Measure 002: 3/4-measure hold on lane 2 (channel 11)
#00211:00D00000000C
*      ^        ^
*      │        └─ 00C = Hold end   (Tail, consumed after pairing)
*      └───────── 00D = Hold start (Head)

*------------------ Measure 003: Kick taps + Drop
#00316:005000005000
#00314:009000000000
```

---

## ⚠️ 6. Caveats & Limitations

* **Do not use lanes `15` or `18`.** Absent from the lane map, they vanish silently without warnings.
* **Key digit width**: If the first `#WAV` line has a 3-char key, the whole file is parsed in 3-digit mode (`DetectNoteValueWidth`). Since the table starts at `#WAV001`, DEFLATE charts use **3-digit mode**; BMS Editer detects width identically from the keysound table and note keys.
* **Drop lane**: Notes on lane `14` also register in `RhythmGameController.dropEventSamples`.
* **BGM entries**: Audio on unmapped channels like `#xxx01` is ignored regardless of filename, creating no ghost notes.
