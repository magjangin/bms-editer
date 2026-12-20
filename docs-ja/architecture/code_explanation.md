[한국어](../../docs/architecture/code_explanation.md) · [English](../../docs-en/architecture/code_explanation.md) · [日本語](../../docs-ja/architecture/code_explanation.md) · [简体中文](../../docs-zh-CN/architecture/code_explanation.md)

> このドキュメントは韓国語版の翻訳です。

# BMS Editor - コード解説書 (Code Explanation)

このドキュメントでは、BMS エディタプロジェクトを構成する各ソースコードファイルの役割、内部アーキテクチャ、およびコンポーネント間のデータフローを説明します。
リンクはリポジトリ内の相対パスなので、GitHub 上でも別 PC に取得したコピーでも開けます。

---

## 📂 1. Models (データモデル)

譜面データ、ヘッダー情報、行／ノーツ構造およびレーン設定を表現するコアオブジェクト階層です。

| ファイル名 | 役割およびコア構造 |
| :--- | :--- |
| **[BmsChart.cs](../../bms%20editer/Models/BmsChart.cs)** | BMS 譜面全体データのコンテナです。ヘッダー (`Header`)、ノーツ (`Notes`)、キー音表 (`WavTable`)、拡張 BPM 表 (`BpmTable`)、小節長さ倍率 (`MeasureLengths`)、BPM 変化 (`BpmChanges`)、保存原文行 (`PreservedLines`)、条件ブロック含有有無 (`HasConditionalBlocks`) を保持します。読み込んだ譜面を差し替える場所は `ReplaceContentWith` 一か所です（コレクションが増えてもここだけ直します）。 |
| **[BmsHeader.cs](../../bms%20editer/Models/BmsHeader.cs)** | タイトル・アーティスト・ジャンル・基本 BPM・プレイヤーモード・Rank・レベルと、エディタ専用ヘッダー 2 つ — 音源オフセット (`AudioOffsetMs` = `#BMSEDITER_OFFSET`) とゲームプロファイル (`ProfileId` = `#BMSEDITER_PROFILE`) — を保存します。パスから推定したプロファイルはここに入れません。 |
| **[BmsNote.cs](../../bms%20editer/Models/BmsNote.cs)** | 個別ノーツです。小節 (`Measure`)、レーン (`LaneId`)、小節内位置 (`Position`, 0.0〜1.0)、キー音 (`WavKey`)、条件ブロック分岐 (`BranchId`)、元行順 (`SourceLineOrder`) を持ちます。選択・移動・コピーに使う小さなレコード（`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`）もここにあります。 |
| **[BpmChange.cs](../../bms%20editer/Models/BpmChange.cs)** | 曲途中の BPM 変化 1 件（`Measure`, `Position`, `Bpm`）です。`#xxx03`・`#xxx08` のどちらから来ても同じ形で扱います。 |
| **[BmsRawLine.cs](../../bms%20editer/Models/BmsRawLine.cs)** | エディタが直接編集しない原文行（BGM、非対応チャンネル、コメント、条件制御文など）をロスなく保持します。行順 (`Order`)、分岐 (`BranchId`)、制御文フラグ (`IsControlFlow`) を追跡します。 |
| **[BmsWavItem.cs](../../bms%20editer/Models/BmsWavItem.cs)** | キー音一覧の 1 行です。キー、再生に使う実パス (`FilePath`)、ファイルに書かれていた原文 (`SourceText`)、パス推測フラグ (`IsPathGuessed`) を持ちます。推測したパスは保存時に原文へ戻して書きます。 |
| **[LaneDefinition.cs](../../bms%20editer/Models/LaneDefinition.cs)** | 編集レーンを定義します。既定は 1P 鍵盤チャンネル `16, 11, 12, 13, 14, 15, 18` です。 |
| **[GameProfile.cs](../../bms%20editer/Models/GameProfile.cs)** | ゲームプロファイル (JSON) モデルです。id・表示名・検証状態 (`ProfileVerification` = `Assumed`/`Source`/`Playtested`)・パスヒント・ホルドルール (`HoldRule`) と、ルール内の判別方式 (`HoldRoleSource` = `KeyValue`/`FileNameKeyword`/`FileNameBase`/`FileNameUid`)・ペアポリシー (`HoldPairingPolicy` 5 種)・範囲 (`HoldScope`)・UID 表 (`UidTable`) を定義します。 |
| **[HoldModels.cs](../../bms%20editer/Models/HoldModels.cs)** | 非破壊の派生リンクモデルです。ペア 1 組 `HoldLink(Head, Tail, Kind)`、診断 `HoldDiagnostic`（種別 `HoldDiagnosticKind` 6 種・レベル `Error`/`Warning`・ノーツ・メッセージ）、結果集合 `HoldPairingResult` を定義します。`Chart.Notes` には触れません。 |

