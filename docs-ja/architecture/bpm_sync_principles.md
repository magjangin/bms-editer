[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](../../docs-en/architecture/bpm_sync_principles.md) · [日本語](../../docs-ja/architecture/bpm_sync_principles.md) · [简体中文](../../docs-zh-CN/architecture/bpm_sync_principles.md)

> このドキュメントは韓国語版の翻訳です。

# BMS Editor - BPM 設定に基づくグリッドおよび波形の同期原理 (BPM & Grid Sync Principles)

このドキュメントでは、エディタ内で BPM（Beats Per Minute）値を変更または設定したとき、オーディオ波形と小節グリッド線（Grid Lines）が画面上でどのように相互作用しリアルタイムに反映されるかを説明します。

---

## 📌 要点 (Core Concept)
1. **オーディオ波形の物理的な形状は固定**されます。（OGG 曲の総時間と時間帯別の波形振幅は不変）
2. **グリッド線（小節／拍線）は BPM に応じて動的に伸縮**します。（BPM が高いほど間隔が狭くなり、低いほど広くなる）
3. エディタはオーディオ時間軸（Seconds）を媒介として波形とグリッド線を同期し、ユーザーが視覚的・聴覚的な打撃点（Onset）へグリッド線を正確に手動調整できるようにします。

---

## 💻 詳細な連動メカニズム

### 1. 小節グリッド線の動的な圧縮と膨張
エディタ画面の総長さ（Timeline Length）は、読み込まれた背景オーディオの総時間（`DurationSeconds`）を基準に決定されます。
この固定された画面長さの中でグリッド線が描かれる間隔（`secondsPerStep`）は、次の式により BPM に反比例して変化します:

$$\text{secondsPerStep} = \frac{240.0}{\text{BPM} \times \text{BeatSplit}}$$

* **BPM が上がるとき (BPM ↑)**
  - `secondsPerStep` が小さくなります。
  - 小節線同士の間隔が**視覚的に狭くなります（グリッド圧縮）**。
  - 固定されたオーディオ長の中に、より多くの小節線が描画されます。
* **BPM が下がるとき (BPM ↓)**
  - `secondsPerStep` が大きくなります。
  - 小節線同士の間隔が**視覚的に広くなります（グリッド膨張）**。
  - 固定されたオーディオ長の中に、より少ない小節線が描画されます。

#### [現在の描画実装: `ChartTimeline` および `EnumerateGridLines`]
初期は `240.0 / (Bpm * split)` という単純な式を使っていましたが、曲の途中の BPM 変更（`#xxx03`/`#xxx08`）や変拍子（`#xxx02`）が発生すると後ろの小節がすべてずれる問題がありました。
現在は **[`ChartTimeline`](../../bms%20editer/Services/ChartTimeline.cs) エンジン**が曲全体の BPM 変化地点と小節倍率を累積した時刻表を作成し、[`TimelineControlBase.EnumerateGridLines`](../../bms%20editer/Views/Controls/TimelineControlBase.cs) がこれを参照してグリッド線を列挙します。
`index / split` 小節位置の絶対秒を `ChartTimeline.SecondsAt` から一元取得し、その時刻が音源の長さを超えたら列挙を止めます。画面位置は `時刻 / 音源の長さ` の比率から求めます（縦ビューは反転）。
詳細なルールとコード位置は [grid_specification.md](../specifications/grid_specification.md) にあります。コードはここに複製しません（複製は静かに食い違うためです）。

---

### 2. 波形の固定マッピング
- 背景音楽波形（`OggWaveformControl`）は、オーディオバッファの実際のインデックスを画面ピクセル比率に 1:1 対応させて描画します。
- そのため、**BPM がどれだけ変わってもオーディオ波形自体は伸び縮みせず、その場に固定**されます。
- この構造により、ユーザーは固定された実オーディオ波形振幅（音量がピークを打つ地点）と動く小節グリッド線を比較しながら、小節開始線がドラムのビートやオンセット（Onset）マーカーと正確に重なるように **BPM を調整する作業** が可能になります。

---

### 3. 配置済みノーツの位置同期
すでにグリッド上に配置されたノーツも、BPM が変更されると新しいグリッド位置に合わせて画面上の座標（`tPos`）が動的に再計算され一緒に移動します。
BPM が 1 つだけで全小節が 4/4 拍子の譜面なら、ノーツの絶対時刻は次の通りです。

$$\text{seconds} = (\text{Measure} + \text{Position}) \times \frac{240.0}{\text{BPM}}$$

実際のコードはこの式を直接使わず、**グリッドと同じ `ChartTimeline`** に問い合わせます。それにより BPM 変化・変拍子がある譜面でもノーツが正しいグリッド線上に留まります。

#### [ノーツ位置の計算]
位置は [`NoteGridControl.Indexing.cs`](../../bms%20editer/Views/Controls/NoteGridControl.Indexing.cs) の `NoteRenderIndex` / `NoteAxis.Position` の一か所で求めます。

* **音源がある場合**は `EffectiveTimeline.SecondsAt(Measure + Position)` で時刻を求め、`時刻 / 音源の長さ` の比率をタイムライン長さに掛けます。グリッド線と**同じ時間軸**なので両者がずれることはありません。
* **音源がない場合**は小節の高さがそのまま画面高さになるため、`(Measure + Position) × 小節高さ` で求めます（縦ビューは反転）。

- **相互作用**: BPM が大きくなると `seconds` が短くなり、ノーツが画面左側（縦ビューでは下側）へ収縮移動し、グリッド線も同じ比率で収縮するため、**ノーツは自身の属するグリッド線上に密着して一緒に動きます。**
- クリックした位置を小節位置に戻すときも同じ時間軸の逆関数（`ChartTimeline.MeasurePositionAt`）を使います。キー音再生時刻も `SecondsAt` で求めます。
- ホールドボディの両端もそれぞれ同じ `NoteAxis.Position` で求めます。小節単位の線形補間では引き伸ばしません。

---

### 4. 音源オフセットとの関係
音源オフセット（`#BMSEDITER_OFFSET`、右パネルの「音源オフセット」）は**グリッドとノーツを動かしません。**
音源から得られたもの（波形・オンセットマーカー・再生カーソル）だけをその分ずらして描画します（`TimelineControlBase.AudioRatio`）。
波形クリックとグリッドの中ボタンスクラブのどちらも `TimelineControlBase.PositionToAudioRatio` を通じてオフセットを差し引き音源内の位置に戻し、再生バー自動スクロールも `PlaybackCursorRatio` によりオフセットを一貫して反映します。
オフセットはエディタ専用ヘッダーでゲームは読まないため、[beat_sync_workflow.md](../guides/beat_sync_workflow.md) を参照してください。
