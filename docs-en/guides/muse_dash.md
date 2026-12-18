[한국어](../../docs/guides/muse_dash.md) · [English](../../docs-en/guides/muse_dash.md) · [日本語](../../docs-ja/guides/muse_dash.md) · [简体中文](../../docs-zh-CN/guides/muse_dash.md)

> This is a translation of the Korean document.

# [Unsupported] Muse Dash BMS Authoring & Integration Guide

> [!CAUTION]
> **🚫 Excluded from Official Support & Chart Authoring**  
> Because Muse Dash relies on a 6-digit filename UID object scheme and per-channel order-of-appearance pairing (odd = start, even = end), **chart authoring and debugging difficulty is extremely high.**  
> In particular, adding or editing even one note mid-chart causes a cascade flipping every subsequent hold's start↔end; a timed 340-note chart took over 4 hours to author, showing a clear usability limit.  
> Accordingly, **Muse Dash has been excluded from official support and chart authoring in BMS Editer.**  
> *(Retained solely for modding specification reference and technical archiving.)*

---

## 🎵 1. Muse Dash Channel Mapping (`ChannelToLaneMap`)

The Muse Dash mod parser maps BMS channels to 2 in-game lanes (Ground/Air) plus boss event lanes.

| BMS Editer Lane ID | BMS Channel | `BmsLane` Enum | Role & In-Game Object |
|:---:|:---:|:---:|:---|
| **13** | `#xxx13` | **`BmsLane.Note`** | **Ground / Air normal object lane (primary channel)** |
| **14** | `#xxx14` | **`BmsLane.Note`** | **Dual-hit or extra object lane** |
| *(Special)* | `#xxx15` | **`BmsLane.BossInOut`** | **Boss entrance / exit events** |
| **18** | `#xxx18` | **`BmsLane.BossAction`** | **Boss attack actions / pattern projectiles** |

---

## 🏷️ 2. Specifying Object Kind via 6-Digit `#WAV` Filename UID

Muse Dash determines monster and obstacle types from the **leading 6-digit numeric UID in the `#WAV` filename**.

### 2.1 Priority Prefix Mapping (First 4 Digits)
* `0002xx`: **HP Recovery Heart** (SFX: `sfx_hp`)
* `0003xx`: **Music Note / Score Note** (SFX: `sfx_score`)
* `0004xx`: **Scene Switch Toggle**

### 2.2 UID Digits 2–3 (`xx`) Object Type Mapping
* `xx02xx`: **Long Note (Hold)** (`NoteType = 3`)
* `xx03xx` or `xx09xx`: **Boss Gear / Obstacle** (`NoteType = 2`)
* `xx04xx`: **Sandbag / Multi-hit Monster** (`NoteType = 8`)
* `xx17xx`: **Ghost Monster** (`NoteType = 4`)
* Others: **Normal Monster** (`NoteType = 1`)

### 2.3 Offset Delta Time (`_dt`) Option
Append `_dt[sec]` at the end of a filename to apply a micro-offset (e.g., `051001_dt0.7.wav`).

---

## 🥊 3. Hold & Sandbag Authoring Rules (`BmsNoteMatcher`)

* **Odd occurrence = Start, Even occurrence = End**:
  * On the same channel, when keysounds classified as `NoteType = 3` (Hold) or `NoteType = 8` (Sandbag) appear, the 1st note becomes Start and the immediately following one pairs automatically as End.
  * Once paired, `Duration` and `LengthInTicks` are computed and injected into the game.

---

## ⏱️ 4. Timing Formula & BPM Change Rules

* **Base tick time formula**:
  $$\text{time += (tick\_delta)} \times 4 \times \frac{60}{\text{BPM}} \quad \left(\text{i.e. } \text{tick} \times \frac{240}{\text{BPM}}\right)$$
* **BPM changes**:
  * [Important] **Channel 03 (direct BPM change) is not supported.** Using channel 03 logs a warning and is ignored.
  * To change BPM mid-song, always **declare `#BPMxx [value]` and use channel `#xxx08:[code]`**.
  * BMS Editer has **no UI for inserting mid-song BPM changes**; add `#BPMxx` + `#xxx08:` in a text editor and the editor will reflect it on the grid and preserve it on save. Although the editor reads channel `03`, Muse Dash ignores it, so convert any `03` changes to `08`.

---

## 📝 5. Sample Muse Dash BMS Text

```bms
#TITLE Muse Dash Custom Track
#ARTIST Modder
#BPM 135
#BPM01 160

* WAV definitions: leading 6-digit UID specifies monster type
#WAV01 010101_small_ground.wav    <-- Normal ground monster
#WAV02 010201_hold_ground.wav     <-- Ground hold (digits 2–3 are 02)
#WAV03 010401_sandbag.wav         <-- Sandbag (digits 2–3 are 04)
#WAV04 000201_hp_heart.wav        <-- Heart (first 4 digits are 0002)

* Measure 001: Ground monster taps & hold (channel 13)
#00113:0100020000000200

* Measure 002: Accelerate to BPM 160 via channel 08
#00208:01000000
```
