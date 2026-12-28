[한국어](../../docs/specifications/game_profiles.md) · [English](../../docs-en/specifications/game_profiles.md) · [日本語](../../docs-ja/specifications/game_profiles.md) · [简体中文](../../docs-zh-CN/specifications/game_profiles.md)

> このドキュメントは韓国語版の翻訳です。

# 🎮 ゲームプロファイル — ゲームごとの値一括表

> [!NOTE]
> **ゲームごとに異なる値だけを集めた単一表です。** どのレーンを使うか、ホールドを何で判別するか、
> どこまで確認したかをここ一か所でのみ管理します。
>
> ペアリングの**ルールとアルゴリズム**はゲーム非依存のため [🔗 ホールドのペアリング仕様](hold_pairing_spec.md) にあります。
> 作成**時間**と改善候補は [⏱️ authoring_time.md](../issues/authoring_time.md) にあります。

> [!IMPORTANT]
> **真実はプロファイル JSON（`bms editer/Profiles/*.json`）です。** この表はそのファイルを読みやすく転記したものです。
> 値を直すときは JSON を先に直し、この表を合わせてください。両者が違えば JSON が正です。
>
> ゲームを追加するときに手を入れる場所は 3 か所です。下の表に 1 行 + プロファイル JSON 1 つ + `guides/` にガイド 1 本。
> 他のドキュメントはゲーム表を別持ちせずこのファイルへリンクします。

---

## 📋 1. プロファイル表

| ゲーム | プロファイル id | 編集レーン | キー幅 | 始点/終点判別 | ペアポリシー | 検証状態 | ガイド |
|:---|:---|:---|:---:|:---|:---|:---:|:---|
| **STARTRAIL** | `startrail` | `16` `11`~`15` `18` | 2 | KeyValue | ReplacePending（ゲートはチャンネル不問） | 🔶 コード確認 | [sixtar_gate_startrail.md](../guides/sixtar_gate_startrail.md) |
| **STARGAZER** | `stargazer` | `16` `12` `13` `11` | 2 | FileNameKeyword | NearestUnconsumedTail（仮定） | ⚠️ 仮定 | [sixtar_gate_stargazer.md](../guides/sixtar_gate_stargazer.md) |
| **GUNVOLT** | `gunvolt` | `16` `11` `12` / `14` `15` `18` | 2 | KeyValue（フェアリーは N:M） | ホールド NearestTailShared · フェアリー FifoQueue | 🔶 コード確認 | [gunvolt_records_cychronicle.md](../guides/gunvolt_records_cychronicle.md) |
| **DEFLATE** | `deflate` | `16` `11` `12` `13` + `14`(ドロップ) | 3 | FileNameKeyword | NearestUnconsumedTail | 🔶 コード確認 | [deflate.md](../guides/deflate.md) |
| **UNBEATABLE** | `unbeatable` | `16` `11`~`15` | 2 | FileNameBase | Alternate（出現順） | 🔶 コード確認 | *(ガイド準備中)* |
| **PUMP IT UP RISE** | `pump_it_up_rise` | `16` `11`~`14` (5キー) | 2 / 3 | FileNameKeyword | ReplacePending | 🔶 コード確認 | [pump_it_up_rise.md](../guides/pump_it_up_rise.md) |
| **Muse Dash** | `muse_dash` | `13` `14` `15` `18` | 2 | FileNameUid | Alternate（出現順） | ✅ プレイ確認 · **サポート対象外** | [muse_dash.md](../guides/muse_dash.md) |

### 検証状態 — JSON の `verification` 値

| 表示 | JSON 値 | 意味 | 画面表示 |
|:---:|:---|:---|:---|
| ✅ プレイ確認 | `Playtested` | 実際に譜面を作ってゲームで確認した | 「実際の譜面を作成しゲーム内で確認済みのルールです。」 |
| 🔶 コード確認 | `Source` | ゲーム MOD のパーサーソースでルールを確認した。プレイ確認はまだ | 「ゲーム MOD コードで確認したルールです。実プレイ確認はまだです。」 |
| ⚠️ 仮定 | `Assumed` | ペアルールをゲームコードで確認できていない。見た目だけ模したもの | **オレンジ色**警告:「画面のホールドボディをそのまま信用しないでください。」 |

> [!NOTE]
> **Muse Dash が唯一の `Playtested` である理由:** 実際に 340 ノーツ譜面を約 4 時間かけて作ってみたゲームが Muse Dash だけだからです。
> まさにその作業が長すぎるため**公式譜面作成対象からは外しました**（[authoring_time.md](../issues/authoring_time.md)）。
> プロファイルは exe にそのまま入っておりドロップダウンから選べます。ペアチェッカー（`ParityBreak`）も動作します。

