[한국어](../../docs/guides/sixtar_gate_startrail.md) · [English](../../docs-en/guides/sixtar_gate_startrail.md) · [日本語](../../docs-ja/guides/sixtar_gate_startrail.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_startrail.md)

> This is a translation of the Korean document.

# Sixtar Gate: STARTRAIL (`sxtg2`) BMS Authoring & Integration Guide

Based on `sxtg2-mod/Loaders/BmsParser.cs` and `02-systems/LANE_EXTRACTION.md` in the mod project `sxtg2` (a separate repository), this guide explains **rules for authoring custom STARTRAIL charts in BMS Editer**.

> [!NOTE]
> **Supported in v0.1.4 · 🔶 Source**: Includes a dedicated `startrail` profile so keysound `02` (start)/`03` (end) long notes and keysound `04`/`05` gate open/close pairs are visualized on the grid.
> Across 15 real charts (183 pairs total, e.g., *MARENOIA* 392 notes = 28 holds · 2 gates), all pairings matched the oracle ported from game mod code. Not yet playtested in-game.
> Add `#BMSEDITER_PROFILE startrail` at the top of the chart or pick the profile in the main window dropdown.
> Profile spec details → **[🎮 Single Game Profile Table](../specifications/game_profiles.md#startrail-startrail--keyvalue)**

---

## 🎮 1. STARTRAIL (`sxtg2`) Channel & Lane Mapping

The `sxtg2` BMS parser maps BMS data channels (`16, 11~15, 18, 04, 05`) directly into the game's `laneData` dictionary (lanes 0–9).

### 📌 Channel ↔ Lane Table (`LaneMapping`)

| BMS Editer Lane ID | BMS Channel | Internal Game Lane | STARTRAIL In-Game Judgment Line |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate (Gate lane)** |
| **11** | `#xxx11` | **Lane 1** | **Key 1** (1P Key 1) |
| **12** | `#xxx12` | **Lane 2** | **Key 2** (1P Key 2) |
| **13** | `#xxx13` | **Lane 3** | **Key 3** (Lunar mode center key) |
| **14** | `#xxx14` | **Lane 4** | **Key 4** (1P Key 4) |
| **15** | `#xxx15` | **Lane 5** | **Key 5** (1P Key 5) |
| **18** | `#xxx18` | **Lane 6** | **Red Gate (Special gate / Shift)** |
| *(Special)* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close (Full gate animation)** |

> [!TIP]
> * When charting **Solar Mode (4K)**: use keys `11, 12, 14, 15` plus `16` (Gate) (leave center lane `13` empty).
> * When charting **Lunar Mode (5K + Gate)**: use all keys `11, 12, 13, 14, 15` plus `16` (Blue Gate) and `18` (Red Gate).

---

## 🎵 2. Note Types by Keysound Value (`NoteTypeMapping`)

The STARTRAIL parser determines note behavior from the slot's Base-36 keysound code:

| Keysound Code (2-digit) | 3-digit Code | `NoteType` | Behavior |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **Normal tap note** |
| **`02`** | `002` | **Long** | **Long note start (Hold Start)** |
| **`03`** | `003` | **HoldEnd** | **Long note end (Hold End)** — parser pairs with preceding `02` to compute length and inject |
| **`04`** | `004` | **Open** | **Gate Open** (gate open effect, auto-assigned to Lane 9) |
| **`05`** | `005` | **Close** | **Gate Close** (gate close effect, auto-assigned to Lane 9) |

### Long Note Authoring Example
To place a long note on a lane (e.g., Key 1 `#xxx11`):
* Place keysound `02` at the start position
* Place keysound `03` at the end position
* `PairHoldNotes` matches `02` and `03` chronologically in the same lane to build the hold object (logs a Warning on mismatch).
* Each lane has **only one pending slot**. Another `02` before `03` **discards** the earlier `02` (`MissingEndNotes`); the editor flags it as `ReplacedHead`.
* Gate keysounds `04`/`05` converge onto game lane 9 regardless of which channel they are placed on. The editor likewise pairs them across channels and draws a connecting line when channels differ.

---

## ⏱️ 3. Timing Formula & BPM

`sxtg2`'s `BmsParser.cs` uses the standard tick-proportional formula directly:

$$\text{Time (s)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* Reads `#BPM nnn` as the base tempo.
* When placing notes snapped to 16-split (default) or 12/24/32-split grids in BMS Editer, `ObjectCount` serializes automatically via LCM subdivision, keeping snapped note positions (up to 1920 split) as exact fractions inside the file.
* Note that this guarantees exact **written file positions**. If an editor-only [audio offset (ignored by games)](beat_sync_workflow.md#-note-audio-offset-applies-only-to-the-editor-screen) is active, in-game sync will differ—always verify final sync in-game.

---

## 📝 4. Sample BMS Text

```bms
#TITLE My Custom StarTrail Chart
#ARTIST Modder
#BPM 150
#PLAYER 1

#WAV01 normal.wav
#WAV02 hold_start.wav
#WAV03 hold_end.wav
#WAV04 gate_open.wav
#WAV05 gate_close.wav

*------------------ Measure 000: Gate open & intro
#00004:04000000
#00016:0100010001000100

*------------------ Measure 001: Key 1 long note + Gate taps
#00111:0200000003000000
#00116:0000010000000100
```
