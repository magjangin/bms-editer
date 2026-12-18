[한국어](../../docs/specifications/grid_specification.md) · [English](../../docs-en/specifications/grid_specification.md) · [日本語](../../docs-ja/specifications/grid_specification.md) · [简体中文](../../docs-zh-CN/specifications/grid_specification.md)

> This is a translation of the Korean document.

# BMS Editor - Grid Split Specification

This document defines the core behavioral specification for grid subdivision inside measures in BMS Editor and the exact code locations implementing each rule.

> Code snippets are intentionally not copied into this document. Copies silently went stale whenever code changed (even after click placement moved from `OnPointerPressed` to `PlacementAt`, the old shape lingered here),
> confusing anyone trusting the doc to edit code. Rules are specified here in prose, and the code is linked directly below.

---

## 📌 Core Requirement: 16 Grid Lines per Measure
When BMS Editor starts or a chart is initialized, **16 grid lines (16th subdivisions) must always be generated across each measure (the space between measure lines)**.

* **Definition**: Based on 4/4 time, dividing one measure into 16 equal parts (16th-note grid) is the baseline default.
* **Purpose**: Lets chart authors snap notes accurately onto the most common 16-beat (16th-note) rhythm grid.

---

## 💻 Where the Rules Are Implemented

### 1. Defaults & Beat Line Classification — [`TimelineControlBase`](../../bms%20editer/Views/Controls/TimelineControlBase.cs)

* The default grid subdivision `BeatSplit` is **16** (initial value of `BeatSplitProperty`). `GridMeasure` (the "Measure" box in `Beat / Measure` on screen, determining how many beat lines appear per measure) defaults to 4.
* Whether a grid line is a measure line, beat line, or sub-line is decided by `ClassifyGridLine`:
  * If `index` is a multiple of `BeatSplit`, it is a **measure line**.
  * Otherwise, `IsMeasureBeatLine` — if `BeatSplit` is a multiple of `GridMeasure` and `index` is a multiple of `BeatSplit / GridMeasure`, it is a **beat line**.
  * Everything else is a **sub-line**.
* The formula determining timeline length (in px) exists in **one place only**: `ComputeTimelineLength`. Code outside the controls (window scroll/scrub coordinates, tests) calls this method and never duplicates the formula.
  With audio loaded: `audioDuration × RowHeight × VerticalZoom × spacingMultiplier / 2` (minimum 1); without audio: `measureCount × RowHeight × VerticalZoom × spacingMultiplier`. `spacingMultiplier` is `BeatSplit / GridMeasure`, clamped to at least 1.

### 2. Grid Line Generator Engine — `TimelineControlBase.EnumerateGridLines`

Previously each control computed `240 / (Bpm * split)` independently, causing the waveform and grid to drift apart on meter changes (`#xxx02`) and BPM changes (`#xxx03`/`#xxx08`).
Now `EnumerateGridLines` calculates exact timestamps through `ChartTimeline` (`EffectiveTimeline`) and acts as the **single source** of grid lines.

* **When background audio is loaded**, it iterates grid steps at measure positions `0, 1/split, 2/split …`, querying `ChartTimeline.SecondsAt` for each position's timestamp, stopping once time exceeds audio duration.
  Screen coordinate is `(time / audioDuration) × timelineLength`.
* **When no audio is loaded**, position is multiplied directly by measure height (`RowHeight × VerticalZoom × spacingMultiplier`), drawing up through the closing line of the final measure.
* In vertical view, 0s is at the bottom, so coordinates are inverted (`ToTimelinePosition`).

Both `NoteGridControl` and `OggWaveformControl` simply draw the lines enumerated here, fully unifying synchronization.
Do not re-implement grid calculation outside this method; coordinates are pinned by [`GridLineTests`](../../bms%20editer.Tests/GridLineTests.cs).

### 3. Snap Handling on Mouse Click Placement — [`NoteGridControl.PlacementAt`](../../bms%20editer/Views/Controls/NoteGridControl.Input.cs)

When placing notes with left-click or deleting with right-click in edit mode, converting the clicked coordinate into `(lane, measure, position)` happens in **one place**: `PlacementAt`.
Converting the click coordinate back to a measure position uses the **same time axis** (`ChartTimeline.MeasurePositionAt`) that drew the grid.
Using `240 / Bpm` directly would misalign clicks from grid lines after BPM or meter changes.

* **Clicks beyond the measure count do not place notes.** This prevents notes from appearing on the final cell of the last measure when clicking late in a chart whose audio outlasts its measures (2026-09-28, [resolved_issues H-2](../issues/resolved_issues.md#-h-issues-found-and-fixed-in-the-2026-09-28-inspection)).
* **When "Snap to Grid" is on**, the click position rounds to the `BeatSplit` grid. The trailing half of the very last cell rounds past the measure boundary, so instead of rejecting it, it **snaps back to the last cell**.
* **When "Snap to Grid" is off**, notes are placed at the exact clicked position (for tuplets, etc.), clamped so they do not exceed the last cell.
* The result passes to the view model via [`NotePlacementArgs`](../../bms%20editer/Models/BmsNote.cs). This rule is pinned by [`NoteEditingTests`](../../bms%20editer.Tests/NoteEditingTests.cs) ("clicking outside measure count does not place").

---

## ✂️ Other Editing Rules

* Right-click deletion removes the **single closest note within half a grid cell** in the same measure and lane (`MainWindowViewModel.RemoveNote`).
* Arrow-key movement shifts notes by one grid step **without re-snapping to the current grid**. Moving a 12-split tuplet while the grid is set to 16-split preserves the tuplet timing.
