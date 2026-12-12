# 시도했다가 실패한 것들 (Dead Ends / Failed Attempts)

중복 삽질을 방지하기 위해, 과거 시도 후 폐기되었거나 롤백된 접근 방식과 원인을 기록합니다.

- ❌ **렌더링 뷰포트 컬링 단순화 시도 (`8b44887` -> `10e1937` 롤백)**
  - 뷰포트 외부 격자선과 노트를 거칠게 잘라내려다가 격자선 누락 및 끝 마디 노트 소실 현상 발생. 렌더 무결성이 최우선이므로 현재의 Skia Canvas 안전 클리핑과 계산된 `minPos/maxPos` 버퍼 구간 컬링을 엄격히 유지해야 합니다.

- ❌ **컨트롤 패널 리스트박스 `ItemTemplate` 내부 `Command` 바인딩**
  - Avalonia Compiled Binding 환경에서 부모 ViewModel 조상 바인딩이 조용히 끊어지는 현상 발생. 목록 항목 내부가 아니라 목록 외부 전용 버튼(`SelectedItem` 바인딩) 및 더블클릭 이벤트 핸들러 방식을 유지해야 합니다.

- ❌ **헤드리스 테스트에서 `RunJobs`로 재생 타이머 돌리기**
  - `DispatcherTimer`는 진짜 메인 루프에서만 돌아서 커서가 0에 머뭅니다. 재생 경로는 `HeadlessUnitTestSession.Dispatch(async ...)` 안에서 `await`로 양보해야 합니다(`RenderingPerformanceRegressionTests` 참고).

