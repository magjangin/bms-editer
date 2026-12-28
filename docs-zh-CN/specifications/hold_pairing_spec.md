[한국어](../../docs/specifications/hold_pairing_spec.md) · [English](../../docs-en/specifications/hold_pairing_spec.md) · [日本語](../../docs-ja/specifications/hold_pairing_spec.md) · [简体中文](../../docs-zh-CN/specifications/hold_pairing_spec.md)

> 本文档为韩语原版的翻译。

# 🔗 长按配对 — 检测 · 检查 · 显示规格

> [!NOTE]
> 本规格定义编辑器如何**读取键音所携带的“角色”以配对长按的起点与终点**、将对应区间在网格上绘制为主体，
> 并在编辑过程中标出配对异常的位置。
>
> **本文档不出现具体游戏名称。** 因游戏而异的设定（哪个键音是起点、关键字是什么等）
> 全部存放在 [🎮 游戏配置文件](game_profiles.md) 的表格与配置文件中。
> 即使以后新增游戏，本文档也无需修改 — 这正是单独编写本规格的原因。
>
> 背景与实测记录：[⏱️ 制谱耗时 — 警告与改进课题](../issues/authoring_time.md)

> [!IMPORTANT]
> **当前实现状态（v0.1.4）：** 配对引擎、检查器、主体渲染（§11 的 P1~P3）均已实现。
> **调色板角色徽章（P0）已于 v0.2.50 加入，拖动放置长按（P4）尚未实现。**
> 代码位置：[`HoldPairingEngine`](../../bms%20editer/Services/Holds/HoldPairingEngine.cs) ·
> [`HoldRoleClassifier`](../../bms%20editer/Services/Holds/HoldRoleClassifier.cs) ·
> [`HoldPolicies`](../../bms%20editer/Services/Holds/HoldPolicies.cs) ·
> [`GameProfileCatalog`](../../bms%20editer/Services/Holds/GameProfileCatalog.cs) ·
> 模型 [`GameProfile`](../../bms%20editer/Models/GameProfile.cs) · [`HoldModels`](../../bms%20editer/Models/HoldModels.cs)

---

## 1. 范围

### 解决的问题

* 为在按键通道中**以 2 个单音符形式放置**的长按配对起点与终点。
* 在网格上将配对后的区间以**主体（Body）**连接绘制。
* **每次编辑时**检查配对错误的位置并列出显示，无需启动游戏即可捕获问题。
* 用同一套机制一并处理**沙包、连打、Gate、Arc** 等所有“起点与终点成对出现”的对象。

### 不解决的问题（Non-goals）

| 不做的事项 | 原因 |
|:---|:---|
| 标准 LN 通道 `51~59` · `#LNOBJ` | [`BmsParser`](../../bms%20editer/Services/BmsParser.cs) 的编辑对象仅限 `16,11,12,13,14,15,18`，`5x` 仅通过 `PreservedLines` 原样透传。若今后纳入编辑对象再单独处理 |
| 将文件**转换**为“规范格式” | 原文保留优先。本功能**只读取并展示**（→ §3） |
| 跨越条件块（`#RANDOM`/`#IF`）分支的配对 | 每次只会游玩其中一个分支。引擎绝对不会把 `BranchId` 不同的音符配成一对 |
| 基于起音（Onset）自动放置 | 起音只能知道“声音突起的瞬间”，无法识别长按。[authoring_time.md 的 🅿️ 项](../issues/authoring_time.md) |

---

## 2. 读取角色的位置有 4 种，配对方式有 5 种

在 BMS 中，能够物理写明“这个音符是长按起点/终点”的地方只有有限几处。
配置文件中的 `role.type` 用于从中选择一种。

| `role.type` | 读取什么 | 决定起点/终点的依据 |
|:---|:---|:---|
| **`KeyValue`** | 槽位代码**本身的值**（`headKeys` / `tailKeys`） | 代码值 |
| **`FileNameKeyword`** | 该代码指向的 **`#WAV` 文件名**关键字 | 关键字 |
| **`FileNameBase`** | 仅凭文件名去掉终点后缀（`stripSuffixes`）后的**基本名**判断种类 | **出现顺序** |
| **`FileNameUid`** | 仅凭文件名前部的 **UID** 判断种类（`uidTable`） | **出现顺序** |

