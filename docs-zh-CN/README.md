[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> 本文档为韩语原版的翻译。

# 📚 BMS Editer 文档库 (Documentation Index)

整理 BMS Editer 项目的设计架构、技术实现原理、各游戏模组联动指南、功能规格说明书及问题追踪的官方文档中心。

---

## 📁 按文件夹划分的文档结构 (Structure)

```
docs/
├── README.md                          # [当前文件] 文档总索引与导航指南
├── architecture/                      # 架构与核心引擎实现原理
│   ├── code_explanation.md            # 源代码整体结构及按类/模块的详细说明
│   ├── bpm_sync_principles.md         # BPM 变更(#xxx03/#xxx08)与变拍(#xxx02)同步原理
│   ├── video_ogg_principles.md        # 低层级音视频联动与起始点(Onset)检测原理
│   └── performance_measurements.md    # ⏱️ 优化前后实测记录与测量方法(注意分层编译)
├── guides/                            # 🎮 作业指南及各游戏模组/谱面注入联动指南
│   ├── beat_sync_workflow.md          # 借助波形、BPM 和播放倍速对齐节拍的作业流程指南
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) 自制谱面/键音注入指南
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) 元数据/谱面注入指南
│   ├── muse_dash.md                   # [已停止支持] Muse Dash (Il2Cpp) 自制谱面指南(制作难度过高已排除，存档用)
│   ├── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6轨道谱面及 Flick/Fairy 指南
│   ├── deflate.md                     # DEFLATE 4轨道(+掉落)谱面及基于文件名的长按编写指南
│   └── pump_it_up_rise.md             # PUMP IT UP RISE (Il2Cpp) 5键谱面及基于文件名的长按编写指南
├── specifications/                    # 规格与标准定义
│   ├── grid_specification.md          # 小节内部网格细分规则与基本行为规格
│   ├── hold_pairing_spec.md           # 🔗 长按配对 — 4种判别方式、5种配对策略、检查器、显示规格(与游戏无关)
│   └── game_profiles.md               # 🎮 各游戏数值统一表 — 轨道、键宽、判别策略、验证状态
├── handover/                          # 🤝 智能体/人工交接(AGENTS.md 路由目标，原版位于 docs/handover/)
│   ├── architecture-and-rationale.md  # 技术栈与设计意图(Rationale)
│   ├── dead-ends.md                   # 尝试后放弃的方案
│   ├── games-bms-and-release.md       # 支持游戏、BMS 公式、构建/CI/发布流程
│   └── update-resilience.md           # 更新耐受性、发布安全机制、运行时耐受表
└── issues/                            # 质量管理与问题追踪
    ├── known_issues.md                # 未解决课题、检查发现的待确认项、实机验证清单
    ├── resolved_issues.md             # 已解决课题及修复方式、按提交记录的修复日志
    └── authoring_time.md              # ⏱️ 制谱耗时警告 · 实测记录 · 改进候选
```

---

## 📑 详细文档摘要

### 1. 系统结构与原理 (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.md)**：详述 Models、Services、ViewModels、Views/Controls 内所有源文件的职责及架构数据流的代码说明书。
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.md)**：通过 `ChartTimeline` 统一“小节位置 ↔ 绝对时间”换算，并在变拍与可变 BPM 环境下精准同步网格、波形与播放头的数学原理。
* **[video_ogg_principles.md](architecture/video_ogg_principles.md)**：说明 Win32 `waveOut` 低延迟音频流、基于 `NVorbis` 的后台解码、基于能量变化率的起始点 (Onset) 检测及 `WebView2` 视频时间轴实时锁定算法。
* **[performance_measurements.md](architecture/performance_measurements.md)**：优化前后实测表（混音器、播放排序、长按配对、打开谱面、波形峰值），以及关闭分层编译并使用 best-of-N 将旧代码与新代码对比结果和耗时的测量方法。同时也记录了因变慢而回退的修改。

