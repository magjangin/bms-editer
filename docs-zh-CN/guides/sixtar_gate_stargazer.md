[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

> 本文档为韩语原版的翻译。

# 六星门：星凝（STARGAZER）BMS 编写与联动指南

本文档基于模组项目 `STARGAZER custom chart`（本仓库之外的独立仓库）中的 `src/Bms/BmsChart.cs`、`HookNoteProbes.BmsInject.cs` 以及 `docs/REFERENCE_BMS_CONVERSION.md` 规范，说明**用于注入 STARGAZER 的 BMS 谱面编写规则**。

> [!NOTE]
> **v0.1.4 支持 · ⚠️ 假设规则**：已内置 STARGAZER 专用配置文件（`stargazer`），可在网格上可视化基于必需关键字 `hold` 与 `시작/끝(start/end)` 的 4 方向长按配对。
> 起点/终点的**分类**已通过模组代码（`ClassifyNoteKind`）确认，但模组只传递标记，**具体配对由游戏引擎完成，因此配对规则尚未确认**。编辑器默认按“同通道其后最近的终点”假设，并在界面上显示橙色警告。（3 首真实谱面 · 6 组配对，如 Discotic Night 555 音符 = 长按 4）
> 请在谱面顶部加入 `#BMSEDITER_PROFILE stargazer` 头信息，或在主界面的下拉框中选择该配置文件进行制作。
> 配置文件详细规格 → **[🎮 游戏配置文件统一表](../specifications/game_profiles.md#stargazer-stargazer--filenamekeyword)**


---

## 🧭 1. STARGAZER 通道 ↔ 方向映射（`BmsChannelLaneOrder`）

STARGAZER 具有 4 方向（上/右/下/左）旋转式轨道。`STARGAZER custom chart` 将 BMS 通道从 **16 号（上）开始按顺时针方向**进行映射。

| BMS Editer 轨道 ID | BMS 通道 | STARGAZER 游戏内方向 | 备注 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **上（Top）** | 基准起点 |
| **12** | `#xxx12` | **右（Right）** | 顺时针 90° |
| **13** | `#xxx13` | **下（Bottom）** | 顺时针 180° |
| **11** | `#xxx11` | **左（Left）** | 顺时针 270° |

> [!IMPORTANT]
> * 代码中定义为 `BmsChannelLaneOrder = { 16, 12, 13, 11 }`。
> * 放置在其他通道（`14, 15, 18` 等）上的音符会被解析器自动跳过（Skipped），日志中会记录各通道的跳过数量。
> * 因此制作 STARGAZER 谱面时，在 BMS Editer 中**请仅使用 `16, 12, 13, 11` 这 4 条轨道**。

---

## 🎯 2. 长按音符（Hold）编写规则 — 基于 `#WAV` 文件名

STARGAZER 模组不是通过声音 ID 数字，而是通过 **`#WAV` 中注册的文件名关键字**来判定长按的起点/终点。

| 文件名条件（不区分大小写） | 判定音符类型 | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold`·`long`·`롱`·`홀드`·`长`·`長` 之一 +（`시작`、`start`、`head`、`开始`、`開始`、`头`、`頭` 等） | **HoldStart（长按起点）** | `StartPoint` |
| `hold`·`long`·`롱`·`홀드`·`长`·`長` 之一 +（`끝`、`end`、`tail`、`结束`、`終了`、`尾` 等） | **HoldEnd（长按终点）** | `EndPoint` |
| 其他普通文件名 | **Normal（普通单按）** | `None` |

### 长按编写示例
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- 包含 'hold' 和 'start'（长按起点）
#WAV03 hold_end.wav        <-- 包含 'hold' 和 'end'（长按终点）

* 在小节 005 的右侧（12 号通道）放置长按：
#00512:0200000003000000
```
* 在同一轨道中，`HoldStart` 与 `HoldEnd` 必须成对（Pair）出现。
* 即使长按跨越小节（Cross-measure Hold），起点和终点也会被拆入不同的 `Area` 并正常注入。

---

## 📐 3. 位置映射原理 — 分数（Fraction）无损保留

* STARGAZER 的引擎不以秒（Seconds）计算时间，而是把一个小节作为一个 `Area`（4 拍），直接使用**分数相对位置（`BeatIndex / BeatSplit`）**：
  $$\text{beatIndex} = \frac{\text{槽位编号} \times \text{小节拍数}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{槽位总数}}{\text{GCD}}$$
* 完全不会产生浮点误差，因此在 BMS Editer 中只要对齐细分线（16 等分、24 等分等）放置音符，就能以 100% 精度配置到游戏内轨道上。

---

## ⚠️ 4. 注意事项与规格限制

* **音源文件**：BGM 通道（`#xxx01`）会被忽略，音源使用曲目文件夹内的单一 `music.ogg` 文件。
* **固定速度**：当前模组引擎仅使用唯一一个 `#BPM nnn` 头字段，不支持曲中的 BPM 变更（`#xxx03`, `#xxx08`）、小节长度变更（`#xxx02`）以及 `#STOP`，因此请编写固定 4/4 拍的谱面。
