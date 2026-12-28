[한국어](../../docs/guides/deflate.md) · [English](../../docs-en/guides/deflate.md) · [日本語](../../docs-ja/guides/deflate.md) · [简体中文](../../docs-zh-CN/guides/deflate.md)

# DEFLATE BMS 작성 및 연동 가이드

이 문서는 모드 프로젝트 `DEFLATE custom chart`(이 저장소 밖의 별도 저장소)의 `Core/Bms/BmsParser.cs`, `Core/Bms/BmsLaneMapper.cs`, 그리고 `docs/bms_mapping_spec.md` 명세를 바탕으로, **DEFLATE에 주입할 커스텀 BMS 채보 작성 규칙**을 안내합니다.

> [!NOTE]
> **v0.1.4 지원 · 🔶 코드 확인**: DEFLATE 전용 게임 프로파일(`deflate`)이 추가되어, `#WAV` 파일명의 `홀드 시작`/`끝` 키워드 기반으로 롱노트가 자동 페어링되며 격자에 반투명 몸통(Body)이 렌더링됩니다.
> 짝 규칙은 게임 모드 코드를 옮긴 것입니다. 개발 PC 의 실제 DEFLATE 차트(どりーむもーど 552노트)에는 홀드가 없어서, **홀드 규칙은 실제 차트로는 아직 확인되지 않았습니다.** 플레이 확인도 전입니다.
> 차트 상단에 `#BMSEDITER_PROFILE deflate` 헤더를 넣거나 메인 화면 콤보박스에서 프로파일을 선택해 작업하십시오.
> 프로파일 사양 상세 → **[🎮 게임 프로파일 단일 표](../specifications/game_profiles.md#deflate-deflate--filenamekeyword)**


---

## 🥁 1. 채널 ↔ 레인 매핑 (`BmsLaneMapper`)

**채널이 곧 레인입니다.** 인식하는 채널은 아래 5개가 전부이며, 그 외 채널의 노트는 전부 무시됩니다.

| BMS Editer 레인 ID | BMS 채널 | 레인 슬롯 ID | HiHat 모드 | KickSnare 모드 |
|:---:|:---:|:---:|:---|:---|
| **16** | `#xxx16` | `lane_1` | **HiHat 1** | **Kick Left** |
| **11** | `#xxx11` | `lane_2` | **HiHat 2** | **Kick Right** |
| **12** | `#xxx12` | `lane_3` | **HiHat 3** | **Snare Left** |
| **13** | `#xxx13` | `lane_4` | **HiHat 4** | **Snare Right** |
| **14** | `#xxx14` | `drop` | **드롭(Drop) 전용 레인** | — |

### 왜 킥/스네어 전용 채널이 없나

DEFLATE의 플레이 레인은 **4개뿐**입니다. 이 4개가 게임의 `DrumMode`(`HiHat` / `KickSnare`)에 따라 하이햇으로도, 킥/스네어로도 바뀝니다. 게임 내부에는 `lane_hihat_1~4`, `lane_kick_left/right`, `lane_snare_left/right` 8개의 컨트롤러가 있지만 **같은 물리 레인 4개를 두 모드로 나눠 놓은 것**입니다. 채널 `11`에 찍은 노트 하나는 `lane_hihat_2`와 `lane_kick_right` 양쪽에 함께 주입되고, 실제로 무엇이 보일지는 게임의 모드 전환이 결정합니다.

> [!IMPORTANT]
> * **레인 판정은 오직 채널로만 합니다.** `#WAV` 파일명으로 레인을 추론하는 폴백은 **없습니다.**
> * 따라서 BMS Editer에서는 **`16, 11, 12, 13`(플레이 4레인)과 `14`(드롭)** 총 5개 레인만 사용해 주십시오. `15`, `18`에 찍은 노트는 경고 없이 조용히 사라집니다.
> * 표준 BMS의 LN 채널(`51`~`69`)과 `#LNOBJ` 파싱 코드는 파서에 남아 있지만, **5x 채널이 레인 매핑표에 없으므로 결과적으로 무시됩니다.** 홀드는 아래 3절의 키음 이름 방식으로 찍으세요.

---

## 🎵 2. `#WAV` 샘플 정의 테이블

> [!NOTE]
> `#WAV` 파일명은 **레인을 결정하지 않습니다.** 레인은 채널이 정하고, 파일명은 ① 재생될 키음 ② **홀드 시작/끝 표시** 두 가지 역할만 합니다.

### 2.1 단노트 (`#WAV001` ~ `#WAV009`)

| `#WAV` ID | 샘플 파일명 | 노트 종류 | `#WAV` ID | 샘플 파일명 | 노트 종류 |
|:---:|:---|:---|:---:|:---|:---|
| `001` | `hihat_1.wav` | HiHat 1 | `006` | `kick_right.wav` | Kick Right |
| `002` | `hihat_2.wav` | HiHat 2 | `007` | `snare_left.wav` | Snare Left |
| `003` | `hihat_3.wav` | HiHat 3 | `008` | `snare_right.wav` | Snare Right |
| `004` | `hihat_4.wav` | HiHat 4 | `009` | `drop.wav` | Drop 전용 |
| `005` | `kick_left.wav` | Kick Left | | | |

### 2.2 홀드 쌍 (`#WAV00A` ~ `#WAV00P`)

| 대상 | 시작 (Head) | 끝 (Tail) | 대상 | 시작 (Head) | 끝 (Tail) |
|:---|:---:|:---:|:---|:---:|:---:|
| HiHat 1 | `00B` | `00A` | Kick Left | `00J` | `00I` |
| HiHat 2 | `00D` | `00C` | Kick Right | `00L` | `00K` |
| HiHat 3 | `00F` | `00E` | Snare Left | `00N` | `00M` |
| HiHat 4 | `00H` | `00G` | Snare Right | `00P` | `00O` |

파일명은 `hihat_1 홀드 시작.wav` / `hihat_1 홀드 끝.wav` 형태입니다.

> [!CAUTION]
> **쌍마다 시작이 뒤 글자, 끝이 앞 글자입니다.** (`00B`=시작 / `00A`=끝) 팔레트에서 번호만 보고 고르면 뒤집히기 쉬우니 주의하십시오.
> 드롭 레인(`14`)에는 홀드 쌍이 없습니다. `009` 단노트만 씁니다.

---

## 🎯 3. 롱노트(Hold) 작성 규칙 — `#WAV` 파일명 기반

DEFLATE 파서는 **`#WAV`에 등록된 파일 이름의 키워드**로 홀드 시작(Head)/끝(Tail)을 판별합니다. (`BmsParser.PairHoldNotesByKeysound`)

### 3.1 인식 키워드 (대소문자 무관 · 부분 일치)

| 구분 | 인식 키워드 |
|:---|:---|
| **Head (홀드 시작)** | `홀드 시작`, `홀드시작`, `hold 시작`, `hold시작`, `hold_시작`, `hold start`, `holdstart`, `hold_start`, `ln start`, `lnstart` |
| **Tail (홀드 끝)** | `홀드 끝`, `홀드끝`, `hold 끝`, `hold끝`, `hold_끝`, `hold end`, `holdend`, `hold_end`, `ln end`, `lnend` |
| 그 외 | **일반 단노트** |

> [!IMPORTANT]
> * **부분 일치**입니다. 파일명 어디에 들어 있어도 걸립니다 (`hihat_1 홀드 시작.wav` → Head).
> * **끝을 먼저 검사합니다.** 한 파일명이 양쪽 키워드를 모두 담고 있으면 Tail로 판정됩니다.

### 3.2 짝 맞추기 규칙

1. **같은 채널**에서 Head보다 **뒤에 있는 가장 가까운 Tail** 하나와 짝을 짓습니다. 마디를 넘어가도 매칭됩니다.
2. 한 번 소비된 Tail은 다른 Head가 다시 가져가지 못합니다.
3. 짝이 맞은 Tail은 노트 목록에서 **제거**됩니다. (남겨두면 홀드 끝 지점에 유령 단타가 하나 더 스폰됩니다)
4. 짝을 못 찾은 Head는 **단타로 강등**되고, 고아 Tail은 제거됩니다. 둘 다 로그에 개수가 남습니다 (`HoldOrphanHeadCount` / `HoldOrphanTailCount`).

홀드도 단노트와 **같은 레인 채널(`16`/`11`/`12`/`13`/`14`)에 그대로** 찍으면 됩니다.

---

## ⏱️ 4. 시간 계산 공식 및 BPM

DEFLATE 파서는 1마디를 **3840틱**(`TicksPerMeasure`)으로 놓고 계산합니다.

$$\text{Time (초)} = \text{Tick} \times \frac{240}{\text{BPM} \times 3840}, \qquad \text{SamplePosition} = \text{Time} \times 44100$$

* **BPM 변경**: 채널 `03`(16진수 직접 지정)과 `08`(`#BPMxx` 표 참조)을 **둘 다 지원**합니다. BMS Editer에는 곡 도중 BPM 변경을 **입력하는 기능이 없습니다.** 텍스트 편집기로 `#BPMxx` + `#xxx08:` 줄을 넣으면 에디터가 읽어 격자·노트·키음에 반영하고, 저장할 때 원문 그대로 되돌려 씁니다.
* **변박**: 마디 길이 배율 `#xxx02`를 지원합니다. 마디별 시작 틱을 누적해서 구하므로 변박 뒤쪽 노트도 밀리지 않습니다.
* 시간은 BPM 이벤트 구간별로 누적 계산되므로, 곡 중간에 BPM이 여러 번 바뀌어도 오차가 쌓이지 않습니다.

---

## 📝 5. 실제 BMS 텍스트 예시

3자리 키음 모드이므로 **슬롯 하나가 3글자**입니다. (아래 데이터 줄은 마디당 4슬롯 = 12글자)

```bms
#TITLE My Custom DEFLATE Chart
#ARTIST Modder
#BPM 140
#PLAYER 1

* 단노트 키음
#WAV001 hihat_1.wav
#WAV002 hihat_2.wav
#WAV005 kick_left.wav
#WAV009 drop.wav

* 홀드 쌍 키음 (시작이 뒤 글자, 끝이 앞 글자)
#WAV00C hihat_2 홀드 끝.wav
#WAV00D hihat_2 홀드 시작.wav

*------------------ 마디 001: 하이햇 1·2 엇박 단타
#00116:001000001000
#00111:000002000002

*------------------ 마디 002: 레인 2(채널 11)에 3/4마디 길이 홀드
#00211:00D00000000C
*      ^        ^
*      │        └─ 00C = 홀드 끝  (Tail, 매칭 후 제거됨)
*      └───────── 00D = 홀드 시작 (Head)

*------------------ 마디 003: 킥 단타 + 드롭
#00316:005000005000
#00314:009000000000
```

---

## ⚠️ 6. 주의사항 및 제한 사양

* **`15`, `18` 레인은 쓰지 마십시오.** 매핑표에 없어 조용히 무시됩니다. 경고도 없이 노트만 사라집니다.
* **키 자릿수**: 첫 `#WAV` 줄의 키가 3글자면 파일 전체가 3자리 모드로 읽힙니다(`DetectNoteValueWidth`). 위 표가 `#WAV001`부터 시작하므로 DEFLATE 차트는 **3자리 모드**입니다. BMS Editer도 키음 표와 노트 키의 최대 길이로 같은 판정을 하므로 그대로 저장하면 맞습니다.
* **드롭 레인**: `14` 레인 노트는 `RhythmGameController.dropEventSamples`에도 함께 등록됩니다.
* **BGM 표기**: `#xxx01`처럼 매핑표 밖 채널에 적은 음원 표기는 파일명과 무관하게 무시되므로 유령 노트가 생기지 않습니다.
