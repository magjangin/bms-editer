[한국어](../../docs/guides/deflate.md) · [English](../../docs-en/guides/deflate.md) · [日本語](../../docs-ja/guides/deflate.md) · [简体中文](../../docs-zh-CN/guides/deflate.md)

> 本文档为韩语原版的翻译。

# DEFLATE BMS 编写与联动指南

本文档基于模组项目 `DEFLATE custom chart`（本仓库之外的独立仓库）中的 `Core/Bms/BmsParser.cs`、`Core/Bms/BmsLaneMapper.cs` 以及 `docs/bms_mapping_spec.md` 规范，说明**用于注入 DEFLATE 的自定义 BMS 谱面编写规则**。

> [!NOTE]
> **v0.1.4 支持 · 🔶 代码确认**：已内置 DEFLATE 专用游戏配置文件（`deflate`），可根据 `#WAV` 文件名中的 `홀드 시작`/`끝` 关键字自动配对长按音符，并在网格上渲染半透明主体（Body）。
> 配对规则照搬了游戏模组代码。由于开发机上的实际 DEFLATE 谱面（どりーむもーど 552 音符）中没有长按，**长按规则尚未通过真实谱面验证**，也尚未进行实机游玩确认。
> 请在谱面顶部加入 `#BMSEDITER_PROFILE deflate` 头信息，或在主界面的下拉框中选择该配置文件进行制作。
> 配置文件详细规格 → **[🎮 游戏配置文件统一表](../specifications/game_profiles.md#deflate-deflate--filenamekeyword)**


---

## 🥁 1. 通道 ↔ 轨道映射（`BmsLaneMapper`）

**通道即轨道。** 仅识别以下 5 个通道，其余通道的音符会被全部忽略。

| BMS Editer 轨道 ID | BMS 通道 | 轨道槽位 ID | HiHat 模式 | KickSnare 模式 |
|:---:|:---:|:---:|:---|:---|
| **16** | `#xxx16` | `lane_1` | **HiHat 1** | **Kick Left** |
| **11** | `#xxx11` | `lane_2` | **HiHat 2** | **Kick Right** |
| **12** | `#xxx12` | `lane_3` | **HiHat 3** | **Snare Left** |
| **13** | `#xxx13` | `lane_4` | **HiHat 4** | **Snare Right** |
| **14** | `#xxx14` | `drop` | **掉落（Drop）专用轨道** | — |

### 为什么没有 Kick/Snare 专用通道

DEFLATE 的游玩轨道**只有 4 条**。这 4 条轨道会根据游戏内的 `DrumMode`（`HiHat` / `KickSnare`）切换为踩镲（HiHat）或底鼓/军鼓（Kick/Snare）。游戏内部虽有 `lane_hihat_1~4`、`lane_kick_left/right`、`lane_snare_left/right` 共 8 个控制器，但实际上是**把相同的 4 条物理轨道拆成两种模式**。放置在通道 `11` 上的一个音符会同时注入 `lane_hihat_2` 和 `lane_kick_right`，实际显示哪种由游戏中的模式切换决定。

> [!IMPORTANT]
> * **轨道判定仅依赖通道。** **没有**根据 `#WAV` 文件名推断轨道的回退机制。
> * 因此在 BMS Editer 中请只使用 **`16, 11, 12, 13`（4 条游玩轨道）与 `14`（掉落轨道）** 这 5 条轨道。放在 `15`、`18` 上的音符会无任何警告地静默消失。
> * 标准 BMS 的 LN 通道（`51`~`69`）与 `#LNOBJ` 解析代码虽然仍留在解析器中，但因为 **5x 通道不在轨道映射表内，最终会被忽略**。请按第 3 节的键音文件名方式放置长按。

---

## 🎵 2. `#WAV` 采样定义表

> [!NOTE]
> `#WAV` 文件名**不决定轨道**。轨道由通道决定，文件名只承担两项职责：① 播放的键音 ② **标识长按的起点/终点**。

### 2.1 单音符（`#WAV001` ~ `#WAV009`）

| `#WAV` ID | 采样文件名 | 音符类型 | `#WAV` ID | 采样文件名 | 音符类型 |
|:---:|:---|:---|:---:|:---|:---|
| `001` | `hihat_1.wav` | HiHat 1 | `006` | `kick_right.wav` | Kick Right |
| `002` | `hihat_2.wav` | HiHat 2 | `007` | `snare_left.wav` | Snare Left |
| `003` | `hihat_3.wav` | HiHat 3 | `008` | `snare_right.wav` | Snare Right |
| `004` | `hihat_4.wav` | HiHat 4 | `009` | `drop.wav` | Drop 专用 |
| `005` | `kick_left.wav` | Kick Left | | | |

### 2.2 长按配对（`#WAV00A` ~ `#WAV00P`）

| 对象 | 起点（Head） | 终点（Tail） | 对象 | 起点（Head） | 终点（Tail） |
|:---|:---:|:---:|:---|:---:|:---:|
| HiHat 1 | `00B` | `00A` | Kick Left | `00J` | `00I` |
| HiHat 2 | `00D` | `00C` | Kick Right | `00L` | `00K` |
| HiHat 3 | `00F` | `00E` | Snare Left | `00N` | `00M` |
| HiHat 4 | `00H` | `00G` | Snare Right | `00P` | `00O` |

文件名格式为 `hihat_1 홀드 시작.wav` / `hihat_1 홀드 끝.wav`。

> [!CAUTION]
> **每组配对中，字母靠后的是起点，靠前的是终点。**（`00B`=起点 / `00A`=终点）在调色板里只看编号挑选很容易选反，请务必注意。
> 掉落轨道（`14`）没有长按配对，仅使用 `009` 单音符。

---

## 🎯 3. 长按音符（Hold）编写规则 — 基于 `#WAV` 文件名

DEFLATE 解析器通过 **`#WAV` 中注册的文件名关键字**来判断长按的起点（Head）与终点（Tail）。（`BmsParser.PairHoldNotesByKeysound`）

### 3.1 识别关键字（不区分大小写 · 子串匹配）

| 类别 | 识别关键字 |
|:---|:---|
| **Head（长按起点）** | `홀드 시작`, `홀드시작`, `hold 시작`, `hold시작`, `hold_시작`, `hold start`, `holdstart`, `hold_start`, `ln start`, `lnstart` |
| **Tail（长按终点）** | `홀드 끝`, `홀드끝`, `hold 끝`, `hold끝`, `hold_끝`, `hold end`, `holdend`, `hold_end`, `ln end`, `lnend` |
| 其他 | **普通单音符** |

> [!IMPORTANT]
> * 采用**子串匹配**。只要出现在文件名任意位置就会命中（`hihat_1 홀드 시작.wav` → Head）。
> * **优先检查终点。** 如果一个文件名同时包含两端的关键字，将被判定为 Tail。

### 3.2 配对规则

1. 在**同一通道**内，与位于 Head **之后最近的那个 Tail** 配对，跨小节也会匹配。
2. 已被消耗的 Tail 不能再被其他 Head 重复匹配。
3. 配对成功的 Tail 会从音符列表中**移除**。（如果不移除，会在长按终点处额外生成一个幽灵单按）
4. 未能匹配到 Tail 的 Head 会**降级为单音符**，孤立的 Tail 会被移除，两者的数量都会记录在日志中（`HoldOrphanHeadCount` / `HoldOrphanTailCount`）。

长按也只需直接放在与单音符**相同的轨道通道（`16`/`11`/`12`/`13`/`14`）**上即可。

---

## ⏱️ 4. 时间计算公式与 BPM

DEFLATE 解析器将 1 个小节设为 **3840 刻**（`TicksPerMeasure`）进行计算。

$$\text{Time (秒)} = \text{Tick} \times \frac{240}{\text{BPM} \times 3840}, \qquad \text{SamplePosition} = \text{Time} \times 44100$$

* **BPM 变更**：**同时支持**通道 `03`（十六进制直接指定）和 `08`（引用 `#BPMxx` 表）。BMS Editer 目前**没有输入曲中 BPM 变更的功能**。用文本编辑器写入 `#BPMxx` + `#xxx08:` 行后，编辑器会读取并反映到网格、音符和键音上，并在保存时按原文写回。
* **变拍**：支持小节长度倍率 `#xxx02`。由于是按小节累计起始刻数，变拍之后的音符也不会错位。
* 时间按每个 BPM 事件区间分段累加计算，因此即使曲中多次变速也不会产生累积误差。

---

## 📝 5. 实际 BMS 文本示例

由于采用 3 位键音模式，**每个槽位占 3 个字符**。（下方数据行每小节 4 个槽位 = 12 个字符）

```bms
#TITLE My Custom DEFLATE Chart
#ARTIST Modder
#BPM 140
#PLAYER 1

* 单音符键音
#WAV001 hihat_1.wav
#WAV002 hihat_2.wav
#WAV005 kick_left.wav
#WAV009 drop.wav

* 长按配对键音（字母靠后为起点，靠前为终点）
#WAV00C hihat_2 홀드 끝.wav
#WAV00D hihat_2 홀드 시작.wav

*------------------ 小节 001：HiHat 1·2 交错单按
#00116:001000001000
#00111:000002000002

*------------------ 小节 002：轨道 2（通道 11）长度 3/4 小节的长按
#00211:00D00000000C
*      ^        ^
*      │        └─ 00C = 长按终点（Tail，配对后移除）
*      └───────── 00D = 长按起点（Head）

*------------------ 小节 003：Kick 单按 + Drop
#00316:005000005000
#00314:009000000000
```

---

## ⚠️ 6. 注意事项与规格限制

* **不要使用 `15`、`18` 轨道。** 它们不在映射表中，会被静默忽略。没有任何警告，音符会直接消失。
* **键位数**：只要第一条 `#WAV` 行的键名为 3 位，整个文件就会按 3 位模式读取（`DetectNoteValueWidth`）。上表从 `#WAV001` 开始，因此 DEFLATE 谱面属于 **3 位模式**。BMS Editer 同样根据键音表与音符键的最大长度做相同判定，直接保存即可保持一致。
* **掉落轨道**：`14` 号轨道的音符还会同步注册到 `RhythmGameController.dropEventSamples`。
* **BGM 标记**：写在 `#xxx01` 等映射表之外通道上的音源标记无论文件名如何都会被忽略，不会产生幽灵音符。
