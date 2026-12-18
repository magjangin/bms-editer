[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

> このドキュメントは韓国語版の翻訳です。

# GUNVOLT RECORDS Cychronicle (GRC2) BMS 作成および連携ガイド

MOD プロジェクト `GRC2`（本リポジトリ外の別リポジトリ）の `GRC2/Parsers/BmsNoteDataParser.cs`、`Converters/BmsNoteConverter.cs`、`GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` の実装仕様に基づき、**GUNVOLT RECORDS Cychronicle（Mono ベース）に注入するカスタム BMS 譜面の作成ルール**を案内します。

> [!NOTE]
> **v0.1.4 対応 · 🔶 コード確認**: ガンヴォルトレコード専用プロファイル（`gunvolt`）が搭載され、キー音 `02`/`19` ホールドペアおよびフェアリーアーク（`11~18` 始点、`1A/1B` 終点）の N:M ペアリングがグリッドに可視化されます。
> 実譜面 5 曲（shut up 361 ノーツ = ホールド 10・フェアリー 2 など、ペア 37 個）でゲーム MOD コードを移植したオラクルとペアがすべて一致しました。ゲームを動かしてのプレイ確認はまだです。
> 譜面先頭に `#BMSEDITER_PROFILE gunvolt` ヘッダーを入れるか、メイン画面のコンボボックスからプロファイルを選んで作業してください。
> プロファイル仕様詳細 → **[🎮 ゲームプロファイル統合表](../specifications/game_profiles.md#gunvolt-gunvolt--keyvalue-nm)**

---

## 🎮 1. 左／右レーン ↔ BMS チャンネルマッピング (`ChannelToLaneMap`)

GUNVOLT RECORDS は画面左／右 2 領域のそれぞれに 3 つのサブレーン（計 6 レーン）を使用します。BMS Editer の 6 レーンが 1:1 で対応します。

| BMS Editer レーン ID | BMS チャンネル | 判定領域 (`IsLeft`) | サブレーン (`Lane`) | 位置名称 |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **左 (Left)** | **Lane 0** | **Left 1 (内側)** |
| **11** | `#xxx11` | **左 (Left)** | **Lane 1** | **Left 2 (中央)** |
| **12** | `#xxx12` | **左 (Left)** | **Lane 2** | **Left 3 (外側)** |
| **14** | `#xxx14` | **右 (Right)** | **Lane 0** | **Right 1 (内側)** |
| **15** | `#xxx15` | **右 (Right)** | **Lane 1** | **Right 2 (中央)** |
| **18** | `#xxx18` | **右 (Right)** | **Lane 2** | **Right 3 (外側)** |

> [!TIP]
> BMS Editer の `13` 番レーンは GRC2 パーサーでマッピングされないため、GRC2 譜面制作時は **`16, 11, 12`（左 3 レーン）と `14, 15, 18`（右 3 レーン）** の計 6 レーンを使用してください。

---

## 🎯 2. キー音コード (16 進数) によるノーツタイプ (`NoteType`)

パーサーは 16 進数のスロットコード値からタッチ、ホールド、8 方向フリック、フェアリーアークノーツを判別します。

### 2.1 基本タッチおよびホールドノーツ
* **`01`**: **Touch（通常単打タッチノーツ）**
* **`02`**: **Hold（ホールド始点）**
* **`19`**: **HoldEnd（ホールド終点）**
  * 同一チャンネル（同レーン + 同左右領域）で `02` ごとに**その後ろの最も近い `19`** とペアになり `Duration` が計算されます。
  * `HoldNoteProcessor.MatchHoldNotes` は終点ノーツを**消費しません。** そのため `02` が 2 個続いた後ろに `19` が 1 個来ると 2 つのホールドが同じ終点を使います。ゲームは正常に受け取りますが、エディタは意図した配置か確認するよう `SharedTail` 注意を出します。

### 2.2 フリックノーツ (`03` 〜 `0A`: 8 方向 Flick)
| コード | 方向 | 意味 | コード | 方向 | 意味 |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | 左 (←) | **`07`** | `Right` | 右 (→) |
| **`04`** | `LeftUp` | 左上 (↖) | **`08`** | `RightDown` | 右下 (↘) |
| **`05`** | `Up` | 上 (↑) | **`09`** | `Down` | 下 (↓) |
| **`06`** | `RightUp` | 右上 (↗) | **`0A`** | `LeftDown` | 左下 (↙) |

### 2.3 フェアリーアークノーツ (`11` 〜 `18` 始点、`1A`/`1B` 終点)
* **フェアリー始点 (`11`〜`18`)**: 反時計回り (11=Left, 12=LeftUp, 13=Up, 14=RightUp, 15=Right, 16=RightDown, 17=Down, 18=LeftDown)
* **フェアリー終点**:
  * **`1A`**: **FairyEnd（左回転）**
  * **`1B`**: **FairyEnd（右回転）**
* パーサーの `FairyNoteProcessor` が同一レーン内で Start (`11~18`) と End (`1A/1B`) を FIFO キューで接続し接続曲線を構成します。

---

## ⏱️ 3. 時間およびサンプル計算公式

$$\text{Time (秒)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (48\text{kHz オーディオサンプル基準})$$

* 1 小節 = 4 拍（4/4 拍子基準）
* BMS Editer で小節分割グリッドに合わせて配置すると、MOD の `NoteCreateDataBuilder` が 48,000Hz 精密サンプル座標へ自動変換してゲーム内へ注入します。

---

## 📝 4. 実際の BMS テキスト例

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ 小節 001: 左レーン 2 (11) 通常タッチおよびフリック
#00111:0100050001000300    <-- タッチ(01), 上フリック(05), タッチ(01), 左フリック(03)

*------------------ 小節 002: 右レーン 1 (14) ホールドノーツ (02 始点 -> 19 終点)
#00214:0200000000001900

*------------------ 小節 003: 左レーン 3 (12) フェアリーアーク (13 上方向始点 -> 1A Left回転終点)
#00312:130000001A000000
```
