[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

> 本文档为韩语原版的翻译。

# 苍蓝雷霆 钢弗特 电子谣曲（GRC2）BMS 编写与联动指南

本文档基于模组项目 `GRC2`（本仓库之外的独立仓库）中的 `GRC2/Parsers/BmsNoteDataParser.cs`、`Converters/BmsNoteConverter.cs` 以及 `GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` 实现规范，说明**用于注入《GUNVOLT RECORDS Cychronicle》（基于 Mono）的自定义 BMS 谱面编写规则**。

> [!NOTE]
> **v0.1.4 支持 · 🔶 代码确认**：已内置专用的《GUNVOLT RECORDS Cychronicle》游戏配置文件（`gunvolt`），可在网格上可视化键音 `02`/`19` 长按配对与 Fairy Arc（`11~18` 起点、`1A/1B` 终点）的 N:M 配对效果。
> 在 5 首真实谱面（如 shut up 361 音符 = 长按 10 · Fairy 2，共计 37 组配对）上，与照搬游戏模组代码的基准实现（Oracle）的配对结果完全一致。尚未进游戏实机试玩验证。
> 请在谱面顶部加入 `#BMSEDITER_PROFILE gunvolt` 头信息，或在主界面的下拉框中选择该配置文件进行制作。
> 配置文件详细规格 → **[🎮 游戏配置文件统一表](../specifications/game_profiles.md#gunvolt-gunvolt--keyvalue-nm)**


---

## 🎮 1. 左/右轨道 ↔ BMS 通道映射（`ChannelToLaneMap`）

《GUNVOLT RECORDS Cychronicle》在画面左、右两个区域各使用 3 条子轨道（共 6 条轨道），与 BMS Editer 的 6 条轨道呈 1:1 对应。

| BMS Editer 轨道 ID | BMS 通道 | 判定区域（`IsLeft`） | 子轨道（`Lane`） | 位置名称 |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **左侧（Left）** | **Lane 0** | **Left 1（内侧）** |
| **11** | `#xxx11` | **左侧（Left）** | **Lane 1** | **Left 2（中间）** |
| **12** | `#xxx12` | **左侧（Left）** | **Lane 2** | **Left 3（外侧）** |
| **14** | `#xxx14` | **右侧（Right）** | **Lane 0** | **Right 1（内侧）** |
| **15** | `#xxx15` | **右侧（Right）** | **Lane 1** | **Right 2（中间）** |
| **18** | `#xxx18` | **右侧（Right）** | **Lane 2** | **Right 3（外侧）** |

> [!TIP]
> BMS Editer 的 `13` 号轨道在《GUNVOLT RECORDS Cychronicle》解析器中没有映射，因此制作 GRC2 谱面时请使用 **`16, 11, 12`（左侧 3 轨）与 `14, 15, 18`（右侧 3 轨）** 共 6 条轨道。

---

## 🎯 2. 按键音代码（十六进制）划分的音符类型（`NoteType`）

《GUNVOLT RECORDS Cychronicle》解析器通过十六进制槽位代码区分点击（Touch）、长按（Hold）、8 方向轻扫（Flick）以及 Fairy Arc 音符。

### 2.1 基础点击与长按音符
* **`01`**：**Touch（普通单按点击音符）**
* **`02`**：**Hold（长按起点）**
* **`19`**：**HoldEnd（长按终点）**
  * 在同一通道（同一轨道 + 同一左/右区域）内，每个 `02` 会与**其后最近的 `19`** 配对以计算 `Duration`。
  * `HoldNoteProcessor.MatchHoldNotes` **不会消耗**终点音符。因此若两个 `02` 后面跟着一个 `19`，这两个长按会共用同一个终点。游戏能正常接收，但编辑器会弹出 `SharedTail` 提示，提醒确认是否是有意如此配置。

### 2.2 轻扫音符（`03` ~ `0A`：8 方向 Flick）
| 代码 | 方向 | 含义 | 代码 | 方向 | 含义 |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | 左（←） | **`07`** | `Right` | 右（→） |
| **`04`** | `LeftUp` | 左上（↖） | **`08`** | `RightDown` | 右下（↘） |
| **`05`** | `Up` | 上（↑） | **`09`** | `Down` | 下（↓） |
| **`06`** | `RightUp` | 右上（↗） | **`0A`** | `LeftDown` | 左下（↙） |

### 2.3 Fairy Arc 音符（`11` ~ `18` 起点，`1A`/`1B` 终点）
* **Fairy 起点（`11`~`18`）**：按逆时针方向排列（11=Left, 12=LeftUp, 13=Up, 14=RightUp, 15=Right, 16=RightDown, 17=Down, 18=LeftDown）
* **Fairy 终点**：
  * **`1A`**：**FairyEnd（Left 旋转）**
  * **`1B`**：**FairyEnd（Right 旋转）**
* 解析器的 `FairyNoteProcessor` 会在同一轨道内按 FIFO 队列连接 Start（`11~18`）与 End（`1A/1B`），并生成连接曲线。

---

## ⏱️ 3. 时间与采样计算公式

$$\text{Time (秒)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (\text{基于 } 48\text{kHz 音频采样})$$

* 1 小节 = 4 拍（基于 4/4 拍）
* 在 BMS Editer 中对齐小节细分网格放置音符后，模组的 `NoteCreateDataBuilder` 会自动将其转换为 48,000Hz 精确采样坐标并注入游戏内。

---

## 📝 4. 实际 BMS 文本示例

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ 小节 001：左侧轨道 2（11）普通点击与轻扫
#00111:0100050001000300    <-- 点击(01)、上轻扫(05)、点击(01)、左轻扫(03)

*------------------ 小节 002：右侧轨道 1（14）长按音符（02 起点 -> 19 终点）
#00214:0200000000001900

*------------------ 小节 003：左侧轨道 3（12）Fairy Arc（13 向上起点 -> 1A Left 旋转终点）
#00312:130000001A000000
```
