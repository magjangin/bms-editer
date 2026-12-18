[한국어](../../docs/architecture/performance_measurements.md) · [English](../../docs-en/architecture/performance_measurements.md) · [日本語](../../docs-ja/architecture/performance_measurements.md) · [简体中文](../../docs-zh-CN/architecture/performance_measurements.md)

> このドキュメントは韓国語版の翻訳です。

# ⏱️ 性能実測記録 (Performance Measurements)

「高速化した」という変更が実際に速くなったかを計測した記録です。計測せずに入れた最適化の 1 つ（v0.2.25 再生ノーツソート）は
実測してみると元より**遅く**、波形ピークループの「最適化」は 3 倍遅くなったため破棄しました（[dead-ends.md](../../docs/handover/dead-ends.md)）。
新しい最適化は以下の方法で前後を計測し、結果をこの表に追記してください。

---

## 1. 計測方法

* **最適化コード同士で比較する。** .NET の階層コンパイル（Tier0 → OSR → Tier1）のため、最初の数十回は同じコードでも 2〜3 倍ぶれます。
  `DOTNET_TieredCompilation=0` を指定して回すか、30 回以上ウォームアップした後に計測します。
* **最小値（best-of-N）を使う。** 平均値はバックグラウンド作業に引きずられます。同じ計測を 2 回以上回して順位が逆転しないか確認します。
* **結果が同じであることを先に確認する。** 旧コードを `git show <コミット>:<ファイル>` で取り出しテストプロジェクトへ別名で入れ、同一入力で
  結果（ペア・診断・サンプル）が同じであることを `Assert` してから時間を測ります。計測用ファイルはコミットしません。
* 計測用ハーネスは xUnit テスト 1 つ（`ITestOutputHelper` で出力）として作成し、
  `dotnet test -c Release --filter "FullyQualifiedName~<名前>" --logger "console;verbosity=detailed"` で実行します。

## 2. 実測結果 (2026-12-12、ローカル Windows 11 / SSD、Release)

| バージョン | 対象 | 入力 | 変更前 | 変更後 | 判断 |
|---|---|---|---|---|---|
| v0.2.24 | `KeySoundPlayer.MixVoice` 音量 100% 整数加算 | 3,528 サンプル × 2 万回 | 51〜64ms | 42ms | 採用 |
| v0.2.25 | `SortByTimeStable`（タプル + `Comparison` デリゲート） | ノーツ 2 万個 | `OrderBy` 1.80ms | 2.08ms | **遅い → v0.2.41 で置換** |
| v0.2.41 | `SortByTimeStable`（`Array.Sort(double[], int[])` + 同値区間補正） | ノーツ 2 万個 | `OrderBy` 1.9ms | 1.4ms | 採用（結果は `OrderBy` と同一、テストで固定） |
| v0.2.26·27 | `HoldPairingEngine`·`HoldPolicies` LINQ 除去 | 合成 DEFLATE ノーツ 2 万・ペア 1 万 | 4.6ms | 3.3ms | 採用（結果同一を確認） |
| v0.2.26·27 | 同変更 | 実 Muse Dash 譜面（ノーツ 572・946） | 0.23〜0.32ms | 0.23〜0.31ms | 差なし（実譜面は元々軽い） |
| v0.2.39 | キー音存在確認をフォルダ一覧 1 回列挙へ | キー音 1,728 個の譜面オープン | 約 20ms | 約 20ms | SSD では誤差範囲。FS 呼び出し約 5 千回 → 1 回のためネットワークドライブ・HDD 向け |
| v0.2.43 | キー音項目 `IsMissing` をパーサー確認結果から設定（キー音ごとの `File.Exists` 除去） | キー音 1,728 個・946 個の譜面オープン | 21〜25ms | 13.5〜16.5ms | 採用（`IsMissing` 結果同一、テストで固定） |
| v0.2.40 | 波形ピークの整数最大値化 | 5 分ステレオ 1,300 万フレーム | 約 50ms | 128〜159ms | **破棄**（元のまま維持、結果固定テストのみ追加） |
| v0.2.40 | 波形ピーク `* (1f / 32768f)` | 同上 | 50〜55ms | 58ms | 差なし、破棄 |

## 3. まだ計測していないもの

* v0.2.34 OGG キー音 44.1kHz ロスレス経路（`WavDecoder.FromOggPcm`）: float 配列確保とサンプルごとの変換 2 回をなくしたため遅くなりようがない構造ですが、数値は未計測。
* オーディオ出力経路を変更した回（v0.2.24, v0.2.34）の実機 `VAD\Process_Loopback` 実測（[AGENTS.md](../../AGENTS.md) ルール 3）。
