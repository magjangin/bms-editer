[한국어](../../docs/guides/pump_it_up_rise.md) · [English](../../docs-en/guides/pump_it_up_rise.md) · [日本語](../../docs-ja/guides/pump_it_up_rise.md) · [简体中文](../../docs-zh-CN/guides/pump_it_up_rise.md)

> このドキュメントは韓国語版の翻訳です。

# PUMP IT UP RISE BMS 作成および連携ガイド

MOD プロジェクト `PUMP IT UP RISE-unity-il2cpp`（本リポジトリ外の別リポジトリ）の `mod/PIURiseCustom/CustomChartParsers.cs` と `CustomPackManager.cs` の実装に基づき、**PUMP IT UP RISE に注入するカスタム BMS 譜面の作成ルール**を案内します。

> [!NOTE]
> **🔶 コード確認**: PUMP IT UP RISE 専用ゲームプロファイル（`pump_it_up_rise`）が追加され、`#WAV` ファイル名の `홀드 시작`/`끝`（`hold start`/`end`）キーワードに基づきロングノーツが自動ペアリングされ、グリッドに半透明のボディ（Body）が描画されます。
> ペアルールはゲーム MOD パーサーコード（`CustomChartParsers.ParseBms`）をそのまま移植したものです。実機ゲーム内プレイ確認前のため検証状態は `Source`（コード確認）です。
> 譜面先頭に `#BMSEDITER_PROFILE pump_it_up_rise` ヘッダーを入れるか、メイン画面のコンボボックスからプロファイルを選んで作業してください。
> プロファイル仕様詳細 → **[🎮 ゲームプロファイル統合表](../specifications/game_profiles.md#pump-it-up-rise-pump_it_up_rise--filenamekeyword--replacepending)**

---

## 🦶 1. チャンネル ↔ レーンマッピング (`MapBmsChannelToPiuLane`)

**チャンネルがそのままパネル（レーン）です。** BMS エディタ左→右の最初の 5 レーン（`16, 11, 12, 13, 14`）をポンプ 5 キーへ順番にマッピングします。

| BMS Editer レーン ID | BMS チャンネル | ポンプ レーンインデックス | パネル方向 | 備考 |
|:---:|:---:|:---:|:---:|:---|
| **16** (1列目 赤) | `#xxx16` | `0` | **↙ (左下)** | 1番パネル |
| **11** (2列目 白) | `#xxx11` | `1` | **↖ (左上)** | 2番パネル |
| **12** (3列目 青) | `#xxx12` | `2` | **◎ (中央)** | 3番パネル |
| **13** (4列目 白) | `#xxx13` | `3` | **↗ (右上)** | 4番パネル |
| **14** (5列目 青) | `#xxx14` | `4` | **↘ (右下)** | 5番パネル |

> [!IMPORTANT]
> * **エディタの `15`、`18` レーンは使わないでください。** `MapBmsChannelToPiuLane` マッピング表になく、ゲーム内で警告なく無視されます。
> * 標準 BMS LN チャンネル（`51`〜`59`）と `#LNOBJ` はパーサーが読みません。ホールドは下の第 3 節の `#WAV` ファイル名キーワード方式で置いてください。

---

## 🎵 2. `#WAV` サンプル定義ルール (2 桁／3 桁キー音自動対応)

> [!NOTE]
> `ParseBms` は基本 2 桁（`#WAV01`〜`#WAVZZ`）で動作し、`#WAV` キーのうち 3 桁（`#WAV001`〜`#WAVZZZ`）が 1 つでも検出されるとデータ行の長さが 3 の倍数のときに自動で 3 桁スロットへ切り替えます。（`#BPM001` 拡張 BPM も併用可能）

通常単ノーツキー音とホールド用キー音の構成例（`hwa/<曲>/hwa2.bms`、3 桁キー音基準）:

| `#WAV` ID | サンプルファイル名例 | 役割 |
|:---:|:---|:---|
| `001`〜`005` | `C5.wav`, `D5.wav`, `E5.wav`, `G5.wav`, `A5.wav` | 通常単打 (`X`, `0x43`) |
| `006` | `홀드 시작.wav` | ロングノーツ始点 (`M`, `0x57`) |
| `007` | `홀드 끝.wav` | ロングノーツ終点 (`W`, `0x5F`) — 間は自動ボディ (`H`, `0x5B`) |

---

## 🎯 3. ロングノーツ (Hold) 作成ルール — `#WAV` ファイル名キーワード + `ReplacePending`

パーサーは `#WAV` ファイル名から**空白 (` `)、アンダースコア (`_`)、ハイフン (`-`) をすべて取り除いた小文字**でキーワードを検査します。

### 3.1 認識キーワード（大文字・小文字不問 · 部分一致 · 始点優先）

| 区分 | 正規化キーワード | ファイル名例 |
|:---|:---|:---|
| **Head (ホールド始点)** | `홀드시작`, `holdstart`, `longstart`, `lnstart` | `홀드 시작.wav`, `hold_start.wav`, `long-start.wav`, `lnstart.wav` |
| **Tail (ホールド終点)** | `홀드끝`, `holdend`, `longend`, `lnend` | `홀드 끝.wav`, `hold_end.wav`, `long-end.wav`, `lnend.wav` |
| その他 | — | 通常単打 (`X`) |

> [!IMPORTANT]
> * **始点キーワードを先に検査します (`tailFirst: false`)。** 1 つのファイル名に始点と終点の両キーワードが含まれていると **始点 (Head)** と判定されます。（DEFLATE と逆）

### 3.2 ペアリングルール (`ReplacePending`)

1. レーンごとに開いているホールドを覚える枠（`lnOpenRow[lane]`）が **1 つだけ**あります。
2. 終点が来る前に同じレーンで始点がまた出ると、**前の始点を上書きして捨て**、新しい始点を覚えます（`ReplacedHead` 診断）。
3. 終点が出ると現在開いている始点とペアを組み、`M`（始点）→ `H`（ボディ）→ `W`（終点）ステップを埋めて待機枠を空にします。
4. 始点と終点が同じ行（`row <= startRow`）に重なるとロングノーツの代わりに単打（`X`）へ変換します。
5. 開いた始点なしに終点だけ出た場合（`OrphanTail`）は、その位置が空いていれば**通常単打 (`X`) へ降格**します。
6. 曲の最後まで閉じられなかった始点（`OrphanHead`）はステップを生成せず**無視**されます。

---

## ⏱️ 4. 時間計算および変速／解像度

* **小節と拍**: 1 小節 = `4.0 × 小節長さ倍率(#xxx02)` 拍として累積計算します。
* **解像度**: 1 拍あたり `16` 分割（64 分音符、`split = 16`）グリッドへ量子化して `Step_t` ブロックを構成します。
* **BPM 変更**: `#BPM` 既定値のほか、チャンネル `03`（16 進）と `08`（`#BPMxx` 拡張表）の両方に対応し、BPM が変わる行ごとに UCS マルチブロックへ分割して変速を反映します。

---

## 📁 5. カスタム曲フォルダ規約 (`hwa/`)

ゲームフォルダ配下の `hwa/<曲フォルダ>/` または `hwa/<アルバムフォルダ>/<曲フォルダ>/` に配置します（`CustomPackManager.cs`）:

* 譜面: `*.bms` / `*.bme` / `*.bml`（または `*.ucs`）
* BGM: `music.ogg` / `*.mp3` / `*.flac`（キー音 `.wav` と区別するため OGG/MP3 推奨）
* BGA: `video.mp4` / `*.webm`（ゲーム内ミュート自動再生）
* ジャケット／ローディングサムネイル: `Thumbnail.png` / `cover.png` / `jacket.png`、最初の 16:9 画像をローディングシーンサムネイルに自動選択
* メタデータ: `info.txt`（`title`, `artist`, `bpm`, `level`/`single`, `double` — BMS ヘッダーより優先）

---

## 📝 6. 実際の BMS テキスト例

```bms
*---------------------- HEADER FIELD
#PLAYER 1
#GENRE POP / ARRANGE
#TITLE Summertime (Arrange ver.)
#ARTIST 화영왕
#BPM 125
#PLAYLEVEL 10
#RANK 3
#BMSEDITER_PROFILE pump_it_up_rise

#WAV001 C5.wav
#WAV002 D5.wav
#WAV003 E5.wav
#WAV004 G5.wav
#WAV005 A5.wav
#WAV006 홀드 시작.wav
#WAV007 홀드 끝.wav
#STAGEFILE Thumbnail.png

*---------------------- MAIN DATA FIELD
* 小節 001: ↙(16) → ↖(11) → ◎(12) → ↗(13) 4分単打 (3桁スロット)
#00116:001000000000
#00111:000002000000
#00112:000000003000
#00113:000000000004

* 小節 002: ↘(14) 3/4小節長さロングノーツ (006=始点, 007=終点)
#00214:006000000007
```
