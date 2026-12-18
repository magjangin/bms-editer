[한국어](../../docs/guides/muse_dash.md) · [English](../../docs-en/guides/muse_dash.md) · [日本語](../../docs-ja/guides/muse_dash.md) · [简体中文](../../docs-zh-CN/guides/muse_dash.md)

# [지원 제외] 뮤즈 대시 (Muse Dash) BMS 작성 및 연동 가이드

> [!CAUTION]
> **🚫 공식 지원 및 채보 작성 대상 제외**  
> 뮤즈 대시는 파일명 앞 6자리 UID 오브젝트 지정 방식과 채널 내 출현 순서(홀수=시작, 짝수=끝) 기반의 페어링 규칙으로 인해 **채보 작성 및 디버깅 난이도가 극도로 높습니다.**  
> 특히 중간에 노트를 하나만 추가/수정해도 이후의 모든 홀드가 시작↔끝으로 뒤집히는 연쇄 전파(Cascade) 문제가 발생하여, 실측 340노트 작성에만 약 4시간 이상이 소요되는 등 작업성의 한계가 명확합니다.  
> 이에 따라 **BMS Editer의 공식 지원 및 채보 제작 대상에서 제외**되었습니다.  
> *(본 가이드는 모딩 사양 및 기술 보존/아카이빙 목적으로만 남겨둡니다.)*

---

## 🎵 1. 뮤즈 대시 채널 매핑 (`ChannelToLaneMap`)

뮤즈 대시 모드 파서는 BMS 채널을 게임 내 2레인(지상/공중) 및 보스 이벤트 레인으로 분류합니다.

| BMS Editer 레인 ID | BMS 채널 | `BmsLane` 열거형 | 역할 및 인게임 오브젝트 |
|:---:|:---:|:---:|:---|
| **13** | `#xxx13` | **`BmsLane.Note`** | **지상 / 공중 일반 오브젝트 레인 (주 채널)** |
| **14** | `#xxx14` | **`BmsLane.Note`** | **동시 타격(Dual) 또는 추가 오브젝트 레인** |
| *(특수)* | `#xxx15` | **`BmsLane.BossInOut`** | **보스 등장 및 퇴장 이벤트** |
| **18** | `#xxx18` | **`BmsLane.BossAction`** | **보스 공격 액션 / 패턴 발사체 레인** |

---

## 🏷️ 2. `#WAV` 파일명 6자리 UID로 오브젝트 종류 지정

뮤즈 대시는 타격할 몬스터나 장애물의 종류를 **`#WAV` 파일명의 맨 앞 6자리 숫자 UID**로 지정합니다.

### 2.1 접두사(Prefix) 우선 매핑 (앞 4자리)
* `0002xx`: **체력 회복 하트 (HP / Heart)** (효과음: `sfx_hp`)
* `0003xx`: **음표 / 스코어 노트 (Score Note)** (효과음: `sfx_score`)
* `0004xx`: **씬 전환 토글 (Scene Switch)**

### 2.2 UID 2~3번째 자리 (`xx`) 오브젝트 타입 매핑
* `xx02xx`: **롱노트 (Hold / Long Note)** (`NoteType = 3`)
* `xx03xx` 또는 `xx09xx`: **장애물 / 톱니 (Boss Gear / Obstacle)** (`NoteType = 2`)
* `xx04xx`: **샌드백 / 연타 몬스터 (Sandbag / Multi-hit)** (`NoteType = 8`)
* `xx17xx`: **유령 몬스터 (Ghost)** (`NoteType = 4`)
* 그 외: **일반 몬스터 (Normal Note)** (`NoteType = 1`)

### 2.3 오프셋 델타 타임 (`_dt`) 옵션
파일명 끝에 `_dt[초]`를 붙여 미세 오프셋을 줄 수 있습니다 (예: `051001_dt0.7.wav`).

---

## 🥊 3. 롱노트(Hold) 및 샌드백(Sandbag) 작성 규칙 (`BmsNoteMatcher`)

* **홀수 번째 = 시작(Start), 짝수 번째 = 끝(End)**:
  * 같은 채널에서 `NoteType = 3`(홀드) 또는 `NoteType = 8`(샌드백)으로 분류된 키음이 나타나면, 첫 번째 노트가 시작점이 되고 바로 다음 나타나는 노트가 종료점으로 자동 매칭됩니다.
  * 매칭이 완료되면 두 노트 사이의 시간차(`Duration`)와 틱 길이(`LengthInTicks`)가 자동 계산되어 게임에 주입됩니다.

---

## ⏱️ 4. 시간 계산 공식 및 BPM 변경 규칙

* **기본 틱 시간 수식**:
  $$\text{time += (tick\_delta)} \times 4 \times \frac{60}{\text{BPM}} \quad \left(\text{즉 } \text{tick} \times \frac{240}{\text{BPM}}\right)$$
* **BPM 변경 작성법**:
  * [중요] **채널 03(직접 BPM 변경)은 지원하지 않습니다.** 채널 03을 쓰면 경고 로그가 남고 무시됩니다.
  * 곡 도중 BPM을 변경하려면 반드시 **`#BPMxx [값]` 선언 후 `#xxx08:[코드]` 채널을 사용**하십시오.
  * BMS Editer에는 곡 도중 BPM 변경을 **입력하는 기능이 없습니다.** 텍스트 편집기로 `#BPMxx` + `#xxx08:` 줄을 넣으면 에디터가 읽어 격자에 반영하고, 저장할 때 원문 그대로 되돌려 씁니다. 채널 `03` 으로 적힌 BPM 변화도 에디터는 읽지만 이 게임은 무시하므로 `08` 로 바꿔 두십시오.

---

## 📝 5. 뮤즈 대시 실제 BMS 텍스트 예시

```bms
#TITLE Muse Dash Custom Track
#ARTIST Modder
#BPM 135
#BPM01 160

* WAV 정의: 앞 6자리 UID로 몬스터 형태 지정
#WAV01 010101_small_ground.wav    <-- 일반 지상 몬스터
#WAV02 010201_hold_ground.wav     <-- 지상 롱노트 (2~3번째 자리가 02)
#WAV03 010401_sandbag.wav         <-- 샌드백 (2~3번째 자리가 04)
#WAV04 000201_hp_heart.wav        <-- 하트 (앞 4자리가 0002)

* 마디 001: 지상 몬스터 단타 및 롱노트 (13번 채널)
#00113:0100020000000200

* 마디 002: 08 채널로 BPM 160 가속
#00208:01000000
```