后两种只靠文件名决定种类（是长按还是沙包），至于起点还是终点，则由**同轨道中该种类是第几次出现**来决定。
因此后两种只能与配对策略 `Alternate` 搭配使用，而前两种只能与除 `Alternate` 之外的策略搭配。
不匹配的组合会在读取配置文件时被拒绝（`GameProfileCatalog.Validate`）。

配对策略（`policy`）共有五种，详见 §5，全部源自真实游戏模组中的代码逻辑。

> 新游戏几乎肯定会落在这几种组合之中。因此每新增一款游戏的成本是 `代码 +0 / 数据 +1`。
> 已知可能存在的例外：把长度直接编码进键音名称的方式（例如 `hold_4beat.wav` 这种完全没有终点音符的形式），
> 因为找不到配对的另一半，需要新机制。目前尚无此类实例。

---

## 3. 核心决策 ① — 游戏消耗终点，编辑器保留终点

游戏的运行时解析器会把已配对的**终点音符从自己的列表里删掉**；如果不删，长按终点处就会多生成一个幽灵单按。因为游戏是**读一次就丢弃**的一方，所以可以这样做。

**编辑器则必须反过来做。** [`BmsWriter`](../../bms%20editer/Services/BmsWriter.cs) 会为 `chart.Notes` 中的**每一个音符写入一个槽位**，既不看 `Type`，也不看长按长度。如果把终点音符从列表里拿掉，**保存的瞬间它就会从文件里消失。**

> [!CAUTION]
> 如果把游戏解析器“吸收 / 从列表移除”的行为照搬进编辑器，谱面就会被破坏。
> 游戏是消耗的一方，编辑器是**必须重新写回文件**的一方。

### 因此：不去修改 `Chart.Notes`

长按不是通过改动音符本身生成的，而是**叠加在音符之上的派生信息**。

```csharp
// Models/HoldModels.cs
// 一对配对好的长按。只“指向”两个音符。
// Kind 是配置文件规则赋予的名称（"Hold", "Sandbag", "Gate", "Fairy" ...）。
// 各游戏中成对出现的对象种类各不相同，因此不固定为枚举。
public readonly record struct HoldLink(BmsNote Head, BmsNote Tail, string Kind);
```

由此获得的好处：

* **免费获得往返安全性。** 一行都不改动 `BmsWriter`，保存链路不会引入任何新风险。
* **不需要**向 `BmsNote` 添加 `EndMeasure`/`EndPosition` 之类的新字段。
* 当配置文件有误时，**错的只是画面而不是文件**，关闭配置就会恢复原样。

这与本仓库一贯的设计原则一致 — `PreservedLines`（不认识的行保留原文）、`IsPathGuessed`（推测结果不写入文件）。

### 不变量（实现必须守住的底线）

| # | 不变量 | 验证测试 |
|:--:|:---|:---|
| **I-1** | 长按检测**不影响保存结果**。按路径推测的配置文件不写入文件，保存后重新读取配对依然一致 | `HoldDocumentTests.경로로_추정한_프로파일은_…`, `RealGameChartTests.저장했다_다시_읽어도_…` |
| **I-2** | 没有配置文件时检测数为 0，界面与保存与引入该功能前**完全相同** | `HoldPairingTests.프로파일이_없으면_아무것도_짝짓지_않는다` |
| **I-3** | 链接表随时可以**丢弃重建**。唯一事实来源是 `Chart.Notes` | `HoldPairingTests.짝_맞추기는_노트를_바꾸지_않는다` |

> 搜索窗口的“长按”筛选不是看音符类型，而是看**链接表**（`MainWindowViewModel.IsHoldNote`）。
> 若没有已配对的长按，该筛选会被锁定并提示“选择游戏配置文件后即可读取长按配对”。

---

## 4. 核心决策 ② — 引擎面向“按轨道划分的序列”

诸如 `Resolve(wavKey, fileName) -> 角色` 这样**只看单个音符的函数无法表达出现顺序方式**。因为角色并不只取决于键音本身，还取决于**它在该轨道中是第几次出现**。
因此，引擎会按每条规则收集音符，整理成**一条线性时间序列（单条轨道或全部轨道）**后再交给策略处理。