### 実ゲーム譜面との照合 (2026-09-22、この開発 PC 基準)

`RealGameChartTests` は PC にインストールされたゲームフォルダ（`<ゲーム>\hwa\<曲>\*.bms`）の譜面を探し、
**ゲーム MOD のペアリングコードを移植したオラクル**（`GameOracles`）とエディタのペアを 1 つずつ比較します。
ゲームを起動するテストではないため、この結果は「コード確認」を裏付けるものであり「プレイ確認」ではありません。
ゲームがない PC（CI など）では 1 行ログを残してスキップします。

| ゲーム | 見つかった譜面 | ペア (種類別) | オラクルとの差 | 備考 |
|:---|:---:|:---|:---:|:---|
| STARTRAIL | 15 曲 | 183 (ホールド 163 · ゲート 20) | 0 | MARENOIA 392 ノーツ = ホールド 28 · ゲート 2 |
| GUNVOLT | 5 曲 | 37 (ホールド 32 · フェアリー 5) | 0 | shut up 361 ノーツ = ホールド 10 · フェアリー 2 |
| STARGAZER | 3 曲 | 6 (ホールド 6) | 0 | オラクルも同じ仮定（ペアはゲームエンジンが結ぶ）を使用 |
| Muse Dash | 4 曲 | 44 (ホールド 44) | 0 | |
| DEFLATE | 1 曲 | **0** | 0 | 譜面にホールドがなく**ホールドルールは実譜面では未確認** |
| UNBEATABLE | 1 曲 (+コピー 1) | **0** | 0 | 同上 |
| PUMP IT UP RISE | 0 曲 (未導入/未確認) | — | 0 | `PIURiseCustom` オラクルと単体テストで検証（`HoldPairingTests`·`GameOracles`） |

---

## 🔧 2. プロファイル別パラメーター

JSON に入っている値です。判別方式とペアポリシーの意味は [hold_pairing_spec.md §2·§5](hold_pairing_spec.md) を参照してください。

### STARTRAIL (`startrail`) — KeyValue

| `kind` | チャンネル | 始点キー | 終点キー | ポリシー | 範囲 (`scope`) |
|:---|:---|:---:|:---:|:---|:---|
| `Hold` | `16` `11`~`15` `18` | `02` | `03` | `ReplacePending` | `Channel` — レーンごとに別々 |
| `Gate` | `16` `11`~`15` `18` | `04` | `05` | `ReplacePending` | `AllChannels` — チャンネルを問わず 1 本の列として |

> ゲームパーサーはレーンごとに**待機枠が 1 つだけ**のため、終点が来る前に始点がもう一度来ると前の始点を捨てます（`ReplacedHead` 診断）。
> ゲート（キー音値 `04`/`05`）はどのチャンネルに置いてもゲーム側レーン 9 番 1 つに集まってペアリングされるため `AllChannels` です。
> チャンネルが異なるペアはグリッドにボディの代わりに**接続線**で描きます。
>
> ガイドのチャンネル `#xxx04`/`#xxx05`（ゲートレーン演出）は編集対象外のため原文保存でそのまま通過します。
> 編集レーンに置く**キー音値** `04`/`05` とは別の層です。

### STARGAZER (`stargazer`) — FileNameKeyword

| 項目 | 値 |
|:---|:---|
| 必須キーワード | **`hold` · `long` · `롱` · `홀드` · `长` · `長`** — これがないファイル名はすべて通常単ノーツ |
| 始点キーワード | `시작` `start` `head` `开始` `開始` `起始` `起点` `头` `頭` |
| 終点キーワード | `끝` `end` `tail` `结束` `終了` `终止` `终点` `尾` |
| `tailFirst` | **`false`** — MOD が始点キーワードを先に見る |
| ポリシー | `NearestUnconsumedTail`（**仮定**） |

> [!WARNING]
> MOD はノーツごとに `StartPoint`/`EndPoint` 目印だけ渡し、**ペアはゲームエンジンが結びます。** そのルールは確認できていません。
> そのためこのプロファイルだけが `Assumed` で、画面にオレンジ色の警告が出ます。
>
> DEFLATE と同じ判別方式ですが**必須キーワードがある点が異なります。** `synth_start.wav` はどちらのゲームでもホールドではありません。

