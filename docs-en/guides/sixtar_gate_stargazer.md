[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

> This is a translation of the Korean document.

# Sixtar Gate: STARGAZER BMS Authoring & Integration Guide

Based on `src/Bms/BmsChart.cs`, `HookNoteProbes.BmsInject.cs`, and `docs/REFERENCE_BMS_CONVERSION.md` in the mod project `STARGAZER custom chart` (a separate repository), this guide explains **BMS chart authoring rules for injection into STARGAZER**.

> [!NOTE]
> **Supported in v0.1.4 · ⚠️ Assumed**: Includes a dedicated `stargazer` profile visualizing 4-way long-note pairing from required keyword `hold` + `시작/끝` (`start/end`) on the grid.
> Start/end **classification** was confirmed in mod code (`ClassifyNoteKind`), but the mod only passes markers while **the game engine pairs them**, so exact pairing rules are unconfirmed. The editor assumes "nearest following end on the same channel" and displays an orange warning on screen (3 real charts · 6 pairs, *Discotic Night* 555 notes = 4 holds).
> Add `#BMSEDITER_PROFILE stargazer` at the top of the chart or pick the profile in the main window dropdown.
> Profile spec details → **[🎮 Single Game Profile Table](../specifications/game_profiles.md#stargazer-stargazer--filenamekeyword)**

---

## 🧭 1. STARGAZER Channel ↔ Direction Mapping (`BmsChannelLaneOrder`)

STARGAZER features 4 directional rotating lanes (Top/Right/Bottom/Left). `STARGAZER custom chart` maps BMS channels **clockwise starting from 16 (Top)**.

| BMS Editer Lane ID | BMS Channel | STARGAZER In-Game Direction | Notes |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Top** | Reference start |
| **12** | `#xxx12` | **Right** | 90° clockwise |
| **13** | `#xxx13` | **Bottom** | 180° clockwise |
| **11** | `#xxx11` | **Left** | 270° clockwise |

> [!IMPORTANT]
> * In code, `BmsChannelLaneOrder = { 16, 12, 13, 11 }`.
> * Notes placed on any other channel (`14, 15, 18`, etc.) are automatically skipped by the parser, and per-channel skip counts are logged.
> * When authoring STARGAZER charts in BMS Editer, **use only the 4 lanes `16, 12, 13, 11`**.

---

## 🎯 2. Long Note (Hold) Rules — `#WAV` Filename Based

The STARGAZER mod identifies hold heads and tails by **keywords in the `#WAV` filename**, not numeric sound IDs.

| Filename Condition (Case-Insensitive) | Classified Note Kind | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| one of `hold`·`long`·`롱`·`홀드`·`长`·`長` + (`시작`, `start`, `head`, `开始`, `開始`, `头`, `頭`, …) | **HoldStart** | `StartPoint` |
| one of `hold`·`long`·`롱`·`홀드`·`长`·`長` + (`끝`, `end`, `tail`, `结束`, `終了`, `尾`, …) | **HoldEnd** | `EndPoint` |
| Any other normal filename | **Normal (tap note)** | `None` |

### Hold Example
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- Contains 'hold' and 'start' (hold start)
#WAV03 hold_end.wav        <-- Contains 'hold' and 'end' (hold end)

* Place a long note on Right (channel 12) in measure 005:
#00512:0200000003000000
```
* `HoldStart` and `HoldEnd` must always form a pair on the same lane.
* Cross-measure holds are split cleanly into their respective `Area` blocks and injected properly.

---

## 📐 3. Position Mapping — Lossless Fractional Preservation

* Rather than converting timestamps to seconds, STARGAZER's engine treats each measure as an `Area` (4 beats) and uses **exact fractional relative positions (`BeatIndex / BeatSplit`)**:
  $$\text{beatIndex} = \frac{\text{Slot Index} \times \text{Beats per Measure}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{Slot Count}}{\text{GCD}}$$
* Because zero floating-point error is introduced, snapping notes cleanly onto grid subdivisions (16-split, 24-split, etc.) in BMS Editer places them on the in-game track with 100% precision.

---

## ⚠️ 4. Caveats & Limitations

* **Audio file**: The BGM channel (`#xxx01`) is ignored; the game plays the single `music.ogg` file inside the song folder.
* **Fixed tempo**: The current mod engine reads only a single `#BPM nnn` header and does not support mid-chart BPM changes (`#xxx03`, `#xxx08`), measure length changes (`#xxx02`), or `#STOP`, so author charts in fixed 4/4 time.