```csharp
// Services/Holds/HoldPairingEngine.cs
HoldPairingResult Pair(IReadOnlyList<BmsNote> notes,
                       IReadOnlyDictionary<string, string> wavTexts,  // 键 -> #WAV 中写入的原文
                       GameProfile? profile);
```

针对每一条规则（`holdRules[]`）：

1. 仅查看属于 `channels` 列表的音符（若为空则涵盖所有可编辑通道）。
2. `HoldRoleClassifier` 为每个音符判定角色：`Head` / `Tail` / `Member`（按顺序决定角色的序列成员）/ 无关。
3. 按 **`BranchId` 与轨道**分组。若 `scope: "AllChannels"`，则不区分轨道合并为一条序列。
4. 按时间（`Measure + Position`）排序。同一位置上，只有 `FifoQueue` 将起点排在前面，其余按文件写入顺序。
5. 由 `HoldPolicies.Apply` 按策略产出配对结果与诊断信息。

### 键名比较前先规范化

配置文件里键名写为 `"02"`，但谱面可能是 3 位模式（`"002"`）。
`NormalizeKey` 会**转为大写并去掉前导 0**，使其无视位数差异化为同一字符串后再进行比较。
由于 2 位和 3 位配置文件**同时存在**，这一步不是可选项而是必需的。

---

## 5. 配对策略（`policy`）

即便看起来相似也不能合并。面对**两个起点后接一个终点**的相同排列，不同策略的结果并不一致。
一旦编辑器的配对逻辑与游戏不同，界面画出的主体就会连到与游戏不一致的地方。

| 策略 | 规则 | 两个起点 · 一个终点时 |
|:---|:---|:---|
| **`NearestUnconsumedTail`**（默认） | 每个起点匹配其**之后**尚未被消耗的最近一个终点。每个终点只用一次 | 前面的起点拿走终点，后面的起点成为孤儿 |
| **`NearestTailShared`** | 每个起点匹配其后最近的终点。**不消耗**终点 | 两个起点共用同一个终点（`SharedTail` 警告） |
| **`FifoQueue`** | 起点排队入队，每当终点出现时与等待最久的起点配对。若终点不晚于起点则**两者一并丢弃** | 与前面的起点配对，后面的起点成为孤儿 |
| **`ReplacePending`** | 待匹配槽位**只有一个**。在终点出现前又遇到起点时，丢弃前一个起点并替换 | 后面的起点拿走终点，前面的起点被丢弃（`ReplacedHead`） |
| **`Alternate`** | 不看文件名的起止标记，按同一种类出现顺序以 奇数=起点、偶数=终点 配对 | 第 1 个起点 ↔ 第 2 个（哪怕写着起点也算作终点），原本的终点成为新序列起点 |

通用规则：

1. **按序列（轨道）彼此独立**，不会跨轨道配对（仅 `AllChannels` 规则例外）。
2. **无视小节边界** — 跨越小节的长按完全正常。
3. 同一位置上的终点不能配对（`NearestUnconsumedTail`、`NearestTailShared` 只向“起点之后”查找）。
4. 到最后仍剩余的起点与找不到起点可配的终点均属于**孤儿**，将上报为 §7 诊断项。

> [!IMPORTANT]
> 当游戏只有一个待匹配槽位（`ReplacePending`）时，编辑器也如实模拟这一行为；但**不会静默吞掉被丢弃的起点**，而是用 `ReplacedHead` 将其标出。在游戏中那个起点会无声无息地消失，这正是检查器必须捕获的问题位置。

---

## 6. 按判别方式划分的规格

### `KeyValue` — 按槽位代码值判定

```json
"role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] }
```

* 键集合对键集合的映射。**必须允许 N:M** — 确实存在 8 种起点可以由任意 2 种终点闭合的配置文件。
* 没有任何启发式猜测，从结构上杜绝误判与漏判。
* 同一个配置文件中可以按 `kind` 配置多条规则（长按 / Gate / Arc）。

### `FileNameKeyword` — 按文件名关键字判定

```json
"role": {
  "type": "FileNameKeyword",
  "requiredKeyword": "hold",
  "headKeywords": [ "홀드 시작", "hold start", "hold_start", "ln start" ],
  "tailKeywords": [ "홀드 끝",   "hold end",   "hold_end",   "ln end" ],
  "tailFirst": true
}
```

必须遵守以下四项，全部来源于真实游戏规则：

