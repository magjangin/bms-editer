[한국어](../../docs/architecture/video_ogg_principles.md) · [English](../../docs-en/architecture/video_ogg_principles.md) · [日本語](../../docs-ja/architecture/video_ogg_principles.md) · [简体中文](../../docs-zh-CN/architecture/video_ogg_principles.md)

> このドキュメントは韓国語版の翻訳です。

# BMS Editor - 動画および OGG オーディオ処理原理 (Video & OGG Audio Principles)

このドキュメントでは、BMS エディタにおいて背景動画（BGA）プレビューを描画し、OGG オーディオを遅延なく低レベルで再生・可視化するコア技術の原理を説明します。

---

## 🎥 1. 動画プレビュー (BGA Sync) の原理

動画プレビューは、クロスプラットフォーム UI フレームワークである Avalonia UI 内で高性能な動画再生を実現するため、**Microsoft WebView2（Chromium ベースの WebView）**技術を採用しています。

### ① ネイティブウィンドウハンドル連携と境界同期
- `VideoPreviewControl` は、コントロールが画面（Visual Tree）へマウントされる時点で `TopLevel` ウィンドウのプラットフォームハンドル（Win32 HWND）を取得します。
- `CoreWebView2Environment` を通じて WebView コントローラー（`CoreWebView2Controller`）を生成したのち、そのウィンドウハンドルに子ウィンドウとしてアタッチします。
- レイアウトが更新されるたびに（`OnLayoutUpdated`）、エディタ画面上のコントロール座標をウィンドウハンドル基準の絶対座標へ変換し、**ディスプレイ倍率（DPI Scale）**を反映して WebView 領域のサイズと可視性（`Bounds`, `IsVisible`）をリアルタイム同期します。

### ② CORS およびローカルファイルセキュリティ制限の回避 (Virtual Host Mapping)
- ローカルデバイスにある大容量の動画ファイルを Web 標準のセキュリティポリシー（CORS など）を回避しつつ高速に読み込むため、WebView2 の**仮想ホストフォルダマッピング機能**を使用します。
- 動画ファイルを含むローカルディレクトリを `bms-video-preview.local` という仮想オリジン（Origin）にマッピングし、内部的に `https://bms-video-preview.local/video_name.mp4` へリクエストして HTML5 ビデオプレイヤーへ安全に読み込みます。

### ③ JavaScript 連携およびフレーム同期
- 再生位置は画面フレーム（`RequestAnimationFrame`）と 16ms `Render` タイマーで更新されますが、WebView2 へ送る非同期スクリプト（`ExecuteScriptAsync`）は **0.2 秒に 1 回**（または巻き戻し時）のみ送信し、毎フレームの IPC 負荷を削減しました。
- ブラウザ内の HTML5 `<video>` 要素の再生時刻（`currentTime`）と、エディタ内部の再生タイマーの絶対時刻をリアルタイムで比較します。
- **許容時間誤差（Tolerance）**を超えたときのみ `currentTime` を補正します（再生中 0.25 秒、停止中 0.06 秒）。再生（`play()`）・一時停止（`pause()`）・再生速度（`playbackRate`）も合わせて同期します。
- WebView2 はネイティブウィンドウ（HWND）であるため Avalonia の `ClipToBounds` が効かず、`VideoPreviewControl.UpdateBounds()` が祖先の `ScrollViewer` ビューポートとウィンドウ領域の交差矩形で `_controller.Bounds` を直接切り抜き、完全に枠外へ出たら非表示にします。

---

## 🎵 2. OGG オーディオ再生および解析の原理

背景オーディオ（OGG）はオーディオ遅延を最小化し譜面配置の同期精度を最大化するため、**Vorbis デコーダーライブラリ**と **Windows 低レベルオーディオ API の P/Invoke** を組み合わせて動作します。

### ① Vorbis デコード (PCM 変換)
- OGG ファイルは圧縮フォーマットであるため、**NVorbis** ライブラリの `VorbisReader` を用いて圧縮ストリームを読み込みます。
- デコードループを実行し、圧縮オーディオサンプルデータをメモリ上で完全な **16 ビットリニア PCM（Pulse Code Modulation）バイト配列**へ直接伸張します。

### ② Windows `waveOut` API 直接制御 (超低遅延再生)
- オーディオデバイスと直接通信するため、Windows マルチメディア API である `winmm.dll` の `waveOut` 系ネイティブ関数を C# ソースジェネレーター（`[LibraryImport]`）でバインディングしています。
- **メモリ固定 (Memory Pinning)**: ガベージコレクタ（GC）によってデコード済み PCM バイトバッファのアドレスが移動するのを防ぐため、`GCHandle.Alloc(..., GCHandleType.Pinned)` でメモリポインタを固定します。
- **部分バッファ再生 (スクラブ対応)**: ユーザーが指定した任意の再生開始秒（Seconds）をオーディオブロック境界（`BlockAlign`）に合わせてバッファ開始オフセットバイトへ換算します。このアドレスを `WaveHeader` 構造体に載せて `waveOutPrepareHeader` と `waveOutWrite` でサウンドドライバの再生キューへ即座に送り込むことでオーディオ遅延（Latency）を最小化します。

### ③ ダウンサンプリング波形化とオンセット (Onset) 検出
- **波形振幅の抽出**: `OggPeakLoader` は曲の長さ × 毎秒 80 個でバケット数を決めます（最小 32、最大 2 万個 — 約 4 分 10 秒より長い曲は毎秒 80 個より粗くなります）。デコードは `OggDecoder` が 1 回だけ行い、再生と波形で結果を共有します。各ブロック内で RMS（二乗平均平方根）エネルギーとピーク最大値を計算・加重平均し、描画用の 0.0〜1.0 範囲の波形ボリュームデータを構築します。
- **オンセット (Onset) 解析**: ドラムの打撃やシンセ音など音量が瞬間的に急上昇する時点（Transients）を捉えるため、直前の音量エネルギーに対する瞬間上昇幅をローカル移動平均重みと比較するオンセット解析アルゴリズムを使用します。得られた打撃マーカー（Onset）を波形上に明るいガイドラインとして描画し、制作者がグリッド同期を合わせる際に聴覚的な打撃を視覚的に連動させやすくします。
