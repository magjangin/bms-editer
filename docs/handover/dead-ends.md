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