---

## ⚙️ 2. Services (ビジネスロジックおよびエンジン)

ファイルパース、シリアライズ保存、オーディオデコード、リアルタイムミキシング再生および時間軸同期を担当するエンジン層です。

| ファイル名 | 役割および主要技術 |
| :--- | :--- |
| **[BmsParser.cs](../../bms%20editer/Services/BmsParser.cs)** | パースパイプライン Core です。`BmsParseResult` 定義と 2 パス `Parse()` — 第 1 パスでヘッダー・`#WAV` 定義を集め、第 2 パスでデータ行をノーツへ展開しつつ編集対象外の行を原文そのまま保存（`PreservedLines`）します。条件ブロック（`#RANDOM`/`#IF`/`#SWITCH`）の分岐（`BranchId`）もここで追跡します。以下 4 パーティションに分割されています。`Parse(filePath, documentPath)` は内容を filePath から読みつつ相対パスは documentPath のフォルダ基準で探します（自動保存を元の場所の文書として復元するときに使用）。小節番号が 9999 を超えるか int 範囲外の行はデータ行として読まず原文のみ保持します（`MaxSupportedMeasure`）。キーは `ToUpperInvariant()` で大文字化します。大文字小文字を区別する `#BASE 62` 譜面は `ThrowIfCaseSensitiveKeys` が理由付きで拒否します（v0.2.49）。 |
| **[BmsParser.Patterns.cs](../../bms%20editer/Services/BmsParser.Patterns.cs)** | BMS 文法正規表現を集めたパーティションです。全 `[GeneratedRegex]` 宣言と、第 1 パスで消費済みヘッダーか判定する `IsConsumedHeader` があります。データ行正規表現は規格を超える 4 桁小節も受け付けます。 |
| **[BmsParser.Headers.cs](../../bms%20editer/Services/BmsParser.Headers.cs)** | ヘッダー解釈パーティションです（v0.2.44）。`BranchTracker` が `#RANDOM`/`#IF`/`#SWITCH` 分岐番号を 1・2 パスとも同じルールで数え、`HeaderReader` がヘッダーを譜面へ格納します。分岐内ヘッダーは元の位置に保持し、画面・再生値にはブロック外に同ヘッダーがないときだけ第 1 分岐のものを使います。 |
| **[BmsParser.Channels.cs](../../bms%20editer/Services/BmsParser.Channels.cs)** | 時間軸チャンネル解釈パーティションです。小節長さ (`02`)・直接 BPM (`03`)・`#BPMxx` 参照 BPM (`08`) を読んで譜面に格納し、2 桁／3 桁キー音分割サイズ判定 (`DetermineChunkSize`) を担当します。（`#STOP` (`09`) はまだ読みません） |
| **[BmsParser.MediaPaths.cs](../../bms%20editer/Services/BmsParser.MediaPaths.cs)** | メディアパス解決パーティションです。譜面フォルダ配下を走査してファイル名インデックスを作り、書かれた場所にファイルがなければ同名を探して紐付けます。その**推測有無を `guessed` で知らせ**、推測結果が保存ファイルに固定されないようにします。 |
| **[BmsParser.Encoding.cs](../../bms%20editer/Services/BmsParser.Encoding.cs)** | エンコーディング検出パーティションです。バイト列を一度だけ読み BOM → 厳密 UTF-8 → CP932/CP949 順に判別します。CP932 と CP949 は互いのバイトをエラーなく通すため、**`#WAV`/`#BMP` ファイル名が実際にフォルダに存在する個数**（第 1 順位）と半角カタカナ・制御文字スコア（第 2 順位）で判定します。選んだエンコーディングは保存にそのまま使われます。 |
| **[BmsWriter.cs](../../bms%20editer/Services/BmsWriter.cs)** | 譜面モデルを BMS テキストへシリアライズします。小節内ノーツ位置の最小公倍数 (LCM) で分割解像度を決め（上限 1920）、編集した鍵盤行と保持した原文行を小節順にマージして書きます。条件行と分岐ノーツは（小節、元行番号）順で同じソートに入ります。 |
| **[SafeFileWriter.cs](../../bms%20editer/Services/SafeFileWriter.cs)** | アトミック保存です。同一フォルダの一時ファイル (`.tmp`) に最後まで書き切った後のみ原本を差し替え、直前の内容を `.bak` として残します。ネットワークドライブなど `File.Replace` が使えない場所では `.bak` なしの `Move(overwrite)` にフォールバックします。保存成功時、以前の異常終了で残った同名 `<guid>.tmp` のうち 10 分（`StaleTempAge`）超のものだけ掃除します。 |
| **[DocumentSnapshotStore.cs](../../bms%20editer/Services/DocumentSnapshotStore.cs)** | 🛟 自動保存・保存履歴・異常終了検知です。文書ごとに `recovery/snapshots/<曲フォルダ>_<ファイル名>_<ハッシュ>/` フォルダへ自動保存 (`_auto`) と上書き直前コピー (`_before-save`) を種別ごとに最新 10 個ずつ残し、1 か月超未使用の文書フォルダは削除します（先に書きかけ `.tmp` を掃除して経過判定が狂わないようにします）。起動ごとに `recovery/sessions/` へセッションファイルを置き、正常終了で消します。親プロセス（PID+開始時刻）が存在しないセッションファイルが残っていれば異常終了とみなし復旧対象になります。復旧待ちスナップショットは上限を超えても削除しません。スナップショットの `#WAV` パスは元の曲フォルダ基準です。 |
| **[ErrorLog.cs](../../bms%20editer/Services/ErrorLog.cs)** | 予期しない例外を `logs/error-*.log` として 1 件ずつ記録します（最新 30 件）。同じ例外が 5 秒以内に繰り返されたら 1 回だけ書き、書き込み失敗時も決して投げません。1 件の例外本文は `MaxExceptionChars` (256K 文字) で切り詰め省略文字数を記し、保持上限以下なら `Prune` はソートなしで即終了します。 |
| **[AppDataPaths.cs](../../bms%20editer/Services/AppDataPaths.cs)** | アプリが作るファイルの場所（`%LocalAppData%\rhythm bms editer` 配下の `logs`・`recovery`・`WebView2`）を `Lazy<string>` で 1 回だけ決定します。決定ルールは `ResolveRoot(localAppData, fallbackBase)` にありテストが実フォルダを汚しません。`%LocalAppData%` が空や相対パスなら一時フォルダ、それもなければ実行フォルダ配下を使います。旧 `bms editer` フォルダがあれば初回起動時に自動移行します。 |
| **[ChartTimeline.cs](../../bms%20editer/Services/ChartTimeline.cs)** | **「小節位置 ↔ 絶対時刻(秒)」変換を専担**します。小節長さ倍率 (`#xxx02`) と BPM 変化 (`#xxx03`/`#xxx08`) を累積し、グリッド線・ノーツ・クリック・キー音再生が同じ時刻基準を使うようにします（`SecondsAt` / `MeasurePositionAt`、二分探索 + 上限/NaN 防御）。 |
| **[KeySoundPlayer.cs](../../bms%20editer/Services/KeySoundPlayer.cs)** | Win32 `waveOut` ベースのマルチチャンネル（ポリフォニック）キー音ミキサーです。ネイティブバッファ 3 つ（各 40ms）をバックグラウンドスレッドが埋め、事前デコード済み PCM を `MixVoice`（音量 100% なら float 変換なしの整数加算）で合算したあとソフトリミッター (`SoftLimit`) で出力します。再生中はデバイスを開いたままデバイスクロック基準で 0.25 秒先にサンプル単位予約（`ScheduleIfDecoded`、実測遅延 0.9ms）し、未展開のキー音はファイルあたり 1 タスクでバックグラウンドデコードします。`ClearCache()` で文書切替時にキャッシュを空にし、`WaveOutWrite` 失敗時はデバイスを閉じて再オープン復旧します。同時発音数は `MaxVoices` (96) で制限し、予約音にはデバイス時計番号 (`ClockId`) を持たせて再接続時の古い予約を破棄します。0.5 秒超開けなければ待機音も破棄します（v0.2.51）。 |
| **[WinMmNative.cs](../../bms%20editer/Services/WinMmNative.cs)** | `KeySoundPlayer` と `OggAudioPlayer` が共有する Win32 `winmm.dll` 定数（`WHDR_*`, `TIME_*`, `SND_*`）、構造体（`MmTime`, `WaveFormat`, `WaveHeader`）、`[LibraryImport("winmm.dll")]` 宣言を 1 か所にまとめたネイティブブリッジです。 |
| **[WavDecoder.cs](../../bms%20editer/Services/WavDecoder.cs)** | WAV（8/16/24/32bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`）と OGG を 44100Hz 16-bit Stereo PCM に統一します（線形補間リサンプリング）。すでに 44.1kHz 16bit の WAV と 44.1kHz モノ／ステレオ OGG (`FromOggPcm`) は `CopyPcm16` 高速経路でサンプルを無損失コピーし、ストリーミング方式のプレースホルダー data サイズ (`0xFFFFFFFF`) はファイル末尾まで読みます。空結果は null を返し `PlaySound` フォールバックへ渡します。 |
| **[WavKey.cs](../../bms%20editer/Services/WavKey.cs)** | Base-36 キー音番号（`01`〜`ZZ`, `001`〜`ZZZ`）のパース・書式・桁数判定ルールの単一箇所です。ビューモデルはすべてここだけを参照します。 |
| **[AudioOutput.cs](../../bms%20editer/Services/AudioOutput.cs)** | デバイスへ出る音を丸ごとオフにするスイッチです。テストと自動実行用で、アプリ画面にはありません。 |
| **[StallDetector.cs](../../bms%20editer/Services/StallDetector.cs)** | オーディオデバイスがエラーなしで停止したことを経過時間で検知します（v0.2.54）。キー音ミキサー（1 秒）と背景音再生（3 秒）で共用します。 |
| **[StableSort.cs](../../bms%20editer/Services/StableSort.cs)** | 同値同士の元の順序を保つソートです（v0.2.49）。「同位置なら後書きが勝つ」規則が掛かる重複ノーツ保存と BPM 変化で使います（`List.Sort` は 16 件超で順序を保ちません）。 |
| **[OggDecoder.cs](../../bms%20editer/Services/OggDecoder.cs)** | 背景音楽 (OGG) を `NVorbis` で一度だけ PCM16 へ展開します。再生と波形がその結果を共有し、実際に得られたサンプル数で長さを再設定します。 |
| **[OggAudioPlayer.cs](../../bms%20editer/Services/OggAudioPlayer.cs)** | `winmm.dll` の `waveOut` を `[LibraryImport]` で直接呼ぶ背景音再生機です。再生速度はデバイスサンプルレート変更で実装し（音程も変化）、カーソルはデバイスの実再生位置（`waveOutGetPosition`）を基準にします。音量は `waveOutSetVolume`（プロセスセッション全体のためキー音まで下がる）ではなく PCM サンプルへ掛けたコピー（`ScalePcm16`）で調整します。 |
| **[OggPeakLoader.cs](../../bms%20editer/Services/OggPeakLoader.cs)** | デコード済み PCM から波形ピーク（毎秒最大 80 枠、最大 2 万枠）とオンセット値を抽出します。バケット ↔ 時刻ルール（`GetBucketRatio` / `GetBucketRange`）をここ一か所に置きます。 |
| **[Holds/GameProfileCatalog.cs](../../bms%20editer/Services/Holds/GameProfileCatalog.cs)** | exe 内蔵プロファイル（`Profiles/*.json`, EmbeddedResource）と exe 横 `profiles\` フォルダの上書きを読み込み、ルールを検証します（`LoadErrors`）。`null` リストは空リストで補い、空のルール／役割・未知ポリシー値・不正正規表現は拒否し、どの例外もそのファイル 1 つだけ除外して進みます。上書きフォルダ自体が読めなくても `ListOverrideFiles` が理由を残し内蔵プロファイルで継続するため、`Lazy` `Default` が起動失敗を記憶するのを防ぎます。譜面パスのフォルダ名からゲームを推定します（`DetectFromPath`、譜面の曲フォルダは最後に見ます）。 |
| **[Holds/HoldPairingEngine.cs](../../bms%20editer/Services/Holds/HoldPairingEngine.cs)** | ルールごとにノーツを分類して `BranchId`・レーン別にまとめ、時系列ソートしてポリシーへ渡し、`HoldLink` と `HoldDiagnostic` の一覧を作ります。編集のたびに回るため役割はキー音番号ごとに記憶し、グループ化は辞書（レーン大文字小文字無視比較子）と `List.Sort`（時刻・同時順位・Index）で処理して LINQ 割り当てなしに `OrderBy` と同順を得ます。 |
| **[Holds/HoldPolicies.cs](../../bms%20editer/Services/Holds/HoldPolicies.cs)** | ペアポリシー 5 種（`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`）の実装です。すべて実ゲーム MOD コードを移植したもので、孤児・破棄始点・順序逆転 (`ParityBreak`)・共有終点・長さ 0 をハッシュ参照なし O(N) で診断します。 |
| **[Holds/HoldRoleClassifier.cs](../../bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | ノーツ 1 つがルール上で始点／終点／列構成員かを判定します。キー値 (`KeyValue`)、ファイル名キーワード (`FileNameKeyword`)、終点目印を除いた基本名 (`FileNameBase`)、ファイル名先頭 UID (`FileNameUid`, `UidTypeResolver`) を読みます。キー音リスト・パレットの役割バッジは `DescribeKey` が同ルールで決めます（v0.2.50）。 |

---

## 🖥️ 3. ViewModels (MVVM ビューモデル)

ユーザー入力コマンド処理、画面バインディング状態維持およびウィンドウ間通信を制御するプレゼンテーションロジック層です。

| ファイル名 | 役割および特徴 |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../bms%20editer/ViewModels/MainWindowViewModel.cs)** | メインビューモデル Core です。ヘッダー・グリッドバインディングプロパティ、小節数計算（曲末尾を `ChartTimeline` で測った小節と譜面の大きい方を下限）、`ChartTimeline` 連携、音源オフセットと ⚡ 自動調整（`TryDetectAudioOffsetMs`）、変更追跡 (Dirty) と `IDisposable` 解放を担います。 |
| **[MainWindowViewModel.Playback.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | 再生パーティションです。再生／停止／トグル、スクラブ（`ScrubPreview` はカーソルのみ、`ScrubCommit` は離すとき 1 回）、デバイスクロック基準再生位置更新（16ms `Render` タイマー + `RequestAnimationFrame`）、二分探索 + 0.25 秒サンプル単位キー音予約を担当します。曲末再生時は 0 秒から再開し (P-8)、停止時は `StopAll()` で即座に音声整理します。音源終了後はウォールクロック（`_audioEndedTimestamp`）で数え続け後半キー音まで鳴らします（v0.2.47）。 |
| **[MainWindowViewModel.Loop.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 区間リピート (A-B) パーティションです。区間は時刻ではなく**小節位置**（`LoopStartPosition`/`LoopEndPosition`、未設定時は `NaN`）で保持するため BPM・オフセットを変えても同じ小節を指します。`TryGetLoopSeconds`・`ShouldWrapLoop`・`LoopPlayStart` を `Playback` が呼び、リピート中は B までしかキー音予約しません。区間はファイルに保存せず `ResetDocumentState` で消します。 |
| **[MainWindowViewModel.UndoRedo.cs](../../bms%20editer/ViewModels/MainWindowViewModel.UndoRedo.cs)** | 元に戻す／やり直しパーティションです。6 大ノーツ編集経路を値型スナップショット（`NoteSnapshot[]`）+ 選択インデックスで最大 100 段階まで記録（`Ctrl+Z` / `Ctrl+Y` / `Ctrl+Shift+Z`）し、連続編集時は直前の配列を共有してメモリを節約します。再生中は `CanUndo`/`CanRedo` が無効になります。 |
| **[MainWindowViewModel.FileIO.cs](../../bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | 入出力パーティションです。BMS 開く／保存、元エンコーディング保持と損失時 UTF-8 フォールバック、OGG 非同期デコード (`LoadOggAsync`)、動画連携、新規文書初期化を担当します。`ResetDocumentState` で前の再生を確実に止め、`DocumentGeneration` により古い OGG 読み込みを破棄 (`OggLoadResult.Superseded`) し、`LoadDocument(内容パス, 文書パス)` 1 か所を通って保存前に履歴へ退避します。 |
| **[MainWindowViewModel.Safety.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Safety.cs)** | 🛟 安全機能パーティションです。未保存変更があるときのみ自動保存 (`AutoSave`)・緊急保存 (`EmergencySave`)、元のパス／エンコーディングの未保存文書としての復元 (`RecoverFromSnapshot`)、保存履歴記録、クリーン時のセッション消去を担います。`Snapshots` が null（テスト／デザイナー）ならディスクへ触れず例外も投げません。 |
| **[MainWindowViewModel.Editing.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | 編集・選択パーティションです。ノーツ配置／削除／移動（1 つでも動かせなければ全体不移動）、小節単位コピー、キー音一括置換、選択状態、キー音追加／削除を担います。再生中クリックはブロックし (P-1)、全編集が `NotifyNotesChanged()` を通りホールド再計算します。`SortByTimeStable`、`GetNextWavKey` 衝突回避、`OccupiedSlots` 分岐別重複判定（v0.2.48）を含みます。 |
| **[MainWindowViewModel.Holds.cs](../../bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | ゲームプロファイル・ホールドパーティションです。プロファイルを決定し（`HoldProfileOrigin`: Header → Path → User → None）、ペア結果・診断・検証文言・`Assumed` 警告を公開します。 |
| **[ControlPanelViewModel.cs](../../bms%20editer/ViewModels/ControlPanelViewModel.cs)** | **🎛️ コントロールパネル** ビューモデルです。`NoteStatsViewModel` の集計を引き継ぎ、選択レーン／キー音ノーツの一括選択とスクロール、プレビュー、一括置換、確認付き一括削除を行います。再集計後もキーで選択行を維持します。 |
| **[NoteStatsViewModel.cs](../../bms%20editer/ViewModels/NoteStatsViewModel.cs)** | **📊 統計ウィンドウ（閲覧専用）** ビューモデルです。実使用レーンとキー音別ノーツ数を 1 パスで集計し、編集通知で更新します。 |
| **[NoteSearchViewModel.cs](../../bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 検索／削除／置換ウィンドウのビューモデルです。選択有無・ノーツ種別（ロング = ホールドペア、非表示は `IsHiddenFilterUsable` 時のみ有効）・小節範囲 (0〜9999)・キー音範囲・レーン条件で検索・選択・削除・置換・小節コピーを実行します。20 件以上 (`ConfirmThreshold`) で確認し、不正キー範囲は何もせず理由を通知します（v0.2.52）。 |
| **[WavPaletteViewModel.cs](../../bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 キー音パレットビューモデルです。メインの `SelectedWavItem` と同期し、検索フィルター・表示モード（一覧〜特大アイコン）・選択時プレビューを提供します。 |
| **[OwnerObservingViewModel.cs](../../bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | 補助ウィンドウビューモデル共通基底クラスです。メイン VM 購読と `Dispose()` 解除を対にし、閉じたウィンドウのリークを防ぎます。 |
| **[BulkObservableCollection.cs](../../bms%20editer/ViewModels/BulkObservableCollection.cs)** | 一括差し替え時に `Reset` 通知 1 回だけを出すコレクションで、読み込み時の過剰な再集計を防ぎます。 |

---

## 🎨 4. Views & Controls (UI 画面およびカスタムコントロール)

Avalonia UI ベースの描画パイプラインとネイティブ連携を担う画面層です。

| ファイル名 | 役割および描画メカニズム |
| :--- | :--- |
| **[MainWindow.axaml](../../bms%20editer/Views/MainWindow.axaml)** | 最上位ウィンドウレイアウトです。メニュー・ツールバー・ステータスバー（音源読込および `DocumentNotice`）、波形+グリッド編集面、右パネル（動画・ヘッダー・ゲームプロファイルとホールド診断・設定・キー音一覧）を定義します。コードビハインドは下 7 ファイルに分割。 |
| **[MainWindow.axaml.cs](../../bms%20editer/Views/MainWindow.axaml.cs)** | コードビハインド Core です。VM 生成と配線、未保存保護の終了確認（`Closing` は非同期不可のため一度キャンセルして再試行、保存して閉じるでもエンコーディング警告を表示）、タイトル更新、VM 通知ルーティング（動画同期含む）を担います。 |
| **[MainWindow.FileIO.cs](../../bms%20editer/Views/MainWindow.FileIO.cs)** | ファイル・メディアダイアログパーティションです。BMS/OGG/動画/WAV 選択、フォルダ自動探索 (`FindBestFile`)、保存パスと安全ファイル名変換、エラー／警告表示を担います。拡張子フィルターは `PickerPatterns` から生成。 |
| **[MainWindow.Input.cs](../../bms%20editer/Views/MainWindow.Input.cs)** | キーボードパーティションです。ウィンドウ全体のショートカット（Space, Delete, Esc, 方向キー, `[`/`]`/`L`, Ctrl+S/Shift+S/O/N）と、テキスト入力・一覧・スライダーへキーを譲る `IsWithin<T>` 判定を担います。 |
| **[MainWindow.ToolWindows.cs](../../bms%20editer/Views/MainWindow.ToolWindows.cs)** | モードレス補助ウィンドウパーティションです。各種類 1 ウィンドウのみ開き、閉じる際に必ず購読解除します (`ShowToolWindow<TWindow>`)。 |
| **[MainWindow.Scrubbing.cs](../../bms%20editer/Views/MainWindow.Scrubbing.cs)** | ポインタースクラブパーティションです。中ボタンドラッグスクラブ（離すときコミット）、波形スクラブ要求、Tunnel 段階での再生停止横取り (`e.Handled = true`) を担います。 |
| **[MainWindow.Viewport.cs](../../bms%20editer/Views/MainWindow.Viewport.cs)** | スクロール・向きパーティションです。横／縦切替、検索／統計から選んだノーツへのスクロール、再生カーソル自動追従を担います。長さは `TimelineControlBase.ComputeTimelineLength` を参照。 |
| **[MainWindow.Safety.cs](../../bms%20editer/Views/MainWindow.Safety.cs)** | 🛟 安全機能パーティションです。`EnableSafety` 時にセッション開始・2 分自動保存タイマー起動・起動時復旧確認・正常終了時セッション削除・未処理 UI 例外時の緊急保存＋エラーダイアログ・記録フォルダ開放を担います。テストウィンドウでは無効。 |
| **[Controls/TimelineControlBase.cs](../../bms%20editer/Views/Controls/TimelineControlBase.cs)** | `NoteGridControl` と `OggWaveformControl` の基底クラスです。ズーム・小節数・分割 (`BeatSplit`, 既定 16)・BPM・音源長さ・オフセット、`ChartTimeline` ベースの `EnumerateGridLines`、再生カーソル、BPM 変更フラッシュ、`ComputeTimelineLength` 単一公式を共有します。 |
| **[Controls/TimelineControlBase.LoopRegion.cs](../../bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | 区間リピートの帯と A・B 境界線を波形・グリッドで共通描画する基底パーティションです（帯はグリッド線の下、境界線は上、"A"/"B" 文字は第 1 レーンのノーツを隠さないよう波形のみに描画）。 |
| **[Controls/NoteGridControl.cs](../../bms%20editer/Views/Controls/NoteGridControl.cs)** | 譜面グリッド・ノーツ・ホールドボディ・ペア問題枠の描画を担います。`Indexing` と `Input` で 3 分割。 |
| **[Controls/NoteGridControl.Indexing.cs](../../bms%20editer/Views/Controls/NoteGridControl.Indexing.cs)** | `NoteRenderIndex`・`HoldRenderIndex`・`HoldProblemRenderIndex` および共有二分探索 (`FindFirstVisible`) により毎フレームの時間・レーン再計算を排除します。 |
| **[Controls/NoteGridControl.Input.cs](../../bms%20editer/Views/Controls/NoteGridControl.Input.cs)** | 編集モード左クリック配置／右クリック削除 (`PlacementAt`)、ドラッグ範囲選択（`NoteRenderIndex` 二分探索再利用、Ctrl/Shift 追加）、ポインターキャプチャ喪失復旧を担います。 |
| **[Controls/OggWaveformControl.cs](../../bms%20editer/Views/Controls/OggWaveformControl.cs)** | BGM 波形とオンセットマーカー、小節番号・秒ラベルを描画し、`TimelineControlBase.PositionToAudioRatio` 経由で左ドラッグスクラブを要求します。 |
| **[Controls/VideoPreviewControl.cs](../../bms%20editer/Views/Controls/VideoPreviewControl.cs)** | Windows `WebView2` (HWND) で BGA 動画を 0.2 秒同期再生します。仮想ホストマッピング、祖先 `ScrollViewer` 交差クリッピング、DPI／位置追従、COM 例外防御、`async void` 内の `ErrorLog` 記録、GPU/レンダラー/ブラウザ停止時の自動復旧（10 秒間隔制限、v0.2.53）を備えます。 |
| **[ToolWindowInputHelper.cs](../../bms%20editer/Views/ToolWindowInputHelper.cs)** | 4 つの補助ウィンドウとメインウィンドウが共有するショートカット（Space, Ctrl+Z/Y, Esc）および `IsWithinTextInput` フォーカス判定ヘルパーです。 |
| **[ConfirmWindow.axaml / .cs](../../bms%20editer/Views/ConfirmWindow.axaml.cs)** | 共通確認ダイアログです。OK/キャンセル、通知のみ、保存/保存しない/キャンセル（×で閉じると `Cancel`）、カスタム 2 択 `ShowChoiceAsync` を提供します。 |
| **[NoteSearchWindow.axaml / .cs](../../bms%20editer/Views/NoteSearchWindow.axaml.cs)** | 🧰 検索／削除／置換ウィンドウ（Esc で閉じます）。 |
| **[NoteStatsWindow.axaml / .cs](../../bms%20editer/Views/NoteStatsWindow.axaml.cs)** | 📊 統計ウィンドウ（閲覧専用）。 |
| **[ControlPanelWindow.axaml / .cs](../../bms%20editer/Views/ControlPanelWindow.axaml.cs)** | 🎛️ コントロールパネル（操作ボタンはすべてリスト外、行ダブルクリックでノーツ選択）。 |
| **[WavPaletteWindow.axaml / .cs](../../bms%20editer/Views/WavPaletteWindow.axaml.cs)** | 🎨 キー音パレット（複数 WAV 一括追加可、開くと編集モードを有効化）。 |

---

## 🧩 5. その他のファイル

| ファイル | 役割 |
| :--- | :--- |
| **[Program.cs](../../bms%20editer/Program.cs) · [App.axaml.cs](../../bms%20editer/App.axaml.cs)** | エントリーポイントです。`App` が安全機能有効でメインウィンドウを生成し `Dispatcher.UIThread.UnhandledException` を受け、`Program` がバックグラウンド例外や起動失敗を `ErrorLog` へ記録します。 |
| **[Profiles/*.json](../../bms%20editer/Profiles)** | ゲームプロファイル原本です。値の意味は [game_profiles.md](../specifications/game_profiles.md) にあります。 |
| **[bms editer.csproj](../../bms%20editer/bms%20editer.csproj) · [win-x64.pubxml](../../bms%20editer/Properties/PublishProfiles/win-x64.pubxml)** | ビルド・配布設定です。配布物は self-contained 単一 exe で、PDB/XML は除外されます。 |
| **[bms editer.Tests/](../../bms%20editer.Tests)** | xUnit テストスイートです。ヘッドレス `WindowSmokeTests`、実譜面比較 `RealGameChartTests`、`ResilienceTests`、`ReleaseConsistencyTests` を含みます。 |
