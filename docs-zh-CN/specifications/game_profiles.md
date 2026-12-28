[한국어](../../docs/specifications/game_profiles.md) · [English](../../docs-en/specifications/game_profiles.md) · [日本語](../../docs-ja/specifications/game_profiles.md) · [简体中文](../../docs-zh-CN/specifications/game_profiles.md)

> 本文档为韩语原版的翻译。

# 🎮 游戏配置文件 — 各游戏数值统一表

> [!NOTE]
> **这是一张只汇集各游戏不同数值的统一表。** 使用哪些轨道、如何判别长按、
> 以及验证到何种程度，都只在这一处集中管理。
>
> 与具体游戏无关的配对**规则与算法**位于 [🔗 长按配对规格](hold_pairing_spec.md)。
> 制作**耗时**与改进候选位于 [⏱️ authoring_time.md](../issues/authoring_time.md)。

> [!IMPORTANT]
> **唯一真值为配置文件 JSON（`bms editer/Profiles/*.json`）。** 本表只是将这些文件整理成便于阅读的形式。
> 修改数值时请先改 JSON 再同步本表；若两者不一致，以 JSON 为准。
>
> 添加新游戏只需修改三处：下表加一行 + 一个配置文件 JSON + `guides/` 下一份指南。
> 其他文档不另建游戏表，一律链接到本文件。

---

## 📋 1. 配置文件总表

| 游戏 | 配置文件 id | 编辑轨道 | 键宽 | 起点/终点判别 | 配对策略 | 验证状态 | 指南 |
|:---|:---|:---|:---:|:---|:---|:---:|:---|
| **STARTRAIL** | `startrail` | `16` `11`~`15` `18` | 2 | KeyValue | ReplacePending（Gate 不限通道） | 🔶 已代码确认 | [sixtar_gate_startrail.md](../guides/sixtar_gate_startrail.md) |
| **STARGAZER** | `stargazer` | `16` `12` `13` `11` | 2 | FileNameKeyword | NearestUnconsumedTail（假设） | ⚠️ 假设 | [sixtar_gate_stargazer.md](../guides/sixtar_gate_stargazer.md) |
| **GUNVOLT** | `gunvolt` | `16` `11` `12` / `14` `15` `18` | 2 | KeyValue（Fairy 为 N:M） | 长按 NearestTailShared · Fairy FifoQueue | 🔶 已代码确认 | [gunvolt_records_cychronicle.md](../guides/gunvolt_records_cychronicle.md) |
| **DEFLATE** | `deflate` | `16` `11` `12` `13` + `14`（掉落） | 3 | FileNameKeyword | NearestUnconsumedTail | 🔶 已代码确认 | [deflate.md](../guides/deflate.md) |
| **UNBEATABLE** | `unbeatable` | `16` `11`~`15` | 2 | FileNameBase | Alternate（按出现顺序） | 🔶 已代码确认 | *(指南筹备中)* |
| **PUMP IT UP RISE** | `pump_it_up_rise` | `16` `11`~`14`（5键） | 2 / 3 | FileNameKeyword | ReplacePending | 🔶 已代码确认 | [pump_it_up_rise.md](../guides/pump_it_up_rise.md) |
| **Muse Dash（喵斯快跑）** | `muse_dash` | `13` `14` `15` `18` | 2 | FileNameUid | Alternate（按出现顺序） | ✅ 已游玩确认 · **停止支持** | [muse_dash.md](../guides/muse_dash.md) |

### 验证状态 — JSON 中的 `verification` 值

| 标识 | JSON 值 | 含义 | 界面提示 |
|:---:|:---|:---|:---|
| ✅ 已游玩确认 | `Playtested` | 实际制谱并在游戏中确认过 | “已实际制谱并在游戏中验证过的规则。” |
| 🔶 已代码确认 | `Source` | 通过游戏模组解析器源码确认了规则，尚未实际游玩确认 | “已通过游戏模组代码确认规则，尚未在实机游玩中验证。” |
| ⚠️ 假设 | `Assumed` | 未能在游戏代码中确认配对规则，仅模拟外观 | **橙色**警告：“请勿完全轻信界面上显示的长按主体。” |