### GUNVOLT (`gunvolt`) — KeyValue (N:M)

| `kind` | 始点キー | 終点キー | ポリシー |
|:---|:---|:---|:---|
| `Hold` | `02` | `19` | `NearestTailShared` — 終点ノーツを**消費しない** |
| `Fairy` | `11` `12` `13` `14` `15` `16` `17` `18` (8方向) | `1A` `1B` | `FifoQueue` — 最も長く待った始点とペアリング |

> [!IMPORTANT]
> * ホールドは終点ノーツを消費しないため、**複数の始点が 1 つの終点を共用できます。** ゲームは正常に受け取りますが、
>   意図した配置か確認するよう `SharedTail` 注意を表示します。
> * フェアリーは始点 8 種 ↔ 終点 2 種の N:M です。始点を待ち行列に並べ、同位置なら始点が先です。
>   終点が始点より後に来なければゲームコード同様**両方捨てます**（両方孤児）。
> * 8 方向フリック（`03`〜`0A`）はペアのない単発のため対象外です。チャンネル `13` はノーツチャンネルではありません。

### DEFLATE (`deflate`) — FileNameKeyword

| 項目 | 値 |
|:---|:---|
| チャンネル | `16` `11` `12` `13` `14` |
| 始点キーワード | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `hold_start` `ln start` `lnstart` |
| 終点キーワード | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `hold_end` `ln end` `lnend` |
| 必須キーワード | なし |
| `tailFirst` | **`true`** — 両方を含むファイル名は終点 |
| ポリシー | `NearestUnconsumedTail` — 各始点より後ろにある未使用の終点のうち最も近い 1 つ |

> [!CAUTION]
> **ホールドペアのキー音番号が役割順と逆です。** `00B`=始点 / `00A`=終点、`00D`=始点 / `00C`=終点 …
> 番号だけ見て選ぶと逆になりやすいです。キー音リスト・パレットの役割バッジ（`▶ 홀드 시작` / `■ 홀드 끝`）を見て選んでください（[spec §8](hold_pairing_spec.md)）。
> 逆に置くとグリッドにボディが出ず孤児警告（オレンジ点線）が出るためその場でわかります。
>
> レーン `15`・`18` に置いたノーツはゲーム内で**警告なく静かに消えます。** ドロップレーン（`14`）にはホールドペアがありません。

### UNBEATABLE (`unbeatable`) — FileNameBase + 出現順

| 項目 | 値 |
|:---|:---|
| チャンネル | `16` `11` `12` `13` `14` `15` |
| 種類 (`kind`) | `Hold` · `Double` · `Spam` — ファイル名基本名で判定 |
| 取り除く接尾辞 | ` end`（スペース含む） — 取り除いた後の基本名を比較 |
| ポリシー | `Alternate` — 同じレーン・同じ種類の出現順で奇数=始点、偶数=終点 |

> ` end` 目印自体はゲーム側がペアを決めるのに使いません。エディタは目印と順序が**初めて食い違った箇所**を
> `ParityBreak` として知らせるためだけに使います。チャンネル `18` はノーツではなくカメラ／方向転換演出です。

### PUMP IT UP RISE (`pump_it_up_rise`) — FileNameKeyword + ReplacePending

| 項目 | 値 |
|:---|:---|
| チャンネル | `16` `11` `12` `13` `14`（エディタ左→右 5 キー: `↙ ↖ ◎ ↗ ↘`） |
| キー幅 | **2 桁 / 3 桁自動**（`#WAV01`~`ZZ` 既定、`#WAV001`~`ZZZ` 検出時に 3 桁切替） |
| 始点キーワード | `홀드 시작` `홀드시작` `hold 시작` `hold시작` `hold start` `holdstart` `long start` `longstart` `ln start` `lnstart`（空白・`_`・`-` 変形含む） |
| 終点キーワード | `홀드 끝` `홀드끝` `hold 끝` `hold끝` `hold end` `holdend` `long end` `longend` `ln end` `lnend`（空白・`_`・`-` 変形含む） |
| `tailFirst` | **`false`** — MOD が始点キーワードを先に見る |
| ポリシー | `ReplacePending` — レーンごとに待機枠が 1 つだけのため新しい始点が前の始点を上書き |

> チャンネル `15`・`18` は無視されます。
> 孤児の始点はゲーム内でステップを生成せず無視され、孤児の終点は空き位置に通常単ノーツ（`X`）として降格されます。

### Muse Dash (`muse_dash`) — FileNameUid + 出現順 · **サポート対象外**

