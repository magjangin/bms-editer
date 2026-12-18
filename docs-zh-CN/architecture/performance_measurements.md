[한국어](../../docs/architecture/performance_measurements.md) · [English](../../docs-en/architecture/performance_measurements.md) · [日本語](../../docs-ja/architecture/performance_measurements.md) · [简体中文](../../docs-zh-CN/architecture/performance_measurements.md)

> 本文档为韩语原版的翻译。

# ⏱️ 性能实测记录 (Performance Measurements)

记录号称“变快了”的改动是否真的变快的数据。此前有一项未实测的优化（v0.2.25 播放音符排序）
实测后反而比原来**更慢**，而波形峰值循环的“优化”更是慢了三倍被废弃（[dead-ends.md](../../docs/handover/dead-ends.md)）。
新的优化请按以下方法测量前后耗时，并将结果追加到本表。

---

## 1. 测量方法

* **在同为优化后的代码之间对比。** 由于 .NET 分层编译（Tier0 → OSR → Tier1），前几十次调用即使同一段代码也会波动两三倍。
  请在设置 `DOTNET_TieredCompilation=0` 后运行，或先预热 30 次以上再计时。
* **取最小值 (best-of-N)。** 平均值容易被后台任务拖累。同一次测试跑两遍以上，确认排名不会颠倒。
* **先验证结果完全一致。** 用 `git show <提交>:<文件>` 把旧代码拉到测试项目中改名放入，对同一输入
  `Assert` 结果（配对、诊断、采样）完全相等后再测时间。测量用的临时文件不要提交。
* 测试脚手架写成单个 xUnit 测试（用 `ITestOutputHelper` 输出），运行：
  `dotnet test -c Release --filter "FullyQualifiedName~<名称>" --logger "console;verbosity=detailed"`。

## 2. 实测结果 (2026-12-12，本地 Windows 11 / SSD，Release)

| 版本 | 对象 | 输入 | 改前 | 改后 | 结论 |
|---|---|---|---|---|---|
| v0.2.24 | `KeySoundPlayer.MixVoice` 音量 100% 整数相加 | 3,528 采样 × 2 万次 | 51~64ms | 42ms | 保留 |
| v0.2.25 | `SortByTimeStable`（元组 + `Comparison` 委托） | 2 万个音符 | `OrderBy` 1.80ms | 2.08ms | **更慢 → 已在 v0.2.41 替换** |
| v0.2.41 | `SortByTimeStable`（`Array.Sort(double[], int[])` + 同值保序修正） | 2 万个音符 | `OrderBy` 1.9ms | 1.4ms | 保留（结果与 `OrderBy` 相同，测试锁定） |
| v0.2.26·27 | 移除 `HoldPairingEngine`·`HoldPolicies` LINQ | 合成 DEFLATE：2 万音符 · 1 万配对 | 4.6ms | 3.3ms | 保留（已验证结果相同） |
| v0.2.26·27 | 同上改动 | 实际 Muse Dash 谱面（572 · 946 音符） | 0.23~0.32ms | 0.23~0.31ms | 无差异（实际谱面本身很轻） |
| v0.2.39 | 键音存在性检查改为单次列出目录 | 打开 1,728 键音谱面 | 约 20ms | 约 20ms | SSD 上在误差范围内；将 5 千余次文件系统调用降为 1 次，利于网络盘/HDD |
| v0.2.43 | 键音项 `IsMissing` 改用解析器检查结果（去掉逐项 `File.Exists`） | 打开 1,728 · 946 键音谱面 | 21~25ms | 13.5~16.5ms | 保留（`IsMissing` 结果相同，测试锁定） |
| v0.2.40 | 波形峰值整数最大值 | 5 分钟立体声 1,300 万帧 | 约 50ms | 128~159ms | **废弃**（保留原版，仅补充结果锁定测试） |
| v0.2.40 | 波形峰值 `* (1f / 32768f)` | 同上 | 50~55ms | 58ms | 无提升，废弃 |

## 3. 尚未测量的项目

* v0.2.34 OGG 键音 44.1kHz 无损路径（`WavDecoder.FromOggPcm`）：结构上去掉了 float 数组分配和每采样两次转换，不可能变慢，但暂无实测数值。
* 改动了音频输出路径的轮次（v0.2.24、v0.2.34）在真实设备上的 `VAD\Process_Loopback` 实测（[AGENTS.md](../../AGENTS.md) 规则 3）。