> [!NOTE]
> **为何只有 Muse Dash（喵斯快跑）是 `Playtested`：** 真正花约 4 小时从头做好一张 340 音符谱面的游戏目前只有 Muse Dash。
> 也正是因为耗时过长，才将其**排除出官方制谱支持范围**（[authoring_time.md](../issues/authoring_time.md)）。
> 配置文件仍内置于 exe 中并可在下拉框选择，`ParityBreak` 检查器也正常工作。

### 实际游戏谱面对照 (2026-09-22，以本开发机为准)

`RealGameChartTests` 会查找本机已安装游戏文件夹（`<游戏>\hwa\<曲目>\*.bms`）中的谱面，
并将编辑器的配对结果逐一与**移植自游戏模组配对代码的预言机（`GameOracles`）**对比。
由于测试不启动游戏，这只能佐证“代码确认”，不等同于“游玩确认”。
未安装游戏的环境（如 CI）会记录一行并跳过。

| 游戏 | 找到谱面 | 配对（按类别） | 与预言机差异 | 备注 |
|:---|:---:|:---|:---:|:---|
| STARTRAIL | 15 首 | 183（长按 163 · Gate 20） | 0 | MARENOIA 392 音符 = 长按 28 · Gate 2 |
| GUNVOLT | 5 首 | 37（长按 32 · Fairy 5） | 0 | shut up 361 音符 = 长按 10 · Fairy 2 |
| STARGAZER | 3 首 | 6（长按 6） | 0 | 预言机也采用同一假设（由游戏引擎配对） |
| Muse Dash（喵斯快跑） | 4 首 | 44（长按 44） | 0 | |
| DEFLATE | 1 首 | **0** | 0 | 谱面中无长按，**长按规则尚未用实谱确认** |
| UNBEATABLE | 1 首 (+1 副本) | **0** | 0 | 同上 |
| PUMP IT UP RISE | 0 首（未安装/未确认） | — | 0 | 通过 `PIURiseCustom` 预言机和单元测试验证（`HoldPairingTests`·`GameOracles`） |

---

## 🔧 2. 各配置文件参数

即 JSON 中的配置项。判别方式与配对策略含义见 [hold_pairing_spec.md §2·§5](hold_pairing_spec.md)。

### STARTRAIL (`startrail`) — KeyValue

| `kind` | 通道 | 起点键 | 终点键 | 策略 | 范围 (`scope`) |
|:---|:---|:---:|:---:|:---|:---|
| `Hold` | `16` `11`~`15` `18` | `02` | `03` | `ReplacePending` | `Channel` — 按轨道独立 |
| `Gate` | `16` `11`~`15` `18` | `04` | `05` | `ReplacePending` | `AllChannels` — 不分通道合并为一列 |

> 游戏解析器每条轨道**只有一个待配对槽位**，终点到来前再次出现起点会丢弃前一个起点（`ReplacedHead` 诊断）。
> Gate（键音值 `04`/`05`）无论放在哪个通道都会汇总到游戏 9 号轨道配对，因此使用 `AllChannels`。
> 跨通道配对在网格上用**连接线**而非主体绘制。
>
> 指南提到的通道 `#xxx04`/`#xxx05`（Gate 轨道演出）不在编辑范围内，仅按原文保留透传，
> 与放在编辑轨道上的**键音值** `04`/`05` 属于不同层级。

### STARGAZER (`stargazer`) — FileNameKeyword

| 项目 | 值 |
|:---|:---|
| 必需关键词 | **`hold` · `long` · `롱` · `홀드` · `长` · `長`** — 不含该词的文件名一律视为普通单键 |
| 起点关键词 | `시작` `start` `head` `开始` `開始` `起始` `起点` `头` `頭` |
| 终点关键词 | `끝` `end` `tail` `结束` `終了` `终止` `终点` `尾` |
| `tailFirst` | **`false`** — 模组先检查起点关键词 |
| 策略 | `NearestUnconsumedTail`（**假设**） |

> [!WARNING]
> 模组只为音符贴上 `StartPoint`/`EndPoint` 标记，**实际配对由游戏引擎完成**，其精确规则尚未确认。
> 因此只有该配置文件状态为 `Assumed`，界面上会弹出橙色警告。
>
> 与 DEFLATE 判别方式相同，但**多了一个必需关键词**：`synth_start.wav` 在两款游戏中都不是长按。

