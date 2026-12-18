[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](../../docs-en/architecture/bpm_sync_principles.md) · [日本語](../../docs-ja/architecture/bpm_sync_principles.md) · [简体中文](../../docs-zh-CN/architecture/bpm_sync_principles.md)

> This is a translation of the Korean document.

# BMS Editor - BPM & Grid Sync Principles

This document explains how the audio waveform and measure grid lines interact and update in real time on screen when setting or changing the BPM (Beats Per Minute) value in the editor.

---

## 📌 Core Concept
1. **The physical shape of the audio waveform is fixed.** (The total duration of the OGG song and waveform amplitude at each timestamp never change.)
2. **Grid lines (measure/beat lines) stretch or compress dynamically with BPM.** (Higher BPM produces narrower spacing; lower BPM produces wider spacing.)
3. The editor synchronizes the waveform and grid lines through the audio time axis (Seconds), allowing users to manually fine-tune grid lines accurately onto visual and audible hit points (Onsets).

---

## 💻 Detailed Synchronization Mechanism

### 1. Dynamic Compression and Expansion of Measure Grid Lines
The total timeline length on the editor screen (`Timeline Length`) is determined by the total duration of the loaded background audio (`DurationSeconds`).
Within this fixed screen length, the spacing at which grid lines are drawn (`secondsPerStep`) is calculated inversely proportional to BPM as follows:

$$\text{secondsPerStep} = \frac{240.0}{\text{BPM} \times \text{BeatSplit}}$$

* **When BPM increases (BPM ↑)**
  - `secondsPerStep` becomes smaller.
  - Spacing between measure lines **visually narrows (grid compression)**.
  - More measure lines are rendered within the fixed audio duration.
* **When BPM decreases (BPM ↓)**
  - `secondsPerStep` becomes larger.
  - Spacing between measure lines **visually widens (grid expansion)**.
  - Fewer measure lines are rendered within the fixed audio duration.

#### [Modern Rendering Implementation: `ChartTimeline` & `EnumerateGridLines`]
Originally, the simple formula `240.0 / (Bpm * split)` was used, which caused all subsequent measures to drift whenever mid-song BPM changes (`#xxx03`/`#xxx08`) or meter changes (`#xxx02`) occurred.
Currently, the **[`ChartTimeline`](../../bms%20editer/Services/ChartTimeline.cs) engine** builds a cumulative schedule of all BPM change points and measure length multipliers across the song, and [`TimelineControlBase.EnumerateGridLines`](../../bms%20editer/Views/Controls/TimelineControlBase.cs) queries it to enumerate grid lines.
Absolute seconds for measure position `index / split` are retrieved uniformly from `ChartTimeline.SecondsAt`, and enumeration stops once the timestamp exceeds the audio duration. Screen position comes from the ratio `time / audioDuration` (inverted in vertical view).
Detailed rules and code locations are in [grid_specification.md](../specifications/grid_specification.md). Code is not duplicated here (since copies silently drift out of sync).

---

### 2. Fixed Mapping of the Waveform
- The background audio waveform (`OggWaveformControl`) draws actual indices of the audio buffer mapped 1:1 to screen pixel proportions.
- Therefore, **no matter how much BPM changes, the audio waveform itself never stretches or shrinks and stays fixed in place**.
- This architecture lets users compare fixed real audio waveform amplitudes (where volume peaks) against moving measure grid lines, enabling **BPM tuning** so measure start lines align squarely with drum beats and onset markers.

---

### 3. Position Synchronization of Placed Notes
Notes already placed on the grid also dynamically recalculate their on-screen coordinates (`tPos`) to stay aligned with the new grid positions whenever BPM changes.
For a chart with a single BPM and all 4/4 measures, a note's absolute time is:

$$\text{seconds} = (\text{Measure} + \text{Position}) \times \frac{240.0}{\text{BPM}}$$

Actual code does not evaluate this formula directly; instead, it queries **the same `ChartTimeline` as the grid**. That keeps notes anchored on their exact grid lines even in charts with BPM or meter changes.

#### [Note Position Calculation]
Positions are computed in a single place: `NoteRenderIndex` / `NoteAxis.Position` in [`NoteGridControl.Indexing.cs`](../../bms%20editer/Views/Controls/NoteGridControl.Indexing.cs).

* **When audio is loaded**, time is obtained via `EffectiveTimeline.SecondsAt(Measure + Position)`, and `time / audioDuration` is multiplied by the timeline length. Because it shares the **exact same time axis** as the grid lines, they never diverge.
* **When no audio is loaded**, measure height equals screen height, so position is `(Measure + Position) × measureHeight` (inverted in vertical view).

- **Interaction**: Increasing BPM shortens `seconds`, pulling notes toward the left (or downward in vertical view), and grid lines contract at the exact same ratio, so **notes move tightly attached to their grid lines**.
- Converting a clicked position back to a measure position uses the inverse on the same time axis (`ChartTimeline.MeasurePositionAt`). Keysound playback times are also queried via `SecondsAt`.
- Both ends of a hold body are likewise computed independently via `NoteAxis.Position` rather than linear interpolation per measure.

---

### 4. Relationship to Audio Offset
Audio offset (`#BMSEDITER_OFFSET`, "Audio Offset" in the right panel) **never moves the grid or notes**.
Only elements derived from the audio (waveform, onset markers, playback cursor) are shifted by that amount (`TimelineControlBase.AudioRatio`).
Both waveform clicks and middle-button grid scrubbing subtract the offset via `TimelineControlBase.PositionToAudioRatio` to recover the position within the audio, and playback bar auto-scrolling consistently accounts for the offset via `PlaybackCursorRatio`.
Because offset is an editor-only header not read by games, see [beat_sync_workflow.md](../guides/beat_sync_workflow.md).
