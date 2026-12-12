# 업데이트 내성 · 릴리즈 안전장치

의존성·SDK·런타임이 바뀌거나 릴리즈를 다시 돌려도 결과가 흔들리지 않게 둔 장치를 모은 문서입니다.
v0.2.1 ~ v0.2.15(2026-12-10) 감사에서 정리했습니다. 새 장치를 더하면 이 표에 한 줄을 추가합니다.

## 1. 빌드 환경 고정

| 장치 | 위치 | 왜 |
|---|---|---|
| SDK 대역 고정 | `global.json` (`10.0.100`, `rollForward: latestFeature`, 프리뷰 금지) | .NET 11 프리뷰 등이 깔려도 빌드가 다른 메이저로 넘어가지 않는다. 10.0.x 안의 기능 대역 갱신은 받아들인다 |
| 버전 단일 출처 | `bms editer/bms editer.csproj` 의 `<Version>` 한 줄 | Assembly/File/InformationalVersion 은 `$(Version)` 에서 파생. 예전에는 네 곳을 손으로 맞춰야 했다 |
| 버전 일치 테스트 | `VersionConsistencyTests` | 파생 설정이 깨져 `ErrorLog` 의 "앱 버전"과 탐색기 속성이 갈리면 실패 |
| Avalonia 동반 버전 테스트 | `AvaloniaPackageVersionTests` | Avalonia* 중 일부만 올라가면 빌드는 되지만 실행 때 `MissingMethodException` 으로 창이 안 뜬다 |
| 릴리즈 일관성 테스트 (v0.2.29~) | `ReleaseConsistencyTests` | csproj `<Version>` ↔ CHANGELOG 맨 위 항목, CHANGELOG 내림차순·중복 없음, 빈 틀(`- `만 있는 줄) 금지, `global.json` 프리뷰 차단과 워크플로 `dotnet-version`·`TargetFramework` 메이저 일치, main CI 동시성 그룹이 커밋별인지. **태그를 밀기 전** main CI 에서 막는다 |
| 문서 링크 테스트 (v0.2.36~) | `DocumentationLinkTests` | 저장소 모든 `.md` 의 상대 링크가 실제 파일을 가리키는지, AGENTS 라우팅 표 문서가 모두 있는지 |

### 1-1. 업데이트가 .NET 10 SDK 를 지웠을 때 (2026-12-12 실제로 겪음)

Visual Studio 등 다른 설치 프로그램이 .NET 을 올리면서 **10.x SDK 를 지우고 11.x SDK 만 남기는** 일이 있다. 설치 도중에는
`shared/Microsoft.NETCore.App/10.*` 런타임도 잠시(약 18분) 사라져 테스트 호스트가 `framework 10.0.x not found` 로 실패한다.
끝나고 나면 `global.json` 이 10.x 대역만 허용하므로 `dotnet` 명령 자체가 "A compatible .NET SDK was not found" 로 멈춘다.

* **먼저 설치가 끝났는지 본다.** `setup.exe`·`msiexec` 가 돌고 있으면 기다린다. 도중에 고치려 들면 반쯤 지워진 상태와 엉킨다.
* **고치는 법:** `winget install --id Microsoft.DotNet.SDK.10 --exact` 로 10.x SDK 를 다시 깐다(관리자 권한). `dotnet --version` 이 10.0.x 를 내면 된다.
* **하지 말 것:** `global.json` 을 `latestMajor` 로 풀어 11.x SDK 로 빌드하기. 로컬과 CI(10.x)의 컴파일러·분석기가 갈려 "로컬에선 되는데 CI 에서 경고"가 생기고, `ReleaseConsistencyTests` 의 메이저 일치 검사와도 어긋난다. 11 로 옮길 때는 `global.json`·워크플로·`TargetFramework` 를 한 번에 올린다.

## 2. 의존성 업데이트

* `.github/dependabot.yml` — 매주 월요일 NuGet(앱·테스트 프로젝트)과 GitHub Actions 업데이트 PR.
* Avalonia* 는 `avalonia` 그룹으로 **한 PR 에서 같이** 올라가고, 메이저(12 → 13)는 API 가 바뀌므로 자동 PR 에서 뺀다. 메이저 이전은 손으로 하고 [dead-ends.md](dead-ends.md) 의 Avalonia 12 관련 항목을 먼저 읽는다.
* xunit·Test SDK 는 `test-tooling` 그룹. 테스트 도구만 바뀐 PR 은 앱 동작에 영향이 없다.
* 첫 그룹 업데이트(Avalonia 12.0.5 → 12.2.1, v0.2.16)에서 걸린 것은 테스트 보조 코드의 `Bitmap.Save(string, int?)` obsolete 하나였다(`PngBitmapEncoderOptions.Default` 오버로드로 교체). 앱 코드는 경고 0 으로 그대로 빌드됐다.
* 두 번째 묶음(v0.2.17): xunit 2.9.3·runner 4.0.2·Test.Sdk 18.13.0(v0.2.15 의 분석기 호환 덕에 그대로 통과), CommunityToolkit.Mvvm 8.4.2, WebView2 1.0.4370.26(실앱에서 영상 렌더·스크롤 클리핑 확인), Actions checkout@v7·setup-dotnet@v6·upload-artifact@v7. 이어서 v0.2.18 에서 actions/cache@v6.
* 모든 업데이트 PR 은 CI(`-warnaserror` 빌드 + 전체 테스트)를 통과해야 머지한다. CI 는 가상 오디오 장치를 깔아 `waveOut` 테스트까지 돈다.

