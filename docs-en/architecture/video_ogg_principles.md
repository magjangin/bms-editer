[한국어](../../docs/architecture/video_ogg_principles.md) · [English](../../docs-en/architecture/video_ogg_principles.md) · [日本語](../../docs-ja/architecture/video_ogg_principles.md) · [简体中文](../../docs-zh-CN/architecture/video_ogg_principles.md)

> This is a translation of the Korean document.

# BMS Editor - Video & OGG Audio Principles

This document explains the core technical principles used in BMS Editor to render background video (BGA) previews and play/visualize OGG audio at low level without lag.

---

## 🎥 1. Video Preview (BGA Sync) Principles

To achieve high-performance video playback inside the cross-platform Avalonia UI framework, the video preview leverages **Microsoft WebView2 (Chromium-based webview)**.

### ① Native Window Handle Binding & Bounds Sync
- When `VideoPreviewControl` is attached to the visual tree, it acquires the platform handle (Win32 HWND) of the `TopLevel` window.
- After creating a `CoreWebView2Controller` via `CoreWebView2Environment`, it attaches the controller as a child of that window handle.
- On every layout update (`OnLayoutUpdated`), control coordinates in the editor are converted to absolute window-handle coordinates with **DPI Scale** applied, syncing webview size and visibility (`Bounds`, `IsVisible`) in real time.

### ② Bypassing CORS & Local File Security Policies (Virtual Host Mapping)
- To load large local video files quickly while bypassing web security restrictions (such as CORS), WebView2's **Virtual Host Folder Mapping** is used.
- The local directory containing the video file is mapped to a virtual origin `bms-video-preview.local`, and requests are issued internally to `https://bms-video-preview.local/video_name.mp4` for safe loading in an HTML5 video player.

### ③ JavaScript Interaction & Frame Synchronization
- Playback position is updated on screen frames (`RequestAnimationFrame`) and a 16ms `Render` timer, while async scripts sent to WebView2 (`ExecuteScriptAsync`) are dispatched only **once every 0.2 seconds** (or on seek/rewind), reducing per-frame IPC overhead.
- The HTML5 `<video>` element's `currentTime` in the browser is compared continuously against the editor's playback timer.
- `currentTime` is corrected only when exceeding a **time tolerance** (0.25s while playing, 0.06s while paused). Play (`play()`), pause (`pause()`), and playback speed (`playbackRate`) are kept synchronized as well.
- Because WebView2 is a native window (HWND), Avalonia's `ClipToBounds` does not clip it; `VideoPreviewControl.UpdateBounds()` explicitly intersects ancestor `ScrollViewer` viewports and window bounds to crop `_controller.Bounds`, hiding it when completely out of view.

---

## 🎵 2. OGG Audio Playback & Analysis Principles

To minimize audio latency and maximize chart sync precision, background audio (OGG) combines a **Vorbis decoder library** with **Windows low-level audio API P/Invoke**.

### ① Vorbis Decoding (PCM Conversion)
- Because OGG is a compressed format, the compressed stream is read using `VorbisReader` from the **NVorbis** library.
- The decoding loop decompresses audio sample data directly in memory into a **16-bit linear PCM (Pulse Code Modulation) byte array**.

### ② Direct Windows `waveOut` API Control (Ultra-Low Latency Playback)
- To communicate directly with the audio device, native `waveOut` functions from Windows' multimedia API `winmm.dll` are bound via C# source generation (`[LibraryImport]`).
- **Memory Pinning**: Uses `GCHandle.Alloc(..., GCHandleType.Pinned)` to pin the decoded PCM byte buffer so the garbage collector (GC) never relocates its memory address.
- **Partial Buffer Playback (Scrubbing Support)**: Converts any user-requested start time (in seconds) aligned to audio block boundaries (`BlockAlign`) into a byte offset. That memory address is passed via a `WaveHeader` struct to `waveOutPrepareHeader` and `waveOutWrite`, pushing samples directly into the sound driver queue for minimal latency.

### ③ Downsampled Waveform & Onset Detection
- **Waveform amplitude extraction**: `OggPeakLoader` computes bucket count as `duration × 80 buckets/sec` (min 32, max 20,000 — songs longer than ~4m10s use fewer than 80 buckets/sec). Decoding happens only once in `OggDecoder` and is shared between playback and waveform. Within each block, RMS (Root Mean Square) energy and peak maximum are computed and weighted-averaged into 0.0–1.0 waveform values.
- **Onset analysis**: To detect transients where volume jumps sharply (such as drum hits or synth attacks), an onset algorithm compares instantaneous energy rise against a local moving-average threshold. Detected onset markers are drawn as bright guide lines over the waveform so authors can visually align auditory hits to the grid.
