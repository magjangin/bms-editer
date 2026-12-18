[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](../../docs-en/architecture/bpm_sync_principles.md) · [日本語](../../docs-ja/architecture/bpm_sync_principles.md) · [简体中文](../../docs-zh-CN/architecture/bpm_sync_principles.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 基于 BPM 设置的网格与波形同步原理 (BPM & Grid Sync Principles)

本文档说明在编辑器中修改或设置 BPM（Beats Per Minute）数值时，音频波形与小节网格线（Grid Lines）如何在画面上交互并实时更新。

---

## 📌 核心要点 (Core Concept)
1. **音频波形的物理形态是固定的。**（OGG 曲目的总时长与各时间段波形振幅保持不变）
2. **网格线（小节/节拍线）会随 BPM 动态伸缩。**（BPM 越高间距越窄，BPM 越低间距越宽）
3. 编辑器以音频时间轴（Seconds）为媒介同步波形和网格线，帮助用户把网格线准确手动对齐到视觉与听觉击打点（Onset）上。

---

## 💻 详细联动机制

### 1. 小节网格线的动态压缩与拉伸
编辑器界面的总长度（Timeline Length）以已加载背景音频的总时长（`DurationSeconds`）为基准决定。
在这段固定画面长度内，网格线的绘制间距（`secondsPerStep`）按以下公式计算，并与 BPM 成反比变化：

$$\text{secondsPerStep} = \frac{240.0}{\text{BPM} \times \text{BeatSplit}}$$

* **当 BPM 升高时 (BPM ↑)**
  - `secondsPerStep` 变小。
  - 小节线之间的间距**在视觉上变窄（网格压缩）**。
  - 固定音频时长内会渲染出更多小节线。
* **当 BPM 降低时 (BPM ↓)**
  - `secondsPerStep` 变大。
  - 小节线之间的间距**在视觉上变宽（网格拉伸）**。
  - 固定音频时长内会渲染出更少小节线。

#### [现代渲染实现：`ChartTimeline` 与 `EnumerateGridLines`]
早期曾直接采用简单公式 `240.0 / (Bpm * split)`，但一旦遇到曲目中途变速（`#xxx03`/`#xxx08`）或变拍（`#xxx02`），后面的小节就会全部偏移。
现在改由 **[`ChartTimeline`](../../bms%20editer/Services/ChartTimeline.cs) 引擎**累计全曲的 BPM 变化点与小节倍率生成时间表，并由 [`TimelineControlBase.EnumerateGridLines`](../../bms%20editer/Views/Controls/TimelineControlBase.cs) 查询该时间表来枚举网格线。
`index / split` 小节位置的绝对秒数统一通过 `ChartTimeline.SecondsAt` 获取，超过音频时长即停止枚举。画面位置由 `时刻 / 音频总长` 比例得出（纵向视图下翻转）。
详细规则与代码位置见 [grid_specification.md](../specifications/grid_specification.md)。此处不复制代码（因为副本会悄然与源码脱节）。

---

### 2. 波形 (Waveform) 的固定映射
- 背景音乐波形（`OggWaveformControl`）将音频缓冲区的实际索引按 1:1 比例映射到屏幕像素上绘制。
- 因此**无论 BPM 如何变化，音频波形本身都不会伸长或缩短，而是固定在原地**。
- 借助这一结构，用户可以对照固定不变的实际音频波形振幅（音量达到峰值的点）与移动的小节网格线，**调整 BPM** 使小节起始线精准贴合鼓点或起始点（Onset）标记。

---

### 3. 已放置音符的位置同步
已经在网格上的音符也会在 BPM 变化时根据新的网格位置动态重算画面坐标（`tPos`）并随之移动。
若谱面只有一个 BPM 且全为 4/4 拍，音符的绝对时刻为：

$$\text{seconds} = (\text{Measure} + \text{Position}) \times \frac{240.0}{\text{BPM}}$$

实际代码不会直接套用该式，而是查询**与网格共用的 `ChartTimeline`**。这样即使存在变速或变拍，音符也会始终留在所属网格线上。

#### [音符位置计算]
位置统一在 [`NoteGridControl.Indexing.cs`](../../bms%20editer/Views/Controls/NoteGridControl.Indexing.cs) 的 `NoteRenderIndex` / `NoteAxis.Position` 一处计算。

* **有音频时**通过 `EffectiveTimeline.SecondsAt(Measure + Position)` 求得时刻，再用 `时刻 / 音频总长` 乘以时间轴总长。与网格线共用**同一时间轴**，两者绝不会错位。
* **无音频时**小节高度即画面高度，直接按 `(Measure + Position) × 小节高度` 计算（纵向视图下翻转）。

- **交互表现**：BPM 增大时 `seconds` 缩短，音符向左（纵向视图下向下）收缩移动，网格线也按相同比例收缩，因此**音符会紧贴所属网格线同步移动**。
- 将点击位置反算回小节位置时同样使用同一时间轴的反函数（`ChartTimeline.MeasurePositionAt`），键音播放时刻也通过 `SecondsAt` 获取。
- 长按主体的两端也分别通过 `NoteAxis.Position` 计算，不按小节做线性插值拉伸。

---

### 4. 与音频偏移的关系
音频偏移（`#BMSEDITER_OFFSET`，右侧面板的“音频偏移”）**不会移动网格与音符**。
只有来自音频的元素（波形、起始点标记、播放光标）会按该偏移量平移绘制（`TimelineControlBase.AudioRatio`）。
波形点击与网格中键拖动均通过 `TimelineControlBase.PositionToAudioRatio` 减去偏移以还原音频内的真实位置，播放条自动滚动也通过 `PlaybackCursorRatio` 一致地计入偏移。
由于该偏移是游戏不会读取的编辑器专用头部，详见 [beat_sync_workflow.md](../guides/beat_sync_workflow.md)。