## 3. CI · 릴리즈

| 장치 | 위치 | 효과 |
|---|---|---|
| NuGet 캐시 | `ci.yml`, `release.yml` (`actions/cache`, 키 = csproj + `global.json` 해시) | 매 실행 수백 MB 복원 생략 |
| 중복 실행 취소 | `ci.yml` `concurrency` | 같은 브랜치에 연달아 밀면 앞 실행 취소. main 은 그룹을 커밋(`github.sha`)마다 따로 둬 결과 유지 (v0.2.31: 그룹이 브랜치 이름뿐이면 `cancel-in-progress: false` 여도 대기 실행이 취소됐다) |
| 태그·버전·CHANGELOG 대조 | `release.yml` "Check version matches tag" | 셋 중 하나라도 다르면 게시 전에 멈춤. 태그 항목이 비었거나 빈 줄머리표가 남아도 멈춤(v0.2.30) |
| exe 파일 버전 대조 | `release.yml` "Verify exe version" | 실제 올릴 `bms editer.exe` 의 `FileVersion` 이 태그와 같은지 확인 |
| 재실행 멱등 | `release.yml` "Package and release" | 릴리즈가 이미 있으면 `upload --clobber` + `edit` 로 덮어씀. Re-run 이 "already exists" 로 실패하지 않는다 |
| 버전 올림 스크립트 | `scripts/bump-version.ps1 <버전>` | csproj 와 CHANGELOG 틀을 함께 올리고, 낮은 버전은 거부. 앞 버전 항목이 빈 틀이면 거부(v0.2.30). PS 5.1·7 겸용(UTF-8 BOM) |

릴리즈 순서: `./scripts/bump-version.ps1 X.Y.Z` → CHANGELOG 내용 채움 → 빌드·테스트 → main 머지 →
`git tag -a vX.Y.Z -m "rhythm bms editer vX.Y.Z"` → `git push origin main vX.Y.Z` (로컬 백업 원격 `local` 에도 같이 민다).

## 4. 실행 환경 변화에 대한 내성 (런타임)

