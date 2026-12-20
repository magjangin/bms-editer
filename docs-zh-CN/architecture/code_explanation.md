[한국어](../../docs/architecture/code_explanation.md) · [English](../../docs-en/architecture/code_explanation.md) · [日本語](../../docs-ja/architecture/code_explanation.md) · [简体中文](../../docs-zh-CN/architecture/code_explanation.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 代码说明（Code Explanation）

本文档说明构成 BMS 编辑器项目的各个源代码文件的作用、内部架构以及组件之间的数据流。
文中的链接均为仓库内的相对路径，在 GitHub 上或克隆到其他电脑的本地副本中均可直接打开。

---

## 📂 1. Models（数据模型）

用于表示谱面数据、头信息、数据行/音符结构以及轨道配置的核心对象层。

| 文件名 | 作用与核心结构 |
| :--- | :--- |
| **[BmsChart.cs](../../bms%20editer/Models/BmsChart.cs)** | BMS 谱面全部数据的容器。保存头信息（`Header`）、音符（`Notes`）、键音表（`WavTable`）、扩展 BPM 表（`BpmTable`）、小节长度倍率（`MeasureLengths`）、BPM 变化（`BpmChanges`）、保留的原文行（`PreservedLines`）以及是否包含条件块（`HasConditionalBlocks`）。将读取的谱面迁移到当前实例的逻辑集中在 `ReplaceContentWith` 一处（新增集合时只需修改此处）。 |
| **[BmsHeader.cs](../../bms%20editer/Models/BmsHeader.cs)** | 保存标题、艺术家、流派、基础 BPM、玩家模式、Rank、等级，以及两个编辑器专用头字段——音源偏移（`AudioOffsetMs` = `#BMSEDITER_OFFSET`）与游戏配置文件（`ProfileId` = `#BMSEDITER_PROFILE`）。通过路径推测出的配置文件不会写入这里。 |
| **[BmsNote.cs](../../bms%20editer/Models/BmsNote.cs)** | 单个音符。包含小节（`Measure`）、轨道（`LaneId`）、小节内位置（`Position`, 0.0~1.0）、键音（`WavKey`）、条件块分支（`BranchId`）与原始行顺序（`SourceLineOrder`）。用于选择、移动、复制的小型记录类型（`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`）也定义于此。 |
| **[BpmChange.cs](../../bms%20editer/Models/BpmChange.cs)** | 曲中的单条 BPM 变化事件（`Measure`, `Position`, `Bpm`）。无论是来自 `#xxx03` 还是 `#xxx08` 都以相同结构处理。 |
| **[BmsRawLine.cs](../../bms%20editer/Models/BmsRawLine.cs)** | 无损保存编辑器不直接编辑的原文行（BGM、未支持通道、注释、条件控制语句等）。追踪行顺序（`Order`）、分支（`BranchId`）以及是否为控制语句（`IsControlFlow`）。 |
| **[BmsWavItem.cs](../../bms%20editer/Models/BmsWavItem.cs)** | 键音列表中的一行。记录键名、用于播放的实际路径（`FilePath`）、文件中原本写着的原文（`SourceText`）以及是否为推测路径（`IsPathGuessed`）。推测出的路径在保存时会恢复写回原文。 |
| **[LaneDefinition.cs](../../bms%20editer/Models/LaneDefinition.cs)** | 定义编辑轨道。默认为 1P 按键通道 `16, 11, 12, 13, 14, 15, 18`。 |
| **[GameProfile.cs](../../bms%20editer/Models/GameProfile.cs)** | 游戏配置文件（JSON）模型。定义 id、显示名称、验证状态（`ProfileVerification` = `Assumed`/`Source`/`Playtested`）、路径提示、长按规则（`HoldRule`），以及规则内的判别方式（`HoldRoleSource` = `KeyValue`/`FileNameKeyword`/`FileNameBase`/`FileNameUid`）、配对策略（`HoldPairingPolicy` 5 种）、范围（`HoldScope`）和 UID 表（`UidTable`）。 |
| **[HoldModels.cs](../../bms%20editer/Models/HoldModels.cs)** | 非破坏性派生链接模型。定义一对配对 `HoldLink(Head, Tail, Kind)`、诊断信息 `HoldDiagnostic`（6 种 `HoldDiagnosticKind` · 级别 `Error`/`Warning` · 音符 · 消息）以及结果集合 `HoldPairingResult`。完全不修改 `Chart.Notes`。 |

---

## ⚙️ 2. Services（业务逻辑与引擎）

负责文件解析、序列化保存、音频解码、实时混音播放以及时间轴同步的引擎层。

| 文件名 | 作用与核心技术 |
| :--- | :--- |
| **[BmsParser.cs](../../bms%20editer/Services/BmsParser.cs)** | 解析管线 Core。包含 `BmsParseResult` 定义与两趟 `Parse()`——第一趟收集头信息与 `#WAV` 定义，第二趟将数据行解析为音符并将非编辑目标行按原文保留（`PreservedLines`）。条件块（`#RANDOM`/`#IF`/`#SWITCH`）的分支（`BranchId`）也在这里追踪。下方拆分为 4 个分部文件。`Parse(filePath, documentPath)` 会从 `filePath` 读取内容，但相对路径按 `documentPath` 所在文件夹查找（用于将自动保存副本还原回原位置的文档）。小节号超过 9999 或超出 int 范围的行不作为数据行读取，仅保留原文（`MaxSupportedMeasure`，避免因单行导致整张谱面打不开或小节数无限膨胀）。键名通过 `ToUpperInvariant()` 转为大写。区分键名大小写的 `#BASE 62` 谱面会由 `ThrowIfCaseSensitiveKeys` 带具体原因拒绝打开（v0.2.49）。 |
| **[BmsParser.Patterns.cs](../../bms%20editer/Services/BmsParser.Patterns.cs)** | 汇总 BMS 语法正则表达式的分部文件。包含所有 `[GeneratedRegex]` 声明以及判断第一趟是否已读取头字段的 `IsConsumedHeader`。数据行正则也接收超出规范的 4 位数小节号。 |
| **[BmsParser.Headers.cs](../../bms%20editer/Services/BmsParser.Headers.cs)** | 头信息解析分部文件（v0.2.44）。`BranchTracker` 在第 1、2 趟中按相同规则统计 `#RANDOM`/`#IF`/`#SWITCH` 分支编号，`HeaderReader` 将头信息写入谱面。分支内的头信息保留在原文位置，而用于界面显示和播放的值仅在条件块外没有同名头信息时采用第一个分支的值。 |
| **[BmsParser.Channels.cs](../../bms%20editer/Services/BmsParser.Channels.cs)** | 时间轴通道解析分部文件。读取小节长度（`02`）、直接 BPM（`03`）、`#BPMxx` 引用 BPM（`08`）并写入谱面，同时负责 2 位/3 位键音的切片长度判定（`DetermineChunkSize`）。`#STOP`（`09`）暂未读取。 |
| **[BmsParser.MediaPaths.cs](../../bms%20editer/Services/BmsParser.MediaPaths.cs)** | 媒体路径解析分部文件。扫描谱面文件夹及其子目录建立文件名索引，当指定位置找不到文件时匹配同名文件并关联。同时**用 `guessed` 标记是否为推测路径**，避免把推测结果写入保存文件。 |
| **[BmsParser.Encoding.cs](../../bms%20editer/Services/BmsParser.Encoding.cs)** | 编码检测分部文件。只读取一次字节流，按 BOM → 严格 UTF-8 → CP932/CP949 的顺序判定。由于 CP932 与 CP949 彼此都会无报错地吞掉对方字节，因而通过**`#WAV`/`#BMP` 文件名在文件夹中实际存在的数量**（第一优先级）与半角片假名/控制字符得分（第二优先级）来裁决。选定的编码会在保存时沿用。 |
| **[BmsWriter.cs](../../bms%20editer/Services/BmsWriter.cs)** | 将谱面模型序列化为 BMS 文本。以小节内音符位置的最小公倍数（LCM）确定分割分辨率（上限 1920），并将编辑过的按键行与保留的原文行按小节顺序合并输出。条件语句行与分支音符按（小节, 原始行号）进入同一排序。 |
| **[SafeFileWriter.cs](../../bms%20editer/Services/SafeFileWriter.cs)** | 原子保存。仅在把同目录临时文件（`.tmp`）完整写完后才替换原文件，并将上一版本保留为 `.bak`。在网络驱动器等无法使用 `File.Replace` 的环境下，回退为不保留 `.bak` 的 `Move(overwrite)`。保存成功后，仅清理因过去异常退出遗留的同名 `<guid>.tmp` 中超过 10 分钟（`StaleTempAge`）的文件。 |
| **[DocumentSnapshotStore.cs](../../bms%20editer/Services/DocumentSnapshotStore.cs)** | 🛟 自动保存副本、保存历史与异常退出检测。按文档在 `recovery/snapshots/<曲目文件夹>_<文件名>_<哈希>/` 下分别保留最近 10 份自动保存副本（`_auto`）和覆盖前副本（`_before-save`），并删除超过一个月未使用的文档文件夹（删除前先清理未写完的 `.tmp`，避免干扰时间判断）。每次启动时在 `recovery/sessions/` 写入会话文件记录“是否存在未保存作业、最新自动保存副本是什么”，正常退出时删除。若残留的会话文件没有对应的存活进程（进程号+启动时间），则判定上次运行已崩溃并列为恢复对象。等待恢复的快照即使超出数量上限也不会被删除。快照中的 `#WAV` 路径以原曲目文件夹为基准。 |
| **[ErrorLog.cs](../../bms%20editer/Services/ErrorLog.cs)** | 将未预料到的异常逐条写入 `logs/error-*.log`（保留最近 30 条）。相同异常在 5 秒内重复发生时只记录一次，且即便写入失败也绝不抛出异常。单条记录的异常正文超过 `MaxExceptionChars`（256K 字符）会截断并注明省略字符数；文件数未超过保留上限时 `Prune` 不进行排序直接返回。 |
| **[AppDataPaths.cs](../../bms%20editer/Services/AppDataPaths.cs)** | 通过 `Lazy<string>` 一次性决定应用生成文件的位置（`%LocalAppData%\rhythm bms editer` 下的 `logs` · `recovery` · `WebView2`）。决策逻辑位于 `ResolveRoot(localAppData, fallbackBase)`，测试不会触碰真实目录。若 `%LocalAppData%` 为空或为相对路径（服务账户、沙箱）则改用临时目录，若仍不可用则使用可执行文件所在目录。存在旧版 `bms editer` 文件夹时，首次启动会自动迁移。 |
| **[ChartTimeline.cs](../../bms%20editer/Services/ChartTimeline.cs)** | **专责“小节位置 ↔ 绝对时间（秒）”转换**。累计小节长度倍率（`#xxx02`）与 BPM 变化（`#xxx03`/`#xxx08`），使网格线、音符、点击与键音播放使用统一的时间基准（`SecondsAt` / `MeasurePositionAt`，二分查找 + 上限/NaN 防护）。 |
| **[KeySoundPlayer.cs](../../bms%20editer/Services/KeySoundPlayer.cs)** | 基于 Win32 `waveOut` 的多通道（复音）键音混音器。由后台线程填充 3 个原生缓冲区（各 40ms），将预解码的 PCM 通过 `MixVoice`（音量为 100% 时走不经浮点转换的整数相加路径）叠加后，经软限幅器（`SoftLimit`）输出。播放过程中保持设备开启，按设备时钟提前 0.25 秒以采样为单位预约播放（`ScheduleIfDecoded`，实测延迟 0.9ms）；尚未解码的键音按每文件 1 个任务在后台解码。切换文档时通过 `ClearCache()` 清空缓存，`WaveOutWrite` 失败时关闭并重新打开设备恢复。最大同时发声数限制为 `MaxVoices`（96），防止长键音堆积导致混音器来不及填充缓冲区。预约的声音会携带设备时钟编号（`ClockId`），设备断开重连后旧时钟编号的预约会被丢弃；若超过 0.5 秒仍打不开设备，等待中的声音也会被丢弃（v0.2.51）。 |
| **[WinMmNative.cs](../../bms%20editer/Services/WinMmNative.cs)** | 将 `KeySoundPlayer` 与 `OggAudioPlayer` 共用的 Win32 `winmm.dll` 常量（`WHDR_*`, `TIME_*`, `SND_*`）、结构体（`MmTime`, `WaveFormat`, `WaveHeader`）和 `[LibraryImport("winmm.dll")]` 声明集中在一处的原生桥接。 |
| **[WavDecoder.cs](../../bms%20editer/Services/WavDecoder.cs)** | 将 WAV（8/16/24/32bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`）与 OGG 统一转换为 44100Hz 16-bit Stereo PCM（线性插值重采样）。本来就是 44.1kHz 16 位 WAV 以及 44.1kHz 单声道/立体声 OGG（`FromOggPcm`）会走 `CopyPcm16` 快速路径原样（无损）拷贝采样；流式占位的 data 大小（`0xFFFFFFFF`）则一直读取到文件末尾。空结果返回 `null`，交由 `PlaySound` 回退路径处理。 |
| **[WavKey.cs](../../bms%20editer/Services/WavKey.cs)** | 统一处理 36 进制键音编号（`01`~`ZZ`, `001`~`ZZZ`）的解析、格式化和位数判定规则。各个视图模型都只调用此处。 |
| **[AudioOutput.cs](../../bms%20editer/Services/AudioOutput.cs)** | 全局关闭输出到音频设备声音的开关。供测试与自动化运行使用，界面上不展示。 |
| **[StallDetector.cs](../../bms%20editer/Services/StallDetector.cs)** | 通过耗时检测音频设备是否在没有报错的情况下卡死停滞（v0.2.54）。键音混音器（1 秒）与背景音播放器（3 秒）共同使用。 |
| **[StableSort.cs](../../bms%20editer/Services/StableSort.cs)** | 相同键值之间保持原有相对顺序的稳定排序（v0.2.49）。用于遵循“同位置后者覆盖前者”规则的重叠音符保存与 BPM 变化排序。`List.Sort` 在元素超过 16 个时不保证稳定性。 |
| **[OggDecoder.cs](../../bms%20editer/Services/OggDecoder.cs)** | 使用 `NVorbis` 将背景音乐（OGG）一次性解码为 PCM16。播放与波形绘制共享解码结果，并以实际读取到的采样数重新校准时长。 |
| **[OggAudioPlayer.cs](../../bms%20editer/Services/OggAudioPlayer.cs)** | 通过 `[LibraryImport]` 直接调用 `winmm.dll` `waveOut` 的背景音播放器。播放倍速通过修改设备采样率实现（音高会同步变化），播放光标以设备实际播放位置（`waveOutGetPosition`）为准。音量不是通过 `waveOutSetVolume`（会作用于整个进程会话导致键音一并变小），而是通过对 PCM 采样做乘法缩放的副本（`ScalePcm16`）实现。 |
| **[OggPeakLoader.cs](../../bms%20editer/Services/OggPeakLoader.cs)** | 从解码后的 PCM 提取波形峰值（每秒最多 80 格，上限 2 万格）与起音（Onset）值。桶索引 ↔ 时间映射规则（`GetBucketRatio` / `GetBucketRange`）集中维护于此。 |
| **[Holds/GameProfileCatalog.cs](../../bms%20editer/Services/Holds/GameProfileCatalog.cs)** | 读取内置于 exe 的配置文件（`Profiles/*.json`, EmbeddedResource）以及 exe 同级 `profiles\` 目录下的覆盖文件，并在加载时校验规则（`LoadErrors`）。写为 `null` 的列表会补为空列表，规则/角色为空、未知策略值、非法正则表达式会被拒绝，且无论出现何种异常都只跳过该文件本身。若覆盖文件夹本身无法读取（失效的联接点、网络驱动器、权限不足），`ListOverrideFiles` 会记录原因并继续使用内置配置文件，避免 `Default`（Lazy）记住异常导致应用无法启动。还会根据谱面路径的文件夹名推测游戏（`DetectFromPath`，包含谱面本身的曲目文件夹放在最后检查）。 |
| **[Holds/HoldPairingEngine.cs](../../bms%20editer/Services/Holds/HoldPairingEngine.cs)** | 按每条规则对音符分类，按 `BranchId` 与轨道分组并按时间顺序排序后交给配对策略，生成 `HoldLink` 列表与 `HoldDiagnostic` 列表。由于每次编辑都会执行，角色会按键音编号缓存，分组使用字典（不区分轨道大小写的比较器）与 `List.Sort`（时间、同时优先级、Index），在无需 LINQ 分配的情况下保持与 `OrderBy` 一致的顺序。 |
| **[Holds/HoldPolicies.cs](../../bms%20editer/Services/Holds/HoldPolicies.cs)** | 实现 5 种配对策略（`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`）。全部照搬自实际游戏模组代码，并诊断孤儿、被抛弃的起点、奇偶反转（`ParityBreak`）、共用终点以及零长度。起点/终点通过 `SplitHeadsAndTails` 单次遍历拆分，用过的终点与共用次数记录在以终点槽位编号为下标的数组中，无需哈希查询即可以 O(N) 完成配对。 |
| **[Holds/HoldRoleClassifier.cs](../../bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | 判定单个音符在规则中属于起点、终点还是序列成员。支持读取键值（`KeyValue`）、文件名关键字（`FileNameKeyword`）、去掉后缀的基本名（`FileNameBase`）、文件名前缀 UID（`FileNameUid`, `UidTypeResolver`）。键音列表与调色板中的角色徽章也由 `DescribeKey` 使用同一套规则确定（v0.2.50）。 |

---

## 🖥️ 3. ViewModels（MVVM 视图模型）

负责处理用户输入指令、维护界面绑定状态以及控制窗口间通信的表示逻辑层。

| 文件名 | 作用与特点 |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../bms%20editer/ViewModels/MainWindowViewModel.cs)** | 主视图模型 Core。负责头信息与网格绑定属性、小节数计算（以 `ChartTimeline` 测得的曲终所在小节和谱面小节数两者较大者为下限）、`ChartTimeline` 联动、音源偏移与 ⚡ 自动对齐（`TryDetectAudioOffsetMs`）、修改追踪（Dirty）以及 `IDisposable` 资源释放。 |
| **[MainWindowViewModel.Playback.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | 播放分部文件。负责播放/停止/切换、拖动定位（`ScrubPreview` 仅移动光标，`ScrubCommit` 仅在松开时提交一次）、基于设备时钟更新播放位置（16ms `Render` 定时器 + `RequestAnimationFrame`）、二分查找 + 0.25 秒按采样预约键音。在曲目末尾播放时会从头（0 秒）重新开始（P-8），停止时立即清理所有发声中的键音（`StopAll()`）。音频播完后设备时钟会停止，因此改用挂钟计时器（`_audioEndedTimestamp`）继续推进，确保曲尾之后的键音也能播放（v0.2.47）。 |
| **[MainWindowViewModel.Loop.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 区间循环（A-B）分部文件。区间不保存绝对时间，而是保存**小节位置**（`LoopStartPosition`/`LoopEndPosition`，未设置时为 `NaN`），因此更改 BPM 或偏移后依然指向相同的小节。光标 → 小节通过将 `PlaybackPositionSeconds + AudioOffsetSeconds` 传入 `ChartTimeline.MeasurePositionAt` 并对齐到网格来计算。播放侧由 `Playback` 分部调用 `TryGetLoopSeconds`（音源时间，在曲长处截断）、`ShouldWrapLoop`（仅当正常播放触及区间终点时回绕）以及 `LoopPlayStart`（光标在区间外时从 A 开始）。循环期间键音只预约到 B 点。区间不写入文件，并由 `ResetDocumentState` 清除。 |
| **[MainWindowViewModel.UndoRedo.cs](../../bms%20editer/ViewModels/MainWindowViewModel.UndoRedo.cs)** | 撤销/重做分部文件。为 6 大音符编辑路径记录值类型快照（`NoteSnapshot[]`）+ 选中索引，最多保留 100 步（`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`），连续编辑时共享上一份快照数组以节省内存。播放过程中会禁用 `CanUndo`/`CanRedo`。 |
| **[MainWindowViewModel.FileIO.cs](../../bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | 输入输出分部文件。负责 BMS 打开/保存、保留原始编码并在有损时回退 UTF-8、OGG 异步解码（`LoadOggAsync`）、视频关联以及新建文档初始化。打开新谱面或初始化前确保停止旧播放（进入 `ResetDocumentState` 时调用 `StopPlayback`）。音频加载完成时仅在文档序号（`DocumentGeneration`）与请求序号仍然匹配时才挂载，若期间已打开其他文档或更换了音频则丢弃结果（`OggLoadResult.Superseded`）。打开统一经过 `LoadDocument(内容路径, 文档路径)`，保存则先将覆写前的文件交给保存历史记录再写入。 |
| **[MainWindowViewModel.Safety.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Safety.cs)** | 🛟 安全机制分部文件。负责仅在存在未保存更改时执行自动保存（`AutoSave`，无变化时不重复写入）与紧急保存（`EmergencySave`）、将自动保存副本按原路径与编码还原为“未保存文档”（`RecoverFromSnapshot`）、写入保存历史，以及在文档恢复干净时向会话写入“无需恢复”。当 `Snapshots` 为空（测试、设计器）时不触碰磁盘，且此处不会抛出任何异常。 |
| **[MainWindowViewModel.Editing.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | 编辑与选择分部文件。负责音符放置/删除/移动（只要有一个音符无法移动就全部不动）、按小节复制、键音批量替换、选择状态、键音添加/删除。播放过程中传入的点击仅停止播放，防止误增误删音符（P-1）。所有编辑统一经过 `NotifyNotesChanged()`，并在那里重新计算长按配对。用于播放的时间排序使用 `SortByTimeStable`（元组键 `Array.Sort`，同时间保持原顺序）；生成新键音编号（`GetNextWavKey`）时会按 36 进制数值比较表中的键，避免选出仅位数或大小写不同的冲突编号（如 `01`/`001`、`0a`/`00A`）。条件块音符的移动与复制通过 `OccupiedSlots` 区分分支检查重叠（v0.2.48）。 |
| **[MainWindowViewModel.Holds.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | 游戏配置文件与长按分部文件。负责确定配置文件（头信息 → 路径推测 → 用户选择，`HoldProfileOrigin`）、将配对引擎结果（`HoldLinks`, `HoldDiagnostics`, `HoldProblemNotes`, `HoldSummaryText`）输出到界面，并生成验证状态文本与 `Assumed` 警告。 |
| **[ControlPanelViewModel.cs](../../bms%20editer/ViewModels/ControlPanelViewModel.cs)** | **🎛️ 控制面板**视图模型。继承 `NoteStatsViewModel` 的统计结果，支持批量选中所选轨道/键音对应的音符并滚动到该位置、键音试听、批量替换编号以及确认后批量删除。即使重新统计，也能按编号找回之前选中的行。 |
| **[NoteStatsViewModel.cs](../../bms%20editer/ViewModels/NoteStatsViewModel.cs)** | **📊 统计窗口（只读）**视图模型。在一次遍历内统计实际使用到的轨道与各键音的音符数，并在收到编辑通知后重新汇总。 |
| **[NoteSearchViewModel.cs](../../bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 搜索/删除/替换窗口视图模型。按选中状态、音符种类（长按 = 长按配对；“隐藏”仅在存在可隐藏音符时解锁 — `IsHiddenFilterUsable`）、小节范围（默认 0~9999）、键音范围、轨道条件检索音符并执行选择、删除、改号或跨小节复制。点击【删除】、【批量修改编号】时，若目标数量 ≥ 20（`ConfirmThreshold`）会先弹出确认，无法弹窗时则不执行。继承 `OwnerObservingViewModel` 订阅主视图模型，重新计算长按配对后刷新“长按”过滤器的锁定状态。若编号范围无法解析则不执行任何操作并说明原因（v0.2.52）。 |
| **[WavPaletteViewModel.cs](../../bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 键音调色板视图模型。直接读写主视图模型的 `SelectedWavItem` 与侧边栏保持同步，提供搜索词过滤、多种视图模式（列表~超大图标）以及选中即试听功能。 |
| **[OwnerObservingViewModel.cs](../../bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | 各辅助窗口视图模型的公共基类。将订阅主视图模型与释放订阅（`Dispose`）成对封装，防止窗口关闭后视图模型仍驻留内存。 |
| **[BulkObservableCollection.cs](../../bms%20editer/ViewModels/BulkObservableCollection.cs)** | 支持一次性整批替换并仅触发一次 `Reset` 通知的集合。避免打开谱面时统计窗口与调色板按键音数量重复计算。 |

---

## 🎨 4. Views & Controls（UI 界面与自定义控件）

基于 Avalonia UI 的渲染管线与负责原生交互的界面层。

| 文件名 | 作用与渲染机制 |
| :--- | :--- |
| **[MainWindow.axaml](../../bms%20editer/Views/MainWindow.axaml)** | 顶层窗口布局。定义菜单、工具栏、状态栏（音频加载与 `DocumentNotice`）、波形+网格编辑区、右侧面板（视频 · 头信息 · 游戏配置文件与长按诊断列表 · 网格/播放/音量/偏移设置 · 键音列表）。代码后置文件包含 Core 共拆分为以下 7 个文件。 |
| **[MainWindow.axaml.cs](../../bms%20editer/Views/MainWindow.axaml.cs)** | 代码后置 Core。负责创建视图模型与事件连线、保护未保存作业的关闭确认（`Closing` 无法 await，因此先取消再重试；点击【保存并关闭】也会在关闭前显示编码警告）、刷新窗口标题，以及转发视图模型变更通知（含视频同步）。 |
| **[MainWindow.FileIO.cs](../../bms%20editer/Views/MainWindow.FileIO.cs)** | 文件与媒体对话框分部文件。负责 BMS/OGG/视频/WAV 选择、打开文件夹时自动检索谱面/音源/视频（`FindBestFile`，找不到视频时卸下旧视频；若加载音源期间打开了其他文档则不挂载视频）、选择保存路径与标题 → 安全文件名转换，以及保存失败/警告提示。对话框的扩展名过滤器由打开文件夹使用的扩展名列表生成（`PickerPatterns`）。 |
| **[MainWindow.Input.cs](../../bms%20editer/Views/MainWindow.Input.cs)** | 键盘输入分部文件。负责全局快捷键（Space 播放、Delete 删除、Esc 取消选择、方向键移动、`[`/`]`/`L` 区间循环、Ctrl+S/Shift+S/O/N），以及当焦点在文本输入、列表或滑块上时让出按键处理的 `IsWithin<T>` 判定。 |
| **[MainWindow.ToolWindows.cs](../../bms%20editer/Views/MainWindow.ToolWindows.cs)** | 无模态辅助窗口分部文件。确保搜索、统计、控制面板、键音调色板每种窗口同时只打开一个，并在关闭窗口时必然解除视图模型订阅（`ShowToolWindow<TWindow>`）。 |
| **[MainWindow.Scrubbing.cs](../../bms%20editer/Views/MainWindow.Scrubbing.cs)** | 指针拖动定位（Scrubbing）分部文件。处理中键拖动调节播放位置（仅松开时提交一次）、接收波形控件的拖动请求，并在 Tunnel 阶段拦截全窗点击，在播放中立即停止（停止时设置 `e.Handled = true`，防止在网格上误放或误删音符）。 |
| **[MainWindow.Viewport.cs](../../bms%20editer/Views/MainWindow.Viewport.cs)** | 滚动与方向分部文件。负责横向/纵向切换、跳转到搜索或统计窗口中所选音符位置（等待布局完成一拍后再滚动），以及播放光标自动跟随。时间轴长度统一向 `TimelineControlBase.ComputeTimelineLength` 查询（不在别处重复编写公式）。 |
| **[MainWindow.Safety.cs](../../bms%20editer/Views/MainWindow.Safety.cs)** | 🛟 安全机制分部文件。当 `EnableSafety` 开启时启动会话并运行 2 分钟自动保存定时器；打开窗口时询问是否恢复上次运行遗留的作业（恢复 / 不恢复 / 取消），正常退出时清除会话。接收 `App` 转发的未处理异常，按 停止播放 → 紧急保存 → 弹出“错误”窗口（【继续作业】/【关闭】）处理。若紧急保存失败，会在窗口中写明情况。文件菜单中的【打开自动保存·错误日志文件夹】也在此处。测试启动的窗口不会开启此功能。 |
| **[Controls/TimelineControlBase.cs](../../bms%20editer/Views/Controls/TimelineControlBase.cs)** | `NoteGridControl` 与 `OggWaveformControl` 的基类。共享缩放、小节数、分割数（`BeatSplit`, 默认 16）、BPM、音源长度、偏移属性、基于 `ChartTimeline` 的网格线枚举（`EnumerateGridLines`）、播放光标以及 BPM 修改闪烁效果。时间轴长度（px）公式只存在于 `ComputeTimelineLength` 一处，控件外部（窗口滚动、拖动定位）也调用它。 |
| **[Controls/TimelineControlBase.LoopRegion.cs](../../bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | 让波形与网格以相同方式绘制区间循环背景带和 A·B 边界线的基类分部。小节位置 → 时间轴坐标与音符共用同一规则（`MeasurePositionToTimeline`）。背景带画在网格线下方、边界线画在网格线上方以免被小节线遮挡，“A”/“B”文字仅画在波形区以免遮挡第一条轨道的音符。 |
| **[Controls/NoteGridControl.cs](../../bms%20editer/Views/Controls/NoteGridControl.cs)** | 负责谱面网格、音符、长按主体与配对问题边框的渲染。拆分为索引缓存（`NoteGridControl.Indexing.cs`）与指针输入（`NoteGridControl.Input.cs`）共 3 个文件。 |
| **[Controls/NoteGridControl.Indexing.cs](../../bms%20editer/Views/Controls/NoteGridControl.Indexing.cs)** | 通过 `NoteRenderIndex`、`HoldRenderIndex`（预缓存画刷/画笔）、`HoldProblemRenderIndex` 以及共用的二分查找（`FindFirstVisible`），消除每帧重新计算时间与轨道的开销。 |
| **[Controls/NoteGridControl.Input.cs](../../bms%20editer/Views/Controls/NoteGridControl.Input.cs)** | 负责编辑模式下的左键放置、右键删除（`PlacementAt`）、框选拖动（复用 `NoteRenderIndex` 二分查找，支持 Ctrl/Shift 累加选择）以及指针捕获丢失恢复。 |
| **[Controls/OggWaveformControl.cs](../../bms%20editer/Views/Controls/OggWaveformControl.cs)** | 绘制背景音乐波形、起音标记与小节号/秒数标签。支持左键拖动定位，并通过 `TimelineControlBase.PositionToAudioRatio` 将加上了音源偏移的位置还原为音源时间传出。 |
| **[Controls/VideoPreviewControl.cs](../../bms%20editer/Views/Controls/VideoPreviewControl.cs)** | 使用 Windows `WebView2`（HWND）播放 BGA 视频，并以 0.2 秒为间隔同步播放位置。通过虚拟主机映射打开本地文件（先用 `TryGetVideoFolder` 确认文件夹存在），包含祖先 `ScrollViewer` 视口相交裁剪、DPI/窗口移动追踪以及 COM 异常防护。`async void` 的 `LoadVideo`/`ClearVideo` 也会捕获意外异常记入 `ErrorLog`，避免蔓延成应用错误弹窗。当 WebView2 进程崩溃时，由 `GetRecovery` 区分类型选择仅重新打开视频（GPU）或从引擎开始重建（渲染器、浏览器），若此前正在播放则从当前光标继续播放；每 10 秒最多自动重启一次（v0.2.53）。 |
| **[ToolWindowInputHelper.cs](../../bms%20editer/Views/ToolWindowInputHelper.cs)** | 4 个辅助窗口与主窗口共用的快捷键（`Space` 播放/停止、`Ctrl+Z`/`Ctrl+Y` 撤销/重做、`Esc` 关闭）以及 `TextBox`/`NumericUpDown` 输入焦点判定（`IsWithinTextInput`）辅助类。 |
| **[ConfirmWindow.axaml / .cs](../../bms%20editer/Views/ConfirmWindow.axaml.cs)** | 通用确认对话框。提供 确定/取消 二选一、仅提示、保存/不保存/取消 三选一。将默认值设为 0 以确保直接关闭窗口时返回 `Cancel`。也提供不带取消按钮、可自定义两按钮文本的 `ShowChoiceAsync`（用于错误窗口的 继续/关闭）。 |
| **[NoteSearchWindow.axaml / .cs](../../bms%20editer/Views/NoteSearchWindow.axaml.cs)** | 🧰 搜索/删除/替换窗口。按 Esc 可关闭。 |
| **[NoteStatsWindow.axaml / .cs](../../bms%20editer/Views/NoteStatsWindow.axaml.cs)** | 📊 统计窗口。无任何可点击操作的只读窗口。 |
| **[ControlPanelWindow.axaml / .cs](../../bms%20editer/Views/ControlPanelWindow.axaml.cs)** | 🎛️ 控制面板。列表项本身不绑定命令，所有操作按钮都在列表外。双击某行可选中该行对应的音符。 |
| **[WavPaletteWindow.axaml / .cs](../../bms%20editer/Views/WavPaletteWindow.axaml.cs)** | 🎨 键音调色板。支持一次添加多个 WAV；由于选中的键音就是编辑画笔，打开该窗口时会自动开启编辑模式。 |

---

## 🧩 5. 其他文件

| 文件 | 作用 |
| :--- | :--- |
| **[Program.cs](../../bms%20editer/Program.cs) · [App.axaml.cs](../../bms%20editer/App.axaml.cs)** | 程序入口点。`App` 创建主窗口并开启安全机制（`EnableSafety`），捕获 UI 线程未处理异常（`Dispatcher.UIThread.UnhandledException`）转交给主窗口。`Program` 将后台线程、被丢弃的 Task 异常以及应用启动失败记录到 `ErrorLog`（已移除早期 exe 旁边的 `crash.log`）。 |
| **[Profiles/*.json](../../bms%20editer/Profiles)** | 游戏配置文件源文件。各字段含义见 [game_profiles.md](../specifications/game_profiles.md)。 |
| **[bms editer.csproj](../../bms%20editer/bms%20editer.csproj) · [win-x64.pubxml](../../bms%20editer/Properties/PublishProfiles/win-x64.pubxml)** | 构建与发布配置。发布产物为 self-contained 单一 exe，发布时排除 PDB/XML。 |
| **[bms editer.Tests/](../../bms%20editer.Tests)** | xUnit 测试套件。包含使用无头 Avalonia 实际拉起窗口的冒烟测试（`WindowSmokeTests`），以及将本机所装游戏真实谱面与游戏代码基准实现（`GameOracles`）对比的测试（`RealGameChartTests`）。CI 还会验证运行环境耐受性（`ResilienceTests`：应用数据路径回退、错误日志上限、配置文件目录枚举失败）和发布一致性（`ReleaseConsistencyTests`：csproj↔CHANGELOG、空占位校验、SDK 主版本、main CI 并发组）。 |
