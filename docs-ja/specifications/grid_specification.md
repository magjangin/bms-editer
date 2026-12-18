[한국어](../../docs/specifications/grid_specification.md) · [English](../../docs-en/specifications/grid_specification.md) · [日本語](../../docs-ja/specifications/grid_specification.md) · [简体中文](../../docs-zh-CN/specifications/grid_specification.md)

> このドキュメントは韓国語版の翻訳です。

# BMS Editor - 基本グリッド分割仕様書 (Grid Split Specification)

このドキュメントでは、BMS エディタの小節（Measure）内部グリッド分割ルールに関する基本動作仕様と、そのルールが実装されたコード位置を定義します。

> コードをこのドキュメントに複製しません。複製はコードが変わるたびに静かに食い違い（クリック配置コードが `OnPointerPressed` から `PlacementAt` へ移ったあとも古い形が残っていました）、
> ドキュメントを信じてコードを直す人を混乱させます。ルールはここで言葉で定め、コードは下のリンクから直接参照してください。

---

## 📌 基本要件: 1 小節あたり 16 本のグリッド線配置
BMS エディタが起動したとき、または譜面が初期化されたとき、**小節と小節の間（1 小節空間）には必ず 16 本のグリッド線（16 分割線）**が生成されなければなりません。

* **定義**: 4/4 拍子を基準に 1 小節を 16 等分するグリッド（16 分音符単位の格子）が初期基準になります。
* **目的**: 譜面制作者がノーツを配置する際、最も一般的な単位である 16 ビット（16 分音符）格子へ正確にスナップ（Snap）して配置できるようにするためです。

---

## 💻 ルールが実装されている場所

### 1. 既定値と拍線の判別 — [`TimelineControlBase`](../../bms%20editer/Views/Controls/TimelineControlBase.cs)

* グリッド分割数 `BeatSplit` の既定値は **16** です（`BeatSplitProperty` の初期値）。1 小節に拍線を何本引くかを決める `GridMeasure`（画面の `ビート / 小節` のうち「小節」欄）の既定値は 4 です。
* グリッド線 1 本が小節線か・拍線か・補助線かは `ClassifyGridLine` が決めます。
  * `index` が `BeatSplit` の倍数なら**小節線**です。
  * そうでなければ `IsMeasureBeatLine` — `BeatSplit` が `GridMeasure` の倍数かつ `index` が `BeatSplit / GridMeasure` の倍数のとき**拍線**です。
  * 残りは**補助線**です。
* タイムライン長さ（px）を決める公式は `ComputeTimelineLength` の**一か所**にしかありません。コントロール外（ウィンドウのスクロール・スクラブ座標、テスト）もこの関数を呼び、式を別書きしません。
  音源があれば `音源長さ × RowHeight × VerticalZoom × 間隔倍率 / 2`（最小 1）、なければ `小節数 × RowHeight × VerticalZoom × 間隔倍率` です。間隔倍率は `BeatSplit / GridMeasure` で 1 未満にはなりません。

### 2. グリッド線を生成するエンジン — `TimelineControlBase.EnumerateGridLines`

以前はコントロールごとに `240 / (Bpm * split)` の数式を直接回して計算していましたが、変拍子（`#xxx02`）や BPM 変更（`#xxx03`/`#xxx08`）が発生すると波形とグリッドがずれる問題がありました。
現在は `EnumerateGridLines` が `ChartTimeline`（`EffectiveTimeline`）を通じて正確な時刻を計算し、線を**単一供給**します。

* **背景音源がある場合**は、グリッドマスを `0, 1/split, 2/split …` 小節位置として順に辿り、各位置の時刻を `ChartTimeline.SecondsAt` に問い合わせます。時刻が音源長さを超えたら止まります。
  画面位置は `時刻 / 音源長さ` の比率にタイムライン長さを掛けて求めます。
* **音源がない場合**は、小節高さ（`RowHeight × VerticalZoom × 間隔倍率`）をそのまま掛けて位置を求めます。最終小節の閉じ線まで描きます。
* 縦ビューでは下が 0 秒なので位置を反転します（`ToTimelinePosition`）。

`NoteGridControl` と `OggWaveformControl` はこの列挙結果を受け取って描くだけなので、同期基準が完全に一元化されています。
グリッド線計算をこの関数の外で新たに作らないでください。ルールは [`GridLineTests`](../../bms%20editer.Tests/GridLineTests.cs) が座標で固定しています。

### 3. マウスクリック配置時のスナップ処理 — [`NoteGridControl.PlacementAt`](../../bms%20editer/Views/Controls/NoteGridControl.Input.cs)

編集モードで左クリックしてノーツを置くとき、または右クリックで消すとき、押した位置をレーン・小節・小節内位置へ変換する処理は `PlacementAt` の**一か所**が担います。
クリック位置を小節位置へ戻す処理はグリッドを描いたのと**同じ時間軸**（`ChartTimeline.MeasurePositionAt`）が担います。
以前のように `240 / Bpm` を直接使うと、BPM 変化・変拍子の後ろでクリック位置と配置位置がずれます。

* **小節数の外を押しても配置しません。** 音源が小節数より長い譜面で曲の後ろ側を押したとき、押した位置の代わりに最終小節の末尾マスへノーツができてしまう問題を防ぐためです（2026-09-28、[resolved_issues H-2](../issues/resolved_issues.md#-h-2026-09-28-点検で見つけて修正した項目)）。
* **「グリッドに合わせる」がオンの場合**は、クリック位置を `BeatSplit` グリッドへ丸めます。末尾マスの後半は丸めが小節境界を越えますが、拒否せず**最後のマスへ引き寄せます。**
* **「グリッドに合わせる」をオフにした場合**は、クリックした位置にそのまま置きます（連符など）。最終マスより先にはみ出ないよう切り詰めます。
* 結果は [`NotePlacementArgs`](../../bms%20editer/Models/BmsNote.cs) としてビューモデルへ渡されます。このルールは [`NoteEditingTests`](../../bms%20editer.Tests/NoteEditingTests.cs) の「小節数の外を押すと配置しない」が固定しています。

---

## ✂️ その他の編集ルール

* 右クリック削除は、同じ小節・レーン内で**グリッド半マス以内の最も近いノーツ 1 個**を消します（`MainWindowViewModel.RemoveNote`）。
* 方向キー移動はグリッド 1 マス分**ずらすだけでグリッドへ再吸着させません。** 12 分割で置いた連符を 16 分割状態で動かしても連符が維持されます。