| 상황 | 대응 | 위치 |
|---|---|---|
| DAW·레코더가 스트리밍 방식으로 쓴 WAV(데이터 크기 `0xFFFFFFFF`) | data 청크를 파일 끝까지 읽음 | `WavDecoder.Decode` |
| 표본이 없거나 60분 넘는 음원 | "성공·무음" 대신 실패(null) → `PlaySound` 대체 재생 | `WavDecoder` |
| 저장 도중 전원 차단으로 남은 `차트.bms.<guid>.tmp` | 다음 저장 때 10분 넘은 것만 정리 | `SafeFileWriter.RemoveStaleTempFiles` |
| 자동 저장 도중 비정상 종료로 남은 복구 폴더 `.tmp` | 실행 시 10분 넘은 것 정리 후 문서 폴더 나이 판단 | `DocumentSnapshotStore.PruneOldDocuments` |
| 긴 키음이 촘촘히 겹침 | 동시 발음 96개 상한, 오래된 소리부터 제거 | `KeySoundPlayer.MaxVoices` |
| 영상 폴더 이동·경로 이상·WebView2 런타임 갱신 직후 낯선 예외 | 앱 오류 창 대신 영상 칸에 "비디오 로드 오류" + `logs` 기록 | `VideoPreviewControl.LoadVideo/ClearVideo` |
| `%LocalAppData%` 를 못 얻는 계정(서비스 계정·샌드박스·망가진 프로필) | 상대 경로 대신 임시 폴더 → 실행 폴더 아래 사용 (v0.2.28) | `AppDataPaths.ResolveRoot` |
| 수 MB 메시지·깊은 중첩의 예외 | 기록 한 건 본문을 256K자로 자르고 생략 글자 수 기록 (v0.2.32) | `ErrorLog.MaxExceptionChars` |
| `profiles\` 덮어쓰기 폴더가 끊긴 정션·네트워크 드라이브·권한 변경 | 열거 실패를 `LoadErrors` 에 남기고 내장 프로파일로 계속. 예전에는 `Default`(Lazy)가 예외를 기억해 앱이 켜지지 않았다 (v0.2.33) | `GameProfileCatalog.ListOverrideFiles` |
| 자릿수·대소문자만 다른 키음 번호(`01`/`001`, `0a`/`00A`)가 섞인 차트 | 새 키음 번호를 base-36 값으로 비교해 저장 때 두 정의가 겹치지 않게 (v0.2.35) | `MainWindowViewModel.GetNextWavKey` |
| 번호의 대소문자를 구분하는 `#BASE 62` 차트 | 여는 자리에서 이유를 알리고 거부. 저장하면 `aa`/`AA` 가 합쳐지기 때문 (v0.2.49) | `BmsParser.ThrowIfCaseSensitiveKeys` |
| 재생 중 오디오 장치가 끊겼다 다시 연결됨 | 옛 장치 시계로 예약한 키음을 버리고, 장치가 없는 동안 쌓인 소리도 버림 (v0.2.51) | `KeySoundPlayer.IsScheduledOnOldClock` |
| 재생 중 오디오 장치가 오류 없이 멈춤(절전 복귀·드라이버 재시작) | 키음은 1초 만에 장치를 다시 열고, 배경음은 3초 만에 재생을 멈추고 알림 (v0.2.54) | `StallDetector` |
| 그래픽 드라이버 재시작·WebView2 런타임 갱신으로 영상 프로세스가 죽음 | GPU 면 영상만, 렌더러·브라우저면 엔진부터 다시 띄우고 재생을 이어 감 (v0.2.53) | `VideoPreviewControl.GetRecovery` |
| 직접 고친 `profiles\` JSON 이 깨짐 | 오른쪽 패널에 개수와 이유 표시. 예전에는 `LoadErrors` 에 모으기만 하고 보여 주지 않았다 (v0.2.52) | `MainWindowViewModel.ProfileLoadErrorText` |

## 5. 연속 릴리즈(감사 반복) 절차 메모

* 한 회차 = `chore/audit-vX.Y.Z` 브랜치 → 변경 + 테스트 → `bump-version.ps1` → CHANGELOG 채움 → `-warnaserror` 빌드·전체 테스트 → 커밋 → main `--no-ff` 머지 → 브랜치 삭제 → `git tag -a` → `origin`·`local` 에 main·태그 푸시.
* 태그마다 `release.yml` 이 따로 돈다. 연달아 밀어도 릴리즈는 태그별로 독립이고, main CI 도 v0.2.31 부터 커밋마다 남는다.
* 키음·배경음 경로를 바꾼 회차(v0.2.24 `MixVoice`, v0.2.34 `FromOggPcm`)는 단위 테스트로 결과 표본이 예전 식과 같음(또는 무손실 복사)을 확인했다. AGENTS 규칙 3의 `VAD\Process_Loopback` 실측은 실제 장치에서 따로 해야 한다.

* 3차 반복(v0.2.55~v0.2.68)은 무작위 시험을 넓히는 데 썼다. 새 시험을 넣을 때는 먼저 크게 돌려(`BMS_FUZZ_ROUNDS` 수천~수만) 실패를 고친 뒤 기본 횟수는 전체 테스트가 1분 남짓에 끝나게 작게 둔다. 같은 생성기에 새 씨앗을 주려면 `BMS_FUZZ_START` 로 시작 씨앗을 옮긴다. 정해진 한계(저장 해상도 1920칸 반올림 등)는 시험에서 허용 오차로 두고 [known_issues.md](../issues/known_issues.md) 에 적는다.
* 회차 도중 다른 설치 프로그램이 .NET SDK 를 바꿀 수 있다(§1-1). 테스트 호스트가 `framework not found` 로 실패하면 코드를 의심하기 전에 `dotnet --list-runtimes` 부터 본다.

## 6. 하지 않은 것 (의도)

* **`packages.lock.json` 은 아직 도입하지 않음(검증 전 후보)** — 직접 참조는 csproj 에 정확한 버전으로 고정돼 있지만 전이 의존성은 고정되지 않는다. 도입하려면 `win-x64` 단일 exe 게시(RID 지정)와 테스트 복원이 같은 잠금 파일로 `--locked-mode` 를 통과하는지 CI 에서 먼저 확인해야 한다.
* **Avalonia 메이저 자동 업데이트 안 함** — AGENTS 규칙 5의 Avalonia 12 드롭 API(`e.DataTransfer`·`TryGetFiles()`) 변경처럼 메이저마다 컴파일은 되더라도 동작이 바뀌는 자리가 있다. 사람이 릴리즈 노트를 읽고 옮긴다.
