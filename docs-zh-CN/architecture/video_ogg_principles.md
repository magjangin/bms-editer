[한국어](../../docs/architecture/video_ogg_principles.md) · [English](../../docs-en/architecture/video_ogg_principles.md) · [日本語](../../docs-ja/architecture/video_ogg_principles.md) · [简体中文](../../docs-zh-CN/architecture/video_ogg_principles.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 视频与 OGG 音频处理原理 (Video & OGG Audio Principles)

本文档说明 BMS 编辑器中渲染背景视频（BGA）预览以及无延迟低层级播放和可视化 OGG 音频的核心技术原理。

---

## 🎥 1. 视频预览 (BGA Sync) 原理

为了在跨平台 UI 框架 Avalonia UI 内实现高性能视频播放，视频预览采用了 **Microsoft WebView2（基于 Chromium 的 Web 视图）**技术。

### ① 原生窗口句柄集成与边界同步
- `VideoPreviewControl` 在控件挂载到视觉树（Visual Tree）时获取 `TopLevel` 窗口的平台句柄（Win32 HWND）。
- 通过 `CoreWebView2Environment` 创建 WebView 控制器（`CoreWebView2Controller`），并将其作为子窗口附加到该窗口句柄上。
- 每当布局更新时（`OnLayoutUpdated`），将编辑器界面上的控件坐标换算为基于窗口句柄的绝对坐标并乘以**显示缩放比例（DPI Scale）**，实时同步 WebView 区域的大小与可见性（`Bounds`、`IsVisible`）。

### ② 绕过 CORS 与本地文件安全策略 (Virtual Host Mapping)
- 为了在绕过 Web 标准安全策略（如 CORS）的同时高速加载本地大体积视频文件，使用了 WebView2 的**虚拟主机文件夹映射功能**。
- 将视频文件所在的本地目录映射为虚拟源 `bms-video-preview.local`，内部通过 `https://bms-video-preview.local/video_name.mp4` 地址请求，从而安全地加载到 HTML5 视频播放器中。

### ③ JavaScript 交互与帧同步
- 播放位置由屏幕帧（`RequestAnimationFrame`）和 16ms `Render` 定时器刷新，但向 WebView2 发送异步脚本（`ExecuteScriptAsync`）仅**每 0.2 秒一次**（或拖动跳转时），大幅降低了逐帧 IPC 开销。
- 实时对比浏览器内 HTML5 `<video>` 元素的播放时间（`currentTime`）与编辑器内部播放定时器的绝对时间。
- 仅当超过**时间容差（Tolerance）**时才校准 `currentTime`（播放中 0.25 秒，暂停时 0.06 秒），并同步播放（`play()`）、暂停（`pause()`）及播放倍速（`playbackRate`）。
- 由于 WebView2 是原生窗口（HWND），Avalonia 的 `ClipToBounds` 对其无效，因此由 `VideoPreviewControl.UpdateBounds()` 计算祖先 `ScrollViewer` 视口与窗口区域的交集矩形来直接裁剪 `_controller.Bounds`，完全移出范围时予以隐藏。

---

## 🎵 2. OGG 音频播放与分析原理

为了将音频延迟降至最低并保证制谱对齐精度，背景音频（OGG）结合了 **Vorbis 解码库**与 **Windows 低层级音频 API P/Invoke**。

### ① Vorbis 解码 (PCM 转换)
- 由于 OGG 为压缩格式，使用 **NVorbis** 库的 `VorbisReader` 读取压缩音频流。
- 在解码循环中直接把压缩音频采样数据解压为内存中的 **16 位线性 PCM（Pulse Code Modulation）字节数组**。

### ② 直接控制 Windows `waveOut` API (超低延迟播放)
- 为直接与音频设备通信，使用 C# 源生成器（`[LibraryImport]`）绑定 Windows 多媒体 API `winmm.dll` 的 `waveOut` 系列原生函数。
- **内存固定 (Memory Pinning)**：使用 `GCHandle.Alloc(..., GCHandleType.Pinned)` 固定解码后的 PCM 字节缓冲区，防止垃圾回收器（GC）移动其内存地址。
- **部分缓冲区播放 (支持拖动试听 Scrubbing)**：将用户指定的任意起始秒数（Seconds）按音频块对齐单位（`BlockAlign`）换算为缓冲区起始字节偏移，把该内存地址填入 `WaveHeader` 结构体并通过 `waveOutPrepareHeader` 和 `waveOutWrite` 立即送入声卡驱动播放队列，从而把延迟（Latency）降到最低。

### ③ 降采样波形化与起始点 (Onset) 检测
- **波形振幅提取**：`OggPeakLoader` 按 `曲长 × 每秒 80 格` 决定桶数量（最少 32，最多 2 万格 — 长于约 4 分 10 秒的曲目密度会低于每秒 80 格）。解码仅在 `OggDecoder` 中执行一次，播放与波形共用结果。随后在每个时间块内计算 RMS（均方根）能量与峰值最大值并加权平均，生成 0.0~1.0 范围的波形音量数据。
- **起始点 (Onset) 分析**：为捕捉鼓点或合成器音色等音量瞬间骤升的瞬间（Transients），使用对比相邻音量能量瞬间跃升幅度与局部滑动平均权重的起始点分析算法。得出的击打标记（Onset）会在波形上以明亮参考线绘制，帮助制谱者在调整网格同步时把听觉击打与视觉标记直观结合。
