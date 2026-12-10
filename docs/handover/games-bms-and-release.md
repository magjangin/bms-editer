# 대상 게임 · 차트 규격 · 빌드/CI/릴리즈 절차

이 문서는 지원 대상 게임, BMS 차트 표준, 빌드·테스트·CI·릴리즈 절차를 정리합니다.

---

## 1. 대상 게임 및 차트 환경

- **지원 및 호환 대상 게임**:
  - *Sixtar Gate: STARTRAIL* (Mono)
  - *Sixtar Gate: STARGAZER* (Il2Cpp)
  - *GUNVOLT RECORDS Cychronicle* (Mono)
  - *Muse Dash* (Il2Cpp / PC & Android)
  - *DEFLATE* (`dizzylab.castor`, Il2Cpp)
  - *PUMP IT UP RISE* (`PIURiseCustom`, Il2Cpp)
  - *UNBEATABLE*, *A Dance of Fire and Ice (ADOFAI)*
- **게임 런타임 및 시그니처 덤프 원칙**:
  - Mono 게임: `ilspycmd` 기반 C# 전체 역디컴파일 로직 분석
  - Il2Cpp 게임: `SignatureDumper` 기반 스켈레톤 시그니처 정적 분석
- **차트 포맷**: 표준 BMS / BMSC 확장 포맷 (Base-36 / Base-16 WAV 정의, `#RANDOM`/`#IF`/`#SWITCH` 조건 분기 보존, 다중 BPM 변경, 변박 마디)
- **BMS 시간 계산 수식 표준**: `time = tick * 240 / bpm` (틱 기반 시간 변환)

---

## 2. 빌드 · 테스트 · CI · 릴리즈 규칙

- **빌드** (빌드 경고 0개, 오류 0개 필수):
  ```powershell
  dotnet build
  ```
- **테스트** (현재 590개 단위/스모크 테스트 100% 통과 필수. 테스트는 CRLF·`waveOut`을 전제하므로 Windows에서 실행):
  ```powershell
  dotnet test
  ```
- **CI**:
  - `.github/workflows/ci.yml`이 push·PR마다 Windows에서 `-warnaserror` 빌드와 전체 테스트를 돌립니다.
  - 게임 DLL이 필요 없는 프로젝트라 클라우드 세션에서도 이 CI 결과로 검증할 수 있습니다.
- **릴리즈**:
  - `./scripts/bump-version.ps1 <버전>` 으로 `csproj` `<Version>`(한 줄 — Assembly/File/InformationalVersion 은 자동 파생)과 `CHANGELOG.md` `## [<버전>]` 틀을 함께 올리고, 내용을 채워 `main`에 머지한 뒤 `v<버전>` 태그를 밀면 `.github/workflows/release.yml`이 테스트 → 단일 exe 게시 → `bms-editer-v<버전>-win-x64.zip`(SHA256 포함) 릴리즈를 만듭니다. 둘이 다르면 멈춥니다.
- **배포 산출물 빌드**:
  ```powershell
  dotnet publish "bms editer/bms editer.csproj" -p:PublishProfile=win-x64
  ```