| 规则 | 原因 |
|:---|:---|
| **子串匹配**，不区分大小写，不使用结尾锚点（`$`） | 实际文件名中存在类似 `hihat_1 홀드 시작.wav` 这样关键字后直接接扩展名的情况，或 `hold_start_01.wav` 这样后面还有后缀的情况 |
| **不预设分隔符** | 空格、`_`、`-`、无分隔符在实际中全都有用到，因此将所有变体都写进关键字列表 |
| **包含韩文关键字**（`홀드`/`시작`/`끝`） | 实际已有两个配置文件使用韩文关键字 |
| **显式指定检查顺序**（`tailFirst`） | 真实存在同时包含两端关键字的文件名，且不同游戏的检查优先顺序相反 |

如果设置了 `requiredKeyword`，不包含该字符串的文件一律视作普通音符。 用 `|` 分隔多个词时，只要包含其中一个即可（`"hold|홀드"`）。

> [!CAUTION]
> **不要把单字符或通用后缀（`_s`, `_e`, `_in`, `_out`）放进默认关键字。**
> 否则 `fade_out.wav`、`kick_in.wav`、`intro_s.wav` 都会被误抓成长按。
> 而且某些配置文件已经将文件名后缀**用于其他用途**（例如偏移增量 `_dt0.7`）。

> [!NOTE]
> **不强制要求 BaseName 对称。** 实际规则是“同通道里任意终点都能闭合起点”。
> 游戏本身能正常匹配 `hihat_1 홀드 시작` ↔ `hihat_2 홀드 끝`，如果编辑器却报孤儿警告，反而属于**误报**。

### `FileNameBase` — 基本名定种类，顺序定起止

```json
"role": { "type": "FileNameBase", "baseNames": [ "Hold" ], "stripSuffixes": [ " end" ] }
```

1. 从文件名（不含扩展名）中剥离 `stripSuffixes` 中的任一项后，该音符的**标记**记为终点。
2. 剥离后剩余的名称需与 `baseNames` 相同（不区分大小写），方才计入本规则的序列成员。
3. 起点/终点由 `Alternate` **按顺序**决定；前述标记仅用于查找 §7 `ParityBreak`。

### `FileNameUid` — UID 定种类，顺序定起止

配置文件的 `uidTable` 原样照搬了游戏解析器的分支顺序。**顺序本身就是规则。**

1. 使用 `pattern` 从文件名前部提取 UID（使用从 0 开始计数的 `offset`/`length` 明确位置，“第几位”的说法容易产生歧义）。
2. 按 `finalPrefixes` → `blockingKeywords` → 前缀位 `prefixTypes` → 类型位 `typeCodes` 的顺序判定种类。
   前缀位**优先于**类型位，因为确实存在同一个 UID 同时命中两边的组合。
3. 仅当 UID 无法确定时，才使用 `nameFallbacks`（文件名关键字）推测。
4. 若种类与规则的 `kind` 相同，则成为序列成员。**不同种类分别独立计数序列。**
5. 文件名中的 `headLabels`/`tailLabels`（如“`시작`”/“`끝`”）不决定配对结果，仅用于检测 `ParityBreak`。

> [!CAUTION]
> **只有出现顺序方式存在“传播（cascade）”现象。** 在序列中间插入一个长按，
> **就会让其后所有的配对全部出现 起点↔终点 反转。** 这正是改了第 47 小节却从第 60 小节开始全盘崩坏的原因。
> 因此检查器**不会标记“之后所有错位的位置”，而是精准指明“最先出错的位置”**（§7 `ParityBreak`）。

---

## 7. 检查器（Pair Linter）

### 诊断列表（`HoldDiagnosticKind`）

| 诊断项 | 含义 | 级别 | 触发策略 |
|:---|:---|:---:|:---|
| `OrphanHead` | 找不到终点的起点 | 🔴 | 全部 |
| `OrphanTail` | 找不到起点的终点 | 🔴 | 除 `Alternate` 外全部 |
| `ReplacedHead` | 终点到来前又出现起点，导致前一个起点被丢弃 | 🔴 | `ReplacePending` |
| `ParityBreak` | 文件名标记与出现顺序**首次**矛盾的位置（每条规则·每条轨道仅报一次） | 🔴 | `Alternate` |
| `SharedTail` | 多个起点共用同一个终点 | 🟡 | `NearestTailShared` |
| `ZeroLength` | 起点与终点位于同一位置 | 🟡 | `ReplacePending` · `Alternate` |

