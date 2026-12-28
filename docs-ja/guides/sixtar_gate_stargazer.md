[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

> このドキュメントは韓国語版の翻訳です。

# Sixtar Gate: STARGAZER BMS 作成および連携ガイド

MOD プロジェクト `STARGAZER custom chart`（本リポジトリ外の別リポジトリ）の `src/Bms/BmsChart.cs`、`HookNoteProbes.BmsInject.cs`、および `docs/REFERENCE_BMS_CONVERSION.md` の仕様に基づき、**STARGAZER に注入する BMS 譜面作成ルール**を案内します。

> [!NOTE]
> **v0.1.4 対応 · ⚠️ 仮定**: STARGAZER 専用プロファイル（`stargazer`）が搭載され、必須キーワード `hold` および `시작/끝`（`start/end`）に基づく 4 方向ロングノーツペアリングがグリッドに可視化されます。
> 始点／終点の**分類**は MOD コード（`ClassifyNoteKind`）で確認しましたが、MOD は目印だけ渡し**ペアはゲームエンジンが結ぶためペアルールは確認できていません。** エディタは「同チャンネルの後方にある最も近い終点」と仮定し、画面にオレンジ色の警告を出します。（実譜面 3 曲・ペア 6 個、Discotic Night 555 ノーツ = ホールド 4）
> 譜面先頭に `#BMSEDITER_PROFILE stargazer` ヘッダーを入れるか、メイン画面のコンボボックスからプロファイルを選んで作業してください。
> プロファイル仕様詳細 → **[🎮 ゲームプロファイル統合表](../specifications/game_profiles.md#stargazer-stargazer--filenamekeyword)**

---

## 🧭 1. STARGAZER チャンネル ↔ 方向マッピング (`BmsChannelLaneOrder`)

STARGAZER は 4 方向（上／右／下／左）回転型レーンを持ちます。`STARGAZER custom chart` は BMS チャンネルを **16 番（上）から時計回り**にマッピングします。

| BMS Editer レーン ID | BMS チャンネル | STARGAZER ゲーム内方向 | 備考 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **上 (Top)** | 基準開始点 |
| **12** | `#xxx12` | **右 (Right)** | 時計回り 90° |
| **13** | `#xxx13` | **下 (Bottom)** | 時計回り 180° |
| **11** | `#xxx11` | **左 (Left)** | 時計回り 270° |

> [!IMPORTANT]
> * コード上では `BmsChannelLaneOrder = { 16, 12, 13, 11 }` として定義されています。
> * それ以外のチャンネル（`14, 15, 18` など）に配置されたノーツはパーサーで自動的にスキップ（Skipped）され、ログにチャンネル別スキップ件数が残ります。
> * したがって STARGAZER 用譜面を作成するときは、BMS Editer で **`16, 12, 13, 11` の 4 レーンのみ使用**してください。

---

## 🎯 2. ロングノーツ (Hold) 作成ルール — `#WAV` ファイル名ベース

STARGAZER MOD はサウンド ID の数字ではなく、**`#WAV` に登録されたファイル名のキーワード**でロングノーツ始点／終点を判別します。

| ファイル名条件（大文字・小文字不問） | 判定ノーツ種別 | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold`·`long`·`롱`·`홀드`·`长`·`長` のいずれか + (`시작`、`start`、`head`、`开始`、`開始`、`头`、`頭` など) | **HoldStart（ホールド始点）** | `StartPoint` |
| `hold`·`long`·`롱`·`홀드`·`长`·`長` のいずれか + (`끝`、`end`、`tail`、`结束`、`終了`、`尾` など) | **HoldEnd（ホールド終点）** | `EndPoint` |
| その他の通常ファイル名 | **Normal（通常単打）** | `None` |

### ロングノーツ作成例
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- 'hold' と 'start' を含む (ホールド始点)
#WAV03 hold_end.wav        <-- 'hold' と 'end' を含む (ホールド終点)

* 小節 005 の右 (12 番チャンネル) にロングノーツ配置:
#00512:0200000003000000
```
* 同一レーンで `HoldStart` と `HoldEnd` が必ずペアを成す必要があります。
* ホールドが小節をまたぐ場合（Cross-measure Hold）でも始点と終点が別々の `Area` に分割され正常に注入されます。

---

## 📐 3. 位置マッピング原理 — 分数 (Fraction) ロスレス保存

* STARGAZER のエンジンは時間を秒（Seconds）で計算せず、小節を 1 つの `Area`（4 拍）として**分数相対位置 (`BeatIndex / BeatSplit`)** を直接使用します:
  $$\text{beatIndex} = \frac{\text{スロット番号} \times \text{小節拍数}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{スロット数}}{\text{GCD}}$$
* 浮動小数点誤差が一切生じないため、BMS Editer で分割線（16 分割、24 分割など）に正確スナップしてノーツを置けば、ゲーム内軌道に 100% 精密配置されます。

---

## ⚠️ 4. 注意事項および制限仕様

* **音源ファイル**: BGM チャンネル（`#xxx01`）は無視され、音源は曲フォルダ内の `music.ogg` 単一ファイルを使用します。
* **テンポ固定**: 現在の MOD エンジンは `#BPM nnn` ヘッダー 1 つのみを使用し、小節途中の BPM 変更（`#xxx03`, `#xxx08`）や小節長変更（`#xxx02`）、`#STOP` は非対応のため固定 4/4 拍子譜面で作成してください。
