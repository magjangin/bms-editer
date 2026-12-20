[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# rhythm bms editer

一款基于 **Avalonia UI** 的节奏游戏谱面编辑器，可以可视化地查看和编辑 BMS（Be-Music Source）谱面。 
提供 OGG 背景音频波形（Waveform）加载、基于起始点（Onset）分析的网格同步可视化，以及 WAV 键音试听功能。

> [!NOTE]
> **v0.1.8 版本**：全文件审计，增强对更新的耐受性——修复拖放文件夹时缺少保存确认（导致作业丢失）的问题；用 `Ctrl+O` 打开的谱面会自动关联同一文件夹中的音频和视频（同一音频不再重复解码）；**修复背景音音量连键音一起调低的问题**（背景音改为按采样调节音量）；修复保存时两个非常接近的音符被合并成一个的问题；限制键音路径搜索深度（共 **552 个**单元/冒烟测试 100% 通过）。 → [resolved_issues Q](docs-zh-CN/issues/resolved_issues.md#-q-全文件审计更新耐受性强化与-v018-发布2026-11-25)
>
> 之前的 v0.1.7：100 步 **Undo / Redo**，PUMP IT UP RISE 5 键（`16, 11~14`）配置文件，修复 BPM 变更后播放崩溃，WebView2 裁切（25-2），`waveOut` 错误自动恢复 → [resolved_issues P](docs-zh-CN/issues/resolved_issues.md#-p-全文件审计更新耐受性强化与-v017-发布2026-11-24)

> [!NOTE]
> **v0.1.6 版本**：更名为 **rhythm bms editer** 并全面改版应用图标（1024x1024 PNG / 16~256px 多尺寸 ICO）。新增 BGM 与键音独立音量滑块、键音列表中缺失（⚠️）/推测路径（🔍）状态徽章、文件/文件夹拖放以及对话框记住上次文件夹；修复 `#SWITCH`/`#CASE` 分支语句隔离错误；加入 AppData 自动迁移。 → [resolved_issues M](docs-zh-CN/issues/resolved_issues.md#-m-rhythm-bms-editer-更名应用图标重制及全面审计修复2026-11)

> [!NOTE]
> **v0.1.5 版本**：播放与编辑安全性紧急补丁（点击停止播放时防止音符被污染 P-1、切换谱面时未停止播放 S-8、停止时停掉键音余音 S-9、在曲目末尾按 Space 时回到开头 P-8、稳定渲染画刷的线程并发），并修复了全面检查中发现的 10 个问题（单行小节号解析错误、土耳其语区域设置下的键错位、搜索窗口的小节范围和隐藏筛选、菜单 Alt 键等）。 → [resolved_issues J](docs-zh-CN/issues/resolved_issues.md#-j-播放与编辑安全性紧急补丁) · [resolved_issues I](docs-zh-CN/issues/resolved_issues.md#-i-2026-10-01-检查中发现并修复的小问题)

> [!NOTE]
> **v0.1.4 版本**：新增基于游戏配置文件的长按/Gate/Fairy 自动配对，以及在网格上渲染主体（Body）。
> 根据 `#WAV` 编号或文件名，长条的起点和终点会在网格上连起来绘制，并实时进行配对检查。
> （※ 但是，由于出现顺序的传播导致制作难度极高，*Muse Dash*（喵斯快跑）已被排除在官方支持范围之外。）
> 详细规格与验证记录 → **[🎮 游戏配置文件统一表](docs-zh-CN/specifications/game_profiles.md)** · **[🔗 长按配对规格](docs-zh-CN/specifications/hold_pairing_spec.md)**


---

## 🚀 主要功能 (Key Features)

1. **BMS 谱面解析与加载**
   - 支持 `.bms`、`.bme`、`.bml` 扩展名的文件。
   - **编码自动识别**：按 BOM → UTF-8（严格）→ Shift_JIS（CP932）/ 韩语完成型（CP949）的顺序判断。
     由于 CP932 和 CP949 都能无错误地接受对方的字节，因此把 `#WAV` 文件名是否真实存在于文件夹中作为首要依据。
     读取到的编码会一直沿用到保存，原文件不会被替换成 UTF-8。
   - 自动解析 2 位/3 位键音排布混用的谱面数据。

2. **实时低层级音频播放**
   - 基于 `NVorbis` VorbisReader 的 OGG 解码。
   - 通过 P/Invoke 直接控制 Win32 `waveOut` API，减少资源占用和音频延迟，支持实时播放/拖动播放（scrubbing）。

3. **高速音频分析与波形可视化**
   - 分析每秒采样密度，输出整段背景音频的波形。
   - 检测音量瞬间跃升的程度，并以起始点（Onset）标记可视化显示（便于对齐节拍和小节）。

4. **灵活的自定义网格控件**
   - `NoteGridControl` 和 `OggWaveformControl` 共享同一个基类（`TimelineControlBase`），优化了重新渲染和布局处理。
   - 支持横向视图（Horizontal View）与纵向视图（Vertical View）布局切换。
   - 小节比例随 BPM 变化灵活调整，并自动滚动跟随播放条。
   - **`ChartTimeline` 统一负责“小节位置 ↔ 时间”的换算。** 曲目中途的 BPM 变化（`#xxx03`/`#xxx08`）和
     非 4/4 的小节（`#xxx02`），网格、音符、点击和播放都按同一基准计算。

5. **快捷键**
   - `Space` 播放/停止 · `Delete` 删除所选 · `Esc` 取消选择 · 方向键移动音符
   - `Ctrl+Z` 撤销 · `Ctrl+Y` / `Ctrl+Shift+Z` 重做（最多 100 步）
   - `G` 切换吸附网格 · `D` 切换锁定垂直位置
   - `[` 区间起点（A） · `]` 区间终点（B） · `L` 开关区间循环（见下方第 16 项）
   - `Ctrl+N` 新建 · `Ctrl+O` 打开 · `Ctrl+S` 保存 · `Ctrl+Shift+S` 另存为
   - `Ctrl`/`Shift` + 拖动可添加到现有选择（编辑模式下也可用）
   - 菜单用 `Alt+F`（文件） · `Alt+E`（编辑） · `Alt+P`（播放） · `Alt+M`（媒体）打开。

6. **键音多声道（复音）混音播放**
   - 定位播放位置时用二分查找（Binary Search）找出“此刻要响的音符”，因此即使在音符数以千计的高密度谱面中，挑选音符的开销也保持不变。
   - **预先 PCM 解码与实时混音**：在后台把 WAV（8/16/24/32bit PCM、IEEE Float）和 OGG 文件预先解码为 44100Hz Stereo PCM（`WavDecoder`）并缓存在内存中。
   - 通过基于 Win32 `waveOut` 的后台流式混音器（`KeySoundPlayer`），即使是同一位置的和弦或快速连打，前面的声音也不会被切断，而是平滑地叠加（Saturation Clamping Mix）一起发声。

7. **BGA（背景视频）预览联动**
   - 通过基于 `WebView2` 的 `VideoPreviewControl` 加载并预览 MP4/WebM/MOV/AVI/MKV 等背景视频。
   - 播放/暂停/跳转（Seek）时实时同步谱面播放位置和视频时间轴。

8. **按文件夹自动加载媒体**
   - 选择文件夹后，按扩展名自动查找其中的 BMS 谱面、OGG 背景音和视频文件，并一次性加载。
   - 优先匹配与文件夹名相同的文件名。

9. **键音（WAV）路径查找增强**
   - 如果以 BMS 文件为基准的相对路径下找不到文件，会在同一文件夹（含子文件夹）内递归查找同名文件并自动匹配。
   - 即使谱面作者把 WAV 文件移到了其他子文件夹，也能无遗漏地加载键音。
   - 如果 `#WAV` 中写的是 `.wav`，但只有同名的 `.ogg`，就使用该文件（LR2・beatoraja 惯例）。这样找到的键音会以 🔍 标示，保存时保留原来的名称。
   - 子文件夹查找最多只深入 4 层（`MediaIndexMaxDepth = 4`）。

10. **BMS 保存功能**
   - 将编辑后的 `Chart`（头部/WAV 表/音符）序列化为 `.bms` 文本格式并保存。
   - 用最小公倍数细分计算每个小节、每条轨道的音符位置，生成可以与原文件完全一致地还原的数据行。
   - 首次保存时弹出保存对话框，之后支持直接保存到同一路径（“저장”，即保存）或另存为。
   - **原子保存**：先完整写入同一文件夹中的临时文件，然后才进行替换。即使写入失败，原文件也完好无损，上一版内容会保留为 `.bak`。
   - **保存历史**：由于 `.bak` 只有一份，覆盖前的文件会另外保留，最多保留最近 10 份（见下方第 15 项）。
   - **保留条件块（`#RANDOM`/`#IF`/`#SWITCH`）的分支**：跟踪分支标识符（`BranchId`）和原始行顺序（`Order`），将各分支的音符分开保存。
     块外的行按小节顺序先写，块内的行和控制行（包括块内的 `#WAV`、`#BMP`、`#BPM` 等头部）按原文顺序写在后面。
     → [known_issues](docs-zh-CN/issues/known_issues.md#-2026-09-22-检查中发现的问题需确认)

11. **音符搜索/删除/替换**
   - 通过工具栏的 🧰 按钮打开的条件搜索窗口。以非模态方式运行，可以直接在网格上查看结果。
   - 条件：目标音符（已选/未选 · 普通/长条 · 隐藏/显示）、小节范围、键音编号范围（base-36 `01`~`ZZ`）、列（轨道）选择。
   - 可以一次性**选择/删除**符合条件的音符，或**批量修改**键音**编号**。
   - 删除和修改编号时，如果目标有 20 个以上，会先显示数量并询问（执行后可用 `Ctrl+Z` 撤销）。

12. **实时音符统计（📊）与控制面板（🎛️）**
   - 工具栏的 **📊** 是**只读**统计窗口，只需查看数字时使用。
   - 工具栏的 **🎛️** 沿用同一份统计，是**一路衔接到实际修改的工具箱**。两者都是非模态的，编辑期间统计会立即随之更新。
   - 数量为 0 的轨道和键音不列入列表，只统计音符实际引用的编号。（两个窗口使用同一份统计，因此数字不会出现分歧）
   - **按轨道/键音批量选择 · 聚焦**：选中一行后按 [레인 노트 선택]（选择轨道音符）·[키음 노트 선택]（选择键音音符）（或双击该行），即可在网格上一次性选中相应音符；如果这些音符在屏幕外，会**滚动到该位置**。
   - **键音试听**：选中一行会立即播放（勾选 [고르면 미리듣기]（选中即试听）），也可以用 [미리듣기 ▶]（试听 ▶）再听一遍。
   - **编号批量替换 · 批量删除**：一次性修改或删除使用所选编号的音符的键音编号。为防止误操作，**删除前会先确认**（支持 `Ctrl+Z` 撤销）；替换后会保持选中新编号所在的行，便于直接继续操作。
   - 即使编辑导致统计重新计算，之前选中的行也会按编号重新选中，因此选择不会丢失。

13. **播放倍速调节（0.1x ~ 1.0x）与键音开关**
   - 用右侧面板的**播放倍速**滑块可以放慢背景音来听。用于凭耳朵捕捉仅看波形无法分辨的
     10~30ms 偏差。降低倍速后，偏差的绝对长度也会相应拉长。
   - 由于放慢的方式是**降低播放设备的采样率**，背景音的音高也会一起降低。
     键音（`#WAV`）通过单独的混音器输出，因此会以**原速度、原音高**发声。
   - 用 **🔊 키음 소리 켜짐（键音开）/ 🔇 끄기（关）** 开关，可以只保留 BGM 来听。
   - 详细的使用步骤见[节拍对齐作业指南](docs-zh-CN/guides/beat_sync_workflow.md)。
   - **音频偏移（-200 ~ +200ms）与 ⚡ 偏移自动对齐**：只移动波形、起始点和播放光标，网格和音符保持不变。会自动找出起始点与 16 分网格最吻合的值。
     保存后会以 `#BMSEDITER_OFFSET` 保留，但**游戏不会读取这个头部**，如果要让游戏也对齐，请裁剪音频。
   - **键音精确预约**：键音混音器以设备的播放位置（`waveOutGetPosition`）为基准，按采样精度提前 0.25 秒预约（实测延迟约 0.9ms）。

14. **基于游戏配置文件的长按/Gate/Fairy 自动配对与主体渲染（v0.1.4）**
   - 按照各游戏的规则（JSON 配置文件），根据槽位键音值（`KeyValue`）或文件名关键词（`FileNameKeyword`）自动识别长条的起点和终点以及 Gate/弧线。
   - 在网格（`NoteGridControl`）上渲染连接两个音符的半透明**主体（Body）和连接线**，起点和终点一目了然。
   - 采用不修改谱面原始音符的非破坏性派生链接（`HoldLink`）设计，确保文件保存的完整性。
   - 可通过谱面中的 `#BMSEDITER_PROFILE <id>` 头部或主界面的下拉菜单即时切换配置文件。
   - 每个配置文件都会显示验证状态（✅ 已游玩确认 · 🔶 已代码确认 · ⚠️ 假设），如果规则是假设的，会显示橙色警告。配对不一致在每次编辑时检查，并在列表和网格（橙色虚线）中显示。

15. **🛟 安全机制：自动保存 · 异常退出恢复 · 保存历史 · 错误记录**
   - 有未保存的更改时，**每 2 分钟自动保存**一次。如果应用崩溃，下次启动时会询问 **“작업 복구”（恢复作业）**，并把最后一次自动保存的内容恢复为原文件位置上的“저장 안 됨（`*`）”（未保存）文档。原文件只有在按下 [저장]（保存）后才会改变。
   - 即使出现意外错误，应用也不会退出。它会当场紧急保存，然后询问 [계속 작업]（继续作业）/ [끄기]（退出）。
   - 每次 [저장]（保存）时，都会把覆盖前的文件保留为**保存历史**（每个文档保留最近 10 份）。
   - 所有文件都位于 `%LocalAppData%` 下的 `rhythm bms editer` 文件夹（`recovery` · `logs`）中，可通过**文件菜单 → [자동 저장·오류 기록 폴더 열기]（打开自动保存·错误记录文件夹）**直接打开。快照以原曲目文件夹为基准记录路径，复制到曲目文件夹中即可直接打开。
   - 详细行为：[resolved_issues G. 安全机制](docs-zh-CN/issues/resolved_issues.md#-g-安全机制) · 局限：[known_issues 🛟 安全机制的局限](docs-zh-CN/issues/known_issues.md#-安全机制的局限)

16. **🔁 区间循环（A-B）播放**
   - 省去每次检查几个小节都要拖动倒回的来回操作。到达区间终点（B）时会回到起点（A），不停顿地继续播放。
   - **设置方法**：在播放光标位置按 `[` 设定起点，按 `]` 设定终点（如果开启了吸附网格，会吸附到最近的网格格子）。两者都设定后，循环会自动开启。
     在没有区间时按 `L`，如果选中了音符，就循环这些音符所跨的小节，否则循环光标所在的那一个小节。
   - 右侧面板的 **🔁 区间循环** 栏和**播放菜单**中也有相同的命令，范围（`#001 +1/2 ~ #002 +3/4 (2.24초)`（초 = 秒））会显示在面板和状态栏中。
   - 在波形和网格上以橙色带和边界线绘制（关闭时为淡灰色虚线）。区间以**小节位置**保存，因此即使修改 BPM 或音频偏移，也仍指向相同的小节。
   - 在区间开启的状态下播放时，如果光标位于区间外，会从起点（A）开始播放。点击区间之后的位置开始的播放不会被拉回。
   - 区间不会保存到谱面文件中。打开新文档时会被清除。

---

## 🛠 构建与运行方法 (Build & Run)

### 环境要求
- **.NET 10.0 SDK** 或更高版本
- Windows OS（音频播放引擎使用 Win32 P/Invoke API）

### 构建命令
在项目根文件夹中运行以下命令。

```powershell
dotnet build "bms editer/bms editer.csproj"
```

### 运行命令
```powershell
dotnet run --project "bms editer/bms editer.csproj"
```

### 发布命令
生成只输出 `publish/win-x64/bms editer.exe` 一个文件的 self-contained 单文件可执行程序。
不需要 .NET 运行时，只复制这个 exe 即可运行。

```powershell
dotnet publish "bms editer/bms editer.csproj" -p:PublishProfile=win-x64
```

发布设置（`RuntimeIdentifier`、`SelfContained`、`PublishSingleFile`、
`IncludeNativeLibrariesForSelfExtract`）位于 `bms editer/Properties/PublishProfiles/win-x64.pubxml`
中。请不要直接在命令行上添加参数——特别是如果漏掉
`IncludeNativeLibrariesForSelfExtract`，输出的将不是单个 exe，而是
4 个原生 DLL 和 `runtimes` 文件夹散落在一起。

> 从发布产物中去除 PDB/XML 的处理由 csproj 中的 `ExcludeSymbolsFromPublish` 目标负责。
> `bin/` 中的 PDB 会原样保留，因此不影响崩溃堆栈的符号分析。

---

## 📂 项目结构 (Project Structure)
- **`Profiles`**：定义各游戏轨道及长按/Gate/Fairy 配对规则的 JSON 文件集合（`startrail`、`stargazer`、`gunvolt`、`deflate`、`pump_it_up_rise`、`unbeatable`、`muse_dash`）。
- **`Models`**：`BmsChart`、`BmsNote`、`LaneDefinition`、`GameProfile`、`HoldModels` 等谱面和配置文件的数据模型。
- **`ViewModels`**：基于 MVVM 架构的主窗口状态管理与操作流程控制（拆分为 `MainWindowViewModel.Holds.cs`、`MainWindowViewModel.UndoRedo.cs` 等文件）。
- **`Services`**：
  - `BmsParser`：BMS 谱面数据文件分析器。
  - `BmsWriter`：将 `Chart` 数据序列化为 `.bms` 文本格式的保存引擎。
  - `SafeFileWriter`：先完整写入临时文件再进行替换的原子保存。
  - `DocumentSnapshotStore` · `ErrorLog`：自动保存、保存历史、异常退出检测与错误记录（位于 `%LocalAppData%\rhythm bms editer` 下）。
  - `ChartTimeline`：小节位置 ↔ 时间换算。BPM 变化和小节长度只在这里处理。
  - `WavDecoder`：将 WAV/OGG 文件统一解码为 44100Hz 16-bit Stereo PCM。
  - `KeySoundPlayer`：基于 Win32 `waveOut` 的实时多声道（复音）键音混音播放器。
  - `WinMmNative`：`KeySoundPlayer` 和 `OggAudioPlayer` 共用的 Win32 `winmm.dll` 原生桥接。
  - `WavKey`：键音编号（base-36）的解析、格式化和位数判断规则。所有视图模型只看这一处。
  - `OggDecoder`：只把 OGG 解码为 PCM16 一次的地方。播放和波形共享其结果。
  - `OggAudioPlayer`：基于 `winmm.dll` 的低层级 PCM 背景音播放引擎。
  - `OggPeakLoader`：降采样峰值与起始点计算器。
  - **`Holds`**：`GameProfileCatalog`（配置文件目录）、`HoldPairingEngine`（配对引擎）、`HoldPolicies`（匹配策略）、`HoldRoleClassifier`（基于键音/文件名的角色分类器）。
- **`Views/Controls` & `Views`**：
  - `TimelineControlBase`：负责通用时间轴调节参数和 `PlaybackCursorLayer` 的基类。
  - `NoteGridControl`（`NoteGridControl.cs`、`NoteGridControl.Indexing.cs`、`NoteGridControl.Input.cs`、`NoteGridControl.Rendering.cs`）：谱面网格，单键与长按主体（Hold Body）的渲染器、索引和输入。
  - `OggWaveformControl`：背景波形与起始点参考线的渲染器。
  - `VideoPreviewControl`：基于 WebView2 的 BGA 视频同步预览控件。
  - `ToolWindowInputHelper`：主窗口和辅助窗口共用的快捷键与输入焦点判定辅助类。

---

## 📖 文档 (Documents)

全部文档的概要和目录请见 **[docs-zh-CN/README.md](docs-zh-CN/README.md)**。

| 分类 | 文档 | 内容 |
|------|------|------|
| **目录** | [README.md](docs-zh-CN/README.md) | 全部文档的索引和目录指南。 |
| **作业指南** | [beat_sync_workflow.md](docs-zh-CN/guides/beat_sync_workflow.md) | **借助波形、BPM 和播放倍速对齐节拍的步骤。** 仅凭波形看不出偏差时，降低倍速用耳朵确认。 |
| **模组制作指南** | [sixtar_gate_startrail.md](docs-zh-CN/guides/sixtar_gate_startrail.md) | Sixtar Gate: STARTRAIL（Mono）自制谱面/键音注入指南。 |
| **模组制作指南** | [sixtar_gate_stargazer.md](docs-zh-CN/guides/sixtar_gate_stargazer.md) | Sixtar Gate: STARGAZER（Il2Cpp）元数据与谱面注入指南。 |
| **模组制作指南** | [muse_dash.md](docs-zh-CN/guides/muse_dash.md) | Muse Dash（Il2Cpp）自制谱面映射与永久保存（Archive）指南。 |
| **模组制作指南** | [gunvolt_records_cychronicle.md](docs-zh-CN/guides/gunvolt_records_cychronicle.md) | GUNVOLT RECORDS Cychronicle（Mono）6 轨道谱面与 Flick/Fairy 指南。 |
| **模组制作指南** | [deflate.md](docs-zh-CN/guides/deflate.md) | DEFLATE 4 条游玩轨道 + 掉落轨道的谱面，以及基于 `#WAV` 文件名关键词编写长按的指南。 |
| **模组制作指南** | [pump_it_up_rise.md](docs-zh-CN/guides/pump_it_up_rise.md) | PUMP IT UP RISE（Il2Cpp）5 键（`16, 11~14`）谱面，以及基于文件名关键词编写长按的指南。 |
| **代码说明** | [code_explanation.md](docs-zh-CN/architecture/code_explanation.md) | 各源文件的作用、结构和组件的详细说明。 |
| **质量/问题** | [known_issues.md](docs-zh-CN/issues/known_issues.md) | **尚未完成的事项。** 仍未解决的课题（通过拖动放置长按等）和实机确认清单。 |
| **质量/问题** | [resolved_issues.md](docs-zh-CN/issues/resolved_issues.md) | **已解决的事项。** 条件块、键音混音播放、🎛️ 控制面板、🛟 安全机制等已解决课题的处理方式，以及按提交记录的修复记录。 |
| **质量/问题** | [authoring_time.md](docs-zh-CN/issues/authoring_time.md) | ⚠️ **制作耗时警告。** 能做出来，但很费时间（Muse Dash 340 个音符 = 约 4 小时）。实测记录、原因分析以及**正在寻找的改进方案**。 |
| **规格** | [grid_specification.md](docs-zh-CN/specifications/grid_specification.md) | 小节内网格细分规则与基本行为规格。 |
| **规格** | [hold_pairing_spec.md](docs-zh-CN/specifications/hold_pairing_spec.md) | 🔗 **长按配对。** 4 种判别方式 × 5 种配对策略、配对检查器、主体显示。不改动 `Chart.Notes` 的非破坏性设计，以及实现进度和验收条件。 |
| **规格** | [game_profiles.md](docs-zh-CN/specifications/game_profiles.md) | 🎮 **各游戏数值统一表。** 轨道、键宽、判别方式、配对策略、验证状态，以及与实际游戏谱面的对照结果。添加游戏时只需修改这一处。 |
| **原理** | [bpm_sync_principles.md](docs-zh-CN/architecture/bpm_sync_principles.md) | BPM 变化时网格与波形的同步原理。 |
| **原理** | [video_ogg_principles.md](docs-zh-CN/architecture/video_ogg_principles.md) | 视频与 OGG 联动的原理。 |
