[한국어](../../docs/issues/resolved_issues.md) · [English](../../docs-en/issues/resolved_issues.md) · [日本語](../../docs-ja/issues/resolved_issues.md) · [简体中文](../../docs-zh-CN/issues/resolved_issues.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 已解决的问题与修复记录（Resolved Issues）

本文档整理了从 [known_issues.md](known_issues.md) 迁出的**已完成课题**、修复方式以及**按提交划分的修复记录**。
尚未完成的工作与仍需确认的项目保留在 [known_issues.md](known_issues.md)。

> ✅ **已解决的核心课题**
> * **A. 条件块（`#RANDOM`/`#IF`/`#SWITCH`）**：追踪分支（`BranchId`）与原始行顺序，按分支分开保存。（在 2026-09-22 检查中曾发现随行排列导致保存顺序错乱的情况 → [known_issues A](known_issues.md#-a-条件块保存顺序已解决2026-11-23)）
> * **B. 键音混音播放**：通过 `WavDecoder` 预解码 WAV（8/16/24/32bit PCM, IEEE Float, Extensible）与 OGG，由 `KeySoundPlayer` 执行多通道（`waveOut`）混音播放（支持和弦与连续发声）。延迟已在 [L](#-l-掉帧与播放瓶颈全面排查2026-11-09) 中优化至实测 0.9ms。
> * **D. 降低渲染分配**：小节/轨道标签（`FormattedText`）缓存、`Notes` 数组缓存、`NoteStats` 单趟遍历。视口剔除曾尝试后因**渲染完整性问题回退**（`10e1937`） → [known_issues D](known_issues.md#-d-渲染开销大部分已解决)
> * **F. 🎛️ 控制面板**：保留 📊 统计窗口为只读，同时在工具栏新增继承同一套统计结果的快捷工具箱 → [F](#-f-控制面板从统计中按键音查找音符)
> * **v0.1.4 游戏配置文件 & 长按自动配对**：依据 JSON 配置文件规则读取长按、Gate、Fairy 等配对并在网格上绘制主体，且每次编辑都会检查配对（[规格](../specifications/hold_pairing_spec.md)）。
> * **G. 安全机制（S-1~S-5·S-7）**：发生异常时应用不退出并紧急保存，每 2 分钟自动保存及异常退出后恢复，保留 10 份保存历史，错误日志写入 `%LocalAppData%`，搜索窗口大批量操作前先询问 → [G](#-g-安全机制)
> * **H. 2026-09-28 检查**：连续打开文件夹时残留前一首音源、谱面比音源短时点击后半段落在末尾小节末格、`#PLAYER 4`·`#RANK 4` 被改写、按曲目文件夹名误判游戏、配置文件 JSON 含 `null` 导致应用无法启动等 7 项 → [H](#-h-2026-09-28-检查中发现并修复的项目)
> * **I. 2026-10-01 检查的小问题**：因单行小节号导致谱面打不开、土耳其语区域设置下键名错乱、搜索窗口小节范围与“隐藏”筛选、时间轴长度公式副本、菜单快捷键助记符等 10 项 → [I](#-i-2026-10-01-检查中发现并修复的小问题)
> * **J. 2026-10-16 播放与编辑安全性紧急补丁**：停止播放的点击误放/误删音符（P-1）、打开新谱面时未停止播放（S-8）、停止后键音余韵继续响（S-9）、曲尾点击播放不回开头（P-8）、静态画刷多线程渲染并发 Bug → [J](#-j-播放与编辑安全性紧急补丁)
> * **K. 2026-11-07 实用性·播放稳定性与构建环境改善**：网格拖动偏移、残留 OGG 清理、G/D 快捷键、Space 焦点独立性、键音缓存清理、MSB3277 警告清零 → [K](#-k-实用性播放稳定性与构建环境改善2026-11-07)
> * **L. 2026-11-09 掉帧与播放瓶颈全面排查**：播放光标专用层、网格/音符剔除、按采样预约键音（延迟 37.4ms → 0.9ms）、软限幅器 → [L](#-l-掉帧与播放瓶颈全面排查2026-11-09)
> * **M. 2026-11 rhythm bms editer 更名、图标及全面审计修复**：品牌重塑、多尺寸高清图标生成、#SWITCH/#CASE 分支隔离 Bug 修复、缺失键音 ⚠️ 徽章、BGM/键音音量控制、拖放与记住文件夹 → [M](#-m-rhythm-bms-editer-更名应用图标重制及全面审计修复2026-11)
> * **N. 2026-11-14 全文件审计·瓶颈改善**：双 CR 换行规范化、打开时长按配对减为 1 次、长按配对 O(N²)→O(N)、键音解码任务去重、框选复用索引、状态栏显示打开警告、时间轴上限 → [N](#-n-全文件审计瓶颈改善2026-11-14)
> * **O. 2026-11-14 全代码库重构·瓶颈消除与 Undo/Redo 实现**：`NoteGridControl` 拆为 3 份、`WinMmNative`·`ToolWindowInputHelper` 合并、100 步 Undo/Redo（内存共享·播放时禁用） → [O](#-o-全代码库重构瓶颈消除与-undoredo-实现2026-11-14)
> * **P. 2026-11-24 全文件审计·更新耐受性强化与 v0.1.7 发布**：修改 BPM 后播放崩溃修复、`waveOut` 错误自动恢复、WebView2 `ScrollViewer` 相交裁剪（25-2）与 COM 耐受性、`PlaceNote`/`RemoveNote` 分桶查询、`BmsWavItem.IsMissing` 缓存、窗口标题带文件夹名（S-13）、无音源提示（P-7）、PUMP IT UP RISE 5 键修正（**539 个**测试通过） → [P](#-p-全文件审计更新耐受性强化与-v017-发布2026-11-24)
> * **Q. 2026-11-25 全文件审计·更新耐受性强化与 v0.1.8 发布**：拖放文件夹缺少保存确认（作业丢失）修复、打开文件对话框残留上一首音源问题、背景音音量连带削减键音问题（进程会话音量）、保存时间距小于 1/1920 小节的音符丢失、键音路径索引无限递归（**547 个**测试通过） → [Q](#-q-全文件审计更新耐受性强化与-v018-发布2026-11-25)
> * **R. 2026-11-23 独立分支审计（2026-11-25 合并至 main）**：条件块（`#RANDOM`/`#IF`/`#SWITCH`）保存顺序、用同名 `.ogg` 匹配写成 `.wav` 的键音、GitHub Actions CI 与基于标签的发布自动化、`CHANGELOG.md` → [R](#-r-2026-11-23-独立分支审计条件块保存顺序键音扩展名回退ci2026-11-25-合并至-main)
> * **S. 2026-11-26 全文件审计·更新耐受性强化与 v0.1.9 发布**：键音子文件夹索引单文件异常恢复力强化、`#BMSEDITER_OFFSET` 浮点完整性（NaN/Infinity）校验、`ChartTimeline` 逆变换数值稳定性强化（**557 个**测试通过） → [S](#-s-全文件审计更新耐受性强化与-v019-发布2026-11-26)
> * **T. 2026-11-27 全面文件审计·功能改进与 v0.2.0 发布**：扩展比音源更长谱面的渲染/键音播放（P-6）、未注册键音音符网格渲染视觉区分（S-12）、防止 `#RANDOM` 条件分支重复播放（P-12）（**561 个**测试通过） → [T](#-t-全文件审计功能改进与-v020-发布2026-11-27)

---

## 🔧 A. 条件块支持

* **最初问题**：条件块（`#RANDOM`/`#IF`/`#SWITCH`）内部的按键行被当成普通音符读取，保存时会合并为一行或被拉到头信息区。
* **初步解决（`7ec07f1`）**：在 `BmsNote`·`BmsRawLine` 中追踪分支（`BranchId`）与原始行顺序，写入器按分支分别写出数据行。
* **遗留问题**：在 2026-09-22 检查中发现随行排列会导致保存顺序错乱（未解决时转入） → [known_issues A](known_issues.md#-a-条件块保存顺序已解决2026-11-23)

---

## 🔊 B. 键音多通道混音播放

* **此前问题**：使用 Win32 `PlaySound(SND_ASYNC)` 以单通道播放，和弦或高速连打时会截断前面的声音，无法靠耳朵验收谱面。
* **解决方案结构**：
  - 通过 `WavDecoder` 在后台将 WAV（8/16/24/32bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`）与 OGG 文件预解码为 44100Hz 16-bit Stereo PCM 并缓存到内存。
  - 构建直接控制 Win32 `waveOut` 原生头（`WAVEHDR`）指针的 `KeySoundPlayer` 流式混音器，借助饱和相加（Saturation Clamping）完整支持实时多通道（复音）混音。

---

## 🎛 F. 控制面板：从统计中按键音查找音符

这是曾经放在统计窗口里后来又**撤掉**的功能，此次做成名为 **🎛️ 控制面板** 的独立窗口重新上线。
（`ControlPanelViewModel` · `ControlPanelWindow`）

### 当初为什么撤掉

制作期间反复踩坑三次，每次原因都不一样：

| 尝试 | 问题出在哪里 |
|------|--------------|
| 1 | 用 `{Binding $parent[ItemsControl].((vm:NoteStatsViewModel)DataContext).…}` 去拉取命令，结果在编译绑定中**静默失败**。按钮的 `Command` 为 null，点击毫无反应，编译和运行时又都不报错 |
| 2 | 按钮样式（`Background`·`BorderBrush`）被 **Fluent 主题的 Button 模板盖住**，画面上完全看不出来。连可点击的视觉提示都没有，自然也没法让人想到去点 |
| 3 | 改成 `ListBox` 后虽然能工作，但选中的音符在屏幕之外时依然不知道点下去到底有没有生效。于是不断往上加滚动网格、提示文案，干起了本不属于统计窗口的活 |

### 这次做了哪些不同

| 以前踩的坑 | 这次的做法 |
|------------|------------|
| 在列表项内部用祖先绑定去够命令 | **不在列表项上绑定任何命令。** 选中行只通过 `SelectedItem` 接收（`SelectedLaneStat`·`SelectedWavStat`），所有可点按钮都在列表**外面**。窗口的 `DataContext` 就是视图模型，绑定一步直达 |
| 按钮被主题模板盖住看不见 | 列表项里不再放按钮，也就无从遮挡。选中行采用与搜索窗口、调色板相同的蓝色（`#3B6FD4`）高亮 |
| 选中的音符在屏幕外时不知是否生效 | 通过 `NoteSelectionSource.Search` 通知选择并**自动滚动过去**（`ScrollToRatioRequested`），并在窗口底部用一行字（`StatusMessage`）报告结果 |
| 视图模型好好的但在界面上断连 | 加入了实际拉起窗口并验证 **6 个操作按钮是否都正确绑定 `Command`** 的测试（`WindowSmokeTests`） |

至于和搜索窗口的职责会不会重叠，是这样划分的：
**看见“这个编号有几个”之后直接动手处理**归控制面板，
**“组合多种条件筛选”**（小节范围 · 音符类型 · 多条轨道）则依然归搜索窗口。
控制面板的批量操作始终只针对**选中的那一行**。

> 📊 统计窗口**保持只读定位**。只想看数量时不会误触改掉几百个音符，
> 且统计逻辑集中于 `NoteStatsViewModel` 一处，两个窗口的数字绝不会对不上。

> （实现当时还没有撤销功能，因此）控制面板的**批量删除总是先弹出确认**。（现已同时支持 `Ctrl+Z` 撤销 → [O](#-o-全代码库重构瓶颈消除与-undoredo-实现2026-11-14)）
> （搜索窗口的【删除】·【批量修改编号】仅在目标 ≥ 20 个时询问 — S-5, `aa685e4`）
> 若无法弹出确认框（没有 `ConfirmAsync`），则不删除任何内容。

> 面板最上方的列（轨道）选择栏保留为日后重新设计形态的占位区 → [known_issues 🅿️](known_issues.md#-后续考虑面板最上方的列轨道选择栏)

---

## 🛟 G. 安全机制

在 `aa685e4` 中一口气修复了 2026-09-23 检查的 S-1~S-5·S-7（[检查时记下的原始记录](#-检查时记下的原始记录)）。S-6（左键立即放置）随后由 [O](#-o-全代码库重构瓶颈消除与-undoredo-实现2026-11-14) 的 Undo/Redo 解决。

**所有文件均存放在 `%LocalAppData%\rhythm bms editer\` 之下**（旧版 `bms editer` 文件夹会自动迁移）。通过文件菜单的**【打开自动保存·错误日志文件夹】**即可直接打开。

| 文件夹 | 存放内容 |
|--------|----------|
| `recovery\snapshots\<曲目文件夹>_<文件名>_<哈希>\` | 每个文档一个文件夹。`…_auto.bms` 为自动保存副本，`…_before-save.bms` 为【保存】覆写前的文件。每种各保留最近 **10 份**，超过一个月未使用的文档文件夹会被清理。旁边的 `.json` 记录原始路径与编码 |
| `recovery\sessions\` | 每个运行中的应用实例对应一个文件，正常退出时删除 |
| `logs\` | 错误日志 `error-*.log`，仅保留最近 30 条 |

**运行机制**

| 情况 | 行为 |
|------|------|
| 编辑中 | 若存在未保存更改，**每 2 分钟**自动保存一次；期间没有变化则不重复写入 |
| 【保存】 | 将覆写前的文件存入保存历史（曲目文件夹内的 `.bak` 仍保留一份）；若与上一份历史完全相同则不再重复创建 |
| 意外异常（UI 线程） | 应用不会直接退出。立即停止播放、**就地紧急保存**、写入错误日志，然后在“错误”窗口询问【继续作业】/【关闭】。若紧急保存失败，会在窗口中写明（[H-7](#-h-2026-09-28-检查中发现并修复的项目)）。若选【关闭】且仍有未保存修改，会按常规弹出“是否保存后关闭？”。窗口显示期间若再发生异常，只写日志不再弹窗 |
| 应用崩溃（强杀进程·断电等） | 下次启动时弹出**“恢复作业”**窗口。【恢复】会将最近一次自动保存副本还原回原路径文档（同时重新挂载音频与视频）并标为“未保存（`*`）”；原文件需点击【保存】才会改动。【不恢复】则不再询问（自动保存副本保留），【取消】则下次启动继续询问 |
| 没有未保存作业时崩溃 | 不弹出提示，仅清理会话文件 |
| 同时开两个窗口 | 不会把对方的会话误判为“已死”（通过进程号与启动时间区分） |

**局限性**仍属于待注意事项，保留在 [known_issues.md 的 🛟 安全机制的局限](known_issues.md#-安全机制的局限)。

### 🧨 检查时记下的原始记录

将 2026-09-23 检查中 [🧨 实际使用中容易崩溃/出错的位置](known_issues.md#-实际使用中容易崩溃出错的位置2026-09-23-检查) 表里的条目在修复后原样迁移至此。

| # | 症状 | 原因 | 验证方式 | 修复方向 |
|:--:|:---|:---|:---|:---|
| S-1 | ✅ **已解决** — **应用遇到一个异常就直接闪退，未保存作业全部丢失** | 没有全局异常处理器（`Dispatcher.UIThread.UnhandledException`）。有 11 处点击处理程序是 `async void`（`MainWindow.FileIO.cs` 7 · `WavPaletteWindow` 1 · `OnWindowClosing` 1 · `VideoPreviewControl` 2），内部漏出的异常无人接住。实际隐患点：`FindBestFile` 的 `Directory.EnumerateFiles`·`new DirectoryInfo(...)`（`MainWindow.FileIO.cs:228`，无 try）、文件对话框、WebView2 调用。不过 `FindBestFile` 是在回答完“是否丢弃？”**之后**运行，所以那条路径只会闪退不丢作业；真正丢作业的是编辑途中随时可能触发的异常 | 用【打开文件夹】选择无权限文件夹或网络驱动器 | **已解决**：`App` 通过 `Dispatcher.UIThread.UnhandledException` 捕获，紧急保存后询问【继续作业】/【关闭】（`MainWindow.Safety`） |
| S-2 | ✅ **已解决** — **崩溃了也不留原因** | `Program.cs:21` 向 exe 所在目录写 `crash.log`。若该目录不可写（如 Program Files），写入再次失败并掩盖原异常。外层的 `try` 能否接住 UI 线程抛出的异常取决于 Avalonia 12 · .NET 10 下异常如何逃出消息循环，**单看代码无法断言**（2026-09-24）。无论如何必须有 S-1 的处理器才能稳妥记录 | 报错后点【打开自动保存·错误日志文件夹】→ 查看 `logs` | **已解决**：`ErrorLog` 向 `%LocalAppData%\bms editer\logs` 逐条写入且绝不抛异常；UI 线程由 S-1 处理器接管，后台线程与未观测 Task 由 `Program.Main` 接管 |
| S-3 | ✅ **已解决** — **没有自动保存** | 只有在用户点击保存时才会写盘 | 修改后等 2 分钟以上用任务管理器结束进程再重启 | **已解决**：存在未保存修改时每 2 分钟自动保存（保留最近 10 份）；异常退出后下次启动询问【恢复作业】 → [G](#-g-安全机制) |
| S-4 | ✅ **已解决** — **连点两次保存会覆盖 `.bak`** | `SafeFileWriter` 只保留一个 `<文件>.bak`。遇到“误删 → 保存 → 哎呀 → 再保存”时备份直接被盖掉；在没有撤销和自动保存的情况下此时恢复手段归零。在不支持 `File.Replace` 的网络驱动器上还会退化为 `Move`，连 `.bak` 都没有 | 连续保存两次，检查保存历史文件夹中是否有两份 | **已解决**：【保存】前将覆写前的原文件存为 `recovery\snapshots` 保存历史（最近 10 份），曲目文件夹内的 `.bak` 仍保留一份 |
| S-5 | ✅ **已解决** — **搜索窗口的【删除】·【批量修改编号】不经确认直接执行** | `NoteSearchViewModel.DeleteMatches` · `ReplaceWavKey`。满足条件的数百个音符会一次性改掉（只有控制面板的删除有确认框） | 放宽条件后直接点【删除】 | **已解决**：≥ 20 个时显示数量并先询问确认；无法弹出确认框时不执行。根本方案仍是撤销（[C](known_issues.md#-c-undo--redo已解决)） |
| S-7 | ✅ **已解决** — 🟡 **退出时可能崩溃** | `KeySoundPlayer.Dispose` 只等混音线程 300ms 就释放原生缓冲区，若线程仍在写入缓冲区就会触发访问冲突。**不过概率较低**：混音循环一轮仅几毫秒且 `Dispose` 会唤醒等待（`WaitOne`），通常 300ms 内能结束；唯一风险是线程被卡在 `waveOutOpen`·`waveOutReset` 等驱动调用中。（先前一并记下的“`LoadOggAsync` 途中关闭窗口会残留新播放器”实际无害，`OggAudioPlayer` 播放前不占用设备，只持托管内存 — 2026-09-24 确认） | 键音密集播放时突然关闭窗口 | **已解决**：最多等待混音线程结束 2 秒，仅在确认结束后才释放缓冲区；超时未结束则不强行释放（进程即将退出，交由操作系统回收） |

---

## 🔎 H. 2026-09-28 检查中发现并修复的项目

在重新通读全仓库文件时找出的问题里，将 **7 项代码层面确凿无疑的问题**于 `8058cef` 直接修复。因未进 known_issues 即已修复，原始记录也一并留在这里。
新增 21 个测试（334 → **355 个**），同时修复了同一轮检查中发现的 3 处文档问题（见下方）。

| # | 症状 | 原因 | 修复方式 | 测试 |
|:--:|:---|:---|:---|:---|
| H-1 | **连续打开文件夹时，上一首歌的音频和视频可能挂到下一张谱面上**，且没有任何读取中的提示 | `LoadOggAsync` 只按解码完成顺序挂载音频，没有检查期间是否已经打开别的文档；打开文件夹又要等音频完成后才挂视频，导致延迟完成的前一个文件夹连视频一起覆盖掉。`IsLoadingOgg` 也未绑定到任何界面 | 为每个文档分配递增编号（`DocumentGeneration`），仅当音频加载开始时的文档编号与请求编号仍匹配时才挂载，否则以 `OggLoadResult.Superseded` 静默丢弃；打开文件夹期间若文档已切换则不再挂视频。状态栏显示“⏳ 正在读取音源…” | `OggLoadingTests` |
| H-2 | **音源比小节数更长的谱面中，点击曲目后半段会落到最后一个小节末格而不是点击位置** | 曾按 `时长 × 初始 BPM / 240` 计算音源所需的最小小节数；遇到 BPM 加速或短小节（`#xxx02`）时算出来的格数不够。网格虽画到曲尾，但点击超出小节数的部分会被拉回末格 | 直接向 `ChartTimeline` 查询曲尾所在小节号；网格点击若落在总小节数之外则不放置音符（保留最后半格向后对齐的行为） | `NoteEditingTests` 3 项 |
| H-3 | **`#PLAYER 4`·`#RANK 4` 只是打开保存一次就会变成 3** | 头信息下拉框最多只到 3，视图模型截断数值后原样写回 | 在下拉框中加入 `4 - Battle`·`4 - VeryEasy`，仅把超出规范范围的值夹紧到最近端点 | `RoundTripCleanlinessTests` |
| H-4 | **曲目文件夹名恰好是另一款游戏的名字时会被误判为那款游戏** | `DetectFromPath` 从离文件最近的文件夹开始匹配，导致 `DEFLATE\hwa\Stargazer\` 被判成 STARGAZER | 将包含谱面的曲目文件夹本身放到最后再检查，仅当上层目录找不到线索时才使用 | `GameProfileCatalogTests` |
| H-5 | **exe 同级 `profiles\*.json` 里只要有一项写着 `null`，应用就彻底打不开** | 校验代码假设列表总不为 null 而抛出 `NullReferenceException`；调用方只捕获 `JsonException`·`FormatException` 导致异常漏出，且 `Lazy` 记住该异常后每次创建主视图模型都会重抛。非法的 `uidTable.pattern` 也会在每次编辑时崩溃 | 把 `null` 列表补为空列表，对空规则/角色、未知策略值和非法正则在加载时拒绝，其余漏出异常也仅跳过该文件并记入 `LoadErrors` | `GameProfileCatalogTests` |
| H-6 | **搜索窗口的“长按”筛选锁定在窗口打开期间不会解除** | 锁定状态（`AreNoteTypeFiltersUsable`）变化时未通知，且搜索窗口视图模型未订阅主视图模型 | 搜索窗口视图模型继承 `OwnerObservingViewModel`，重新计算长按配对后刷新锁定状态，关闭窗口时取消订阅 | `HoldDocumentTests` |
| H-7 | **即使紧急保存失败，错误窗口仍会提示“没有未保存的更改”** | `AutoSave` 在无需保存与保存失败两种情况下都返回 `null`，而错误窗口把 `null` 一概当成没有修改 | 执行紧急保存前先记录当时是否存在修改，若保存失败则提示“自动保存失败，请手动保存” | `SafetyWindowTests` |

**一并修复的文档**

* 8 个锚点链接在 GitHub 上无法准确跳转，原因是标题 Emoji 所带的不可见字符 U+FE0F 会被保留进 GitHub 锚点中。
  已从 `C. Undo / Redo`、`后续考虑`、`F. 控制面板` 标题中移除该字符（`后续考虑` 中的 🅿️ 同样会被当作字符留在锚点中，因此改成了 💤）。
* [docs-zh-CN/README.md](../README.md) 中的“3 种策略” → 4 种判别方式 · 5 种配对策略。
* [beat_sync_workflow.md](../guides/beat_sync_workflow.md#-参考音频偏移仅作用于编辑器界面) 中的 ⚡ 自动对齐说明：并非“仅按第一段 BPM 区间对齐”，而是把全曲起音对照唯一一个 `#BPM` 画出的网格，因此遇到 BPM 变化或 `#xxx02` 时第一段数值也可能算错。

---

## 🧹 I. 2026-10-01 检查中发现并修复的小问题

在重新通读全仓库文件时找出的**10 项小问题**已于 `859db1b` 修复。本次未动大项（🟠·🟡）。
新增 14 个测试（355 → **369 个**），其中 4 个新测试已确认在修复前代码上必定失败。

| # | 症状 | 原因 | 修复方式 | 测试 |
|:--:|:---|:---|:---|:---|
| I-1 | **仅因一行小节号超大就整张谱面打不开**（`#99999999999911:01` → "Value was either too large…"） | 数据行小节号用 `int.Parse` 读取，溢出即抛异常导致打开失败；即使没溢出，极大值也会让小节数与时间表无限膨胀 | 超过 9999 或超出 int 范围时不按数据行解析，**仅保留原文**（保存时原样写回）；9999 以内仍照常读取 | `BmsRoundTripTests` |
| I-2 | **在土耳其语区域设置下，`0i` 键会变成 `0İ`**，导致音符与键音表彼此找不到 | 用了受文化区域影响的 `ToUpper()` 转换键名 | 改用 `ToUpperInvariant()` | `BmsRoundTripTests` |
| I-3 | **搜索窗口搜不到 1000 小节以上的音符** | 小节范围默认上限和输入框最大值只有 999，而解析器支持 4 位数小节 | 两者均调整为 9999（与小节输入框上限一致） | `HoldDocumentTests` |
| I-4 | **一识别到长按，“隐藏”筛选就会解锁，但结果永远是 0 个** | 复用了与“长按”相同的锁（`AreNoteTypeFiltersUsable`），而编辑器根本不会生成隐藏音符（`NoteType.Invisible`） | 拆分出仅当存在隐藏音符时才解锁的 `IsHiddenFilterUsable`，“长按”锁定也收窄为 `LongStart`/`LongEnd` | `HoldDocumentTests` |
| I-5 | **时间轴长度公式在三处各自复制了一份**（控件、窗口滚动/拖动、测试） | 32 号修过“统一”但窗口和测试仍留着副本，一旦只改一处就会导致拖动定位与声音错位 | 全部统一为调用 `TimelineControlBase.ComputeTimelineLength` | `GridLineTests` |
| I-6 | **打开视频对话框里看不到 `.ogv`**（打开文件夹却能识别） | 扩展名列表在两处分开硬编码 | 对话框过滤器改由打开文件夹所用的扩展名列表自动生成 | — |
| I-7 | **关闭窗口时点击【保存并关闭】不会显示编码回退为 UTF-8 的警告** | 警告（`LastWarningMessage`）只接在【保存】路径上 | 在关闭前同样弹出该提示 | —（对话框） |
| I-8 | `Dispose` 未停止播放速度防抖定时器 | 三个定时器漏停了一个 | 一并停止 | — |
| I-9 | **菜单里的 `文件 (F)` 只是纯文字，按 `Alt+F` 没反应** | Avalonia 的快捷键助记符写法是下划线（`_`） | 改为 `文件(_F)` · `编辑(_E)` · `播放(_P)` · `媒体(_M)` | `WindowSmokeTests` |
| I-10 | `muse_dash.json` 的 `pathHints` 里存在仅大小写不同的重复项（`Muse Dash`·`muse dash`） | 匹配时不区分大小写 | 只保留一个 | `GameProfileCatalogTests` |

---

## 🗒️ 按提交划分的修复记录

| 提交 | 编号 | 内容 |
|------|------|------|
| `f86a58c` | — | 因波形峰值桶索引截断导致时间轴累积偏移的问题（2 分钟处偏 53ms） |
| `15a867f` | — | 保存时丢失 BGM、小节长度、BPM 变化、扩展头信息等问题（36 行丢 23 行 → 1 行） |
| `e19c25b` | — | 播放光标以挂钟时间为准导致领先实际声音的问题（约 12ms + 漂移） |
| `80c26b6` | — | **“没有测试项目”** — 建立了测试项目，新增解析器/写入器往返测试与网格线计算测试 |
| `3a026fe` | 10 | 新建文档被保存为 `#PLAYER 2`（Couple）的问题 |
| `3a026fe` | — | 网格线计算散落四处的问题 → 收拢至 `TimelineControlBase.EnumerateGridLines` 一处 |
| `3a026fe` | — | 各辅助窗口各自复制取消订阅代码的问题 → 收拢至 `OwnerObservingViewModel` |
| `6e8fcf8` | **20** | 保存非原子性的问题 → `SafeFileWriter`：写满临时文件后原子替换，并保留 `.bak` |
| `6e8fcf8` | **8·9·19** | 三项编码问题 → 仅读一次字节流按 BOM → UTF-8（严格）→ CP932/CP949 检测，将 `#WAV` 文件名在文件夹中实际存在的数量作为第一优先级依据，且保存沿用读取到的编码 |
| `6e8fcf8` | **11·1** | 两项 3 位键名问题 → 从键音表与音符键两侧联合确定 `keyWidth`，`GetNextWavKey` 也按谱面位数生成 |
| `6e8fcf8` | **16** | `#WAV` 路径被推测结果覆写的问题 → 仅当为推测路径时保存时写回原文 |
| `6e8fcf8` | **18** | `#RANDOM`/`#IF` 谱面被破坏 → 通过**禁止破坏性覆盖**使损坏降为 0；完整解析在 [A](#-a-条件块支持) 中完成 |
| `c910519` | **27** | 仅起音标记使用了 `i/(count-1)` 导致曲尾偏早 12~15ms 的问题，规则统一至 `OggPeakLoader.GetBucketRatio` |
| `c910519` | **21** | 播放途中异常直接导致应用崩溃的问题 |
| `c910519` | **22** | OGG 加载失败把原本正常的音源也一起清掉的问题 |
| `c910519` | **24** | 拖动定位时鼠标每移动一点就重开音频设备的问题 → 拖动中只移光标，松开时提交一次 |
| `c910519` | **29** | 缺少播放/停止按钮的问题（有命令却没有可点的按钮） |
| `c910519` | **7-1** | 只有在网格有焦点时 Delete·方向键才生效的问题，连同 Ctrl+S/O/N·Esc·Space 一并补齐 |
| `c910519` | **37** | 打开没有 BMS 的文件夹时把新音源套到旧谱面上的问题 |
| `14b1fc8` | **13** | 点 X 关闭窗口时未保存修改毫无警告直接丢失的问题 |
| `14b1fc8` | **26-6** | `ConfirmWindow` 只有二选一的局限 → 扩展为 保存/不保存/取消 三选一 |
| `14b1fc8` | — | 新增 dirty 追踪与标题栏显示（文件名 + `*`），顺手修掉未修改也弹确认框的问题 |
| `b48cc23` | **12·7-2·30** | 小节数没有明确归属的问题：以音频与谱面二者较大者为下限，并加上小节数输入框 |
| `b48cc23` | **4** | 方向键移动强制吸附当前网格的问题 |
| `b48cc23` | **5·6** | 成组移动只移动一部分或互相重叠覆盖的问题 → 只要有一个移不动就全体不动 |
| `b48cc23` | **23** | 删除键音后使用该编号的音符仍残留的问题 → 删除前先确认 |
| `b48cc23` | **7-4** | `【添加键音】` 静默失败的问题 |
| `f2a4ec5` | **14·35** | 没人读取变拍与 BPM 变化的问题 → 收拢至 `ChartTimeline`，网格、音符、点击、播放全部由此换算 |
| `f2a4ec5` | **31** | 横向缩放遗漏在 `AffectsMeasure` 外导致宽度不更新的问题 |
| `7d02c36` | **2·3** | “对齐网格”·“锁定垂直位置”复选框完全不起作用的问题 |
| `7d02c36` | **15** | “长按”·“隐藏”筛选永远筛不到的问题 → 没有对应音符前保持锁定 |
| `7d02c36` | **7-3** | 右键删除容差比放置宽 50 倍的问题 → 改为半格以内最近的一个 |
| `7d02c36` | **7-6** | 文件中的注释在保存时丢失的问题 |
| `7d02c36` | **26-1** | 重复 `#WAV` 保存时变成两行的问题 |
| `7d02c36` | **26-2** | 生成原文件中没有的空头字段的问题 |
| `7d02c36` | **26-3** | 第 1000 小节以上的行跑到头信息块里的问题 |
| `7d02c36` | **26-4** | 搜索窗口键位数在打开窗口那一刻被写死的问题 |
| `7d02c36` | **26-5** | 曲目标题含文件名非法字符导致保存对话框报错的问题 |
| `f33007e` | **33** | OGG 被完整解码两次且卡死窗口的问题 → 改为 `OggDecoder` 一次解码并放进 `Task.Run` |
| `f33007e` | **17** | 解码器输出略多于 `TotalSamples` 就导致整首歌加载失败的问题 |
| `f33007e` | **28** | 打开谱面时统计与调色板按键音数量反复重算的问题（301 次 → 2 次） |
| `4106152` | **36·26-7** | 编辑模式下无法选中音符且缺少 Ctrl/Shift 多选的问题 |
| `4106152` | **25-1** | 向视频控件每秒发送 30 次 IPC 的问题 → 改为每 0.2 秒一次 |
| `4106152` | **25-3** | 初始化途中卸载导致 WebView2 控制器泄漏的问题 |
| `4106152` | **32** | 将时间轴长度公式的第三套分支（`Bounds`）统一回标准公式 |
| `4106152` | **34** | README 写着与实际行为相反内容的问题（宣称支持混音播放 → 写明局限） |
| `4106152` | **7-5** | 保存成功提示 → 改用标题栏 `*` 消失来直观体现 |
| `4106152` | — | 为原本空壳的菜单项补全真实命令，清理未使用成员及 `.gitignore` 拼写错误 |
| `d297291` | — | 将每次渲染新建的画笔与画刷改为共享 |
| `8b44887` | **D** | 视口剔除及渲染/集合分配优化（可见区域网格/音符/波形渲染、消除 `Notes` 数组分配、`NoteStats` 单趟遍历） |
| `594d4f5` | **B** | 键音 WAV/OGG PCM 预解码与多通道（`KeySoundPlayer`）混音播放支持（和弦及连续发声） |
| `7ec07f1` | **A** | 条件块（`#RANDOM`/`#IF`/`#SWITCH`）分支上下文（`BranchId`）保留与按分支写出安全保存 |
| `10e1937` | **D** | 全面移除不稳定的手动视口剔除，恢复渲染完整性（确保网格线与音符 100% 完整绘制） |
| `ea93c56` | — | 移除工具栏多余的播放/停止按钮（三角/方块）以精简界面 |
| `f8756bd` | **B** | `KeySoundPlayer` 直接控制非托管原生头指针并支持 `WAVE_FORMAT_EXTENSIBLE`，稳定键音发声 |
| `b784684` | **F** | 新增 **🎛️ 控制面板**：选中轨道/键音行在网格上批量选中并聚焦、键音试听、批量替换编号、确认后批量删除（📊 统计窗口保持只读，统计逻辑继承自 `NoteStatsViewModel` 同一处） |
| `b784684` | — | `LaneNoteStat` 的 `LaneId` 被填入 `lane.Header` 的问题 → 分开保存通道号与显示名 |
| `b784684` | — | 36 进制键音编号规则在各个视图模型各自复制一份的问题 → 收拢至 `Services/WavKey` |
| `b784684` | — | 网格选中音符高亮色由黄色改为 **红色**（框选矩形仍为黄色） |
| `57940eb` | **v0.1.2** | 统一波形桶索引↔时间规则并修复瞬时峰值遗漏 |
| `48d334a` | **v0.1.3** | 支持音源偏移（Audio Offset）并新增 `【⚡ 自动对齐偏移】` 功能 |
| `cd9c26a` | **v0.1.3** | 拓宽搜索/删除/替换窗口中按小节移动复制控件的宽度（修复 3 位数被截断的问题） |
| `7eceeee` | — | 将 `MainWindow` 代码后置拆分为 6 个分部文件重构 |
| `74a3d93` | — | 将 `BmsParser` 拆分为 5 个分部文件重构 |
| `aaea4d7` | **v0.1.4** | 新增基于游戏配置文件的长按/Gate/Fairy 自动配对与网格主体（Body）渲染支持，建成 306 个测试 |
| `aa685e4` | **S-1** | 遇到一个异常应用就直接闪退的问题 → 由 UI 线程全局处理器接管，停播并紧急保存后询问【继续作业】/【关闭】 |
| `aa685e4` | **S-2** | 错误日志写到 exe 目录失败时连带掩盖原异常的问题 → 改向 `%LocalAppData%` 的 `logs` 逐条写入且绝不抛异常 |
| `aa685e4` | **S-3** | 没有自动保存的问题 → 每 2 分钟自动保存，异常退出后下次启动询问恢复（[G](#-g-安全机制)） |
| `aa685e4` | **S-4** | 连点两次保存会连唯一 `.bak` 也盖掉的问题 → 将覆写前原文件存入保存历史（每种最近 10 份） |
| `aa685e4` | **S-5** | 搜索窗口的批量删除与批量改号不确认直接执行的问题 → 超过 20 个先弹窗询问 |
| `aa685e4` | **S-7** | 退出时仅等待混音线程 300ms 就释放缓冲区的问题 → 改为仅在确认线程结束后才释放 |
| `aa685e4` | — | 新增 28 个测试（306 → **334 个**），使用无头窗口验证异常能否上抛全局处理器以及恢复窗口能否实际弹出并还原 |
| `8058cef` | **H-1** | 连续打开文件夹时上一首歌的音视频会挂到下一张谱面的问题 → 仅在文档与请求编号仍匹配时挂载，状态栏显示“⏳ 正在读取音源…” |
| `8058cef` | **H-2** | 音源比小节数更长的谱面中点击曲尾落在末格的问题 → 由 `ChartTimeline` 计算小节数，超出小节数不落子 |
| `8058cef` | **H-3** | `#PLAYER 4`·`#RANK 4` 打开保存后变成 3 的问题 |
| `8058cef` | **H-4** | 曲目文件夹名恰好是别的游戏名字时被误判的问题 → 曲目文件夹放到最后检查 |
| `8058cef` | **H-5** | 配置文件 JSON 里一个 `null` 就让应用启动不了的问题 |
| `8058cef` | **H-6** | 搜索窗口“长按”筛选锁定在开窗期间不解除的问题 |
| `8058cef` | **H-7** | 紧急保存失败时错误窗口却显示“没有未保存更改”的问题 |
| `8058cef` | — | 新增 21 个测试（334 → **355 个**） |
| `859db1b` | **I-1** | 单行小节号过大导致谱面打不开的问题 → 超出 9999 或 int 范围仅保留原文 |
| `859db1b` | **I-2** | 键名用 `ToUpper()` 导致土耳其语区域下 `0i` 变 `0İ` 的问题 → `ToUpperInvariant()` |
| `859db1b` | **I-3** | 搜索窗口小节范围截止于 999 的问题 → 9999 |
| `859db1b` | **I-4** | 检测到长按就会解锁但结果永远 0 个的“隐藏”筛选 → 仅存在隐藏音符时解锁 |
| `859db1b` | **I-5** | 时间轴长度公式多处拷贝（窗口·测试） → 收拢至 `TimelineControlBase.ComputeTimelineLength` 一处 |
| `859db1b` | **I-6~I-10** | `.ogv` 过滤器缺失 · 关闭时漏掉保存警告 · 防抖定时器清理 · 菜单助记符 · `pathHints` 去重 |
| `859db1b` | — | 新增 14 个测试（355 → **369 个**） |
| `13f33bf` | **P-1** | 播放中想点击停止却误放/误删音符的问题 → Tunnel 阶段设 `e.Handled = true` 并加 ViewModel 提前返回防护 |
| `13f33bf` | **S-8** | 播放中打开别的谱面或新建文档时未停止播放的问题 → 进入 `ResetDocumentState` 时调用 `StopPlayback(resetCursor: true)` |
| `13f33bf` | **S-9** | 停止播放后键音余韵仍响的问题 → `StopPlayback` 时联动 `_keySoundPlayer.StopAll()` |
| `13f33bf` | **P-8** | 播到曲尾后再点播放会在第一帧直接停下的问题 → `Play()` 处于曲尾时从 0 秒起播 |
| `13f33bf` | — | 新增 7 个测试（369 → **376 个**）：P-1 UI/ViewModel 测试、S-8 重置测试、S-9 余韵停止测试、P-8 曲尾重播测试、30 种真实游戏 BMS 谱面 ViewModel 加载与 UI 渲染冒烟测试；修正 `AudioOffsetTests` 谱面字符串的反引号换行（`` `r`n ``）为 `\r\n` |
| — | **K-1 (第 4 项)** | 修复网格拖动定位与播放条自动滚动遗漏音频偏移（`AudioOffsetSeconds` / `PlaybackCursorRatio`）的问题 |
| — | **K-2 (第 5 项)** | 修复打开无音源文件夹时残留上一首 OGG 的问题（实现 `ClearOgg()`，在 `媒体(_M)` 菜单新增【移除 OGG】） |
| — | **K-3 (第 6 项)** | 为复选框标签上的 `(G)` / `(D)` 补齐快捷键绑定（`Key.G` -> 切换对齐网格、`Key.D` -> 切换锁定垂直位置） |
| — | **K-4 (第 7 项)** | 修复 `BmsParser.BuildFileNameIndex` 遇到无权限子文件夹或 ReparsePoint 时打开失败的问题（启用 `EnumerationOptions`） |
| — | **K-5 (第 8 项)** | 修复 `_keySoundPlayer.PreloadAsync` 未拷贝集合快照导致的多线程枚举异常（`.ToArray()`） |
| — | **K-6 (第 10 项)** | 将与行为不符的旧代码注释（`BmsChart`、`BmsParser.Patterns`、`NoteGridControl`、`OggPeakLoader`）更新为当前实现规格 |
| — | **K-7 (P-2)** | 修复工具栏/侧边栏按钮及开关抢占焦点阻碍 Space 播放/停止的问题（`Focusable="False"`，优化 Space 分支） |
| — | **K-8 (P-3)** | 修复辅助窗口（调色板、搜索、控制面板、统计）处于激活状态时按 Space 无法控制主窗口播放/停止的问题 |
| — | **K-9 (P-4)** | 修复修改键音后旧声音缓存不散的问题（新增 `KeySoundPlayer.ClearCache()` 并在重置文档状态时自动调用） |
| — | **K-10 (P-5)** | 播放中编辑音符时实时更新 `_playbackNotes`（在 `NotifyNotesChanged` 内实时同步） |
| — | **K-11** | 彻底抑制构建警告 MSB3277（在 `.csproj` 中配置 NoWarn / MSBuildWarningsAsMessages，实现 0 警告） |
| — | — | 新增 2 个测试（**443 个**通过） |

---

## 🎧 J. 播放与编辑安全性紧急补丁

* **P-1（防数据污染）**：
  - **症状**：✏️ 编辑模式下播放中试图点击画面停止时，点击事件透传到网格控件导致误放意外音符或（右键时）误删现有音符。
  - **解决**：在 `MainWindow.Scrubbing.cs` 的 `OnWindowPointerPressedTunnel` 中停止播放时设置 `e.Handled = true;`，彻底阻断向子控件的路由事件；同时在 `MainWindowViewModel.Editing.cs` 的 `PlaceNote` 与 `RemoveNote` 中也做了若 `IsPlaying` 则立即 `return` 的双重防护，并在 `WindowSmokeTests` 中添加无头窗口事件测试验证点击后音符数不变。
* **S-8（漏停播放）**：
  - **症状**：播放中通过 `Ctrl+O` 打开其他 BMS 或新建文档时，上一首的背景音与键音并未停止，继续发出杂乱声音。
  - **解决**：在所有打开/新建文档路径的公共初始化函数 `ResetDocumentState()` 入口处调用 `StopPlayback(resetCursor: true)`，确保彻底中止播放。
* **S-9（键音余韵继续响）**：
  - **症状**：停止播放或拖动定位时背景音虽然停了，但已被触发的长键音 PCM 缓冲区仍会继续发声。
  - **解决**：在 `MainWindowViewModel.Playback.cs` 的 `StopPlayback(bool)` 内部调用 `_keySoundPlayer.StopAll();` 立即清理活跃声部，并在 `PlaybackSpeedAndKeySoundTests` 中新增合成 WAV 发声后停止时活跃声部归零的验证测试。
* **P-8（曲尾播放回绕）**：
  - **症状**：播放到曲尾后再按 Space 时光标仍停在末尾，导致在第一帧立刻停住无法继续播放。
  - **解决**：在 `MainWindowViewModel.Playback.cs` 的 `Play()` 入口处若光标位于曲尾（-0.05 秒以内）则重置为从 0 秒起播，并在 `PlaybackSpeedAndKeySoundTests` 中新增曲尾起播测试。
* **多线程渲染并发稳定性（Avalonia Thread Affinity）**：
  - **症状**：后台 xUnit 测试线程若先引用了 `NoteGridControl` 从而先初始化静态画刷（`SolidColorBrush`），随后在 UI 线程执行无头渲染时就会抛出 "The calling thread cannot access this object because a different thread owns it" 异常导致整批 UI 测试连锁失败。
  - **解决**：为 `NoteGridControl.cs` 与 `OggWaveformControl.cs` 中全部 `static readonly` 画刷与画笔加上 `.ToImmutable()`，冻结为跨线程安全的 `Immutable` 实例共享。全部 376 个单元/UI 测试 100% 通过。
* **30 种真实游戏谱面端到端加载与 UI 渲染验证**：
  - **内容**：除虚拟测试数据外，还将本机安装的 30 个真实游戏谱面（Sixtar Gate STARTRAIL 15 首、GUNVOLT RECORDS Cychronicle 5 首、Sixtar Gate STARGAZER 3 首、Muse Dash 4 首、DEFLATE 1 首、UNBEATABLE/ADOFAI 2 首）绑定至 `MainWindowViewModel.LoadBms` 与 Avalonia `MainWindow`，验证直到无头渲染（`ShowAndDraw`）均无异常通过（`WindowSmokeTests.cs`）。

---

## 🔧 K. 实用性·播放稳定性与构建环境改善（2026-11-07）

* **第 4 项（修复网格拖动与光标跟随漏算偏移）**：
  - 与波形控件不同，主窗口网格表面拖动定位（`ScrubFromEditorSurface`）与播放条视口自动跟随（`FollowPlaybackCursorIfNeeded`）遗漏了 `AudioOffsetSeconds`，导致开启偏移时位置错位；通过统一使用 `vm.PlaybackCursorRatio` 与修正偏移公式解决。
* **第 5 项（解决打开无音源文件夹残留音源的问题）**：
  - 打开只有谱面没有 OGG 音源的文件夹时，上一首歌的音频与波形会残留下来。实现 `vm.ClearOgg()` 在无音源时立即清空，并在 `媒体(_M)` 菜单新增【移除 OGG】项。
* **第 6 项（绑定 (G) / (D) 快捷键）**：
  - 将复选框标签中写明的 `对齐网格(G)` 与 `锁定垂直位置(D)` 真正绑定到 `HandleEditorKey`，分别按 `Key.G` / `Key.D` 切换 `SnapToGrid` 与 `LockVerticalPosition`。
* **第 7 项（增强无权限子文件夹访问稳定性）**：
  - 修复 `BmsParser.BuildFileNameIndex` 遍历子文件夹时遇到无权限目录或符号链接（ReparsePoint）抛出 `UnauthorizedAccessException` 导致谱面打不开的问题，改用 `EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }` 安全绕过。
* **第 8 项（修复键音异步预加载集合并发安全）**：
  - 调用 `_keySoundPlayer.PreloadAsync` 时原本直接把 `Chart.WavTable.Values` 传到后台可能触发 `Collection was modified`，改为先 `.ToArray()` 生成安全快照再传入。
* **第 10 项（同步过时代码注释）**：
  - 将虽已支持条件块却仍写着“阻止保存”的 `BmsChart.HasConditionalBlocks`、仍写着“暂不解析”的 `BmsParser.Patterns`、写着“编辑在下一阶段扩展”的 `NoteGridControl`、写着“先解码 OGG”的 `OggPeakLoader` 注释更新至与当前实现一致。
* **P-2（消除 Space 键焦点抢占干扰）**：
  - 为工具栏与侧边栏按钮、复选框、开关统一加上 `Focusable="False"`，在 `OnKeyDown` 中除处于文本输入（`TextBox`/`NumericUpDown`）外一律优先由 Space 执行播放/停止。
* **P-3（辅助窗口支持 Space 键控制播放/停止）**：
  - 即使键音调色板（`WavPaletteWindow`）、音符搜索（`NoteSearchWindow`）、控制面板（`ControlPanelWindow`）、音符统计（`NoteStatsWindow`）处于开启激活状态，按 Space 也能即时联动主窗口播放/停止（`vm.Owner.TogglePlaybackCommand`）。
* **P-4（支持手动及按文档清理键音缓存）**：
  - 在外部 DAW 修改 WAV 或打开新文档后不残留旧声音：实现 `KeySoundPlayer.ClearCache()` 并在 `ResetDocumentState()` 中自动调用。
* **P-5（播放中编辑音符时实时刷新待播列表）**：
  - 在播放途中新增、删除、移动音符时，只要处于 `IsPlaying` 状态就在 `NotifyNotesChanged()` 中实时重新排序更新 `_playbackNotes`，避免已删音符继续发声或排序错乱。
* **彻底抑制构建警告 MSB3277**：
  - 在 `bms editer.csproj` 与 `bms editer.Tests.csproj` 中配置 `<NoWarn>$(NoWarn);MSB3277</NoWarn>` 与 `<MSBuildWarningsAsMessages>$(MSBuildWarningsAsMessages);MSB3277</MSBuildWarningsAsMessages>`，彻底消除 WebView2 带来的无用构建警告（警告数清零）。
* 新增 2 个测试（**443 个**通过）。

---

## 🚀 L. 掉帧与播放瓶颈全面排查（2026-11-09）

播放光标移动单帧耗时（约 1 万音符、Debug 构建、无头渲染）：**11.06ms → 1.13ms**。可通过 `PerformanceBenchmarkTests` 复测。

**渲染**
* **将播放光标拆进专用层**：此前光标位置带有 `AffectsRender`，导致每次播放嘀嗒都会重录全部音符、网格、波形与标签。现在只在轻量子图层中绘制光标并只移动该图层（`TimelineControlBase.PlaybackCursorLayer`）。
* **网格线只遍历屏幕可见区间**：将每帧从第 0 格一路扫到曲尾、跳过屏幕外元素的循环，改为从进入视口的第一格起算并在离开视口时停止。
* **对按时间排列的音符索引执行二分查找**：将每次遍历所有音符并按字符串匹配轨道的方式改为索引（`NoteRenderIndex`），仅在音符数组或时间轴变化时重建。
* **消除滚动时的无效重录**：只要当前可见区域仍在已绘制缓存范围（视口 + 缓冲区）内就不再重绘。
* 缩小起音标记遍历范围、移除每帧新建画笔/画刷、`ChartTimeline.MeasurePositionAt` 改为二分查找、WebView2 边界仅在数值变化时更新。

**播放·音频**
* **提升播放定时器优先级**：默认的 `Background` 优先级容易被输入和布局挤占，导致滚动时出现光标与键音卡顿。提升为 `Render` 优先级 16ms；光标本身按屏幕帧率刷新（`RequestAnimationFrame`），定时器保留用于窗口被遮挡时兜底。
* **P-10** 消除 UI 线程同步解码。播放中跳过尚未解码的键音（`ScheduleIfDecoded`），试听则待解码完成后立即播放；若单帧滞后超过 0.25 秒则丢弃过期音符。预加载并行执行，并在打开新文档时中止。
* **P-9** 播放期间保持设备开启 + **按采样精准预约**。若只是把设备开着，3 个静音缓冲区（120ms）会始终堵在队列里反而拖慢键音（在 `d7775f9` 中从 37ms 恶化到 111ms 后经实测定位）。现改以设备播放位置为基准提前 0.25 秒预约键音，混音器精确合入对应帧。若起点紧随其后就有音符，则在背景音前垫入 0.2 秒静音以确保首音也能被预约（若无则直接播放）。
* **修复键音尾部最多被截断 40ms 的 Bug**（此前在最后一个声音尚未播完时就关闭设备）。改为非播放状态下等最后一个声音播完再立即关闭设备，同时避免试听声音排在静音队列后面；一并修复了短于 40ms 的试听声音完全听不到的 Bug。曲目自然播完时不截断最后一个键音的余韵，也不播放曲尾之后的音符。
* **P-11** 相加后接入软限幅器，阈值（约 85%）以下的采样保持原样无损。
* **P-7** 因设备出错无法启动播放时弹出提示窗口。
* **修复曲尾仍停留在播放状态的问题**：仅比对位置容易因浮点误差或驱动上报值导致达不到曲长，现同时检查设备的播放完成标志。
* 提高混音线程优先级、拦截停止后瞬间插入的声音、改为共享文件模式避免解码器锁死文件。

**加载·编辑**
* 将 `LoadOggAsync` 的波形计算真正移入后台线程（此前与注释描述相反，其实跑在 UI 线程）；消除每帧 64 位除法。
* 批量删除 O(N²) → O(N)；将自动保存写盘移到后台线程（此前正是每 2 分钟卡顿一下的元凶）。
* 按键音编号缓存长按角色分类；解析器对数据行跳过头信息正则；子文件夹索引改为按需建立。
* 修复弹出确认框期间如果在调色板选中了其他键音，列表会误删错项的 Bug（`RemoveWavAsync`）。

新增 30 个测试（**476 个**通过），包含拉起真实窗口与真实音频设备验证光标推进与曲尾停止的集成测试。

**实测**（真实桌面窗口，使用进程回环录制真实输出：左声道背景音滴答声与右声道键音滴答声的时差）

| 指标 | 之前（`05003e5`） | 现在 |
|---|---|---|
| 键音延迟平均值 / 标准差 | 37.4ms / 9.6ms | **0.9ms / 0.1ms** |
| 0.5 倍速键音延迟 | 未测 | 0.9ms |
| 300ms 试听音的实际长度 | 268.5ms | 300.0ms |
| 真实乐曲播放嘀嗒间隔（中位数） | 45.9ms | 9.6ms |
| 光标卡住未动的帧数 | 1097 / 1539 | 5 / 1970 |
| 真实乐曲帧间隔 p99 | 30.5ms | 11.1ms |
| 跳至曲尾前 4 秒至自动停止耗时 | 4.051s | 4.016s |
| 单一键音与背景音的音量比 | 1.0 | 1.0 |

实测曲目：STARTRAIL《シルエット》（1082 音符，含视频）。该电脑屏幕刷新率约 100~170Hz。

边界区间（5 个起播位置各测 10 次，取起播后前 3 音共 30 个）：仅靠预约时首音有 6 次漏响、4 次偏慢 39~79ms；加上曲首垫静音后漏响 0 次，平均 -0.1ms，最大 1.7ms。
点击停止的那一刻，已经写进混音器队列的声音（最多 120ms）无法撤回，会播完当前缓冲。

---

## 🎨 M. rhythm bms editer 更名、应用图标重制及全面审计修复（2026-11）

共 480 个单元与冒烟测试 100% 通过。

### 1. 品牌与视觉形象全面重塑
* **应用更名**：将产品名称、窗口标题、错误日志、安全机制提示文案与 AppData 存储路径统一更名为 `rhythm bms editer`。
* **重制高清多尺寸应用图标**：
  - `Assets/icon.png`：绘制 1024x1024 高清霓虹风格图标，融合音游转盘与时间轴主题。
  - `Assets/icon.ico`：打包 Windows 标准全尺寸（16x16, 32x32, 48x48, 64x64, 128x128, 256x256）优化 ICO。
* **AppData 存储目录自动迁移**：
  - 将默认数据目录迁至 `%LocalAppData%\rhythm bms editer`，若检测到旧版 `%LocalAppData%\bms editer` 目录，则自动迁移原有配置、恢复快照与日志（`AppDataPaths.cs`）。

### 2. 全面审计 Bug 修复与安全性强化
* **M-1：#SWITCH/#CASE/#DEF 条件分支隔离与结束还原修复（严重 🔴）**
  - 修复原解析器解析 `#SWITCH` 语句时每遇到 `#CASE` 不断递增分配新 `BranchId`，而在遇到 `#ENDSW` 时却未恢复上一层分支 ID，导致条件块之后所有普通音符被最后一个 Case 的 `BranchId` 永久污染的致命 Bug。
  - 引入 `switchStack`（`Stack<bool>`），在切换 Case 时安全弹出上一个分支 ID，并在 `#ENDSW` 时准确恢复为父级/默认分支（0）。
* **M-2：键音列表（`BmsWavItem`）缺失与推测路径状态徽章可视化**
  - 为磁盘上不存在实际文件的键音标注 ⚠️（无文件）警告徽章，为通过子文件夹递归检索推测出的文件标注 🔍（推测路径）徽章。
  - 加载键音时统计缺失文件数量并提示。（该提示此前其实并未在任何地方显示，后在 N-4 中移至状态栏）
* **M-3：新增 BGM 与键音独立音量控制功能及 UI 滑块**
  - 在侧边栏播放控制区新增 BGM 音量与键音音量滑块（0% ~ 100%）。
  - 通过 `OggAudioPlayer` 的 `waveOutSetVolume` Win32 API 与 `KeySoundPlayer` 的混音增益实现即时音量平衡调节。
  - ⚠️（于 Q-3 纠正）`waveOutSetVolume` 作用于整个进程音频会话，**并非真正独立**；调低背景音时会按相同比例削减键音。
* **M-4：文件/文件夹对话框记住上次路径（RememberFolder）与拖放支持**
  - 打开文件、打开文件夹、加载 OGG/视频时记住用户上次访问的目录，作为下次对话框的默认起始位置（`SuggestedStartLocation`）。
  - 接入基于 Avalonia 12 现代 `IDataTransfer` 的处理器，支持将 BMS/BME/BML 谱面、文件夹、OGG 音源、视频文件直接拖放进编辑器主窗口打开。

---

## 🔍 N. 全文件审计·瓶颈改善（2026-11-14）

共 507 个单元与冒烟测试通过（新增 18 个回归测试位于 `AuditRegressionTests`）。

### 1. 仓库卫生
* **N-1：双 CR 换行符规范化**：`KeySoundPlayer.cs`、`BmsParser.cs`、`MainWindow.axaml` 等 7 个文件以 `\r\r\n` 保存，导致 git 将其视为二进制文件（`-text`），使得 `ef66b44`、`6b26505` 的 diff 显示成整文件替换。现已统一换行符并加入 `.gitattributes`（`* text=auto`）防止复发。
* **N-2：MainWindow 分部类缩进修正**：虽然使用了 file-scoped namespace，成员却仍缩进 8 格。已仅修正空格缩进。

### 2. 瓶颈
* **N-3：打开文档时长按配对重复跑 4~5 次的问题**：音符通知、替换键音列表、应用配置文件各自触发了 `RecomputeHolds`。通过 `DeferHoldRecompute` 在打开过程中延迟触发，改为最后统一计算 1 次。
* **N-5：长按配对 O(N²)**：`NearestUnconsumedTail`（DEFLATE·STARGAZER）与 `NearestTailShared`（GUNVOLT）每次从起点都从头遍历终点列表。由于起点按时间有序，前一个起点跨过的终点对后面的起点同样可跨过，因此改为顺序接着往后扫描。在 2 万起点·2 万终点的布局下从 5 秒降至瞬时完成，并通过随机输入与原全量扫描对照确认结果完全一致。
* **N-6：播放期间为每个未解码键音重复发起 `Task.Run`**：指向同一个文件的音符每帧都会多提交一个任务，大量任务阻塞在 `Lazy` 锁上耗尽线程池。现改为每个文件最多只发起一个任务（`_decodesInFlight`），用户手动触发的试听不受限制。
* **N-7：框选范围重新计算全曲所有音符的时间**：每次松开鼠标都对所有音符调用 `SecondsAt` 和字符串匹配轨道。改用渲染索引（`NoteRenderIndex`）二分查找，仅检查与选框矩形相交的区间，所用坐标也与屏幕绘制完全一致。
* **N-8：解析器逐行文化比较与正则表达式开销**：`line.StartsWith("#")` 默认按当前文化区域比较导致逐行变慢，改为字符重载；控制行不再连续跑六遍正则，改用 `ControlFlowRegex` 捕获的控制关键字分派。
* **N-9：OGG 解码 PCM 转换**：不再逐字节写入，而是直接以 `short` 写入（产出字节完全相同）。

### 3. Bug
* **N-4：打开警告从未真正显示出来的问题**：缺失键音数量和“文件夹中有多张谱面已自动挑选其中一张”的提示虽然写入了 `LastWarningMessage`，但打开流程里没人展示，下次保存又将其覆盖，文件夹警告甚至是在打开**之前**写入又马上被打开流程清掉。现已全部迁至状态栏 `DocumentNotice`，新建或打开其他文档时自动清除。
* **N-10：`ChartTimeline.SecondsAt` 没有上限**：遇到一个极大值小节位置时边界表会无限增长（无穷大或 NaN 甚至直接抛异常）。现与 `MeasurePositionAt` 同样在上限处停止。
* **N-11：打开非 OGG 文件后文件句柄保持锁定未释放的问题**：`VorbisReader` 构造函数抛异常时没人关闭流。现已妥善关闭。
* **N-12：视频预览卸载后重新挂载不再显示的问题**：`Dispose` 标记一直残留未重置，现改为重新挂载时恢复；且没有视频时播放帧不再拼装脚本字符串。

### 4. 整理
* 将从文件夹筛选谱面/音源/视频的规则（`FindFilesInFolder`·`PickByFolderName`）与扩展名比对（`HasExtension`）统一至一处（此前混用了 `ToLowerInvariant` 与 `OrdinalIgnoreCase`）。
* 删除不再使用的 `NoteGridControl.ComputeNoteTPos`·`FindLaneIndex`，整理 `OggAudioPlayer.Play` 缩进。

---

## 🔧 O. 全代码库重构、瓶颈消除与 Undo/Redo 实现（2026-11-14）

共 511 个单元与冒烟测试通过（含 4 个新回归测试，0 构建警告）。

### 1. 结构重构与去重
* **O-1：`NoteGridControl` 拆分为 3 个文件并引入 `HoldProblemRenderIndex`**：
  - 将原本 943 行的单文件 `NoteGridControl.cs` 拆分为渲染（`NoteGridControl.cs`）、索引与坐标缓存（`NoteGridControl.Indexing.cs`）、指针输入与拖动框选（`NoteGridControl.Input.cs`）。
  - 新增 `HoldProblemRenderIndex` 与共用二分查找辅助方法 `FindFirstVisible`，消除了每帧渲染 `DrawHoldProblems` 反复调用 `timeline.SecondsAt` 与查找轨道的瓶颈。
* **O-2：合并 `WinMmNative`**：
  - 将重复声明在 `KeySoundPlayer.cs` 与 `OggAudioPlayer.cs` 中的 Win32 `winmm.dll` 常量（`WHDR_*`, `TIME_*`, `SND_*`）、结构体（`MmTime`, `WaveFormat`, `WaveHeader`）和 `[LibraryImport("winmm.dll")]` 方法统一收拢至 `bms editer/Services/WinMmNative.cs`。
* **O-3：统一时间轴拖动定位数学计算与辅助窗口输入帮助类**：
  - 将散落在 `OggWaveformControl.RequestScrub` 与 `MainWindow.ScrubFromEditorSurface` 中含偏移计算拖动比例的公式统一收拢至 `TimelineControlBase.PositionToAudioRatio`。
  - 将 4 个辅助窗口（`NoteSearchWindow`, `WavPaletteWindow`, `ControlPanelWindow`, `NoteStatsWindow`）与 `MainWindow.Input.cs` 的通用快捷键及基于视觉树祖先节点的输入焦点判断（`IsWithinTextInput`/`IsWithin<T>`）统一收拢至 `bms editer/Views/ToolWindowInputHelper.cs`，防止焦点在 `NumericUpDown` 内部输入框时误触发 Space 或快捷键。

### 2. 瓶颈改善
* **O-4：优化解析器、解码器与长按字典热点路径**：
  - 在 `BmsParser` 第 1 阶段与 `IsConsumedHeader` 中优先对占头行绝大多数（95%+）的 `#WAV` 做首字母分支，并通过首字符 switch 省掉 10 次多余的正则匹配。
  - 在 `BmsParser.Parse` 与 `BmsParser.Channels` 中先用 `IsZeroSlot` 识别空槽位（`"00"`, `"000"`），省去 `Substring`·`ToUpperInvariant` 字符串分配与临时 `List<string>` 创建。
  - `WavDecoder.DecodeOgg` 与 16 位 PCM `ExtractFrames` 改用 `MemoryMarshal.Cast<byte, short>` 直接转换，消除 `short[]` 中间拷贝分配（`Buffer.BlockCopy`）。
  - 用 `_wavTextsCache` 缓存 `MainWindowViewModel.Holds.BuildWavTexts()`，避免每次编辑音符都要为 `WavList` 新建 `Dictionary<string, string>`，仅在 `WavList.CollectionChanged` 与 `ResetDocumentState()` 时失效。

### 3. 制谱功能 & 测试卫生
* **O-5：全音符编辑 Undo / Redo（`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`）**：
  - 新增 `MainWindowViewModel.UndoRedo.cs`，基于值类型快照（`NoteSnapshot[]`）为 `PlaceNote`·`RemoveNote`·`DeleteNotes`·`MoveSelectedNotes`·`ReplaceWavKey`·`CopyNotesByMeasureOffset` 6 大编辑路径提供最多 100 步撤销/重做并还原音符选中状态。
  - 在 `MainWindow.axaml` 的 `编辑(_E)` 菜单添加 `撤销(_U)`·`重做(_R)`，并在 `MainWindow.Input.cs` 与全部 4 个辅助窗口（`ToolWindowInputHelper`）中均支持快捷键。
* **O-6：测试临时文件夹清理（`IDisposable`）**：
  - 修复 `AudioOffsetTests` 与 `WindowSmokeTests`，确保在 `Dispose()` 中清理其在 `%TEMP%\bms-editer-tests` 下创建的临时目录。

### 4. 审计后续（2026-11-14）
* **O-7：将 Undo 历史内存占用减半**：
  - 此前每条历史同时保存编辑前、编辑后两份全曲音符数组，1 万音符的曲子攒满 100 步要占约 95MB（3 万音符约 290MB）。
  - 连续编辑时本次的“编辑前”恰等于上一条记录的“编辑后”。`RecordNoteHistory` 经比对一致后直接复用上一条记录的数组；撤销后再新编辑时也与留下的最后一条记录共享。
* **O-8：播放期间禁用撤销与重做**：
  - `Undo()`/`Redo()` 在播放中本就不会执行任何动作，但 `CanUndo`/`CanRedo` 未检查播放状态导致菜单仍是亮的。现改为 `IsPlaying` 时禁用，并在 `OnIsPlayingChanged` 中刷新命令状态。
* 新增 2 个回归测试（`AuditRegressionTests`），共 513 个通过。

---

## 🧱 P. 全文件审计、更新耐受性强化与 v0.1.7 发布（2026-11-24）

共 **539 个**单元与冒烟测试 100% 通过（新增 10 个回归测试，0 构建警告）。

### 1. 致命 Bug 及音频·恢复·UI 耐受性强化
* **P-1（致命）：修复修改 BPM 后播放崩溃抛出 `IndexOutOfRangeException` 的问题**
  - 修复 `MainWindowViewModel.InvalidateTimeline()` 只清空 `_sortedNoteSecondsCache` 却保留 `_sortedNotesCache`，导致修改 BPM 后重新播放时 `_playbackNoteSeconds` 变成空数组的缺陷；在播放途中修改 BPM 时也会立即重建 `_playbackNotes`/`_playbackNoteSeconds`。
* **P-2：防止 `KeySoundPlayer` `waveOut` 出错时混音线程永久死锁**
  - 当 `WaveOutPrepareHeader`/`WaveOutWrite` 返回失败（`!= 0`）时，调用 `CloseWaveOut()` 并在下一轮循环重新打开设备自愈。
* **P-3：强化 `DocumentSnapshotStore` 恢复编码与原子刷盘**
  - 在 `SnapshotInfo.GetEncoding()` 中确保注册 `CodePagesEncodingProvider`，防止刚启动应用立即恢复 CP932/CP949 时编码丢失；并在 `WriteAtomically` 中加入 `Flush(flushToDisk: true)` 与 `CopyBeforeOverwrite` IO 异常防护。
* **P-4：`VideoPreviewControl` `ScrollViewer` 相交裁剪（25-2）与 WebView2 COM 耐受性**
  - 订阅祖先 `ScrollViewer.ScrollChanged`、`TopLevel.ScalingChanged`、`Window.PositionChanged`，在 `UpdateBounds()` 中将 `_controller.Bounds` 按祖先视口与窗口边界交集裁剪。
  - 增加 WebView2 COM 调用异常防护、`ProcessFailed` 处理、`ExecuteScriptAsync` 未观测异常拦截，并修正 `Render()` 使用局部坐标（`new Rect(Bounds.Size)`）。
* **P-5：`WavDecoder`·`OggDecoder`·`OggAudioPlayer`·`ChartTimeline`·`BmsParser`·`BmsWriter` 输入耐受性**
  - 修复 `WavDecoder.DecodeOgg` 剩余采样索引错误、支持 `data` 块在前的 WAV、对未支持区块改用 `stream.Seek`（消除无用堆分配）以及 `NaN`/溢出防护。
  - `OggDecoder`/`OggAudioPlayer` 改用基于 `long` 的缓冲区与偏移计算，并加入 0 声道防护。
  - `BmsParser`/`ChartTimeline` 加入 `double.IsFinite`·`NaN` 防护及非法 `#WAV` 路径异常防护。
  - `BmsWriter` 防止 2 位/3 位相同编号（`01`/`001`）的 `#WAV` 重复输出；修复 `UidTypeResolver` 大小写比较并设置正则超时（防 ReDoS）。
  - `AppDataPaths` 使用 `Lazy<string>` 单次迁移、`ErrorLog` 使用 `FileMode.CreateNew` 原子创建、`WavKey.Format` 增加负数与越界防护。

### 2. 瓶颈消除及编辑·易用性改善
* **P-6：消除 `PlaceNote` / `RemoveNote` O(N) 线性扫描** — 引入 `(LaneId, Measure)` 惰性分桶缓存，并防止重复点击相同键音时误标 Dirty。
* **P-7：缓存 `BmsWavItem.IsMissing` & 预缓存 `HoldRenderIndex` 画刷/画笔 & 缓存 `NoteStatsViewModel` 文件名映射** — 消除 UI 绑定期间重复执行 `File.Exists()` IO 与每帧 `lock`/字典查找。
* **P-8：`MainWindowViewModel` 状态与数值稳定性** — `ClearOgg()`/`Dispose()` 时使进行中的 OGG 加载失效、`UndoRedo` 时同步恢复 `MeasureCount`、为关键数值属性（`Bpm`·`PlaybackSpeed`·`AudioOffsetMs`·`BeatSplit`·`GridMeasure`·`RowHeight`）加上 `IsFinite` + `Math.Clamp` 防护、将 `AutoSaveInBackgroundAsync` 写会话文件也放入后台线程。
* **P-9：解决剩余 UX 项目** — 窗口标题并列显示曲目文件夹名（`S-13`）、无背景音播放时在状态栏提示（`P-7`）、搜索窗口切换 3 位谱面时自动将 `WavKeyTo` 更新为 `"ZZZ"`、补全 `PointerCaptureLost` 恢复、为 `HandleEditorKey` 增加修饰键检查、`WavPaletteWindow` 联动记住上次文件夹、将 `MainWindow.axaml` 的滑块统一为 `Focusable="False"`。
* **P-10：修正 PUMP IT UP RISE 5 键通道映射（`16, 11~14`）并同步更新全部文档与链接。**

---

## 🧭 Q. 全文件审计、更新耐受性强化与 v0.1.8 发布（2026-11-25）

共 **547 个**单元与冒烟测试 100% 通过（新增 8 个回归测试位于 `ReleaseAuditRegressionTests`，0 构建警告）。

### 1. 曾导致作业丢失或错挂音频的路径
* **Q-1（🔴 作业丢失）：将文件夹拖放进窗口时会不询问未保存更改直接丢弃作业**
  - 保存确认此前只写在【打开文件夹】按钮上，拖放文件夹会直接调用 `LoadBms`。现将确认逻辑移入 `MainWindow.LoadFolderMediaAsync` 由两条路径共用，且调整为**先确认文件夹里确实有谱面可开之后**再弹出询问（消除在无谱面文件夹答完“丢弃”后又看到“保持原样”的混乱）。
* **Q-2：通过打开文件对话框（`Ctrl+O`）打开另一首歌时，上一首歌的音源、波形与视频原封不动留在界面上**
  - 拖放、资源管理器打开与崩溃恢复都会挂载同目录音频，唯独这条路径漏掉了。现已统一经过 `LoadCompanionMediaAsync`。
  - 为了在打开同曲目文件夹下其他难度时不重复耗费数秒重新解码，由 `MainWindowViewModel.IsSameOggLoaded` 通过**路径 + 大小 + 修改时间**判定是否为同一音频（在 DAW 中重新导出的音频会正常重新读取）。

### 2. 音频
* **Q-3：背景音音量会连带削减键音音量的问题（实测确认）**
  - 自 Vista 起 `waveOutSetVolume` 作用于**整个进程音频会话而非单个句柄**。实测：给句柄 A 设为 25% → 句柄 B 也变成 `0x40004000`，将背景音滑块拉到 0 时键音也彻底听不见。
  - `OggAudioPlayer` 现不再触碰设备音量，改为播放按音量缩放过的 PCM 采样副本（`ScalePcm16`，仅在音量变化时生成一次，拖动定位直接复用）。播放中调节音量时与倍速一样防抖 80ms 后从当前位置重启播放（`RestartPlaybackSoon`）。
  - 考虑到旧版本退出时可能已把会话音量调低（Windows 会按应用记住），每次启动后的首次播放会主动将系统会话音量复位回 100% 一次。

### 3. 保存与打开耐受性
* **Q-4：保存时间距近于 1/1920 小节的两个音符会静默消失**
  - 未对齐网格放置的两个音符（间距大于放置容差 0.0001）若被四舍五入到同一个槽位，此前会被 `BmsWriter` 用后者直接覆盖前者。现改为只要位置确实不同的音符发生碰撞，就自动扩充到 1920 等分重排；若仍碰撞则顺移到最近的空槽位（偏差 ≤ 1/1920 小节）。没有碰撞的数据行仍沿用最小等分数写出。
* **Q-5（瓶颈）：键音路径索引无限递归扫描子文件夹**
  - 为了找原位置缺失的键音，此前会从谱面文件夹往下无限递归遍历。若把谱面放在桌面、下载或盘符根目录，打开时几乎要把整个磁盘扫一遍导致 UI 卡死。现限制在深度 4、文件数 20,000 上限处停止（`BmsParser.MediaIndexMaxDepth`/`MediaIndexMaxFiles`）。

### 4. 整理
* 引入 Undo/Redo 后，把 `ControlPanelViewModel`·`NoteSearchViewModel` 及控制面板提示中“无法撤销”的旧文案修改为符合现状的表述。
* 将播放重启防抖定时器合并为倍速与音量共用（`_playbackRestartDebounceTimer`）。
* 向测试项目开放 `InternalsVisibleTo`，对窗口内部路径（打开文件夹）进行无头测试验证。

---

## 🧩 R. 2026-11-23 独立分支审计：条件块保存顺序、键音扩展名回退、CI（2026-11-25 合并至 main）

共 518 个测试（含 5 个新回归测试 `ConditionalAndMediaFallbackTests`）；合并至 main 后全量 **552 个**通过（main 547 + 本分支 5）。构建与测试由新引入的 GitHub Actions（Windows）验证。

* **R-1：条件块保存顺序（known_issues 检查第 1 项，🔴）**：
  - 写入器曾把控制行挂在“上一条数据行的小节”上再同其他行按小节重新排序，导致跨越多个小节的 `#IF` 块中间插进了块外行（如 BGM），使其变成条件行。
  - 现由 `BmsWriter.Write` 先按小节顺序写出块外行，再严格按原文行顺序写出块内行与控制行。在 BMS 中块外数据行的相对位置不影响语义，结果等价。
  - 没有原始行号的分支音符（例如移动至其他小节的音符）紧跟在同一分支最后一条原始行之后；过去曾赋予 `10000 + 1000 + 轨道` 的顺序值，导致在超过 1000 行的文件中滑出条件块变成无条件音符。
  - 块内的注释与未识别行也同样留在块内原位。
* **R-2：用同名 `.ogg` 匹配写成 `.wav` 的键音**：
  - LR2·beatoraja 遇到 `#WAV01 kick.wav` 但硬盘只有 `kick.ogg` 时会直接改用 OGG。很多谱面为了打包发布只把键音转成 OGG，导致在编辑器里整排键音全变成 ⚠️。
  - `ResolveMediaPath` 现按 原路径 → 仅换扩展名 → 子文件夹索引（原名、换扩展名）顺序查找；替换匹配到的项标为 🔍（推测路径），保存时仍按原文（`kick.wav`）写回。编码判别中的“实际存在文件”证据也采用同一规则。
* **R-3：限制子文件夹索引深度**：曾把缺键音时扫描整个曲目目录的索引限制为 6 层深度（合并时统一为 main 的 Q-5 规则 — 深度 4 · 2 万文件），避免在桌面或下载目录打开谱面时卡死数十秒。
* **R-4：`AppDataPaths.Root` 仅计算一次**（与 main 的 P-5 改动相同，故保留 main 侧代码）：避免每次读取都要检查两次磁盘且迁移失败后反复重试，改为通过 `Lazy` 只执行一次。
* **R-5：CI 与发布自动化**：新增 `.github/workflows/ci.yml`（Windows，将警告视为错误进行构建并跑全量测试）与 `release.yml`（推送 `v<版本>` 标签 → 测试 → 发布单 exe → 生成 zip·SHA256 → 创建 GitHub Release 并附 `CHANGELOG.md` 摘要）。此前没有 CI，只能靠开发机验证提交是否可编译，v0.1.5 与 v0.1.6 也仅写在 README 中尚未发布。

---

## 🛡️ S. 全文件审计、更新耐受性强化与 v0.1.9 发布（2026-11-26）

共 **557 个**单元与冒烟测试 100% 通过（新增 5 个回归测试 `AuditRegressionTests`，0 构建警告）。

* **S-1：强化键音子文件夹索引单文件异常恢复力（`BmsParser.MediaPaths.cs`）**
  - 在 `Directory.EnumerateFiles` 过程中即使因异常文件路径或权限问题在 `Path.GetFileName` 抛出异常，也不会中断整个索引循环，安全跳过继续扫描下一个文件。
* **S-2：校验音频偏移浮点完整性（`BmsParser.cs`, `BmsWriter.cs`）**
  - 在解析与保存 `#BMSEDITER_OFFSET` 时加强 `double.IsFinite` 检查，拦截 `NaN` 或 `Infinity` 写入文件或进入模型。
* **S-3：强化时间轴-小节逆变换数值稳定性（`ChartTimeline.cs`）**
  - 在 `MeasurePositionAt` 中对 `SpanSeconds` 运算及剩余时间计算可能产生的分母为 0 或异常浮点数（NaN）进行钳位，防止向网格渲染器传播坐标错误。
* **S-4：新增并验证防回归单元测试**
  - 新增 3 项极端时间输入与 NaN 音频偏移解析/保存防护测试。

---

## 🚀 T. 全文件审计、功能改进与 v0.2.0 发布（2026-11-27）

共 **561 个**单元与冒烟测试 100% 通过（新增 4 个回归测试 `AuditRegressionTests`，0 构建警告）。

* **T-1：扩展比音源更长谱面的渲染与键音播放（解决 P-6）**
  - `TimelineControlBase.ComputeTimelineLength`：即使存在音源，只要按谱面小节数算出的长度（`measureLength`）更长，就将时间轴完整延伸至小节末尾（`Math.Max(audioLength, measureLength)`）。
  - `MainWindowViewModel.TotalTimelineDurationSeconds`：绑定 `Math.Max(OggDurationSeconds, Timeline.SecondsAt(MeasureCount))`，确保音源之后的小节与音符不被裁出网格外。
  - `OggWaveformControl`：分离实际音源长度（`AudioDurationSeconds`）与总时间轴长度，仅在 0 秒~音源末尾区间准确绘制波形与起音标记，之后留空。
  - `MainWindowViewModel.Playback.cs`：音源播完后，只要谱面后半段仍有键音音符，播放与光标移动就会持续到所有键音演奏结束为止（`EffectivePlaybackDuration`）。
* **T-2：网格渲染视觉区分未注册键音编号的音符（解决 S-12）**
  - `NoteGridControl`：新增 `WavTableProperty` 绑定，在构建 `NoteRenderIndex` 时预先检查每个音符的键音是否已在 `#WAV` 头中定义（`IsUnregisteredWav`）。
  - 渲染网格时为未注册键音音符绘制醒目的红色边框（`UnregisteredOutlinePen`）与内部 X 形警告斜线（`UnregisteredHatchPen`），使游戏中会静默无声的音符在网格上一目了然。
* **T-3：过滤 `#RANDOM` 条件块谱面分支播放（解决 P-12）**
  - `MainWindowViewModel.Playback.cs`：防止 `ScheduleNotesInTimeRange` 同时触发所有分支的音符导致声音糊成一团。
  - 引入 `ActivePlaybackBranchId` 属性，默认仅向音频混音器预约公共音符（`BranchId == 0`）与第一个有效分支（或用户指定分支）的音符。
* **T-4：新增并验证 4 项防回归单元测试**
  - 新增比音源更长谱面的时间轴保留、ViewModel 总时间计算、未注册键音音符判定以及条件分支播放过滤测试。

---

## 🔁 U. 15 轮迭代审计 · 更新耐受性 · 发布 v0.2.1 ~ v0.2.15（2026-12-10）

每轮按“审计 → 改进 → 构建（0 警告）→ 全量测试 → 合并 main → 打标签发布”循环推进，测试从 572 个增至 **590 个以上**通过。全部机制汇总表见 [update-resilience.md](../../docs/handover/update-resilience.md)。

* **U-1 (v0.2.1) WAV 快速路径** — 本来就是 44.1kHz 16 位的 WAV 通过 `CopyPcm16` 直接拷贝，不走 float 中间数组，节省内存与计算并消除 1 LSB 往返损耗。
* **U-2 (v0.2.2) 流式 WAV** — 按 `uint` 读取 data 大小并以剩余字节数截断（允许 `0xFFFFFFFF`），空结果返回 null。
* **U-3 (v0.2.3) 同时发声数上限** — `KeySoundPlayer.MaxVoices = 96`，优先淘汰最早的声音防止混音器欠载卡顿。
* **U-4 (v0.2.4) 清理保存临时文件** — `SafeFileWriter.RemoveStaleTempFiles`：仅清理符合 `名称.32位十六进制.tmp` 格式且超过 10 分钟的文件。
* **U-5 (v0.2.5) 清理恢复文件夹临时文件** — `DocumentSnapshotStore.PruneOldDocuments` 先清理会话与文档目录中的过期 `.tmp`。
* **U-6 (v0.2.6) 视频异常隔离** — `VideoPreviewControl.TryGetVideoFolder` + 在 `async void` 最外层 catch 中写入 `ErrorLog`。
* **U-7 (v0.2.7) 版本号单一来源** — 从 `$(Version)` 统一派生 + `VersionConsistencyTests`。
* **U-8 (v0.2.8) `global.json`** — 锁定 .NET 10 SDK 通道（`latestFeature`，禁止预览版）。
* **U-9 (v0.2.9) Dependabot** — 将 Avalonia 打包分组并排除主版本升级 + `AvaloniaPackageVersionTests`。
* **U-10 (v0.2.10) CI 缓存与并发** — 启用 NuGet 缓存，取消非 main 分支上的重复排队运行。
* **U-11 (v0.2.11) 发布幂等性** — 若 Release 已存在则执行 `upload --clobber`/`edit`，并在发布前校验 exe 的 `FileVersion`。
* **U-12 (v0.2.12) `scripts/bump-version.ps1`** — 同步更新 csproj 与 CHANGELOG 模板，拒绝降级版本号。
* **U-13 (v0.2.13) 交接文档** — 新建 `docs/handover/update-resilience.md`，更新路由表。
* **U-14 (v0.2.14) 同步代码说明** — 更新 `code_explanation.md` 中的 WavDecoder·KeySoundPlayer·SafeFileWriter·DocumentSnapshotStore·VideoPreviewControl 条目及本节记录。
* **U-15 (v0.2.15) 测试前向兼容与仓库清理** — Dependabot 的测试工具 PR（xunit 2.9.3·runner 4.0.2·Test.Sdk 18.13.0）触发新分析器警告（`xUnit1031` 阻塞式等待、`xUnit2029` `Assert.Empty`+`Where`）导致 `-warnaserror` 构建失败。将对应 3 处测试改为 `async Task`+`await` 与 `Assert.DoesNotContain`，在本地验证新旧版本均 0 警告且 590 个测试全过，并清理本地发布产物（`publish/`）与已合并分支。

---

## 🔁 V. 5 轮迭代审计 · 性能优化 · 发布 v0.2.19 ~ v0.2.23（2026-12-10）

在 Avalonia 12.2.1 环境下围绕 `async void` 异常防护、消除 LINQ 分配、渲染缓存、文档与测试同步进行了 5 轮检查、优化与发布（590 → **597 个**通过，0 警告）。

* **V-1 (v0.2.19) `async void` 异常防护及关窗/释放安全性** — 补强 `MainWindow.OnWindowClosing`·`OnPlaybackFailed` 异常处理，为 `WavPaletteWindow.OnAddWavClick` 加上防重入保护并改为调用 `ErrorLog.Write`，用已关闭标志（`_isWindowClosed`）拦截自动保存定时器嘀嗒（+1 测试）。
* **V-2 (v0.2.20) 消除 `BmsWriter` LINQ 分配** — 去掉 `#WAV` 去重排序和音符分组排序中的 `GroupBy`/`OrderBy`/`ToList`/`Where` 分配，降低保存与自动保存的 GC 压力（+1 测试）。
* **V-3 (v0.2.21) 优化 `NoteGridControl`·`OggWaveformControl` 渲染** — 预缓存 `GetLaneBrushes` 消除每帧字符串分配与锁查询，合并 `DrawSingleNote`，为小节标签 `FormattedText` 缓存设定上限（512 个）（+4 测试）。
* **V-4 (v0.2.22) 优化 `ChartTimeline`·`DocumentSnapshotStore` 分配与 I/O** — 去掉 `ChartTimeline` 构造函数 LINQ 并让普通谱面共享空字典，合并 `ListSnapshotsInDirectory` 并为 `Prune` 加入早退（+1 测试）。
* **V-5 (v0.2.23) Avalonia 12.2.1 全面核对及文档·版本同步** — 复核 `CompiledBindings` 与 0 警告状态，同步 `AGENTS.md`·`known_issues.md`·`resolved_issues.md`·`CHANGELOG.md` 的测试数量与历史。

---

## 🔁 W. 15 轮迭代审计 · 瓶颈消除 · 更新耐受性强化 · 发布 v0.2.24 ~ v0.2.38（2026-12-12）

分 15 轮检查、优化并发布了音频混音器/播放排序/长按配对的分配瓶颈、运行环境耐受性（路径/日志/配置文件目录）、发布安全阀（CI 并发/CHANGELOG 空模板/版本一致性）与文档完整性（597 → **619 个**通过，0 警告）。每轮严格按 `chore/audit-vX.Y.Z` 分支 → `-warnaserror` 构建与全量测试 → main `--no-ff` 合并 → 打标签 → 推送 `origin`·`local` → 触发 `release.yml` 推进。

* **W-1 (v0.2.24) 键音混音器整数相加** — 拆分 `KeySoundPlayer.MixVoice`，音量 100% 时直接整数相加不转 float，音量 0 时跳过；输出采样与原公式完全一致（+1 测试）。
* **W-2 (v0.2.25) 播放音符排序** — 将 `GetSortedNotes` 的 `OrderBy` 替换为 `SortByTimeStable`（元组键 `Array.Sort`，同时间维持原顺序）（+1）。
* **W-3 (v0.2.26) 长按分组与排序** — 将 `HoldPairingEngine` 的 `GroupBy`/`OrderBy`/`ThenBy` 替换为分组字典（轨道不区分大小写比较器）+ `List.Sort`，保持首次出现的分组顺序（+1）。
* **W-4 (v0.2.27) 长按策略** — `SplitHeadsAndTails` 单趟遍历，用过的终点与共用次数改用槽位编号数组记录，去掉 `KindName` 中的 `ToUpperInvariant`（+1）。
* **W-5 (v0.2.28) 应用数据路径耐受性** — 当 `%LocalAppData%` 为空或为相对路径时按 临时目录 → 可执行目录 回退（`AppDataPaths.ResolveRoot`），新增 `ResilienceTests`（+6）。
* **W-6 (v0.2.29) 发布一致性测试** — 打标签前自动核对 csproj↔CHANGELOG、CHANGELOG 顺序与重复、空占位、SDK/工作流/`TargetFramework` 主版本一致（`ReleaseConsistencyTests`, +4）。
* **W-7 (v0.2.30) 拦截空 CHANGELOG 模板** — `release.yml` 版本校验与 `bump-version.ps1` 拒绝仍留有未填写 `- ` 行的发布。
* **W-8 (v0.2.31) main CI 并发控制** — 用 `github.sha` 分组解决仅以分支名分组导致连续合并时排队 CI 被取消的问题（+1）。
* **W-9 (v0.2.32) 错误日志上限** — `ErrorLog.MaxExceptionChars`（256K 字符）截断，`Prune` 加入早退与 `Array.Sort`（+1）。
* **W-10 (v0.2.33) 配置文件目录枚举失败** — 用 `ListOverrideFiles` 拦截失效联接点等导致的异常，防止 `Default`（Lazy）记住异常使应用打不开，已在修复前复现 `DirectoryNotFoundException`（+1）。
* **W-11 (v0.2.34) OGG 键音无损快速路径** — 44.1kHz 单声道/立体声 OGG 在 `FromOggPcm` 中直接走 `CopyPcm16` 拷贝，消除 float 往返及 1 LSB 损耗（+2）。
* **W-12 (v0.2.35) 键音编号冲突** — `GetNextWavKey` 按 36 进制数值比较表键避免 `01`/`001`、`0a`/`00A` 冲突；“避开只有音符指向的编号”方案因与既有工作流冲突而废弃（[dead-ends.md](../../docs/handover/dead-ends.md)）（+1）。
* **W-13 (v0.2.36) 代码说明与文档链接检查** — 同步 `code_explanation.md`，校验仓库全量 `.md` 相对链接（253 个）与 AGENTS 路由表（`DocumentationLinkTests`, +2）。
* **W-14 (v0.2.37) 交接文档** — 向 `update-resilience.md` 补充安全机制、运行时耐受性与连续发布流程，向 `dead-ends.md` 补充 3 个废弃方案，并更新 AGENTS 路由表。
* **W-15 (v0.2.38) 历史/数值同步与清理** — 同步 `AGENTS.md`·`known_issues.md` 测试数（619 个）与本 W 节，清理已合并分支与临时工具。

待确认：W-1·W-11 涉及音频链路改动，仍需按 AGENTS 规则 3 在真实设备上另行做 `VAD\Process_Loopback` 实测（目前仅通过单元测试验证采样一致与无损）。

---

## 🔁 X. 15 轮迭代审计 · 保存完整性 · 播放与视频恢复 · 发布 v0.2.39 ~ v0.2.53（2026-12-12）

重新通读全部源文件，围绕“静默出错的位置”集中修复（619 → **672 个**通过，0 警告），流程同 W 节。

* **X-1 (v0.2.39) 打开谱面文件存在检查** — 将每个 `#WAV` 调一次 `File.Exists` 改为一次目录枚举（`MediaLookup`）（+1）。
* **X-2 (v0.2.40) 固定波形峰值回归测试** — 逐位锁定输出结果的回归测试（+3）；整数优化方案实测反而更慢故废弃（[dead-ends.md](../../docs/handover/dead-ends.md)）。
* **X-3 (v0.2.41) 播放音符排序** — v0.2.25 的排序反而比 `OrderBy` 慢，改为原生基本类型键排序加以纠正（+1）。
* **X-4 (v0.2.42) 实测记录** — 新建 [performance_measurements.md](../architecture/performance_measurements.md)，确立“先实测再合入优化”原则。
* **X-5 (v0.2.43) 消除重复存在检查** — 通过 `SetFilePath` 直接传递解析器已掌握的结果，打开真实谱面从 21~25ms 降至 13.5~16.5ms（+1）。
* **X-6 (v0.2.44) 保留分支内头信息** — 修复 `#IF` 内的 `#WAV`·`#BMP`·`#TITLE` 等保存时被拽出条件块的问题，拆分出 `BmsParser.Headers.cs`（+5）。
* **X-7 (v0.2.45) 保留键音路径原文斜杠** — 修复 `sounds/kick.wav` 仅保存就会变成 `sounds\kick.wav` 的问题，同时保留绝对路径→相对路径转换（+2）。
* **X-8 (v0.2.46) 拖动与自动滚动坐标** — 将比音源更长谱面中点击位置与光标不一致的问题统一归到总时间轴长度基准下（+7）。
* **X-9 (v0.2.47) 音源结束之后的播放** — 修复设备时钟在音源结束处停住导致后续音符不响的问题，音源结束后用挂钟计时器接力计数（+2）。
* **X-10 (v0.2.48) 区分分支的移动与复制** — 修复复制出来的音符跑出条件块外、或两条分支占用同一位置时互相拦截移动的问题（+4）。
* **X-11 (v0.2.49) 重叠音符保存顺序与 `#BASE 62`** — 修复 `List.Sort` 在超过 16 个同位置音符时打乱顺序导致最终留下的音符飘忽不定的问题（`StableSort`）；带说明拒绝区分大小写的谱面（+7）。
* **X-12 (v0.2.50) 长按角色徽章** — 在键音列表与调色板显示 `▶ 长按起点`/`■ 长按终点`，消除了原待办事项第 1 顺位（+5）。
* **X-13 (v0.2.51) 音频设备重连** — 修复按旧设备时钟预约的键音在好一会儿后才响、或堆积声音一股脑爆发的问题（+4）。
* **X-14 (v0.2.52) 搜索范围误输 · 重复键音 · 配置文件报错** — 修复填错编号范围后静默放行导致误删/误换全曲、删掉一个同名重复定义让剩下的也丢声音、未能读取的配置文件不在界面告知的问题（+6）。
* **X-15 (v0.2.53) 视频引擎恢复** — 修复 WebView2 进程崩溃后画面一直黑着不恢复的问题；已在实机应用中逐个杀掉 GPU、渲染器、浏览器进程验证自动恢复与继续播放（+5）。

随后在 v0.2.54 中修复的内容（672 → **682 个**）：

* **X-16 (v0.2.54) 随机往返模糊测试** — `ChartFuzzTests` 抓出的两个保存 Bug：3 位谱面中仅包含未定义编号的行被截成 2 位（`DetermineChunkSize`），以及位于分支内小节长度（02）之后的行跑到了前面盖过另一个值（`BmsWriter`）。只要改动打开/保存代码，务必加上 `BMS_FUZZ_ROUNDS=20000` 跑一遍（约 3 分钟）。
* **X-17 (v0.2.54) 卡死的音频设备** — 修复 `waveOut` 不报错却迟迟不返回完成信号时键音混音器无限等待的问题；用 `StallDetector` 监控（键音 1 秒·背景音 3 秒）。已用真实设备配合 `waveOutPause` 验证，尚未实机热拔插验证。
* **X-18 (v0.2.54) 隐藏属性的键音** — 修复 X-1 的目录枚举跳过隐藏和系统文件的问题。

待确认：X-9 音源结束后的键音时差与 X-13 尚未做 `VAD\Process_Loopback` 实测（X-13 仅确认了强制关闭真实设备时预约会被清空）。

## 🔁 Y. 第 3 轮迭代审计 · 扩大模糊测试 · 发布 v0.2.55 ~ v0.2.68（2026-12-12）

不再只是重读代码，而是重点定义不变量性质（property）并用随机输入去打崩它（691 → **729 个**通过，0 警告）。模糊测试默认轮数较小，修改相关代码时请调大 `BMS_FUZZ_ROUNDS` 运行。

* **Y-1 (v0.2.55) 分支内偏移** — 当块外偏移为 0 而分支内存在 `#BMSEDITER_OFFSET` 时，保存省掉 0 导致重开后分支内的值（如 46.7ms）胜出的问题。由多样头信息往返测试模式发现（+4）。
* **Y-2 (v0.2.56) 短小的韩语·日语标题** — 诸如 `"카"`（CP949）恰好撞上合法 UTF-8 字节序列的短谱面被按 UTF-8 读取导致标题和键音乱码的问题。只含非 CJK 字符时对比传统编码解码结果与实际键音文件命中数，`EncodingFuzzTests`（+4）。
* **Y-3 (v0.2.57) 编辑 Undo/Redo 随机测试** — 每次修改音符的编辑操作后 Undo 精确退回一步，全量撤销与重做严格还原每一步状态（+1）。
* **Y-4 (v0.2.58) 长按配对性质** — 针对 7 种内置配置文件验证：结果与输入顺序无关、起终点无重复（`NearestTailShared` 按设计共用终点）、起点严格早于终点、同分支且同轨道（+7）。
* **Y-5 (v0.2.59) 节拍·时间换算** — 将 `ChartTimeline` 与独立积分对照（相对误差 1e-9），并验证单调性与 小节↔秒 往返（+1）。
* **Y-6 (v0.2.60) 损坏 OGG 过量内存分配** — 尾页 granule 数值离谱的 4KB 损坏 OGG 会预先申请 954MB 内存的问题，上限封为 文件大小 × 128（`OggDecoder.MaxExpansionRatio`）（+1）。
* **Y-7 (v0.2.61) 数据行尾部附带文字** — 将 `#00113:0101 后缀文字`·`01 01` 按两位切出垃圾音符并在保存时连累原音符错位的问题。混入非字母数字字符的音符行改为保留原文，由损坏谱面模式发现（+5）。
* **Y-8 (v0.2.62) 编辑后往返保存** — 切换不同分割数编辑后保存重开；若同小节同轨混用 192·7·5 等分则会四舍五入至 1920 格，该既定上限记入 [known_issues.md](known_issues.md)（+1）。
* **Y-9 (v0.2.63) SDK 被误删** — 审计中途因其他安装程序卸掉 .NET 10 SDK 导致构建中断，将恢复步骤记入 [update-resilience.md](../../docs/handover/update-resilience.md) §1-1。
* **Y-10 (v0.2.64) 配置文件 UID 位宽溢出** — 用户配置文件中的 `typeLength` 等过大时 `offset + length` 发生 int 溢出绕过范围校验，导致每次编辑配对都会抛异常；`ProfileFuzzTests`（+5）。
* **Y-11 (v0.2.65) 打开损坏文件** — 对掺杂随机字节、NUL、混杂换行和荒谬数字的文件执行打开再保存（25,000 次，未发现新缺陷）（+1）。
* **Y-12 (v0.2.66) 损坏 WAV 过量内存分配** — 采样率写成 7Hz 的头拉伸至 44.1kHz 时一个 8KB 文件申请 98.5MB 内存的问题，低于 1kHz 一律拒绝（`WavDecoder.MinSourceSampleRate`）（+7）。
* **Y-13 (v0.2.67) 损坏的恢复文件** — 破坏会话与元数据 JSON 后验证启动时的恢复检索与清理不抛任何异常（2,000 次，未发现新缺陷）（+1）。
* **Y-14 (v0.2.68) 交接文档** — 更新 AGENTS 测试数、模糊测试用法及本节记录。

中止原因：最后两轮（Y-11·Y-13）未再发现新缺陷，继续采用相同手法收益递减。下一步值得检查的是需要真实设备的音频链路（`VAD\Process_Loopback` 实测）与 UI 交互（无头窗口）。
