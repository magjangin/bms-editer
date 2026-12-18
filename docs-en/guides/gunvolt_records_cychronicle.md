[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

> This is a translation of the Korean document.

# GUNVOLT RECORDS Cychronicle (GRC2) BMS Authoring & Integration Guide

Based on `GRC2/Parsers/BmsNoteDataParser.cs`, `Converters/BmsNoteConverter.cs`, and `GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` in the mod project `GRC2` (a separate repository), this guide covers **custom BMS chart authoring rules for GUNVOLT RECORDS Cychronicle (Mono)**.

> [!NOTE]
> **Supported in v0.1.4 · 🔶 Source**: Includes a dedicated `gunvolt` profile visualizing `02`/`19` hold pairs and N:M fairy arcs (`11~18` start, `1A/1B` end) on the grid.
> Across 5 real charts (37 pairs total, e.g., *shut up* 361 notes = 10 holds · 2 fairies), all pairings matched the oracle ported from game mod code. Not yet playtested in-game.
> Add `#BMSEDITER_PROFILE gunvolt` at the top of the chart or pick the profile from the main window dropdown.
> Profile spec details → **[🎮 Single Game Profile Table](../specifications/game_profiles.md#gunvolt-gunvolt--keyvalue-nm)**

---

## 🎮 1. Left/Right Lanes ↔ BMS Channel Mapping (`ChannelToLaneMap`)

GUNVOLT RECORDS uses 3 sub-lanes on each side (left/right, 6 lanes total), matching 6 lanes in BMS Editer 1:1.

| BMS Editer Lane ID | BMS Channel | Judgment Side (`IsLeft`) | Sub-Lane (`Lane`) | Position Label |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Left** | **Lane 0** | **Left 1 (Inner)** |
| **11** | `#xxx11` | **Left** | **Lane 1** | **Left 2 (Middle)** |
| **12** | `#xxx12` | **Left** | **Lane 2** | **Left 3 (Outer)** |
| **14** | `#xxx14` | **Right** | **Lane 0** | **Right 1 (Inner)** |
| **15** | `#xxx15` | **Right** | **Lane 1** | **Right 2 (Middle)** |
| **18** | `#xxx18` | **Right** | **Lane 2** | **Right 3 (Outer)** |

> [!TIP]
> BMS Editer lane `13` is unmapped in the GRC2 parser, so use **`16, 11, 12` (left 3 lanes) and `14, 15, 18` (right 3 lanes)**—6 lanes total.

---

## 🎯 2. Note Types by Hex Keysound Code (`NoteType`)

The parser distinguishes touch, hold, 8-way flick, and fairy arc notes from hex slot values.

### 2.1 Basic Touch & Hold Notes
* **`01`**: **Touch (normal tap note)**
* **`02`**: **Hold (hold start)**
* **`19`**: **HoldEnd (hold end)**
  * Within the same channel (same lane + same side), each `02` pairs with the **nearest following `19`** to compute `Duration`.
  * `HoldNoteProcessor.MatchHoldNotes` **does not consume** end notes, so two `02`s followed by one `19` share that end note. The game accepts this cleanly, while the editor raises a `SharedTail` caution to verify intent.

### 2.2 Flick Notes (`03` – `0A`: 8-Way Flick)
| Code | Direction | Meaning | Code | Direction | Meaning |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | Left (←) | **`07`** | `Right` | Right (→) |
| **`04`** | `LeftUp` | Up-Left (↖) | **`08`** | `RightDown` | Down-Right (↘) |
| **`05`** | `Up` | Up (↑) | **`09`** | `Down` | Down (↓) |
| **`06`** | `RightUp` | Up-Right (↗) | **`0A`** | `LeftDown` | Down-Left (↙) |

### 2.3 Fairy Arc Notes (`11`–`18` Start, `1A`/`1B` End)
* **Fairy start (`11`–`18`)**: Counter-clockwise (`11`=Left, `12`=LeftUp, `13`=Up, `14`=RightUp, `15`=Right, `16`=RightDown, `17`=Down, `18`=LeftDown)
* **Fairy end**:
  * **`1A`**: **FairyEnd (Left turn)**
  * **`1B`**: **FairyEnd (Right turn)**
* `FairyNoteProcessor` pairs Start (`11~18`) and End (`1A/1B`) in the same lane via a FIFO queue and builds the connecting arc curve.

---

## ⏱️ 3. Time & Sample Formula

$$\text{Time (s)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (\text{48 kHz audio samples})$$

* 1 measure = 4 beats (4/4 time)
* Aligning notes to subdivided measure grids in BMS Editer lets the mod's `NoteCreateDataBuilder` convert them to exact 48,000 Hz sample positions in-game.

---

## 📝 4. Sample BMS Text

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ Measure 001: Left lane 2 (11) normal touches & flicks
#00111:0100050001000300    <-- Touch (01), Up flick (05), Touch (01), Left flick (03)

*------------------ Measure 002: Right lane 1 (14) hold note (02 start -> 19 end)
#00214:0200000000001900

*------------------ Measure 003: Left lane 3 (12) fairy arc (13 Up start -> 1A Left-turn end)
#00312:130000001A000000
```