> 没有单独设置“把终点移到起点前面”（设计时的 `ReversedPair`）类型。由于策略只看“起点之后的终点”，
> 该情况会自然表现为孤儿（`OrphanHead`/`OrphanTail`）。

### 显示规则

* 诊断文案**不是讲“编辑器没能做什么”，而是说明“在游戏里会变成怎样”**。配置文件规则中的
  `orphanHeadOutcome` / `orphanTailOutcome` 说明会附在消息后面，目的在于让制谱者不必再去翻游戏日志。
* 在右侧面板列表中显示为 `🔴 012小节 · 11 · 消息`。点击某项会选中对应音符，并**将网格滚动到该位置**（`SetNoteSelection(..., NoteSelectionSource.Search)`）。
* 🔴 级别的音符在网格上绘制**橙色虚线边框**。🟡 只显示在列表中（避免警告变得满屏麻木）。
* 状态栏会显示 `长按配对 N 个 · 🔴 问题 n · 🟡 注意 m`。**不会阻止保存** — 编辑做到一半时出现未闭合的配对再正常不过。

### 何时重新计算

* 音符编辑：[`NotifyNotesChanged()`](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) **唯一入口**，所有编辑路径均会经过这里。
* 键音表（`WavList`）发生变化时 — 因为存在依据文件名判别的规则。
* 切换配置文件、打开或新建文档时。

始终执行**全量重新计算**。时间复杂度相对音符数为 O(n log n)，在实际规模（数百至上千音符）下几乎不可察觉。
局部增量更新容易带来缓存不一致的 Bug，因此在变慢之前保持全量重算最为稳妥。

---

## 8. 渲染显示 (Rendering)

### 长按主体（[`NoteGridControl.DrawHoldBodies`](../../bms%20editer/Views/Controls/NoteGridControl.cs)）

* 起点与终点的屏幕坐标**分别**使用与音符相同的 `NoteAxis.Position`（= `ChartTimeline.SecondsAt(measure + position)`）求得。
* **不采用按小节线性插值拉伸主体。** 否则经过 BPM 变化（`#xxx03`/`#xxx08`）或变拍（`#xxx02`）区间的长按终点会错位。
  [`bpm_sync_principles.md`](../architecture/bpm_sync_principles.md) 正是出于同一原因制定的规则。
* 纵向与横向视图均会绘制。主体宽度为轨道宽度的 44% 并居中放置，避免掩盖同轨道上的其他音符。
* 不同种类（`Kind`）颜色不同：长按黄 · 沙包粉 · Gate 天蓝 · Fairy 紫 · Double 绿 · 连打橙。
* 跨通道形成的配对（`AllChannels` 规则）不画矩形主体，而是绘制**连接两个音符的线段**。
* 主体在音符之前绘制，确保起点和终点音符覆盖在主体上方。

### 键音列表·调色板角色徽章 — ✅ v0.2.50

[`BmsWavItem.DisplayText`](../../bms%20editer/Models/BmsWavItem.cs) 与 🎨 调色板会在编号旁显示角色徽章（`▶ 长按起点` / `■ 长按终点`，种类名称取自规则的 `Kind`）。
角色由 `HoldRoleClassifier.DescribeKey` 使用与配对相同的 `Classify` 判定，仅在配置文件或键音列表变更时由 `RefreshWavRoleBadges` 刷新。调色板搜索框也支持按角色搜索（`▶`, `■` 等）。

> 某些配置文件中**起点是靠后字母、终点是靠前字母**（`00B`=起点 / `00A`=终点）。
> 只看编号挑很容易选反，徽章可在**落笔之前**防住这种失误。
> 出现顺序方式（`FileNameUid`·`FileNameBase`）无法仅凭键音确定角色，因此不加徽章。
> 若因不同通道规则分歧导致同一键音既是起点又是终点，与其贴错徽章，不如不显示任何徽章。

---

## 9. 现有编辑功能会破坏配对的地方

这些都是检查器应当捕获的真实路径，且全部是**已经存在的功能**。

