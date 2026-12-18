[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> このドキュメントは韓国語版の翻訳です。

# 📚 BMS Editer ドキュメント保管庫 (Documentation Index)

BMS Editer プロジェクトの設計アーキテクチャ、技術的実装原理、ゲーム別 MOD 連携ガイド、機能仕様書、課題トラッカーをまとめた公式ドキュメントハブです。

---

## 📁 フォルダ別ドキュメント構成 (Structure)

```
docs/
├── README.md                          # [現在のファイル] ドキュメント全体のインデックスおよびナビゲーションガイド
├── architecture/                      # アーキテクチャおよびコアエンジン実装原理
│   ├── code_explanation.md            # ソースコード全体構造およびクラス／モジュール別詳細解説書
│   ├── bpm_sync_principles.md         # BPM 変更(#xxx03/#xxx08)および変拍子(#xxx02)同期原理
│   ├── video_ogg_principles.md        # 低レベルオーディオ／動画連携およびオンセット(Onset)検出原理
│   └── performance_measurements.md    # ⏱️ 最適化前後の実測記録と計測方法(階層コンパイル注意)
├── guides/                            # 🎮 作業ガイドおよびゲーム別 MOD・譜面注入連携ガイド
│   ├── beat_sync_workflow.md          # 波形・BPM・再生速度で拍を合わせる作業手順ガイド
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) カスタム譜面／キー音注入ガイド
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) メタデータ／譜面注入ガイド
│   ├── muse_dash.md                   # [サポート対象外] Muse Dash (Il2Cpp) カスタム譜面ガイド(作成難度過多により除外、保存用)
│   ├── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6レーン譜面およびフリック／フェアリーガイド
│   ├── deflate.md                     # DEFLATE 4レーン(+ドロップ)譜面およびファイル名ベースホールド作成ガイド
│   └── pump_it_up_rise.md             # PUMP IT UP RISE (Il2Cpp) 5キー譜面およびファイル名ベースホールド作成ガイド
├── specifications/                    # 仕様および規格定義書
│   ├── grid_specification.md          # 小節内部グリッド分割ルールおよび基本動作仕様書
│   ├── hold_pairing_spec.md           # 🔗 ホールドのペアリング — 判別方式4種・ペアポリシー5種・チェッカー・表示仕様(ゲーム非依存)
│   └── game_profiles.md               # 🎮 ゲームごとの値単一表 — レーン・キー幅・判別戦略・検証状態
├── handover/                          # 🤝 エージェント・人間引き継ぎ(AGENTS.md ルーティング対象、原文は docs/handover/)
│   ├── architecture-and-rationale.md  # 技術スタックと設計意図(Rationale)
│   ├── dead-ends.md                   # 試みて破棄したアプローチ
│   ├── games-bms-and-release.md       # 対応ゲーム・BMS 数式・ビルド/CI/リリース手順
│   └── update-resilience.md           # アップデート耐性・リリース安全装置・ランタイム耐性表
└── issues/                            # 品質管理および課題追跡
    ├── known_issues.md                # 未解決課題、点検で見つかった要確認項目、実機確認チェックリスト
    ├── resolved_issues.md             # 解決済み課題と修正方式、コミット別修正記録
    └── authoring_time.md              # ⏱️ 譜面作成時間の警告 · 実測記録 · 改善候補
```

---

## 📑 詳細ドキュメント要約

### 1. システム構成および原理 (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.md)**: Models、Services、ViewModels、Views/Controls 内の全ソースファイルの責務とアーキテクチャ上のデータフローを詳述するコード解説書です。
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.md)**: `ChartTimeline` を通じて小節位置 ↔ 絶対時刻変換を一元化し、変拍子や可変 BPM 環境でグリッド・波形・再生ヘッドを精密に同期する数学的原理を扱います。
* **[video_ogg_principles.md](architecture/video_ogg_principles.md)**: Win32 `waveOut` 低遅延オーディオストリーミング、`NVorbis` ベースのバックグラウンドデコード、エネルギー変化率ベースのオンセット検出、`WebView2` 動画タイムラインのリアルタイムロックアルゴリズムを説明します。
* **[performance_measurements.md](architecture/performance_measurements.md)**: 最適化前後の実測表（ミキサー・再生ソート・ホールドペアリング・譜面読み込み・波形ピーク）と、階層コンパイルを無効化し best-of-N で旧コードと結果・時間を比較する計測方法です。遅くなったため差し戻した変更も記録しています。

