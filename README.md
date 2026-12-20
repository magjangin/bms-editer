[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# rhythm bms editer

BMS(Be-Music Source) 차트를 시각적으로 확인하고 편집할 수 있는 **Avalonia UI** 기반의 리듬게임 채보 에디터입니다. 
OGG 배경 오디오 파형(Waveform) 로딩, 온셋(Onset) 분석에 따른 그리드 씽크 시각화, 그리고 WAV 키음 미리듣기 기능을 제공합니다.

> [!NOTE]
> **v0.1.8 릴리스**: 전체 파일 감사·업데이트 내성 강화 — 폴더 끌어다 놓기 시 저장 확인 누락(작업 유실) 수정, `Ctrl+O` 로 연 차트에 같은 폴더 음원·영상 자동 연결(같은 음원은 재디코딩 생략), **배경음 음량이 키음까지 줄이던 문제 해결**(배경음은 표본 단위 음량), 저장 시 아주 가까운 두 노트가 하나로 합쳐지던 문제, 키음 경로 탐색 깊이 제한 (총 **552개** 단위/스모크 테스트 100% 통과). → [resolved_issues Q](docs/issues/resolved_issues.md#-q-전체-파일-감사-업데이트-내성-강화-및-v018-릴리즈-2026-11-25)
>
> 이전 v0.1.7: 100단계 **Undo / Redo**, PUMP IT UP RISE 5키(`16, 11~14`) 프로파일, BPM 변경 후 재생 크래시 수정, WebView2 클리핑(25-2), `waveOut` 오류 자동 복구 → [resolved_issues P](docs/issues/resolved_issues.md#-p-전체-파일-감사-업데이트-내성-강화-및-v017-릴리즈-2026-11-24)

> [!NOTE]
> **v0.1.6 릴리스**: **rhythm bms editer** 리브랜딩 및 앱 아이콘 전면 개편(1024x1024 PNG / 16~256px 멀티사이즈 ICO). BGM & 키음 독립 볼륨 조절 슬라이더, 키음 목록 누락(⚠️)/추측 경로(🔍) 상태 뱃지, 파일/폴더 드래그 앤 드롭 및 대화상자 마지막 폴더 기억, `#SWITCH`/`#CASE` 분기문 격리 버그 해결, AppData 자동 마이그레이션 적용. → [resolved_issues M](docs/issues/resolved_issues.md#-m-rhythm-bms-editer-리브랜딩-앱-아이콘-재생성-및-전면-감사-버그-수정-2026-11)

> [!NOTE]
> **v0.1.5 릴리스**: 재생 및 편집 안전성 긴급 패치(재생 정지 클릭 시 노트 오염 방지 P-1, 차트 전환 시 재생 정지 누락 S-8, 정지 시 키음 잔향 정지 S-9, 곡 끝에서 Space 시 처음 복귀 P-8, 렌더 브러시 스레드 동시성 안정화) 및 전체 점검에서 찾은 10건(마디 번호 한 줄 파싱 오류, 터키어 문화권 키 어긋남, 검색 창 마디 범위·숨기기 필터, 메뉴 Alt 키 등)을 고쳤습니다. → [resolved_issues J](docs/issues/resolved_issues.md#-j-재생-및-편집-안전성-긴급-패치) · [resolved_issues I](docs/issues/resolved_issues.md#-i-2026-10-01-점검에서-찾아-고친-작은-것)

> [!NOTE]
> **v0.1.4 릴리스**: 게임 프로파일 기반 홀드/게이트/페어리 자동 페어링 및 격자 몸통(Body) 렌더링이 추가되었습니다.
> `#WAV` 번호나 파일명 기반으로 롱노트 시작·끝이 격자에 이어 그려지며 짝 검사가 실시간 수행됩니다.
> (※ 단, 출현 순서 전파로 작업 난이도가 극심한 *뮤즈 대시*는 공식 지원 대상에서 제외되었습니다.)
> 상세 사양 및 검증 내역 → **[🎮 게임 프로파일 단일 표](docs/specifications/game_profiles.md)** · **[🔗 홀드 짝 맞추기 사양](docs/specifications/hold_pairing_spec.md)**


---

## 🚀 주요 기능 (Key Features)

1. **BMS 차트 파싱 및 로드**
   - `.bms`, `.bme`, `.bml` 확장자 파일 지원.
   - **인코딩 자동 인식**: BOM → UTF-8(엄격) → Shift_JIS(CP932) / 한국어 완성형(CP949) 순으로 판별.
     CP932와 CP949는 서로의 바이트를 오류 없이 삼키므로, `#WAV` 파일명이 실제로 폴더에 있는지를 1순위 증거로 씁니다.
     읽어낸 인코딩은 저장까지 이어져서 원본이 UTF-8로 갈아치워지지 않습니다.
   - 2자리/3자리 키음 배치가 혼용된 차트 데이터 자동 파싱.

2. **실시간 저수준 오디오 재생**
   - `NVorbis` VorbisReader 기반 OGG 디코딩.
   - Win32 `waveOut` API P/Invoke 직접 제어 방식을 사용하여 리소스 점유와 오디오 지연을 줄이고 실시간 재생/스크러빙 지원.

3. **고속 오디오 분석 및 파형 가시화**
   - 초당 샘플 밀도를 분석하여 전체 배경 오디오 파형 출력.
   - 음량이 순간적으로 튀는 정도를 탐지하여 온셋(Onset) 마커를 시각적으로 표시 (박자 및 마디 씽크 조율 편리).

4. **유연한 커스텀 그리드 컨트롤**
   - `NoteGridControl` 및 `OggWaveformControl`이 단일 베이스 클래스(`TimelineControlBase`)를 공유하는 구조로 구현되어 리렌더링 및 레이아웃 처리 최적화.
   - 가로형 뷰(Horizontal View) 및 세로형 뷰(Vertical View) 레이아웃 전환 지원.
   - BPM 변화에 유동적인 마디 비율 조절 및 재생바 추적 자동 스크롤링.
   - **`ChartTimeline` 이 "마디 위치 ↔ 시각" 변환을 한 곳에서 맡습니다.** 곡 도중의 BPM 변화(`#xxx03`/`#xxx08`)와
     4/4가 아닌 마디(`#xxx02`)를 격자·노트·클릭·재생이 모두 같은 기준으로 계산합니다.

5. **단축키**
   - `Space` 재생/정지 · `Delete` 선택 삭제 · `Esc` 선택 해제 · 방향키 노트 이동
   - `Ctrl+Z` 되돌리기 · `Ctrl+Y` / `Ctrl+Shift+Z` 다시 실행 (최대 100단계)
   - `G` 격자에 맞추기 토글 · `D` 수직위치 고정 토글
   - `[` 구간 시작(A) · `]` 구간 끝(B) · `L` 구간 반복 켜기/끄기 (아래 16번)
   - `Ctrl+N` 새로 만들기 · `Ctrl+O` 열기 · `Ctrl+S` 저장 · `Ctrl+Shift+S` 다른 이름으로 저장
   - `Ctrl`/`Shift` + 드래그로 기존 선택에 더하기 (편집 모드에서도 됩니다)
   - 메뉴는 `Alt+F`(파일) · `Alt+E`(편집) · `Alt+P`(재생) · `Alt+M`(미디어)로 엽니다.

6. **키음 다중 채널(폴리포닉) 믹싱 재생**
   - 재생 위치 탐색 시 이진 탐색(Binary Search)으로 "지금 울릴 노트"를 찾으므로, 수천 개가 넘는 고밀도 채보에서도 노트를 고르는 비용은 일정합니다.
   - **사전 PCM 디코딩 & 실시간 믹싱**: WAV (8/16/24/32bit PCM, IEEE Float) 및 OGG 파일을 44100Hz Stereo PCM으로 백그라운드 사전 디코딩(`WavDecoder`)하여 메모리에 캐싱합니다.
   - Win32 `waveOut` 기반 백그라운드 스트리밍 믹서(`KeySoundPlayer`)를 통해, 같은 자리의 화음이나 빠른 연속 타건 시에도 앞선 소리가 끊기지 않고 부드럽게 합산(Saturation Clamping Mix)되어 함께 울립니다.

7. **BGA(배경 영상) 미리보기 연동**
   - `WebView2` 기반 `VideoPreviewControl`을 통해 MP4/WebM/MOV/AVI/MKV 등 배경 영상을 로드하고 미리보기.
   - 재생/일시정지/탐색(Seek) 시 채보 재생 위치와 영상 타임라인을 실시간 동기화.

8. **폴더 단위 미디어 자동 로드**
   - 폴더 선택 시 내부의 BMS 차트, OGG 배경음, 영상 파일을 확장자 기준으로 자동 탐색하여 한 번에 로드.
   - 폴더명과 동일한 파일명을 우선순위로 매칭.

9. **키음(WAV) 경로 탐색 보강**
   - BMS 파일 기준 상대 경로에 파일이 없을 경우, 같은 폴더(하위 폴더 포함) 내에서 동일한 파일명을 재귀적으로 탐색하여 자동 매칭.
   - 채보 제작자가 WAV 파일을 다른 하위 폴더로 옮겨 놓은 경우에도 키음 유실 없이 로드 가능.
   - `#WAV` 에 `.wav` 로 적혔는데 같은 이름의 `.ogg` 만 있으면 그 파일을 씁니다(LR2·beatoraja 관례). 이렇게 찾은 키음은 🔍 로 표시되고, 저장할 때는 원문 이름을 지킵니다.
   - 하위 폴더 탐색은 4단계 깊이까지만 합니다(`MediaIndexMaxDepth = 4`).

10. **BMS 저장 기능**
   - 편집한 `Chart`(헤더/WAV 테이블/노트)를 `.bms` 텍스트 포맷으로 직렬화하여 저장.
   - 마디·레인별 노트 위치를 최소공배수 분할로 계산해 원본과 동일하게 복원 가능한 데이터 라인 생성.
   - 최초 저장 시 저장 대화상자를 띄우고, 이후에는 같은 경로로 즉시 저장("저장") 또는 다른 이름으로 저장 지원.
   - **원자적 저장**: 같은 폴더 임시 파일에 끝까지 쓴 뒤에만 바꿔치기합니다. 쓰다 실패해도 원본은 온전하고, 직전 내용이 `.bak` 으로 남습니다.
   - **저장 이력**: `.bak` 은 한 벌뿐이라, 덮어쓰기 직전의 파일을 따로 최근 10벌까지 남깁니다(아래 15번).
   - **조건 블록(`#RANDOM`/`#IF`/`#SWITCH`) 분기 보존**: 분기 식별자(`BranchId`)와 원본 줄 순서(`Order`)를 추적하여 갈래별 노트를 나눠 저장합니다.
     블록 밖 줄은 마디 순으로 먼저, 블록 안 줄과 제어 줄(갈래 안의 `#WAV`·`#BMP`·`#BPM` 등 헤더 포함)은 원문 순서 그대로 뒤에 씁니다.
     → [known_issues](docs/issues/known_issues.md#-2026-09-22-점검에서-찾은-것-확인-필요)

11. **노트 검색/삭제/교체**
   - 툴바의 🧰 버튼으로 여는 조건 검색 창. 결과를 격자에서 바로 보도록 모드리스로 동작합니다.
   - 조건: 대상 노트(선택/미선택 · 일반/롱 · 숨기기/보이기), 마디 범위, 키음 번호 범위(base-36 `01`~`ZZ`), 열(레인) 선택.
   - 조건에 맞는 노트를 한 번에 **선택 / 삭제**하거나, 키음 **번호를 일괄 변경**할 수 있습니다.
   - 삭제·번호 변경은 대상이 20개 이상이면 개수를 보여 주고 먼저 묻습니다(실행 후 `Ctrl+Z` 로 되돌릴 수 있습니다).

12. **실시간 노트 통계 (📊) 와 컨트롤 패널 (🎛️)**
   - 툴바의 **📊** 는 **보기 전용** 통계 창입니다. 숫자만 확인할 때 씁니다.
   - 툴바의 **🎛️** 는 같은 집계를 물려받아 **손대는 것까지 잇는 공구함**입니다. 둘 다 모드리스라 편집하는 동안 집계가 즉시 따라 갱신됩니다.
   - 개수가 0인 레인·키음은 목록에서 빼고, 노트가 실제로 가리키는 번호만 집계합니다. (두 창이 같은 집계를 쓰므로 숫자가 갈라지지 않습니다)
   - **레인/키음별 일괄 선택 · 포커스**: 줄을 고르고 [레인 노트 선택]·[키음 노트 선택] (또는 줄을 두 번 클릭)을 누르면 해당 노트를 격자에서 한꺼번에 선택하고, 그 노트가 화면 밖이면 **그 자리로 스크롤**합니다.
   - **키음 미리듣기**: 줄을 고르면 바로 들려주고([고르면 미리듣기] 체크), [미리듣기 ▶]로 다시 들을 수 있습니다.
   - **번호 일괄 교체 · 일괄 삭제**: 고른 번호를 쓰는 노트의 키음 번호를 한꺼번에 바꾸거나 지웁니다. 실수 방지를 위해 **삭제는 먼저 확인**을 받으며(`Ctrl+Z` 되돌리기 지원), 교체 후에는 바뀐 번호 줄을 고른 채로 두어 곧바로 이어 작업할 수 있습니다.
   - 편집으로 집계가 다시 돌아도 고르고 있던 줄은 번호로 다시 잡으므로 선택이 풀리지 않습니다.

13. **재생 배속 조절(0.1x ~ 1.0x)과 키음 끄기/켜기**
   - 오른쪽 패널의 **재생 배속** 슬라이더로 배경음을 늦춰 들을 수 있습니다. 파형만 봐서는 가릴 수 없는
     10~30ms 어긋남을 귀로 잡을 때 씁니다. 배속을 낮추면 어긋남의 절대 길이가 그대로 늘어납니다.
   - 늦추는 방식이 **재생 장치의 샘플레이트를 낮추는 것**이라 배경음은 음정도 함께 내려갑니다.
     키음(`#WAV`)은 별도 믹서로 나가므로 **원래 속도·원래 음정 그대로** 울립니다.
   - **🔊 키음 소리 켜짐 / 🔇 끄기** 토글로 BGM 만 남겨 놓고 들을 수 있습니다.
   - 자세한 사용 순서는 [박자 맞추기 작업 가이드](docs/guides/beat_sync_workflow.md)에 있습니다.
   - **음원 오프셋 (-200 ~ +200ms)과 ⚡ 오프셋 자동 맞춤**: 파형·온셋·재생 커서만 밀고 격자·노트는 그대로 둡니다. 온셋이 16분 격자에 가장 잘 붙는 값을 자동으로 찾습니다.
     저장하면 `#BMSEDITER_OFFSET` 으로 남지만 **게임은 이 헤더를 읽지 않으므로**, 게임까지 맞추려면 음원을 자르십시오.
   - **키음 정밀 예약**: 키음 믹서는 장치의 재생 위치(`waveOutGetPosition`)를 기준으로 0.25초 앞서 샘플 단위로 예약합니다(실측 지연 약 0.9ms).

14. **게임 프로파일 기반 홀드/게이트/페어리 자동 페어링 및 몸통 렌더링 (v0.1.4)**
   - 게임별 규칙(JSON 프로파일)에 따라 슬롯 키음 값(`KeyValue`) 또는 파일명 키워드(`FileNameKeyword`)로 롱노트 시작·끝과 게이트/아크를 자동 감지.
   - 격자판(`NoteGridControl`)에 두 노트를 잇는 반투명 **몸통(Body) 및 연결선**을 렌더링하여 시작/끝을 한눈에 식별.
   - 차트 원본 노트를 변형하지 않는 비파괴 파생 링크(`HoldLink`) 설계로 파일 저장 무결성 보장.
   - 차트 내 `#BMSEDITER_PROFILE <id>` 헤더 또는 메인 화면 드롭다운으로 프로파일 즉시 전환.
   - 프로파일마다 검증 상태(✅ 플레이 확인 · 🔶 코드 확인 · ⚠️ 가정)를 보여 주고, 가정한 규칙이면 주황색 경고를 띄웁니다. 짝 어긋남은 편집할 때마다 검사해 목록과 격자(주황 점선)로 보여 줍니다.

15. **🛟 안전장치: 자동 저장 · 비정상 종료 복구 · 저장 이력 · 오류 기록**
   - 저장 안 된 변경이 있으면 **2분마다 자동 저장**합니다. 앱이 죽으면 다음에 켤 때 **"작업 복구"** 를 물어, 마지막 자동 저장본을 원래 파일 자리의 "저장 안 됨(`*`)" 문서로 되살립니다. 원래 파일은 [저장]을 눌러야 바뀝니다.
   - 예상하지 못한 오류가 나도 앱이 꺼지지 않습니다. 그 자리에서 비상 저장한 뒤 [계속 작업] / [끄기] 를 묻습니다.
   - [저장]할 때마다 덮어쓰기 직전의 파일을 **저장 이력**으로 남깁니다(문서마다 최근 10벌).
   - 파일은 모두 `%LocalAppData%` 의 `rhythm bms editer` 폴더(`recovery` · `logs`)에 있고, **파일 메뉴 → [자동 저장·오류 기록 폴더 열기]** 로 바로 열립니다. 스냅숏은 원래 곡 폴더 기준 경로로 적혀 있어, 곡 폴더에 복사해 넣으면 그대로 열립니다.
   - 자세한 동작: [resolved_issues G. 안전장치](docs/issues/resolved_issues.md#-g-안전장치) · 한계: [known_issues 🛟 안전장치의 한계](docs/issues/known_issues.md#-안전장치의-한계)

16. **🔁 구간 반복(A-B) 재생**
   - 몇 마디를 검수할 때마다 스크럽으로 되감는 왕복을 없앱니다. 구간 끝(B)에 닿으면 시작(A)으로 돌아가 멈추지 않고 이어 틉니다.
   - **잡는 법**: 재생 커서 자리에서 `[` 로 시작, `]` 로 끝을 정합니다(격자에 맞추기가 켜져 있으면 가까운 격자 칸에 붙습니다). 둘 다 정해지면 반복이 저절로 켜집니다.
     구간 없이 `L` 을 누르면 노트를 고른 경우 그 노트들이 걸친 마디를, 아니면 커서가 있는 마디 하나를 반복합니다.
   - 오른쪽 패널의 **🔁 구간 반복** 칸과 **재생 메뉴**에도 같은 명령이 있고, 범위(`#001 +1/2 ~ #002 +3/4 (2.24초)`)를 패널과 상태 표시줄에 보여 줍니다.
   - 파형과 격자에 주황 띠와 경계선으로 그립니다(꺼 두면 흐린 회색 점선). 구간은 **마디 위치**로 저장되므로 BPM·음원 오프셋을 바꿔도 같은 마디를 가리킵니다.
   - 구간이 켜진 채 재생하면, 커서가 구간 밖일 때 시작(A)에서 틉니다. 구간 뒤를 눌러 튼 재생은 되돌리지 않습니다.
   - 구간은 차트 파일에 저장하지 않습니다. 새 문서를 열면 지워집니다.

---

## 🛠 빌드 및 실행 방법 (Build & Run)

### 요구사항
- **.NET 10.0 SDK** 이상
- Windows OS (오디오 재생 엔진이 Win32 P/Invoke API를 사용합니다)

### 빌드 명령어
프로젝트 루트 폴더에서 아래 명령을 실행합니다.

```powershell
dotnet build "bms editer/bms editer.csproj"
```

### 실행 명령어
```powershell
dotnet run --project "bms editer/bms editer.csproj"
```

### 배포 명령어
`publish/win-x64/bms editer.exe` 하나로 떨어지는 self-contained 단일 실행 파일을 만듭니다.
.NET 런타임이 필요 없으므로 이 exe만 복사하면 실행됩니다.

```powershell
dotnet publish "bms editer/bms editer.csproj" -p:PublishProfile=win-x64
```

배포 설정(`RuntimeIdentifier`, `SelfContained`, `PublishSingleFile`,
`IncludeNativeLibrariesForSelfExtract`)은 `bms editer/Properties/PublishProfiles/win-x64.pubxml`에
들어 있습니다. 명령줄에 플래그를 직접 붙이지 마세요 — 특히
`IncludeNativeLibrariesForSelfExtract`를 빠뜨리면 단일 exe가 아니라
네이티브 DLL 4개와 `runtimes` 폴더가 함께 흩어져 나옵니다.

> 배포본에서 PDB/XML을 빼는 처리는 csproj의 `ExcludeSymbolsFromPublish` 타겟이 맡습니다.
> `bin/`의 PDB는 그대로 남아 크래시 스택 심볼 분석에는 영향이 없습니다.

---

## 📂 프로젝트 구조 (Project Structure)
- **`Profiles`**: 게임별 레인 및 홀드/게이트/페어리 페어링 규칙 JSON 정의 파일 모음 (`startrail`, `stargazer`, `gunvolt`, `deflate`, `pump_it_up_rise`, `unbeatable`, `muse_dash`).
- **`Models`**: `BmsChart`, `BmsNote`, `LaneDefinition`, `GameProfile`, `HoldModels` 등 차트 및 프로파일 데이터 모델.
- **`ViewModels`**: MVVM 아키텍처 기반의 메인 윈도우 상태 관리 및 액션 흐름 제어 (`MainWindowViewModel.Holds.cs`, `MainWindowViewModel.UndoRedo.cs` 등 분할 구성).
- **`Services`**:
  - `BmsParser`: BMS 차트 데이터 파일 분석기.
  - `BmsWriter`: `Chart` 데이터를 `.bms` 텍스트 포맷으로 직렬화하는 저장 엔진.
  - `SafeFileWriter`: 임시 파일에 다 쓴 뒤에만 바꿔치기하는 원자적 저장.
  - `DocumentSnapshotStore` · `ErrorLog`: 자동 저장본·저장 이력·비정상 종료 감지와 오류 기록 (`%LocalAppData%\rhythm bms editer` 아래).
  - `ChartTimeline`: 마디 위치 ↔ 시각 변환. BPM 변화와 마디 길이를 여기서만 다룹니다.
  - `WavDecoder`: WAV/OGG 파일을 44100Hz 16-bit Stereo PCM으로 통일 디코딩.
  - `KeySoundPlayer`: Win32 `waveOut` 기반 실시간 다중 채널(폴리포닉) 키음 믹서 플레이어.
  - `WinMmNative`: `KeySoundPlayer`와 `OggAudioPlayer`가 공유하는 Win32 `winmm.dll` 네이티브 브리지.
  - `WavKey`: 키음 번호(base-36)의 파싱·서식·자릿수 판별 규칙. 뷰모델들이 여기 하나만 봅니다.
  - `OggDecoder`: OGG를 PCM16으로 한 번만 푸는 곳. 재생과 파형이 그 결과를 나눠 씁니다.
  - `OggAudioPlayer`: `winmm.dll` 기반의 로우 레벨 PCM 배경음 재생 엔진.
  - `OggPeakLoader`: 다운샘플링 피크 및 온셋 계산기.
  - **`Holds`**: `GameProfileCatalog`(프로파일 카탈로그), `HoldPairingEngine`(짝 맞추기 엔진), `HoldPolicies`(매칭 정책), `HoldRoleClassifier`(키음/파일명 기반 역할 분류기).
- **`Views/Controls` & `Views`**:
  - `TimelineControlBase`: 공통 타임라인 조절 파라미터 및 `PlaybackCursorLayer`를 담당하는 베이스 클래스.
  - `NoteGridControl` (`NoteGridControl.cs`, `NoteGridControl.Indexing.cs`, `NoteGridControl.Input.cs`, `NoteGridControl.Rendering.cs`): 채보 격자판, 단노트 및 홀드 몸통(Hold Body) 렌더러·색인·입력.
  - `OggWaveformControl`: 배경 파형 및 온셋 가이드 라인 렌더러.
  - `VideoPreviewControl`: WebView2 기반 BGA 비디오 동기화 프리뷰 컨트롤.
  - `ToolWindowInputHelper`: 메인 창 및 보조 창 공통 단축키·입력 포커스 판정 헬퍼.

---

## 📖 문서 (Documents)

전체 문서의 개요 및 목차는 **[docs/README.md](docs/README.md)** 에서 확인할 수 있습니다.

| 분류 | 문서 | 내용 |
|------|------|------|
| **목차** | [README.md](docs/README.md) | 문서 전체 인덱스 및 디렉터리 가이드. |
| **작업 가이드** | [beat_sync_workflow.md](docs/guides/beat_sync_workflow.md) | **파형·BPM·재생 배속으로 박자 맞추는 순서.** 파형만으로 어긋남이 안 보일 때 배속을 낮춰 귀로 확인합니다. |
| **모딩 가이드** | [sixtar_gate_startrail.md](docs/guides/sixtar_gate_startrail.md) | 식스타 게이트: 스타트레일 (Mono) 커스텀 차트/키음 주입 가이드. |
| **모딩 가이드** | [sixtar_gate_stargazer.md](docs/guides/sixtar_gate_stargazer.md) | 식스타 게이트: 스타게이저 (Il2Cpp) 메타데이터 및 차트 주입 가이드. |
| **모딩 가이드** | [muse_dash.md](docs/guides/muse_dash.md) | 뮤즈 대시 (Il2Cpp) 커스텀 채보 매핑 및 영구 보존(Archive) 가이드. |
| **모딩 가이드** | [gunvolt_records_cychronicle.md](docs/guides/gunvolt_records_cychronicle.md) | 건볼트 레코즈 사이크로니클 (Mono) 6레인 채보 및 플릭/페어리 가이드. |
| **모딩 가이드** | [deflate.md](docs/guides/deflate.md) | DEFLATE 플레이 4레인 + 드롭 레인 채보, `#WAV` 파일명 키워드 기반 홀드 작성 가이드. |
| **모딩 가이드** | [pump_it_up_rise.md](docs/guides/pump_it_up_rise.md) | PUMP IT UP RISE (Il2Cpp) 5키(`16, 11~14`) 채보 및 파일명 키워드 기반 홀드 작성 가이드. |
| **코드 설명서** | [code_explanation.md](docs/architecture/code_explanation.md) | 소스 파일별 역할, 구조 및 컴포넌트 상세 설명서. |
| **품질/이슈** | [known_issues.md](docs/issues/known_issues.md) | **남은 일.** 아직 남아 있는 과제(드래그로 홀드 배치 등)와 실물 확인 체크리스트. |
| **품질/이슈** | [resolved_issues.md](docs/issues/resolved_issues.md) | **해결한 것.** 조건 블록·키음 믹싱 재생·🎛️ 컨트롤 패널·🛟 안전장치 등 해결한 과제의 방식과 커밋별 고친 기록. |
| **품질/이슈** | [authoring_time.md](docs/issues/authoring_time.md) | ⚠️ **작성 시간 경고.** 만들 수는 있지만 오래 걸립니다(뮤즈 대시 340노트 = 약 4시간). 실측 기록과 원인 분석, **찾고 있는 개선 후보**. |
| **사양** | [grid_specification.md](docs/specifications/grid_specification.md) | 마디 내부 그리드 분할 규칙과 기본 동작 사양. |
| **사양** | [hold_pairing_spec.md](docs/specifications/hold_pairing_spec.md) | 🔗 **홀드 짝 맞추기.** 판별 방식 4가지 × 짝 정책 5가지, 짝 검사기, 몸통 표시. `Chart.Notes` 를 건드리지 않는 비파괴 설계와 구현 현황·수용 조건. |
| **사양** | [game_profiles.md](docs/specifications/game_profiles.md) | 🎮 **게임별 값 단일 표.** 레인·키 폭·판별 방식·짝 정책·검증 상태와 실제 게임 차트 대조 결과. 게임 추가 시 손볼 곳이 여기 한 곳입니다. |
| **원리** | [bpm_sync_principles.md](docs/architecture/bpm_sync_principles.md) | BPM 변경에 따른 격자·파형 동기화 원리. |
| **원리** | [video_ogg_principles.md](docs/architecture/video_ogg_principles.md) | 비디오·OGG 연동 원리. |