- ❌ **키음 지연을 줄이려고 장치만 계속 열어 두기 (`d7775f9`)**
  - 무음 버퍼가 대기열에 항상 차서 지연이 37ms에서 111ms로 늘었습니다. 장치 유지는 재생 위치 기준 예약([Rationale 8](architecture-and-rationale.md#2-설계-의도-및-rationale-우회-방식과-불변-계약))과 함께여야 합니다.

- ❌ **재생 정지 클릭 시 포커스 전파 방치**
  - 재생 중 정지하려고 에디터 화면을 누를 때 클릭 이벤트가 격자로 흘러들어가 노트를 덮어쓰거나 우클릭 삭제되는 현상 발생. 터널링 단계에서 `e.Handled = true`로 차단하고 ViewModel 차원에서 `IsPlaying` 시 노트 배치/삭제를 가드해야 합니다.

- ❌ **Avalonia 12 `DragEventArgs.Data` 구형 API 직접 접근 시도**
  - Avalonia 12.0.5에서는 `e.Data`가 `e.DataTransfer`(`IDataTransfer`)로 개편되었으며, `DataFormats.Files` 대신 `DataFormat.File`과 `TryGetFiles()`, `IStorageItem.TryGetLocalPath()`를 사용하는 현대적 API로 구현해야 합니다.

- ❌ **미리듣기(`KeySoundPlayer.Play`)까지 디코딩 중복 제거**
  - 재생 중 노트(`ScheduleIfDecoded`)는 파일당 백그라운드 작업 하나로 묶었지만, 미리듣기에도 같은 묶음을 쓰면 재생 예약이 먼저 풀기 시작한 파일을 사용자가 눌렀을 때 소리가 조용히 사라집니다. 미리듣기는 드물고 하나하나 들려야 하므로 예전처럼 둡니다.

- ❌ **`waveOutSetVolume`으로 배경음 음량만 따로 조절**
  - Vista 이후 이 API는 프로세스 세션 음량이라 키음(`KeySoundPlayer`)까지 같이 줄었습니다(v0.1.6~v0.1.7). 핸들을 달리 열어도 같습니다. 표본에 곱하는 방식(`OggAudioPlayer.ScalePcm16`)만 독립적입니다([Rationale 18](architecture-and-rationale.md#2-설계-의도-및-rationale-우회-방식과-불변-계약)).

- ❌ **헤드리스 창 테스트에서 고친(dirty) 문서를 든 채 `window.Close()`**
  - "저장하고 닫을까요?" 대화상자가 떠서 테스트 호스트가 끝나지 않습니다(5분 넘게 멈춤). 닫기 전에 `vm.MarkClean()` 하십시오.

- ❌ **`CommunityToolkit.Mvvm` `OnPropertyChanging(ref T)` 부분 메서드 시도**
  - 소스 생성기가 `ref` 형태의 부분 메서드를 지원하지 않으므로, 유효성 검사 및 클램핑이 필요한 프로퍼티는 수동 getter/setter와 `SetProperty`를 사용하는 것이 가장 안정적입니다.

- ❌ **새 키음 번호를 고를 때 노트가 가리키는 번호까지 "쓰인 번호"로 보기 (v0.2.35 검토 후 폐기)**
  - `#WAV` 정의가 빠진 채 열린 차트에서 그 번호를 새 키음에 주면 소리 없던 노트가 갑자기 울리므로 피하려 했지만, 빠진 키음 파일을 다시 담아 노트를 되살리는 흐름을 사용자가 쓰고 테스트(`쓰이는_키음을_지우려_하면_확인을_받는다`)도 그 흐름에 기댑니다. 테이블 키의 자릿수·대소문자 겹침만 값으로 막고, 노트만 가리키는 번호는 빈 번호로 둡니다.

- ❌ **main CI 동시성 그룹을 브랜치 이름(`ci-${{ github.ref }}`)으로만 묶기**
  - `cancel-in-progress: false` 라도 GitHub 은 그룹당 **대기** 실행을 하나만 남깁니다. 머지를 연달아 밀면 중간 커밋의 CI 가 `cancelled` 로 사라졌습니다(v0.2.27 직후 실측). main 은 `github.sha` 로 그룹을 나눕니다(v0.2.31).

- ❌ **임시 작업 스크립트를 세션 scratchpad(`%TEMP%\claude\...`)에만 두기**
  - 반복 릴리즈 도중 다른 Claude Code 프로세스의 시작 정리로 scratchpad 가 통째로 지워져 스크립트가 사라졌습니다. 여러 회차에 걸쳐 쓸 보조 스크립트는 추적되지 않는 `.git/` 아래(예: `.git/audit-tools/`)에 두십시오.

- ❌ **파형 피크 루프(`OggPeakLoader.Load`)를 정수 최댓값·역수 곱셈으로 "최적화" (v0.2.40 실측 후 폐기)**
  - 채널마다 `Math.Abs(s / 32768f)` 를 하는 대신 정수 절댓값 최댓값을 한 번 나누면 결과는 비트까지 같지만, 5분 스테레오(1,300만 프레임) 실측에서 원본 약 50ms → 분기식 128ms, `Math.Abs(int)`/`Math.Max(int)` 159ms 로 오히려 느렸습니다(`DOTNET_TieredCompilation=0` 로 최적화 코드끼리 비교). `* (1f / 32768f)` 도 차이가 측정 오차 안이었습니다. 원본 float 루프를 그대로 두고, `파형_피크는_예전_채널별_float_계산과_비트까지_같다` 테스트로 결과를 고정했습니다.
  - 성능 측정은 계층 컴파일(Tier0→OSR) 때문에 첫 몇 번 호출이 크게 흔들립니다. 반복 측정 시 `DOTNET_TieredCompilation=0` 이나 30회 이상 예열 후 최솟값을 비교하십시오.

- ❌ **WebView2 의 GPU 프로세스 종료를 "스스로 되살리니 무시"하기 (v0.2.53 실측 후 폐기)**
  - 문서에는 GPU 프로세스가 자동으로 다시 뜬다고 되어 있고 실제로 뜨지만, **멈춰 있던 영상은 다음 탐색 때까지 검게 남았습니다**(실앱에서 `--type=gpu-process` 를 끊어 확인). 영상을 다시 열어야 화면이 돌아옵니다. 반대로 종류를 안 가리고 컨트롤러를 닫기만 하던 예전 방식은 영상이 꺼진 채였습니다.

- ❌ **새 WebView2 컨트롤러에 앞 컨트롤러의 크기 기록을 그대로 두기**
  - `UpdateBounds` 는 바뀐 게 없으면 COM 호출을 건너뜁니다. 컨트롤러를 새로 만들 때 `_lastAppliedBounds` 를 비우지 않으면 새 컨트롤러가 크기 0 인 채로 남아, 엔진이 다시 떠도 영상이 보이지 않습니다.