### 2. 作業ガイドおよびゲーム別 MOD 連携 (`guides/`)
* **[beat_sync_workflow.md](guides/beat_sync_workflow.md)**: 固定された波形の上にグリッドを合わせる作業ガイドです。**波形だけではずれを見分けられないときに再生速度（0.1x〜1.0x）を下げて耳で確認する方法**、音源オフセットと ⚡ 自動調整（エディタ画面専用）、症状別の原因切り分け（音源オフセット / BPM 小数点 / BPM 変化・変拍子・`#STOP` / オンセット信頼度）を扱います。
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.md)**: Unity Mono ベースの *Sixtar Gate: STARTRAIL*（`sxtg2`）で BMS Editer のレーンを Solar (4K) / Lunar (5K+Gate) モードへマッピングし、ロングノーツ（`02`/`03`）とゲート開閉（`04`/`05`）を注入するガイドです。
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.md)**: Il2Cpp ベースの *Sixtar Gate: STARGAZER* における 4 方向回転型レーン（`16, 12, 13, 11`）、`#WAV` ファイル名ベースのロングノーツ判別、分数ロスレス `Area/BeatInfo` 注入ガイドです。
* **[muse_dash.md](guides/muse_dash.md)**: **[サポート対象外]** Muse Dash の 2 レーン構造マッピングおよび MOD アーカイブガイドです。6 桁 UID 体系と出現順の伝播（Cascade）による極端な制作難度のため公式サポート対象から除外されました（保存用アーカイブ）。
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.md)**: Unity Mono ベースの *GUNVOLT RECORDS Cychronicle*（`GRC2`）における左右 6 レーンマッピング（`16, 11, 12` vs `14, 15, 18`）、8 方向フリック（`03~0A`）およびフェアリーアーク（`11~18`, `1A/1B`）注入ガイドです。
* **[deflate.md](guides/deflate.md)**: *DEFLATE* のプレイ 4 レーン（`16, 11, 12, 13`）+ ドロップレーン（`14`）マッピング、`DrumMode`（HiHat/KickSnare）が同一物理レーンを共有する構造、**`#WAV` ファイル名キーワードによるホールド始点・終点判別ルール**（部分一致・Tail 優先・最も近い Tail）と 1 小節 3840 ティックの時間計算ガイドです。
* **[pump_it_up_rise.md](guides/pump_it_up_rise.md)**: *PUMP IT UP RISE*（`PIURiseCustom`）の 5 キー（`16, 11~14` → `↙↖◎↗↘`）マッピング、2 桁／3 桁キー音自動切り替えルール、`#WAV` ファイル名キーワード（始点優先）+ `ReplacePending` ロングノーツペアリングおよび `hwa/` フォルダ規約ガイドです。

### 3. 仕様および動作規定 (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.md)**: 小節あたりの既定 16 分割（16 ビットスナップ）グリッド描画ルール、拡大／縮小倍率、主要拍線（Beat Line）分類ロジックの仕様を定義します。
* **[hold_pairing_spec.md](specifications/hold_pairing_spec.md)**: 🔗 **ホールドのペアリング仕様。** キー音が持つ「役割」を読み取りホールドの始点・終点をペアリングし、ボディでつないで描き、編集中のずれを指摘します。役割は **4 か所**（スロットコード値・ファイル名キーワード・ファイル名基本名・ファイル名 UID）から読み取り、ペアは **5 種のポリシー** のいずれかで結びます。核心決定は **「ゲームは消費し、エディタは保存する」** — `Chart.Notes` に触れない派生リンク表のため保存往復が安全です。**この文書にはゲーム名が登場しません。**
* **[game_profiles.md](specifications/game_profiles.md)**: 🎮 **ゲームごとの値単一表。** レーン・キー幅・判別方式・ペアポリシー・検証状態（✅ プレイ確認 / 🔶 コード確認 / ⚠️ 仮定）と実ゲーム譜面との照合結果を一か所で管理します。値の真実はプロファイル JSON であり、この表はそれを転記したものです。ゲーム追加 = この表に 1 行 + JSON 1 つ + ガイド 1 本。

### 4. 課題および品質管理 (`issues/`)
* **[known_issues.md](issues/known_issues.md)**: **まだ残っているものだけ**をまとめます。単体／スモークテストの現状と合わせ、残っている課題（ドラッグによるホールド配置など）や実機確認チェックリストがここにあります。
* **[resolved_issues.md](issues/resolved_issues.md)**: **解決が終わったもの**を `known_issues` から移したドキュメントです。主要解決課題（条件ブロック 1 次解決、キー音ミキシング再生、🎛️ コントロールパネル、🛟 安全機能、フレームドロップ・再生ボトルネック L、リブランディング M、全体監査・ボトルネック N、リファクタリング・Undo/Redo O、v0.1.7 アップデート耐性強化 P、v0.1.8 作業消失・音量分離 Q）とコミット別修正記録があります。
* **[authoring_time.md](issues/authoring_time.md)**: ⏱️ **譜面作成時間の分析と改善課題。** 実測記録（Muse Dash 340 ノーツ = 約 4 時間）とボトルネック原因分析、これを減らすため v0.1.4 に入れたプロファイルベースのホールド自動ペアリング／ボディ描画、そして今後の課題を扱います。v0.1.4 以降の作成時間はまだ再計測していません。