| 功能 | 如何破坏配对 | 检查器提示 |
|:---|:---|:---|
| [`ReplaceWavKey`](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) | 批量替换选中音符的键音 → 起点变成终点键音 | `OrphanHead` + `OrphanTail` |
| `CopyNotesByMeasureOffset` | 可能只选中配对的**一端**进行复制 | 被复制的一端成为孤儿 |
| `MoveSelectedNotes` | 可能把终点移到起点之前 | 孤儿（按策略报 `OrphanHead`/`OrphanTail`） |
| `DeleteNotes` | 可能只删除了其中一端 | 留下的一端成为孤儿 |
| `PlaceNote` | 在同一位置放置会**覆盖原有音符的键音** | 被覆盖的一端成为孤儿 |
| 在出现顺序方式下**插入** | 其后所有配对全部反转 | `ParityBreak`（仅标出首次位置） |

> [!NOTE]
> 上表不是“需要禁止的操作清单”。**允许批量操作正常执行，一旦破坏配对就立刻显示出来**，这才是本设计的选择。
> 如果禁止一切会破坏配对的编辑，制谱操作会变得迟缓，而当前最大的问题恰恰就是制谱太慢。

---

## 10. 配置文件放在哪里、如何选择

### 存放位置 — 不破坏单一 exe 承诺

[README.zh-CN.md](../../README.zh-CN.md) 承诺*“只需复制这个 exe 即可运行”*。如果只靠外部 JSON 文件夹，就会打破这一承诺。

| 位置 | 用法 |
|:---|:---|
| **内置**于 `bms editer/Profiles/*.json` | 通过 csproj 的 `<EmbeddedResource Include="Profiles\*.json" LogicalName="profiles/…" />` 打进 exe。不用 AvaloniaResource 是为了让单元测试无需拉起 Avalonia 即可直接读取 |
| exe 同级 `profiles\*.json` **覆盖** | 若存在同名 id 的文件则替换内置配置文件。**无需重新编译即可添加新游戏** |

无法读取的配置文件不会出现在列表中，原因会记入 `GameProfileCatalog.LoadErrors`。缺少规则或
判别方式与策略不匹配的配置文件会在加载时拒绝 — 防止出现“一个长按都抓不到”的静默失败。

### 选择方式 — 同一时间只能启用一个

同时应用多个配置文件**必然产生误检**。键音 `02` 在某个游戏里是长按起点，在另一个游戏里只是普通 2 号键音。

谱面可以自带配置文件标记。非标准头字段已有先例 — `#BMSEDITER_OFFSET`。

```bms
#BMSEDITER_PROFILE deflate
```

| 来源（`HoldProfileOrigin`） | 时机 | 是否写入文件 |
|:---|:---|:---:|
| `Header` | 文件内已有 `#BMSEDITER_PROFILE` 且为已知 id | 保留不变 |
| `UnknownHeader` | 有该头字段但 id 未知，不读取配对 | 原样保留原文 |
| `Path` | 没有头字段，但谱面路径中的文件夹名称命中 `pathHints`（包含谱面的曲目文件夹最后匹配，往上按由近及远顺序，同一文件夹内优先长提示） | **不写入** |
| `User` | 用户从下拉框中手动选择 | 写入 |
| `None` | 均无 → 全部关闭长按检测（不变量 I-2） | — |

游戏侧解析器会忽略不认识的头字段，因此对注入没有任何影响。

---

## 11. 阶段与验收条件

| 阶段 | 内容 | 状态 |
|:---:|:---|:---:|
| **P0** | 调色板**角色徽章**（§8） | ✅ v0.2.50 |
| **P1** | `KeyValue` + 配对引擎 + 检查器 + 主体渲染 | ✅ v0.1.4 |
| **P2** | `FileNameKeyword` | ✅ v0.1.4 |
| **P3** | 出现顺序方式（`FileNameBase`·`FileNameUid` + `Alternate`）+ `ParityBreak` | ✅ v0.1.4 |
| **P4** | 通过拖动放置长按（§13） | ⬜ 待定（Undo/Redo 已完成，可着手实施） |

P0~P3 属于**只读与展示**阶段，而 P4 则是直接修改文件的编辑功能（[B-1 撤销](../issues/authoring_time.md) 已完成）。

### 验收条件

