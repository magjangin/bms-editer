[한국어](../../docs/guides/sixtar_gate_startrail.md) · [English](../../docs-en/guides/sixtar_gate_startrail.md) · [日本語](../../docs-ja/guides/sixtar_gate_startrail.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_startrail.md)

> 本文档为韩语原版的翻译。

# 六星门：星轨（sxtg2）BMS 编写与联动指南

本文档基于模组项目 `sxtg2`（本仓库之外的独立仓库）中的 `sxtg2-mod/Loaders/BmsParser.cs` 与 `02-systems/LANE_EXTRACTION.md` 实现规范，说明**在 BMS Editer 中编写《Sixtar Gate: STARTRAIL》自定义谱面的规则**。

> [!NOTE]
> **v0.1.4 支持 · 🔶 代码确认**：已内置 STARTRAIL 专用配置文件（`startrail`），可在网格上可视化基于键音 `02`（起点）与 `03`（终点）的长按以及基于键音 `04`/`05` 的 Gate 开闭配对。
> 在 15 首真实谱面（如 MARENOIA 392 音符 = 长按 28 · Gate 2 等，共计 183 组配对）上，与照搬游戏模组代码的基准实现（Oracle）的配对结果完全一致。尚未进游戏实机试玩验证。
> 请在谱面顶部加入 `#BMSEDITER_PROFILE startrail` 头信息，或在主界面的下拉框中选择该配置文件进行制作。
> 配置文件详细规格 → **[🎮 游戏配置文件统一表](../specifications/game_profiles.md#startrail-startrail--keyvalue)**


---

## 🎮 1. STARTRAIL（sxtg2）通道与轨道映射

`sxtg2` 的 BMS 解析器将 BMS 数据通道（`16, 11~15, 18, 04, 05`）直接映射到游戏内部的 `laneData` 字典（轨道 0~9）。

### 📌 通道 ↔ 轨道对应表（`LaneMapping`）

| BMS Editer 轨道 ID | BMS 通道 | 游戏内部 Lane 编号 | STARTRAIL 游戏内判定线 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate（Gate 轨道）** |
| **11** | `#xxx11` | **Lane 1** | **按键 1**（1P Key 1） |
| **12** | `#xxx12` | **Lane 2** | **按键 2**（1P Key 2） |
| **13** | `#xxx13` | **Lane 3** | **按键 3**（Lunar 模式中央键） |
| **14** | `#xxx14` | **Lane 4** | **按键 4**（1P Key 4） |
| **15** | `#xxx15` | **Lane 5** | **按键 5**（1P Key 5） |
| **18** | `#xxx18` | **Lane 6** | **Red Gate（特殊 Gate/切换）** |
| *（特殊）* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close（全体 Gate 开闭）** |

> [!TIP]
> * 制作 **Solar 模式（4K）** 时：使用 `11, 12, 14, 15` 按键与 `16`（Gate）（`13` 号中央轨道留空）。
> * 制作 **Lunar 模式（5K + Gate）** 时：使用 `11, 12, 13, 14, 15` 全部按键以及 `16`（Blue Gate）、`18`（Red Gate）。

---

## 🎵 2. 按键音值（Note Value）划分的音符类型（`NoteTypeMapping`）

STARTRAIL 解析器根据槽位中填入的键音编号（36 进制代码）判断音符的行为方式。

| 键音代码（2 位） | 3 位代码 | `NoteType` | 行为说明 |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **普通单按音符** |
| **`02`** | `002` | **Long** | **长按起点（Hold Start）** |
| **`03`** | `003` | **HoldEnd** | **长按终点（Hold End）** — 解析器会与前一个 `02` 配对并计算长度后注入游戏 |
| **`04`** | `004` | **Open** | **Gate Open**（Gate 打开演出，自动指定为 Lane 9） |
| **`05`** | `005` | **Close** | **Gate Close**（Gate 关闭演出，自动指定为 Lane 9） |

### 长按编写规则示例
若要在同一轨道（例如 1 号键 `#xxx11`）上放置长按：
* 在起点位置放置键音 `02`
* 在终点位置放置键音 `03`
* 解析器（`PairHoldNotes`）会在同一轨道内按时间顺序将 `02` 和 `03` 配对并生成长按对象。（起点/终点配对失败会在日志中记录 Warning）
* 每条轨道**只有一个待匹配槽位**。在 `03` 出现之前若在同一轨道又出现 `02`，前面的 `02` 会被**丢弃**（`MissingEndNotes`）。编辑器会将该位置标记为 `ReplacedHead`。
* Gate 键音 `04`/`05` 无论放在哪个通道，都会汇集到游戏内唯一的 9 号轨道上进行配对。编辑器同样不区分通道进行配对，若两者位于不同通道，会用线段连接这两个音符。

---

## ⏱️ 3. 时间计算公式与 BPM

`sxtg2` 的 `BmsParser.cs` 直接使用基于刻的比例公式：

$$\text{Time (秒)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* 从 BMS 头字段 `#BPM nnn` 读取基准速度。
* 在 BMS Editer 中将网格设为 16 等分（默认）或 12/24/32 等分并放置音符时，`ObjectCount` 会按最小公倍数自动细分序列化，因此对齐网格放置的音符（等分数 ≤ 1920）在文件中保存的位置会严格保留上述公式所需的小节内分数。
* 不过这只是**写入文件中的位置**的精确性。如果启用了编辑器专用的[音频偏移（游戏不会读取）](beat_sync_workflow.md#-参考音频偏移仅作用于编辑器界面)，游戏内表现就会与编辑器不同，因此最终同步请务必在游戏中确认。

---

## 📝 4. 实际 BMS 文本示例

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

*------------------ 小节 000：Gate 打开与前奏
#00004:04000000
#00016:0100010001000100

*------------------ 小节 001：1 号键长按 + Gate 单按
#00111:0200000003000000
#00116:0000010000000100
```
