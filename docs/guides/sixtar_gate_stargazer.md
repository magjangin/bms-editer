[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

# 식스타 게이트: 스타게이저 (STARGAZER) BMS 작성 및 연동 가이드

이 문서는 모드 프로젝트 `STARGAZER custom chart`(이 저장소 밖의 별도 저장소)의 `src/Bms/BmsChart.cs`, `HookNoteProbes.BmsInject.cs`, 그리고 `docs/REFERENCE_BMS_CONVERSION.md` 명세를 바탕으로, **스타게이저에 주입할 BMS 차트 작성 규칙**을 안내합니다.

> [!NOTE]
> **v0.1.4 지원 · ⚠️ 가정**: 스타게이저 전용 프로파일(`stargazer`)이 탑재되어, 필수 키워드 `hold` 및 `시작/끝(start/end)` 기반의 4방향 롱노트 페어링이 격자에 시각화됩니다.
> 시작/끝 **분류**는 모드 코드(`ClassifyNoteKind`)로 확인했지만, 모드는 표식만 넘기고 **짝은 게임 엔진이 맺어서 짝 규칙은 확인하지 못했습니다.** 에디터는 "같은 채널의 뒤에 있는 가장 가까운 끝" 으로 가정하고, 화면에 주황색 경고를 띄웁니다. (실제 차트 3곡 · 짝 6개, Discotic Night 555노트 = 홀드 4)
> 차트 상단에 `#BMSEDITER_PROFILE stargazer` 헤더를 넣거나 메인 화면 콤보박스에서 프로파일을 선택해 작업하십시오.
> 프로파일 사양 상세 → **[🎮 게임 프로파일 단일 표](../specifications/game_profiles.md#스타게이저-stargazer--filenamekeyword)**


---

## 🧭 1. 스타게이저 채널 ↔ 방향 매핑 (`BmsChannelLaneOrder`)

스타게이저는 4방향(위/오른쪽/아래/왼쪽) 회전형 레인을 가집니다. `STARGAZER custom chart`는 BMS 채널을 **16번(위)부터 시계 방향**으로 매핑합니다.

| BMS Editer 레인 ID | BMS 채널 | 스타게이저 인게임 방향 | 비고 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **위 (Top)** | 기준 시작점 |
| **12** | `#xxx12` | **오른쪽 (Right)** | 시계 방향 90° |
| **13** | `#xxx13` | **아래 (Bottom)** | 시계 방향 180° |
| **11** | `#xxx11` | **왼쪽 (Left)** | 시계 방향 270° |

> [!IMPORTANT]
> * 코드상 `BmsChannelLaneOrder = { 16, 12, 13, 11 }`로 정의되어 있습니다.
> * 그 외 채널(`14, 15, 18` 등)에 배치된 노트는 파서에서 자동으로 건너뛰어지며(Skipped), 로그에 채널별 스킵 개수가 남습니다.
> * 따라서 스타게이저용 차트를 작성할 때는 BMS Editer에서 **`16, 12, 13, 11` 4개 레인만 사용**해 주십시오.

---

## 🎯 2. 롱노트(Hold) 작성 규칙 — `#WAV` 파일명 기반

스타게이저 모드는 사운드 ID 숫자가 아니라, **`#WAV`에 등록된 파일 이름의 키워드**로 롱노트 시작/끝을 판별합니다.

| 파일 이름 조건 (대소문자 무관) | 판정 노트 종류 | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold`·`long`·`롱`·`홀드`·`长`·`長` 중 하나 + (`시작`, `start`, `head`, `开始`, `開始`, `头`, `頭` 등) | **HoldStart (홀드 시작)** | `StartPoint` |
| `hold`·`long`·`롱`·`홀드`·`长`·`長` 중 하나 + (`끝`, `end`, `tail`, `结束`, `終了`, `尾` 등) | **HoldEnd (홀드 끝)** | `EndPoint` |
| 그 외 일반 파일명 | **Normal (일반 단타)** | `None` |

### 롱노트 작성 예시
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- 'hold' 와 'start' 포함 (홀드 시작)
#WAV03 hold_end.wav        <-- 'hold' 와 'end' 포함 (홀드 끝)

* 마디 005의 오른쪽(12번 채널)에 롱노트 배치:
#00512:0200000003000000
```
* 동일 레인에서 `HoldStart`와 `HoldEnd`가 반드시 쌍(Pair)을 이루어야 합니다.
* 홀드가 마디를 넘어가는 경우(Cross-measure Hold)에도 시작과 끝이 서로 다른 `Area`에 분할되어 정상 주입됩니다.

---

## 📐 3. 위치 매핑 원리 — 분수(Fraction) 무손실 보존

* 스타게이저의 엔진은 시간을 초(Seconds)로 계산하지 않고, 마디를 하나의 `Area`(4비트)로 삼아 **분수 상대 위치(`BeatIndex / BeatSplit`)**를 직접 사용합니다:
  $$\text{beatIndex} = \frac{\text{슬롯 번호} \times \text{마디 비트 수}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{슬롯 개수}}{\text{GCD}}$$
* 부동소수점 오차가 전혀 발생하지 않으므로, BMS Editer에서 분할선(16분할, 24분할 등)에 정확히 스냅해 노트를 찍으면 인게임 궤도에 100% 정밀하게 배치됩니다.

---

## ⚠️ 4. 주의사항 및 제한 사양

* **음원 파일**: BGM 채널(`#xxx01`)은 무시되며, 음원은 곡 폴더 내의 `music.ogg` 단일 파일을 사용합니다.
* **템포 고정**: 현재 모드 엔진은 `#BPM nnn` 헤더 하나만 사용하며, 마디 도중의 BPM 변경(`#xxx03`, `#xxx08`)이나 마디 길이 변경(`#xxx02`), `#STOP`은 지원하지 않으므로 고정 4/4 박자 채보로 작성해 주세요.
