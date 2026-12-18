[한국어](../../docs/architecture/performance_measurements.md) · [English](../../docs-en/architecture/performance_measurements.md) · [日本語](../../docs-ja/architecture/performance_measurements.md) · [简体中文](../../docs-zh-CN/architecture/performance_measurements.md)

# ⏱️ 성능 실측 기록 (Performance Measurements)

"빠르게 바꿨다"는 변경이 실제로 빨라졌는지 잰 기록입니다. 측정 없이 넣은 최적화 중 하나(v0.2.25 재생 노트 정렬)는
실측해 보니 원래보다 **느렸고**, 파형 피크 루프의 "최적화"는 세 배 느려져 폐기했습니다([dead-ends.md](../handover/dead-ends.md)).
새 최적화는 아래 방법으로 전후를 재고, 결과를 이 표에 더하십시오.

---

## 1. 측정 방법

* **최적화 코드끼리 비교한다.** .NET 의 계층 컴파일(Tier0 → OSR → Tier1) 때문에 첫 수십 번 호출은 같은 코드도 두세 배씩 흔들린다.
  `DOTNET_TieredCompilation=0` 을 주고 돌리거나, 30회 이상 예열한 뒤 측정한다.
* **최솟값(best-of-N)을 쓴다.** 평균은 백그라운드 작업에 끌려간다. 같은 측정을 두 번 이상 돌려 순서가 뒤집히지 않는지 본다.
* **결과가 같음을 먼저 확인한다.** 옛 코드를 `git show <커밋>:<파일>` 로 꺼내 테스트 프로젝트에 이름을 바꿔 넣고, 같은 입력에서
  결과(짝·진단·표본)가 같은지 `Assert` 한 다음 시간을 잰다. 측정용 파일은 커밋하지 않는다.
* 측정 틀은 xUnit 테스트 하나(`ITestOutputHelper` 로 출력)로 만들고
  `dotnet test -c Release --filter "FullyQualifiedName~<이름>" --logger "console;verbosity=detailed"` 로 돌린다.

## 2. 실측 결과 (2026-12-12, 로컬 Windows 11 / SSD, Release)

| 버전 | 대상 | 입력 | 전 | 후 | 판단 |
|---|---|---|---|---|---|
| v0.2.24 | `KeySoundPlayer.MixVoice` 음량 100% 정수 합산 | 3,528표본 × 2만 회 | 51~64ms | 42ms | 유지 |
| v0.2.25 | `SortByTimeStable` (튜플 + `Comparison` 델리게이트) | 노트 2만 개 | `OrderBy` 1.80ms | 2.08ms | **느림 → v0.2.41 에서 교체** |
| v0.2.41 | `SortByTimeStable` (`Array.Sort(double[], int[])` + 동률 구간 보정) | 노트 2만 개 | `OrderBy` 1.9ms | 1.4ms | 유지 (결과 `OrderBy` 와 동일, 테스트로 고정) |
| v0.2.26·27 | `HoldPairingEngine`·`HoldPolicies` LINQ 제거 | 합성 DEFLATE 노트 2만·짝 1만 | 4.6ms | 3.3ms | 유지 (결과 동일 확인) |
| v0.2.26·27 | 같은 변경 | 실제 Muse Dash 차트(노트 572·946) | 0.23~0.32ms | 0.23~0.31ms | 차이 없음 (실제 차트는 원래 가벼움) |
| v0.2.39 | 키음 존재 확인을 폴더 목록 1회 나열로 | 키음 1,728개 차트 열기 | 약 20ms | 약 20ms | SSD 에선 오차 수준. 파일 시스템 호출 5천여 회 → 1회라 네트워크 드라이브·HDD 용 |
| v0.2.43 | 키음 항목 `IsMissing` 을 파서 확인 결과로 (키음마다 `File.Exists` 제거) | 키음 1,728개·946개 차트 열기 | 21~25ms | 13.5~16.5ms | 유지 (`IsMissing` 결과 동일, 테스트로 고정) |
| v0.2.40 | 파형 피크 정수 최댓값 | 5분 스테레오 1,300만 프레임 | 약 50ms | 128~159ms | **폐기** (원본 유지, 결과 고정 테스트만 추가) |
| v0.2.40 | 파형 피크 `* (1f / 32768f)` | 같음 | 50~55ms | 58ms | 차이 없음, 폐기 |

## 3. 아직 재지 않은 것

* v0.2.34 OGG 키음 44.1kHz 무손실 경로(`WavDecoder.FromOggPcm`): float 배열 할당과 표본당 변환 두 번을 없앤 것이라 느려질 수 없는 구조지만, 수치는 없다.
* 오디오 출력 경로를 바꾼 회차(v0.2.24, v0.2.34)의 실제 장치 `VAD\Process_Loopback` 실측 ([AGENTS.md](../../AGENTS.md) 규칙 3).
