[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

# 건볼트 레코즈 사이크로니클 (GRC2) BMS 작성 및 연동 가이드

이 문서는 모드 프로젝트 `GRC2`(이 저장소 밖의 별도 저장소)의 `GRC2/Parsers/BmsNoteDataParser.cs`, `Converters/BmsNoteConverter.cs`, `GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` 구현 사양을 바탕으로, **건볼트 레코즈 사이크로니클(GUNVOLT RECORDS Cychronicle, Mono 기반)에 주입할 커스텀 BMS 채보 작성 규칙**을 안내합니다.

> [!NOTE]
> **v0.1.4 지원 · 🔶 코드 확인**: 건볼트 레코즈 전용 프로파일(`gunvolt`)이 탑재되어, 키음 `02`/`19` 홀드 쌍 및 페어리 아크(`11~18` 시작, `1A/1B` 끝) N:M 페어링이 격자에 시각화됩니다.
> 실제 차트 5곡(shut up 361노트 = 홀드 10 · 페어리 2 등, 짝 37개)에서 게임 모드 코드를 옮긴 오라클과 짝이 모두 일치했습니다. 게임을 돌려 본 플레이 확인은 아직입니다.
> 차트 상단에 `#BMSEDITER_PROFILE gunvolt` 헤더를 넣거나 메인 화면 콤보박스에서 프로파일을 선택해 작업하십시오.
> 프로파일 사양 상세 → **[🎮 게임 프로파일 단일 표](../specifications/game_profiles.md#건볼트-gunvolt--keyvalue-nm)**


---

## 🎮 1. 좌/우 레인 ↔ BMS 채널 매핑 (`ChannelToLaneMap`)

건볼트 레코즈는 화면 좌/우 2개 영역 각각에 3개 서브 레인(총 6레인)을 사용합니다. BMS Editer의 6개 레인이 1:1로 매칭됩니다.

| BMS Editer 레인 ID | BMS 채널 | 판정 구역 (`IsLeft`) | 서브 레인 (`Lane`) | 위치 명칭 |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **왼쪽 (Left)** | **Lane 0** | **Left 1 (안쪽)** |
| **11** | `#xxx11` | **왼쪽 (Left)** | **Lane 1** | **Left 2 (중간)** |
| **12** | `#xxx12` | **왼쪽 (Left)** | **Lane 2** | **Left 3 (바깥쪽)** |
| **14** | `#xxx14` | **오른쪽 (Right)** | **Lane 0** | **Right 1 (안쪽)** |
| **15** | `#xxx15` | **오른쪽 (Right)** | **Lane 1** | **Right 2 (중간)** |
| **18** | `#xxx18` | **오른쪽 (Right)** | **Lane 2** | **Right 3 (바깥쪽)** |

> [!TIP]
> BMS Editer의 `13`번 레인은 건볼트 레코즈 파서에서 매핑되지 않으므로, GRC2 차트 제작 시에는 **`16, 11, 12`(왼쪽 3레인)와 `14, 15, 18`(오른쪽 3레인)**의 총 6개 레인을 사용해 주십시오.

---

## 🎯 2. 키음 코드(16진수)에 따른 노트 타입 (`NoteType`)

건볼트 레코즈 파서는 16진수 슬롯 코드값으로 터치, 홀드, 8방향 플릭, 페어리 아크 노트를 판별합니다.

### 2.1 기본 터치 및 홀드 노트
* **`01`**: **Touch (일반 단타 터치 노트)**
* **`02`**: **Hold (홀드 시작)**
* **`19`**: **HoldEnd (홀드 종료)**
  * 동일 채널(같은 레인 + 같은 좌/우 구역)에서 `02` 마다 **그 뒤의 가장 가까운 `19`** 와 짝을 이루어 `Duration`이 계산됩니다.
  * `HoldNoteProcessor.MatchHoldNotes` 는 끝 노트를 **소비하지 않습니다.** 그래서 `02` 두 개 뒤에 `19` 하나가 오면 두 홀드가 같은 끝을 씁니다. 게임은 정상으로 받지만 에디터는 의도한 배치인지 확인하라고 `SharedTail` 주의를 띄웁니다.

### 2.2 플릭 노트 (`03` ~ `0A`: 8방향 Flick)
| 코드 | 방향 | 의미 | 코드 | 방향 | 의미 |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | 왼쪽 (←) | **`07`** | `Right` | 오른쪽 (→) |
| **`04`** | `LeftUp` | 왼쪽 위 (↖) | **`08`** | `RightDown` | 오른쪽 아래 (↘) |
| **`05`** | `Up` | 위 (↑) | **`09`** | `Down` | 아래 (↓) |
| **`06`** | `RightUp` | 오른쪽 위 (↗) | **`0A`** | `LeftDown` | 왼쪽 아래 (↙) |

### 2.3 페어리 아크 노트 (`11` ~ `18` 시작, `1A`/`1B` 종료)
* **페어리 시작 (`11`~`18`)**: 반시계 방향 (11=Left, 12=LeftUp, 13=Up, 14=RightUp, 15=Right, 16=RightDown, 17=Down, 18=LeftDown)
* **페어리 종료**:
  * **`1A`**: **FairyEnd (Left 턴 회전)**
  * **`1B`**: **FairyEnd (Right 턴 회전)**
* 파서의 `FairyNoteProcessor`가 동일 레인 내에서 Start(`11~18`)와 End(`1A/1B`)를 FIFO 큐로 연결하고 연결 곡선을 구성합니다.

---

## ⏱️ 3. 시간 및 샘플 계산 공식

$$\text{Time (초)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (48\text{kHz 오디오 샘플 기준})$$

* 1 마디 = 4 비트 (4/4 박자 기준)
* BMS Editer에서 마디 분할 격자에 맞춰 배치하면 모드의 `NoteCreateDataBuilder`가 48,000Hz 정밀 샘플 좌표로 자동 변환하여 인게임에 주입합니다.

---

## 📝 4. 실제 BMS 텍스트 예시

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ 마디 001: 왼쪽 레인2(11) 일반 터치 및 플릭
#00111:0100050001000300    <-- 터치(01), 위플릭(05), 터치(01), 좌플릭(03)

*------------------ 마디 002: 오른쪽 레인1(14) 홀드 노트 (02 시작 -> 19 끝)
#00214:0200000000001900

*------------------ 마디 003: 왼쪽 레인3(12) 페어리 아크 (13 위방향 시작 -> 1A Left턴 끝)
#00312:130000001A000000
```