> [!WARNING]
> 6 桁 UID 体系と出現順の伝播により作成時間がかかりすぎるため（340 ノーツで約 4 時間）**公式譜面作成対象から除外**しました。
> 以下は exe に入っているプロファイルの値です。

| 項目 | 値 |
|:---|:---|
| UID | ファイル名先頭 6 桁の数字 (`^([0-9]{6})`) |
| 先頭 4 桁 (優先) | `0002`=ハート · `0003`=スコア · `0004`=シーン切替 → ペア対象外 |
| タイプ桁 | 0 始まり `offset 2`, `length 2` — `02`=ホールド, `04`=サンドバッグ, `03`/`09`=障害物, `17`=幽霊 |
| 名前推定 | UID で決まらないときのみ `heart`·`score`·`sandbag`·`hold` などのキーワードで判定 |
| ポリシー | `Alternate` — `Hold` と `Sandbag` は**列を別々に**数える（ゲームコード確認済み） |

> [!CAUTION]
> **出現順方式にのみ伝播があります。** 列の途中にホールドを 1 つ差し込むと**それ以降すべてが反転します。**
> チェッカーは**初めてずれた箇所**のみ `ParityBreak` として指摘します。ファイル名末尾の `_dt[秒]` はオフセットデルタのため
> このゲームでは接尾辞をキーワードに使ってはいけません。

---

## 🚫 3. 全プロファイルに共通すること

* **編集対象チャンネルは `16,11,12,13,14,15,18` だけです**（[`BmsParser`](../../bms%20editer/Services/BmsParser.cs)）。プロファイルのチャンネル一覧はこのうち**どこを見るか**を絞るものであり、増やすことはできません。
* **標準 LN チャンネル `51~59` と `#LNOBJ` はどのプロファイルも使いません。** 原文保存でそのまま通過します。
* **プロファイルが決まらなければホールド検出はすべてオフになります。** 通常の BMS は従来どおり動きます。
* プロファイルは次の順で決まります（[spec §10](hold_pairing_spec.md)）。
  1. ファイルの `#BMSEDITER_PROFILE <id>` — ユーザーがドロップダウンから選ぶと保存時に書かれます。
  2. なければ譜面パスのフォルダ名（`pathHints`）から推定 — **画面にのみ使いファイルには書きません。**
     譜面が入った曲フォルダは**一番最後に**見ます。曲タイトルにはゲーム名と同じ単語がよく含まれるため（`DEFLATE\hwa\Stargazer\`）、
     曲フォルダから見ると別ゲームと誤推定されます。
* exe 横の `profiles\` フォルダの JSON は手で編集できます。読めなかったファイルは**そのファイルだけ**除外され理由が `LoadErrors` に残ります。
  `null` と書かれたリストは空リストとして読み、ルール・役割が空、未知のポリシー値、不正な `uidTable.pattern` 正規表現は読み込み時に拒否します。
* 条件ブロック（`#RANDOM`/`#IF`）の分岐同士をまたいでペアリングすることは絶対にありません。

---

## ➕ 4. ゲームを追加する手順

1. ゲーム MOD のパーサーソースを読み、`guides/` に**ガイド文書**を 1 本書きます。
2. `bms editer/Profiles/<id>.json` を追加します。**コードは直しません。** 判別方式（`role.type`）と
   ペアポリシー（`policy`）は既存のものから選びます。合うものがなければ [spec §2·§5](hold_pairing_spec.md) に先に書いてからコードへ追加します。
   `FileNameUid`/`FileNameBase` は `Alternate` とのみ、それ以外は `Alternate` 以外のポリシーとのみ組み合わさります（読み込み時に検査）。
3. `verification` はゲームコードで確認済みなら `Source`、そうでなければ `Assumed` から始めます。
4. **この文書 §1 の表に 1 行**、§2 にパラメーター節を追加します。
5. 実譜面照合を入れるには、テストの `GameOracles` にゲームコードを移植し `GameChartCorpus` にゲームフォルダを書きます。
6. 実際に譜面を作ってゲームで確認したら `Playtested` へ上げます。

> exe 横に `profiles\` フォルダを置き同じ id の JSON を入れると内蔵プロファイルを上書きします。リビルドなしで試せます。

---

関連ドキュメント: [🔗 hold_pairing_spec.md](hold_pairing_spec.md)（ペアリングルール） · [⏱️ authoring_time.md](../issues/authoring_time.md)（作成時間・改善候補） · [grid_specification.md](grid_specification.md)（グリッド分割ルール）