### 2. 作业指南与各游戏模组联动 (`guides/`)
* **[beat_sync_workflow.md](guides/beat_sync_workflow.md)**：在固定波形上对齐网格的作业指南。涵盖**仅凭波形看不出偏差时降低播放倍速（0.1x~1.0x）用耳朵确认的方法**、音频偏移与 ⚡ 自动对齐（仅限编辑器界面），以及按症状排查原因（音频偏移 / BPM 小数点 / BPM 变化・变拍・`#STOP` / 起始点可信度）。
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.md)**：在基于 Unity Mono 的 *Sixtar Gate: STARTRAIL*（`sxtg2`）中将 BMS Editer 轨道映射到 Solar (4K) / Lunar (5K+Gate) 模式并注入长条（`02`/`03`）和 Gate 开合（`04`/`05`）的指南。
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.md)**：基于 Il2Cpp 的 *Sixtar Gate: STARGAZER* 4 方向旋转轨道（`16, 12, 13, 11`）、基于 `#WAV` 文件名的长条判别及无损分数 `Area/BeatInfo` 注入指南。
* **[muse_dash.md](guides/muse_dash.md)**：**[已停止支持]** Muse Dash（喵斯快跑）双轨映射及模组存档指南。因 6 位 UID 体系与按出现顺序传播（Cascade）导致的极高制作难度，已被排除在官方支持范围之外（保留作存档参考）。
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.md)**：在基于 Unity Mono 的 *GUNVOLT RECORDS Cychronicle*（`GRC2`）中的左右 6 轨道映射（`16, 11, 12` vs `14, 15, 18`）、8 方向 Flick（`03~0A`）及 Fairy 弧线（`11~18`, `1A/1B`）注入指南。
* **[deflate.md](guides/deflate.md)**：*DEFLATE* 的游玩 4 轨道（`16, 11, 12, 13`）+ 掉落轨道（`14`）映射、`DrumMode`（HiHat/KickSnare）共用物理轨道的结构、**通过 `#WAV` 文件名关键词判别长按起点/终点的规则**（子串匹配 · Tail 优先 · 最近 Tail）及每小节 3840 刻时间计算指南。
* **[pump_it_up_rise.md](guides/pump_it_up_rise.md)**：*PUMP IT UP RISE*（`PIURiseCustom`）5 键（`16, 11~14` → `↙↖◎↗↘`）映射、2 位/3 位键音自动切换规则、`#WAV` 文件名关键词（起点优先）+ `ReplacePending` 长按配对及 `hwa/` 文件夹规范指南。

### 3. 规格与行为规范 (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.md)**：定义每小节默认 16 等分（16 分音符吸附）网格渲染规则、缩放比例与主拍线（Beat Line）分类逻辑的规格。
* **[hold_pairing_spec.md](specifications/hold_pairing_spec.md)**：🔗 **长按配对规格。** 读取键音所带“角色”以配对长按起点和终点，在网格上连成主体绘制，并在编辑时标出不一致的位置。角色从 **4 个位置**（槽位代码值 · 文件名关键词 · 文件名基本名 · 文件名 UID）读取，配对采用 **5 种策略** 之一。核心决策是 **“游戏负责消费，编辑器负责保留”** — 不触碰 `Chart.Notes` 的派生链接表让保存往返天然安全。**本文档不出现游戏名称。**
* **[game_profiles.md](specifications/game_profiles.md)**：🎮 **各游戏数值统一表。** 集中管理轨道、键宽、判别方式、配对策略、验证状态（✅ 已游玩确认 / 🔶 已代码确认 / ⚠️ 假设）以及与实际游戏谱面的对照结果。数值以配置文件 JSON 为准，本表为其镜像。添加游戏 = 本表加一行 + 一个 JSON + 一份指南。

### 4. 问题与质量管理 (`issues/`)
* **[known_issues.md](issues/known_issues.md)**：**只汇集尚未解决的问题。** 包含单元/冒烟测试现状、待完成课题（通过拖动放置长按等）及实机验证清单。
* **[resolved_issues.md](issues/resolved_issues.md)**：将**已解决的问题**从 `known_issues` 移至此处。记录重点里程碑（条件块初步解决、键音混音播放、🎛️ 控制面板、🛟 安全机制、掉帧与播放瓶颈 L、更名 M、全面审计与瓶颈 N、重构与 Undo/Redo O、v0.1.7 更新耐受性强化 P、v0.1.8 防丢失与音量分离 Q）及按提交记录的修复详情。
* **[authoring_time.md](issues/authoring_time.md)**：⏱️ **制谱耗时分析与改进课题。** 实测记录（Muse Dash 340 个音符 = 约 4 小时）与瓶颈原因分析、为缩减耗时在 v0.1.4 引入的基于配置文件的长按自动配对/主体渲染，以及后续改进课题。v0.1.4 之后的制谱耗时尚未重新实测。
