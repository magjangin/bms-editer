[한국어](../../docs/guides/pump_it_up_rise.md) · [English](../../docs-en/guides/pump_it_up_rise.md) · [日本語](../../docs-ja/guides/pump_it_up_rise.md) · [简体中文](../../docs-zh-CN/guides/pump_it_up_rise.md)

> This is a translation of the Korean document.

# PUMP IT UP RISE BMS Authoring & Integration Guide

Based on `mod/PIURiseCustom/CustomChartParsers.cs` and `CustomPackManager.cs` in the mod project `PUMP IT UP RISE-unity-il2cpp` (a separate repository), this guide explains **custom BMS chart authoring rules for PUMP IT UP RISE**.

> [!NOTE]
> **🔶 Source**: Includes a dedicated `pump_it_up_rise` game profile so long notes pair automatically from `홀드 시작`/`끝` (`hold start`/`end`) keywords in `#WAV` filenames and render semi-transparent bodies on the grid.
> Pairing rules were ported verbatim from the mod parser (`CustomChartParsers.ParseBms`). Verification status is `Source` pending in-game playtesting.
> Add `#BMSEDITER_PROFILE pump_it_up_rise` at the top of the chart or pick the profile in the main window dropdown.
> Profile spec details → **[🎮 Single Game Profile Table](../specifications/game_profiles.md#pump-it-up-rise-pump_it_up_rise--filenamekeyword--replacepending)**

---

## 🦶 1. Channel ↔ Lane Mapping (`MapBmsChannelToPiuLane`)

**Channel equals panel (lane).** The first 5 editor lanes from left to right (`16, 11, 12, 13, 14`) map in order to the 5 Pump panels.

| BMS Editer Lane ID | BMS Channel | Pump Lane Index | Panel Direction | Notes |
|:---:|:---:|:---:|:---:|:---|
| **16** (Col 1 Red) | `#xxx16` | `0` | **↙ (Down-Left)** | Panel 1 |
| **11** (Col 2 White) | `#xxx11` | `1` | **↖ (Up-Left)** | Panel 2 |
| **12** (Col 3 Blue) | `#xxx12` | `2` | **◎ (Center)** | Panel 3 |
| **13** (Col 4 White) | `#xxx13` | `3` | **↗ (Up-Right)** | Panel 4 |
| **14** (Col 5 Blue) | `#xxx14` | `4` | **↘ (Down-Right)** | Panel 5 |

> [!IMPORTANT]
> * **Do not use editor lanes `15` or `18`.** They are absent from `MapBmsChannelToPiuLane` and ignored silently in-game.
> * Standard BMS LN channels (`51`–`59`) and `#LNOBJ` are not read by the parser. Author holds via `#WAV` filename keywords as in Section 3 below.

---

## 🎵 2. `#WAV` Sample Definition Rules (Auto 2-Digit / 3-Digit Keysound Support)

> [!NOTE]
> `ParseBms` defaults to 2-digit keys (`#WAV01`–`#WAVZZ`), and automatically switches to 3-digit slots if any 3-digit `#WAV` key (`#WAV001`–`#WAVZZZ`) is detected and data line length is a multiple of 3. (Also supports `#BPM001` extended BPMs.)

Sample tap and hold keysound setup (`hwa/<song>/hwa2.bms`, 3-digit keysounds):

| `#WAV` ID | Example Filename | Role |
|:---:|:---|:---|
| `001`–`005` | `C5.wav`, `D5.wav`, `E5.wav`, `G5.wav`, `A5.wav` | Normal tap (`X`, `0x43`) |
| `006` | `홀드 시작.wav` | Hold start (`M`, `0x57`) |
| `007` | `홀드 끝.wav` | Hold end (`W`, `0x5F`) — body (`H`, `0x5B`) auto-filled between them |

---

## 🎯 3. Long Note (Hold) Rules — `#WAV` Filename Keywords + `ReplacePending`

The parser strips **all spaces (` `), underscores (`_`), and hyphens (`-`)** and lowercases `#WAV` filenames before matching keywords.

### 3.1 Recognized Keywords (Case-Insensitive · Substring Match · Head-First)

| Role | Normalized Keywords | Example Filenames |
|:---|:---|:---|
| **Head (Hold start)** | `홀드시작`, `holdstart`, `longstart`, `lnstart` | `홀드 시작.wav`, `hold_start.wav`, `long-start.wav`, `lnstart.wav` |
| **Tail (Hold end)** | `홀드끝`, `holdend`, `longend`, `lnend` | `홀드 끝.wav`, `hold_end.wav`, `long-end.wav`, `lnend.wav` |
| Others | — | Normal tap (`X`) |

> [!IMPORTANT]
> * **Head keywords are checked first (`tailFirst: false`).** If a filename contains both head and tail keywords, it is classified as **Head** (opposite of DEFLATE).

### 3.2 Pairing Rules (`ReplacePending`)

1. Each lane has **only one** slot (`lnOpenRow[lane]`) remembering an open hold.
2. If another Head appears in the same lane before a Tail, **the earlier Head is overwritten and discarded** (`ReplacedHead` diagnostic).
3. When a Tail arrives, it pairs with the currently open Head to emit `M` (head) → `H` (body) → `W` (tail) steps and clears the slot.
4. If Head and Tail land on the same row (`row <= startRow`), they convert into a normal tap (`X`) instead of a hold.
5. An orphan Tail with no open Head (`OrphanTail`) **downgrades to a normal tap (`X`)** if the spot is empty.
6. An unclosed Head at song end (`OrphanHead`) emits no steps and is **ignored**.

---

## ⏱️ 4. Timing, Speed Changes & Resolution

* **Measures & beats**: 1 measure accumulates as `4.0 × measureLengthMultiplier(#xxx02)` beats.
* **Resolution**: Quantized to `16` subdivisions per beat (64th notes, `split = 16`) into `Step_t` blocks.
* **BPM changes**: In addition to `#BPM`, supports channel `03` (hex) and `08` (`#BPMxx` extended table), splitting into UCS multi-blocks whenever BPM changes.

---

## 📁 5. Custom Song Folder Layout (`hwa/`)

Place under `<game>/hwa/<song_folder>/` or `<game>/hwa/<album_folder>/<song_folder>/` (`CustomPackManager.cs`):

* Chart: `*.bms` / `*.bme` / `*.bml` (or `*.ucs`)
* BGM: `music.ogg` / `*.mp3` / `*.flac` (OGG/MP3 recommended to distinguish from `.wav` keysounds)
* BGA: `video.mp4` / `*.webm` (auto-plays muted in-game)
* Jacket / Loading thumbnail: `Thumbnail.png` / `cover.png` / `jacket.png`; first 16:9 image auto-selected for loading scene thumbnail
* Metadata: `info.txt` (`title`, `artist`, `bpm`, `level`/`single`, `double` — takes priority over BMS headers)

---

## 📝 6. Sample BMS Text

```bms
*---------------------- HEADER FIELD
#PLAYER 1
#GENRE POP / ARRANGE
#TITLE Summertime (Arrange ver.)
#ARTIST 화영왕
#BPM 125
#PLAYLEVEL 10
#RANK 3
#BMSEDITER_PROFILE pump_it_up_rise

#WAV001 C5.wav
#WAV002 D5.wav
#WAV003 E5.wav
#WAV004 G5.wav
#WAV005 A5.wav
#WAV006 홀드 시작.wav
#WAV007 홀드 끝.wav
#STAGEFILE Thumbnail.png

*---------------------- MAIN DATA FIELD
* Measure 001: ↙(16) → ↖(11) → ◎(12) → ↗(13) quarter-note taps (3-digit slots)
#00116:001000000000
#00111:000002000000
#00112:000000003000
#00113:000000000004

* Measure 002: ↘(14) 3/4-measure long note (006=start, 007=end)
#00214:006000000007
```