### GUNVOLT (`gunvolt`) — KeyValue (N:M)

| `kind` | 起点键 | 终点键 | 策略 |
|:---|:---|:---|:---|
| `Hold` | `02` | `19` | `NearestTailShared` — **不消耗**终点音符 |
| `Fairy` | `11` `12` `13` `14` `15` `16` `17` `18`（8方向） | `1A` `1B` | `FifoQueue` — 与等待最久的起点配对 |

> [!IMPORTANT]
> * 长按不消耗终点音符，因此**多个起点可以共用同一个终点**。游戏会正常接受，
>   但编辑器会给出 `SharedTail` 提示以确认是否为有意放置。
> * Fairy 为 8 种起点 ↔ 2 种终点的 N:M。起点按队列排队，同一位置时起点优先。
>   若终点未排在起点之后，则同游戏代码一样**两者皆丢弃**（均成为孤儿）。
> * 8 方向 Flick（`03`~`0A`）为无配对的单发音符，不参与配对。通道 `13` 不是音符通道。

### DEFLATE (`deflate`) — FileNameKeyword

| 项目 | 值 |
|:---|:---|
| 通道 | `16` `11` `12` `13` `14` |
| 起点关键词 | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `hold_start` `ln start` `lnstart` |
| 终点关键词 | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `hold_end` `ln end` `lnend` |
| 必需关键词 | 无 |
| `tailFirst` | **`true`** — 同时包含双方关键词的文件名判为终点 |
| 策略 | `NearestUnconsumedTail` — 每个起点匹配其后最近的未使用终点 |

> [!CAUTION]
> **长按配对键音编号顺序与角色相反。** `00B`=起点 / `00A`=终点，`00D`=起点 / `00C`=终点 …
> 只看编号很容易选反，请看键音列表或调色板中的角色徽章（`▶ 홀드 시작` / `■ 홀드 끝`）来选（[spec §8](hold_pairing_spec.md)）。
> 若放反了，网格不会生成主体并立即出现孤儿警告（橙色虚线）。
>
> 放在 `15`、`18` 轨道上的音符在游戏中会**无警告地静默消失**。掉落轨道（`14`）没有长按配对。

### UNBEATABLE (`unbeatable`) — FileNameBase + 出现顺序

| 项目 | 值 |
|:---|:---|
| 通道 | `16` `11` `12` `13` `14` `15` |
| 类别 (`kind`) | `Hold` · `Double` · `Spam` — 由文件基本名决定 |
| 剥离后缀 | ` end`（含空格） — 剥离后比较基本名 |
| 策略 | `Alternate` — 同轨道同类别按出现顺序，奇数=起点、偶数=终点 |

> 游戏本身并不用 ` end` 标记来决定配对。编辑器仅在标记与顺序**首次出现偏差的位置**
> 报告 `ParityBreak`。通道 `18` 不是音符，而是镜头/方向切换演出。

### PUMP IT UP RISE (`pump_it_up_rise`) — FileNameKeyword + ReplacePending

| 项目 | 值 |
|:---|:---|
| 通道 | `16` `11` `12` `13` `14`（编辑器左→右 5 键：`↙ ↖ ◎ ↗ ↘`） |
| 键宽 | **2 位 / 3 位自动**（默认 `#WAV01`~`ZZ`，检测到 `#WAV001`~`ZZZ` 时切换为 3 位） |
| 起点关键词 | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `long start` `longstart` `ln start` `lnstart`（含空格/`_`/`-` 变体） |
| 终点关键词 | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `long end` `longend` `ln end` `lnend`（含空格/`_`/`-` 变体） |
| `tailFirst` | **`false`** — 模组先检查起点关键词 |
| 策略 | `ReplacePending` — 每条轨道只有一个待配对槽位，新起点覆盖前一个起点 |

> 通道 `15`、`18` 会被忽略。
> 孤儿起点在游戏中不生成踩踏并被忽略；孤儿终点若对应位置为空则降级为普通单键（`X`）。

### Muse Dash（喵斯快跑，`muse_dash`） — FileNameUid + 出现顺序 · **停止支持**

