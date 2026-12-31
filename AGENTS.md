# rhythm bms editer — Agent Guidelines

BMS/BMSC 리듬게임 차트 에디터(`rhythm bms editer`, 구 `bms editer`). `.NET 10.0` (`net10.0`, C# 13, `Nullable`), `Avalonia UI 12.2.2` (Skia, `FluentTheme`, `CompiledBindings`), `CommunityToolkit.Mvvm 8.4.2`, Win32 `waveOut` + `NVorbis` + `WebView2` 기반이며 앱 데이터는 `%LocalAppData%\rhythm bms editer`를 사용합니다. 시간 변환 표준은 `time = tick * 240 / bpm`입니다.

---

## Always-On 불변 규칙

1. **UI 스레드 비차단 & 렌더링**: 키음 디코딩·파형·자동 저장은 백그라운드 실행. 타임라인 길이는 `ComputeTimelineLength()` 단일 공식, 재생 커서는 `PlaybackCursorLayer`의 `TranslateTransform`으로만 이동(`AffectsRender`·`InvalidateArrange` 금지). 정적 브러시·펜은 `.ToImmutable()`, 툴바 버튼은 `Focusable="False"` 유지(Space 독립성).
2. **노트 배열 불변 & Undo/Redo**: `NoteRenderIndex`는 참조만 비교하므로 제자리 수정 금지(`NotifyNotesChanged`로 새 배열 전달). 편집 경로 추가 시 `MainWindowViewModel.UndoRedo.cs`(`NoteSnapshot[]`, 100단계) 기록 연결, `IsPlaying` 중 편집·`CanUndo`/`CanRedo` 차단.
3. **오디오 분리 & 실측**: `waveOutSetVolume` 사용 금지(세션 전체 음량; `ResetLegacySessionVolumeOnce` 예외). 배경음은 `OggAudioPlayer.ScalePcm16`, 키음은 `KeySoundPlayer` 믹서 게인 사용. 재생 중 키음은 `ScheduleIfDecoded`(0.25s 룩어헤드, 0.2s lead-in), 오디오 변경 시 `VAD\Process_Loopback` 실측 필수.
4. **열기·저장·조건 블록**: 모든 열기는 `LoadFolderMediaAsync`/`LoadCompanionMediaAsync` 관문 통과 + `DeferHoldRecompute()`. `BmsWriter.Write`는 블록 밖=마디 순, 블록 안(`IsControlFlow || BranchId > 0`)=원문 `Order` 순, 갈래 안 헤더(`#WAV`·`#BMP`·`#TITLE` 등)도 원문 자리에 보존(`BmsWavItem.IsConditional`은 블록 밖 목록에 쓰지 않음), 갈래 추적은 `BmsParser.BranchTracker` 한 곳, 충돌은 `FillSlots`(1920→인접 빈 칸) 회피.
5. **줄바꿈·테스트·Avalonia 12**: `.gitattributes`(`* text=auto`) 준수(`\r\r\n` 금지, `git ls-files --eol` `i/lf`). 헤드리스 창 테스트 종료 전 `vm.MarkClean()` 호출. 드롭은 `e.DataTransfer`·`DataFormat.File`·`TryGetFiles()` 사용.

---

## 빌드 · 테스트 · 배포

```powershell
dotnet build                                                         # 경고 0 / 오류 0 필수
dotnet test                                                          # 798개 테스트 통과 필수 (Windows / CRLF·waveOut)
dotnet publish "bms editer/bms editer.csproj" -p:PublishProfile=win-x64
./scripts/bump-version.ps1 0.2.13                                    # 릴리즈 버전 올림(csproj + CHANGELOG 틀)
```
- **테스트·에이전트 실행은 무음, 사람은 소리 출력**: `SilentTestRun` 이 테스트 중 `AudioOutput.Muted` 를 켜고, 앱 직접 실행 시에는 에이전트/CI 환경 변수(`ANTIGRAVITY_AGENT`, `CLAUDECODE`, `CODEX_THREAD_ID`, `CI` 등)가 있으면 자동 무음, 사람이 직접 실행하면 소리가 정상 출력됩니다. 강제 제어는 `BMSEDITER_MUTE=1`/`0`, 테스트 소리 확인은 `BMSEDITER_TEST_SOUND=1`. 소리를 내는 출력 경로를 새로 만들면 이 스위치를 꼭 보게 하십시오.
- **SDK 고정**: 루트 `global.json` 이 .NET 10 SDK 대역(`10.0.100`, `rollForward: latestFeature`, 프리뷰 금지)을 고정합니다. 11.x 프리뷰나 다른 메이저가 설치돼도 빌드가 그쪽으로 넘어가지 않습니다. 업데이트가 10.x SDK 를 지우면 `dotnet` 이 "compatible SDK not found" 로 멈춥니다 → `winget install --id Microsoft.DotNet.SDK.10 --exact` ([update-resilience.md §1-1](docs/handover/update-resilience.md)).
- **의존성 업데이트**: `.github/dependabot.yml` 이 매주 월요일 NuGet·Actions 업데이트 PR 을 엽니다. Avalonia* 는 한 그룹으로만 올라가고 메이저는 제외되며, `AvaloniaPackageVersionTests` 가 버전이 갈린 PR 을 막습니다.
- **무작위 시험(fuzz)**: `*FuzzTests` 9종(차트 왕복 3모드·인코딩·편집 Undo·편집 후 저장·홀드 짝·타임라인·프로파일·깨진 파일·복구 저장소)은 기본 수십~수백 회만 돕니다. 파서·저장기·인코딩·홀드·프로파일 코드를 고치면 `$env:BMS_FUZZ_ROUNDS=20000` (+ 새 구간은 `BMS_FUZZ_START`)으로 크게 돌려 보십시오. v0.2.54~v0.2.66 에서 무작위 시험이 결함 6건을, 깨진 OGG·WAV 시험이 과다 할당 2건을 찾았습니다([resolved_issues.md](docs/issues/resolved_issues.md) Y 절).
- **최적화는 실측 후 반영**: 옛 코드와 결과가 같음을 확인하고 `DOTNET_TieredCompilation=0`·best-of-N 으로 전후를 잰 뒤 [performance_measurements.md](docs/architecture/performance_measurements.md) 표에 더합니다. 측정 없이 넣은 "최적화"가 실제로 느렸던 사례가 있습니다(v0.2.25·v0.2.40).
- **CI/릴리즈**: `.github/workflows/ci.yml`(`-warnaserror`) · `.github/workflows/release.yml` (`csproj` `<Version>` 한 줄 — Assembly/File/InformationalVersion 은 자동 파생 + `CHANGELOG.md` `## [<버전>]` 동기화 후 `v<버전>` 태그 푸시). 릴리즈는 exe 파일 버전을 태그와 대조하고, 재실행해도 기존 릴리즈에 자산을 덮어써 멱등입니다.

---

## 상세 문서 라우팅 테이블

| 작업 영역 | 문서 | 포함 내용 |
|---|---|---|
| 아키텍처 & 23 Rationale | [architecture-and-rationale.md](docs/handover/architecture-and-rationale.md) | 기술 스택, `EmbeddedResource`, 오디오 믹싱·음량 분리, 조건 블록·Undo/Redo·열기/저장 관문 |
| 업데이트 내성 · 릴리즈 안전장치 | [update-resilience.md](docs/handover/update-resilience.md) | `global.json`·버전 단일 출처·Dependabot(Avalonia 그룹)·CI 캐시·릴리즈 멱등·`bump-version.ps1`·`ReleaseConsistencyTests`·`DocumentationLinkTests`·연속 릴리즈 절차·런타임 내성 표 |
| 실패한 시도 (Dead Ends) | [dead-ends.md](docs/handover/dead-ends.md) | 롤백·폐기된 16가지 접근 (`8b44887`, `d7775f9`, `waveOutSetVolume`, 헤드리스 `RunJobs`/`Close`, main CI 동시성 그룹 등) |
| 지원 게임 · BMS · 릴리즈 | [games-bms-and-release.md](docs/handover/games-bms-and-release.md) | 지원 게임 8종·분석 원칙(`ilspycmd`/`SignatureDumper`)·BMS 수식·CI/릴리즈 절차 |
| 직관적인 개선 계획 | [intuitive-ux-plan.md](docs/handover/intuitive-ux-plan.md) | 툴바 압축·보조 창 통폐합·컨텍스트 미니 바·구간반복 직접 조작·두 에디터 경계 정리안 |
| 전체 문서 허브 | [docs/README.md](docs/README.md) | 기존 아키텍처·게임 가이드·사양서·이슈 트래커 전체 인덱스 |
| 코드 구조 · 동기화 · AV | [docs/architecture/](docs/architecture/) | [code_explanation.md](docs/architecture/code_explanation.md), [bpm_sync_principles.md](docs/architecture/bpm_sync_principles.md), [video_ogg_principles.md](docs/architecture/video_ogg_principles.md), [performance_measurements.md](docs/architecture/performance_measurements.md) |
| 박자 · 게임별 가이드 | [docs/guides/](docs/guides/) | [beat_sync_workflow.md](docs/guides/beat_sync_workflow.md) 및 STARTRAIL·STARGAZER·GRC·DEFLATE·PIU RISE·Muse Dash |
| 그리드 · 홀드 · 프로파일 | [docs/specifications/](docs/specifications/) | [grid_specification.md](docs/specifications/grid_specification.md), [hold_pairing_spec.md](docs/specifications/hold_pairing_spec.md), [game_profiles.md](docs/specifications/game_profiles.md) |
| 이슈 · 채보 시간 분석 | [docs/issues/](docs/issues/) | [known_issues.md](docs/issues/known_issues.md), [resolved_issues.md](docs/issues/resolved_issues.md), [authoring_time.md](docs/issues/authoring_time.md) |

## 화면 모양 (2026-12-23)

- `Styles/Hwa.axaml`은 도구 31곳이 함께 쓰는 공통 모양이다(버튼·탭 크기, 카드, 순서 번호, 빈 목록 안내). **이 저장소에서만 고치지 말 것.** 이 도구에만 필요한 모양은 `App.axaml`이나 화면 파일에 둔다. 강조색과 바탕색은 `App.axaml`의 `FluentTheme.Palettes`에 있다.
- 빈 목록에는 다음에 할 일을 적는다(`StackPanel Classes="empty"`). 목록 항목 수 바인딩은 `IsVisible="{Binding !#목록이름.ItemCount}"`.
- 화면 확인은 Avalonia.Headless로 실제 앱을 창 없이 띄워 그림으로 뽑아서 했다(어두운 테마). 마우스로 직접 눌러 보는 실기는 하지 않았다.
- **UI 재진입·종료 레이스 가드 (2026-12-31):** `MainWindow.OnWindowDrop`(`_isHandlingDrop`), 파일 대화상자/저장/키음 추가 핸들러(`_isFileDialogOpen`) 및 `await` 이후 `_isWindowClosed` 가드를 추가하고, `OnWindowClosed`에서 `PointerPressedEvent`·`DragDrop` 핸들러를 해제합니다.