| # | 条件 | 验证方式 | 状态 |
|:--:|:---|:---|:---:|
| **A-1** | 启用配置文件打开并保存后，**保存结果与配置文件无关** | `RealGameChartTests.저장했다_다시_읽어도_홀드_짝이_그대로다`, `HoldDocumentTests` | ✅ |
| **A-2** | 未指定配置文件的普通 BMS 中**检测数为 0** | `HoldPairingTests.프로파일이_없으면_…` | ✅ |
| **A-3** | 在真实谱面上编辑器的配对**与游戏模组代码完全一致** | `RealGameChartTests` — 与照搬游戏代码的基准实现对比。[结果表](game_profiles.md) | ✅（代码对照） |
| **A-4** | 在序列中间**刻意插入一个长按**，检查器能够标出**插入位置** | `HoldPairingTests` 的“插入的长按会指明该位置” | ✅ |
| **A-5** | 经过 BPM 变化/变拍的长按，其**主体终点与终点音符精确重合** | `HoldRenderingTests.BPM이_바뀌는_구간을_지나도_…` | ✅ |
| **A-6** | 在实际游戏中配对结果**与界面主体一致** | 制作谱面并启动游戏试玩 | 仅 `Playtested` 配置文件达标 |

---

## 12. 如何处理可信度提示

> [!WARNING]
> 一旦画面上把主体连起来了，用户就会信任这个结果。
> 当配置文件有误时，**“自信地画出错误的主体”比“什么都不画”更糟糕。**

* 每个配置文件都带有 `verification` 字段：`Playtested`（游戏内实测确认）/ `Source`（游戏模组代码确认）/ `Assumed`（假设）。
* 界面上会在配置文件下拉框下方用一行字说明其含义。**若为 `Assumed`，则显示橙色警告**（“请勿轻信界面上的长按主体”）。
* 各配置文件取值列表见 [game_profiles.md](game_profiles.md)，该表抄录自 JSON。**JSON 才是唯一准绳。**

### 待确认问题（确认后更新配置文件与本文档）

| # | 问题 | 状态 |
|:--:|:---|:---|
| **Q1** | 在出现顺序方式下，不同种类对象（长按·沙包）的序列是否**分别**计数 | 已对照对应游戏代码确认 — 分别计数 |
| **Q2** | 出现顺序方式中的数字位到底是**第几位** | 用从 0 开始的 `offset`/`length` 固定在配置文件中，并通过实机游玩确认 |
| **Q3** | N:M 终点键音（Arc）中**哪个起点与哪个终点**配对 | 已对照对应游戏代码确认 — `FifoQueue` |
| **Q4** | 游戏如何处理零长度长按（生成 · 忽略 · 崩溃） | ⬜ 未确认 — 目前仅显示 `ZeroLength` 提示 |
| **Q5** | 由游戏引擎内部配对的配置文件（`Assumed`）实际使用的配对规则 | ⬜ 未确认 |

---

## 13. 通过拖动放置长按 — 必须先解决输入冲突

“从起点拖到终点自动生成一对音符”是最能从结构上保证配对不被破坏的方法，但**与目前的输入方式正面冲突**。

* 编辑模式左键是**按下瞬间立即放置**（[`NoteGridControl`](../../bms%20editer/Views/Controls/NoteGridControl.cs) `OnPointerPressed`）。
* Ctrl/Shift + 拖动**已经分配给框选范围**。

| 方案 | 优点 | 缺点 |
|:---|:---|:---|
| (a) 独立的“长按工具”开关 | 不影响原有操作手感 | 需要频繁来回切换开关 |
| **(b) “点一下起点 → 点一下终点”两次点击** | 无需新输入规则，实现最轻量 | 需要展示只放了起点的中间状态 |
| (c) 将编辑模式左键改为 press-drag-release | 最直观 | **会改变单按放置的手感**，在连放 340 个音符的作业里这是重大改动 |

目前倾向于方案 **(b)** — 完全不改变现有输入方式，中间状态只需复用孤儿边框即可表示。
出现顺序方式中“起点/终点”不能由用户指定（由顺序决定），因此不适用于本功能。

---

相关文档：[🎮 game_profiles.md](game_profiles.md)（各游戏数值 · 验证状态） · [⏱️ authoring_time.md](../issues/authoring_time.md)（实测与改进候选） · [known_issues.md](../issues/known_issues.md)（待办事项） · [bpm_sync_principles.md](../architecture/bpm_sync_principles.md)（时间换算规则）