> [!WARNING]
> 由于 6 位 UID 体系和按出现顺序传播导致制谱耗时过长（340 音符约 4 小时），已**排除出官方制谱支持范围**。
> 以下为内置于 exe 中的配置文件参数。

| 项目 | 值 |
|:---|:---|
| UID | 文件名前 6 位数字 (`^([0-9]{6})`) |
| 前 4 位（优先） | `0002`=红心 · `0003`=音符分 · `0004`=切场景 → 不参与配对 |
| 类型位 | 从 0 计 `offset 2`, `length 2` — `02`=长按, `04`=沙袋, `03`/`09`=障碍物, `17`=幽灵 |
| 名称兜底 | 仅当 UID 无法确定时使用 `heart`·`score`·`sandbag`·`hold` 等关键词 |
| 策略 | `Alternate` — `Hold` 与 `Sandbag` **分开计数**（已通过游戏代码确认） |

> [!CAUTION]
> **只有按出现顺序的方式存在传播效应。** 在序列中间插入一个长按，**后面的所有配对都会反转**。
> 检查器仅将**首次错位处**标为 `ParityBreak`。文件名末尾的 `_dt[秒]` 为偏移增量，
> 因此在该游戏中不能将后缀用作关键词。

---

## 🚫 3. 所有配置文件共通的规则

* **可编辑通道只有 `16,11,12,13,14,15,18`**（[`BmsParser`](../../bms%20editer/Services/BmsParser.cs)）。配置文件的通道列表只能从中**缩小查看范围**，无法扩展出新通道。
* **任何配置文件都不使用标准 LN 通道 `51~59` 和 `#LNOBJ`。** 仅按原文保留透传。
* **未选定配置文件时，所有长按检测全部关闭。** 普通 BMS 的行为与以往完全一致。
* 配置文件按以下顺序确定（[spec §10](hold_pairing_spec.md)）：
  1. 文件中的 `#BMSEDITER_PROFILE <id>` — 用户在下拉框选定后，保存时会写入该行。
  2. 若无，则按谱面路径的文件夹名（`pathHints`）推测 — **仅用于界面显示，不写入文件**。
     直接存放谱面的曲目文件夹**最后才看**，因为曲名常包含其他游戏名称（如 `DEFLATE\hwa\Stargazer\`），先看曲目文件夹会误判。
* exe 旁 `profiles\` 文件夹的 JSON 可手动修改。读取失败的文件**只跳过该文件本身**并在 `LoadErrors` 记录原因。
  写为 `null` 的列表视为空列表，缺少规则/角色、未知策略值或无效的 `uidTable.pattern` 正则会在加载时拒绝。
* 条件块（`#RANDOM`/`#IF`）的不同分支之间绝不交叉配对。

---

## ➕ 4. 添加新游戏的步骤

1. 阅读游戏模组的解析器源码，并在 `guides/` 下编写一份**指南文档**。
2. 添加 `bms editer/Profiles/<id>.json`。**不改代码。** 从已有方案中选择判别方式（`role.type`）与
   配对策略（`policy`）。若无合适方案，先写入 [spec §2·§5](hold_pairing_spec.md) 再改代码。
   `FileNameUid`/`FileNameBase` 只能搭配 `Alternate`，其余只能搭配非 `Alternate` 策略（加载时会校验）。
3. 若已通过游戏代码确认，`verification` 从 `Source` 开始，否则从 `Assumed` 开始。
4. 在**本文档 §1 表中添加一行**，并在 §2 添加参数小节。
5. 如需加入实谱对照，把游戏代码移植进测试的 `GameOracles` 并在 `GameChartCorpus` 中登记游戏文件夹。
6. 实际制谱并在游戏中确认后，将 `verification` 升为 `Playtested`。

> 在 exe 旁放置 `profiles\` 文件夹并放入同 id 的 JSON 即可覆盖内置配置，无需重新编译即可测试。

---

相关文档：[🔗 hold_pairing_spec.md](hold_pairing_spec.md)（配对规则） · [⏱️ authoring_time.md](../issues/authoring_time.md)（制谱耗时 · 改进候选） · [grid_specification.md](grid_specification.md)（网格细分规则）
