[한국어](../../docs/specifications/grid_specification.md) · [English](../../docs-en/specifications/grid_specification.md) · [日本語](../../docs-ja/specifications/grid_specification.md) · [简体中文](../../docs-zh-CN/specifications/grid_specification.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 基础网格细分规格说明书 (Grid Split Specification)

本文档定义 BMS 编辑器中小节（Measure）内部网格细分规则的核心行为规格，以及实现这些规则的代码位置。

> 本文档刻意不复制粘贴代码片段。副本每次在代码改动后都会悄然失真（点击放置代码从 `OnPointerPressed` 移到 `PlacementAt` 后旧代码仍留在这里），
> 容易误导信任文档去改代码的人。规则在此用文字定下，代码请直接通过下方链接查看。

---

## 📌 基本要求：每小节布置 16 条网格线
BMS 编辑器启动或初始化谱面时，**小节与小节之间（1 小节空间内）必须始终生成 16 条网格线（16 等分线）**。

* **定义**：以 4/4 拍为基准将一小节均分为 16 份的网格（16 分音符网格）作为初始基准。
* **目的**：让制谱者在放置音符时能够精准吸附（Snap）到最常用的 16 分音符网格上。

---

## 💻 规则实现位置

### 1. 默认值与节拍线判定 — [`TimelineControlBase`](../../bms%20editer/Views/Controls/TimelineControlBase.cs)

* 网格细分数 `BeatSplit` 的默认值为 **16**（`BeatSplitProperty` 初始值）。决定一小节画几条节拍线的 `GridMeasure`（界面上 `拍 / 小节` 中的“小节”栏）默认值为 4。
* 某一条网格线是小节线、节拍线还是辅助线，由 `ClassifyGridLine` 决定：
  * 若 `index` 是 `BeatSplit` 的倍数，则为**小节线**。
  * 否则 `IsMeasureBeatLine` — 若 `BeatSplit` 是 `GridMeasure` 的倍数且 `index` 是 `BeatSplit / GridMeasure` 的倍数，则为**节拍线**。
  * 其余为**辅助线**。
* 决定时间轴总长度（px）的公式仅存在于 `ComputeTimelineLength` **一处**。控件外部（窗口滚动、拖动坐标、测试）也统一调用该函数，不另写公式。
  有音频时为 `音频总长 × RowHeight × VerticalZoom × 间距倍率 / 2`（最小 1），无音频时为 `小节数 × RowHeight × VerticalZoom × 间距倍率`。间距倍率为 `BeatSplit / GridMeasure` 且不低于 1。

### 2. 生成网格线的引擎 — `TimelineControlBase.EnumerateGridLines`

过去各控件分别用 `240 / (Bpm * split)` 计算，遇到变拍（`#xxx02`）和变速（`#xxx03`/`#xxx08`）时波形与网格就会错位。
如今由 `EnumerateGridLines` 通过 `ChartTimeline`（`EffectiveTimeline`）计算准确时间并**统一供应**网格线。

* **有背景音频时**，依次以 `0, 1/split, 2/split …` 小节位置遍历网格格点，向 `ChartTimeline.SecondsAt` 查询各位置时间，时间超过音频总长即停。
  画面位置由 `时间 / 音频总长` 乘以时间轴总长得到。
* **无音频时**，直接乘以小节高度（`RowHeight × VerticalZoom × 间距倍率`）得出位置，并画到最后一小节的闭合线。
* 纵向视图以底部为 0 秒，因此会翻转坐标（`ToTimelinePosition`）。

`NoteGridControl` 与 `OggWaveformControl` 只负责接收枚举结果并绘制，从而彻底统一同步基准。
请勿在该函数之外重复实现网格线计算；规则由 [`GridLineTests`](../../bms%20editer.Tests/GridLineTests.cs) 通过坐标锁定。

### 3. 鼠标点击放置时的吸附处理 — [`NoteGridControl.PlacementAt`](../../bms%20editer/Views/Controls/NoteGridControl.Input.cs)

在编辑模式下左键放置或右键删除音符时，把点击位置转换为“轨道 · 小节 · 小节内位置”的逻辑仅位于 `PlacementAt` **一处**。
将点击位置反算回小节位置由与绘制网格**相同的时间轴**（`ChartTimeline.MeasurePositionAt`）负责。
如果像过去那样直接用 `240 / Bpm`，在变速或变拍之后点击处与落点就会错位。

* **点击超出小节数范围时不放置。** 防止在音频长于小节数的谱面中点击曲尾时，音符被错误放到最后一小节末尾格子里（2026-09-28，[resolved_issues H-2](../issues/resolved_issues.md#-h-2026-09-28-检查中发现并修复的项目)）。
* **开启“吸附网格”时**，点击位置四舍五入到 `BeatSplit` 网格。最后一格的后半段虽然会四舍五入越过小节边界，但不会拒绝，而是**拉回最后一格**。
* **关闭“吸附网格”时**，原样落在点击位置（如连音等），仅裁剪使其不越过最后一格。
* 结果通过 [`NotePlacementArgs`](../../bms%20editer/Models/BmsNote.cs) 传给视图模型。该规则由 [`NoteEditingTests`](../../bms%20editer.Tests/NoteEditingTests.cs) 中的“点击超出小节数时不放置”测试锁定。

---

## ✂️ 其他编辑规则

* 右键删除会在同一小节与轨道内删去**网格半格范围内最近的单个音符**（`MainWindowViewModel.RemoveNote`）。
* 方向键移动只会把音符平移一格，**不会重新吸附到当前网格**。在 16 等分模式下移动用 12 等分放置的连音，连音位置依然保留。
