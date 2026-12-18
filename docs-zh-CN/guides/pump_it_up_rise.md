[한국어](../../docs/guides/pump_it_up_rise.md) · [English](../../docs-en/guides/pump_it_up_rise.md) · [日本語](../../docs-ja/guides/pump_it_up_rise.md) · [简体中文](../../docs-zh-CN/guides/pump_it_up_rise.md)

> 本文档为韩语原版的翻译。

# PUMP IT UP RISE BMS 编写与联动指南

本文档基于模组项目 `PUMP IT UP RISE-unity-il2cpp`（本仓库之外的独立仓库）中的 `mod/PIURiseCustom/CustomChartParsers.cs` 与 `CustomPackManager.cs` 实现，说明**用于注入 PUMP IT UP RISE 的自定义 BMS 谱面编写规则**。

> [!NOTE]
> **🔶 代码确认**：已内置 PUMP IT UP RISE 专用游戏配置文件（`pump_it_up_rise`），可根据 `#WAV` 文件名中的 `홀드 시작`/`끝` 关键字自动配对长按音符，并在网格上渲染半透明主体（Body）。
> 配对规则照搬自游戏模组解析器代码（`CustomChartParsers.ParseBms`）。由于尚未进游戏实机试玩验证，目前的验证状态为 `Source`（代码确认）。
> 请在谱面顶部加入 `#BMSEDITER_PROFILE pump_it_up_rise` 头信息，或在主界面的下拉框中选择该配置文件进行制作。
> 配置文件详细规格 → **[🎮 游戏配置文件统一表](../specifications/game_profiles.md#pump-it-up-rise-pump_it_up_rise--filenamekeyword--replacepending)**

---

## 🦶 1. 通道 ↔ 轨道映射（`MapBmsChannelToPiuLane`）

**通道即踏板（轨道）。** BMS 编辑器从左到右前 5 条轨道（`16, 11, 12, 13, 14`）按顺序映射到 Pump 5 键。

| BMS Editer 轨道 ID | BMS 通道 | Pump 轨道索引 | 踏板方向 | 备注 |
|:---:|:---:|:---:|:---:|:---|
| **16**（第 1 列 红） | `#xxx16` | `0` | **↙（左下）** | 1 号踏板 |
| **11**（第 2 列 白） | `#xxx11` | `1` | **↖（左上）** | 2 号踏板 |
| **12**（第 3 列 蓝） | `#xxx12` | `2` | **◎（中央）** | 3 号踏板 |
| **13**（第 4 列 白） | `#xxx13` | `3` | **↗（右上）** | 4 号踏板 |
| **14**（第 5 列 蓝） | `#xxx14` | `4` | **↘（右下）** | 5 号踏板 |

> [!IMPORTANT]
> * **不要使用编辑器的 `15`、`18` 轨道。** 它们不在 `MapBmsChannelToPiuLane` 映射表内，在游戏里会被无警告忽略。
> * 解析器不会读取标准 BMS 的 LN 通道（`51`~`59`）与 `#LNOBJ`。请按照第 3 节的 `#WAV` 文件名关键字方式放置长按。

---

## 🎵 2. `#WAV` 采样定义规则（自动支持 2 位 / 3 位键音）

> [!NOTE]
> `ParseBms` 默认按 2 位（`#WAV01`~`#WAVZZ`）工作，只要检测到任意一个 3 位 `#WAV` 键名（`#WAV001`~`#WAVZZZ`），当数据行长度为 3 的倍数时便会自动切换为 3 位槽位。（同时支持 `#BPM001` 扩展 BPM）

普通单音符键音与长按用键音的配置示例（`hwa/<曲目>/hwa2.bms`，基于 3 位键音）：

| `#WAV` ID | 采样文件名示例 | 作用 |
|:---:|:---|:---|
| `001`~`005` | `C5.wav`, `D5.wav`, `E5.wav`, `G5.wav`, `A5.wav` | 普通单按（`X`, `0x43`） |
| `006` | `홀드 시작.wav` | 长按起点（`M`, `0x57`） |
| `007` | `홀드 끝.wav` | 长按终点（`W`, `0x5F`） — 中间自动填充主体（`H`, `0x5B`） |

---

## 🎯 3. 长按音符（Hold）编写规则 — `#WAV` 文件名关键字 + `ReplacePending`

解析器会在从 `#WAV` 文件名中**移除所有空格（` `）、下划线（`_`）、连字符（`-`）后的小写字符串**里检查关键字。

### 3.1 识别关键字（不区分大小写 · 子串匹配 · 起点优先）

| 类别 | 规范化关键字 | 文件名示例 |
|:---|:---|:---|
| **Head（长按起点）** | `홀드시작`, `holdstart`, `longstart`, `lnstart` | `홀드 시작.wav`, `hold_start.wav`, `long-start.wav`, `lnstart.wav` |
| **Tail（长按终点）** | `홀드끝`, `holdend`, `longend`, `lnend` | `홀드 끝.wav`, `hold_end.wav`, `long-end.wav`, `lnend.wav` |
| 其他 | — | 普通单按（`X`） |

> [!IMPORTANT]
> * **优先检查起点关键字（`tailFirst: false`）。** 若同一个文件名中同时包含起点和终点关键字，将被判定为**起点（Head）**。（与 DEFLATE 相反）

### 3.2 配对规则（`ReplacePending`）

1. 每条轨道用来记录未闭合长按的槽位（`lnOpenRow[lane]`）**只有一个**。
2. 在终点出现前，若同一轨道再次出现起点，会**覆盖并丢弃前一个起点**，改为记录新起点（`ReplacedHead` 诊断）。
3. 出现终点时，与当前未闭合的起点配对，填充 `M`（起点）→ `H`（主体）→ `W`（终点）舞步，并清空待匹配槽位。
4. 若起点与终点重叠在同一行（`row <= startRow`），则不生成长按，而是转换为单按（`X`）。
5. 若在没有未闭合起点的情况下出现终点（`OrphanTail`），当该位置为空时**降级为普通单按（`X`）**。
6. 直到曲终仍未闭合的起点（`OrphanHead`）不会生成舞步并被**忽略**。

---

## ⏱️ 4. 时间计算与变速 / 分辨率

* **小节与拍**：1 小节 = `4.0 × 小节长度倍率(#xxx02)` 拍，依次累加计算。
* **分辨率**：按每拍 `16` 分割（64 分音符，`split = 16`）量化到网格，生成 `Step_t` 块。
* **BPM 变更**：除 `#BPM` 默认值外，同时支持通道 `03`（十六进制）与 `08`（`#BPMxx` 扩展表），在 BPM 发生变化的每一行拆分为 UCS 多块以反映变速。

---

## 📁 5. 自定义曲目文件夹规范（`hwa/`）

放置于游戏目录下的 `hwa/<曲目文件夹>/` 或 `hwa/<专辑文件夹>/<曲目文件夹>/`（`CustomPackManager.cs`）。

* 谱面：`*.bms` / `*.bme` / `*.bml`（或 `*.ucs`）
* BGM：`music.ogg` / `*.mp3` / `*.flac`（为与键音 `.wav` 区分，推荐使用 OGG/MP3）
* BGA：`video.mp4` / `*.webm`（游戏内静音自动播放）
* 曲绘 / 加载缩略图：`Thumbnail.png` / `cover.png` / `jacket.png`，第一张 16:9 图片会自动选作加载场景缩略图
* 元数据：`info.txt`（`title`, `artist`, `bpm`, `level`/`single`, `double` — 优先级高于 BMS 头信息）

---

## 📝 6. 实际 BMS 文本示例

```bms
*---------------------- HEADER FIELD
#PLAYER 1
#GENRE POP / ARRANGE
#TITLE Summertime (Arrange ver.)
#ARTIST 화영왕
#BPM 125
#PLAYLEVEL 10
#RANK 3
#BMSEDITER_PROFILE pump_it_up_rise

#WAV001 C5.wav
#WAV002 D5.wav
#WAV003 E5.wav
#WAV004 G5.wav
#WAV005 A5.wav
#WAV006 홀드 시작.wav
#WAV007 홀드 끝.wav
#STAGEFILE Thumbnail.png

*---------------------- MAIN DATA FIELD
* 小节 001：↙(16) → ↖(11) → ◎(12) → ↗(13) 4 分音符单按（3 位槽位）
#00116:001000000000
#00111:000002000000
#00112:000000003000
#00113:000000000004

* 小节 002：↘(14) 3/4 小节长度长按（006=起点，007=终点）
#00214:006000000007
```
