[한국어](../../docs/guides/beat_sync_workflow.md) · [English](../../docs-en/guides/beat_sync_workflow.md) · [日本語](../../docs-ja/guides/beat_sync_workflow.md) · [简体中文](../../docs-zh-CN/guides/beat_sync_workflow.md)

> This is a translation of the Korean document.

# Beat Sync Workflow Guide (Waveform · BPM · Playback Speed)

A guide to aligning measure lines onto the song's beats with the waveform displayed.
Covers what to suspect and in what order to adjust when **"looking at the waveform, the beat doesn't line up."**

Related docs: [bpm_sync_principles.md](../architecture/bpm_sync_principles.md) (principles) · [grid_specification.md](../specifications/grid_specification.md) (grid rules)

---

## 📌 Know First: What Stays Fixed vs. What Moves

| Target | When You Change BPM |
|------|---------------|
| Background audio waveform | **Does not move.** Song duration and waveform shape stay unchanged |
| Measure lines · beat lines | **Stretch and shrink.** Higher BPM packs lines closer together |
| Already placed notes | **Move together** along with the grid |

In other words, this task is **overlaying the grid onto a fixed waveform**.
You do not align the waveform to the grid—you align the grid to the waveform.

Use two visual references:

* **Points where waveform amplitude spikes** — hard hits like kicks and snares
* **Onset markers** — vertical lines drawn by the editor wherever volume jumps sharply

Beside each thick white measure line appears a label like `#003 (5.7600s)` showing the **measure number and timestamp in seconds**.
Those numbers are the inputs for the BPM formula below.

---

## 🎚️ Key Technique: Lower Playback Speed and Listen When Beats Feel Off

Looking at the waveform only tells you **"it's off," not "by how much or in which direction."**
One waveform bar spans 12.5ms, and zooming in further does not reveal finer detail.
Yet the timing errors that actually matter are usually 10–30ms.

**This is what the "Playback Speed" slider (0.1x–1.0x) on the right panel is for.**

Lowering playback speed **stretches the absolute duration of the offset directly.**
A 20ms drift sounds merely "slightly weird" at 1.0x, but at 0.25x it becomes 80ms—making
**"the note hits first, then the kick"** unmistakable by ear.

### Guide for Choosing Speed

| Speed | When to Use |
|------|-----------|
| **1.0x** | Overall flow check. Spot sections that feel off while listening through |
| **0.5x** | Check whether measure start lines align with kicks. Most BPM tuning finishes here |
| **0.25x** | Distinguish before/after at 16th-note resolution |
| **0.1x** | Tuplets, snare rolls, and momentary micro-drifts |

### Step-by-Step Procedure

1. **With playback stopped**, move the speed slider to the desired value.
2. Click the point on the waveform to inspect (or middle-button drag on the grid). **Playback starts from that point on mouse release.**
3. Once you confirm the drift, press `Space` to stop and edit BPM.
4. To hear the same spot again, click the waveform as in step 2 (`Space` resumes **from where it stopped**).

> 💡 **Click-to-stop during playback & Space shortcut**
> Clicking anywhere on screen during playback immediately stops playback only; even in edit mode, clicks are blocked from placing or deleting notes.
> Toolbar/sidebar buttons and sliders have `Focusable="False"`, so `Space` always toggles play/stop even after clicking them—except when focus is inside a **numeric/text input box (`TextBox`/`NumericUpDown`)** like BPM.

> ⚠️ **You cannot change speed while playing.**
> In this editor, clicking anywhere on screen during playback immediately stops playback (except middle-button drag).
> Grabbing the slider is also a click, so touching speed while playing **stops playback first**.
> Hence the order: "set speed first, play second."

### What Changes at Lower Speed

| | What Happens | Why |
|---|---|---|
| **BGM (OGG) pitch** | **Drops along with speed.** Sounds like slowing down a tape | Slowdown is achieved by lowering the playback device sample rate, which lowers pitch too |
| **Keysounds (`#WAV`)** | Play at **original speed and original pitch** | Keysounds route through a separate mixer unaffected by playback speed |
| **Video (BGA)** | Slows down at the same speed | |
| **Chart data** | **Nothing changes** | Speed is strictly "listening speed"; note positions, BPM, and saved files are unaffected |

Having slowed BGM paired with full-speed keysounds is actually **an advantage**.
Crisp keysounds sit atop stretched BGM, making any misalignment stand out immediately.

> [!NOTE]
> The keysound mixer schedules samples 0.25s ahead of the device playback clock (`waveOutGetPosition`, measured latency ~0.9ms).
> Even at 1.0x, BGM and keysounds lock together accurately; lower speed only when isolating subtle 10–30ms offsets by ear.

Just **do not judge timing by BGM pitch**. Lowered pitch makes the song sound unfamiliar—focus strictly on **attack transients**.

> 🚫 **Do not place notes by feel while slowed down.**
> Playback speed only changes listening speed, not the chart's time axis. Always snap placements to the grid and use speed **strictly to verify alignment**.

---

## 🔍 Still Off? Diagnose Cause by Symptom

Listening at reduced speed reveals the **shape of the drift**. Different shapes point to different causes.

### 1. Shifted by a **constant amount** from start to finish

The entire song is shifted earlier or later. **This is not a BPM problem.**
Silence/padding at the start of the audio (offset) does not match measure 0.

Adjusting BPM here would fix the start while breaking the end—**do not touch BPM**.

**First measure how far it is shifted.** Use the **"Audio Offset"** slider (-200 to +200ms) and the
**[⚡ Auto-fit Offset]** button on the right panel ([see note below](#-note-audio-offset-applies-only-to-the-editor-screen)).
Auto-fit finds the shift where detected onsets snap best to the 16th-note grid—that value is your audio offset.
If auto-fit or the file's `#BMSEDITER_OFFSET` goes beyond ±200ms, the slider stays at its end while the real value is shown in the number next to it and is kept when you save.

> [!WARNING]
> **Offset applies only to the editor screen.** Saving writes `#BMSEDITER_OFFSET`, **which games do not read.**
> If you place notes aligned to an active offset, they will be off by that exact offset in-game.
> Unless the game itself has an offset setting, align **the audio or chart itself** using one of these two methods:

* **Edit the audio file (recommended)** — In an audio editor, trim or prepend silence so the first beat lands at 0.000s.
  Trim/pad by the measured offset (add silence if positive, trim the front if negative).
  Since the game and editor must share the same audio file, use the trimmed audio and reset editor offset to 0.
* **Absorb into measure 0 length** — Open `.bms` in a text editor and add `#00002:` (measure length multiplier).
  This editor **reads channel 02 and reflects it on the grid**, so reopening shows the shifted grid.
  For example, if a measure is 2s and you need +0.25s, set `#00002:1.125`.
  (Works nicely when measure 0 is empty and the chart starts at measure 1.)

### 2. Accurate at the start, **gradually drifting apart later**

The BPM decimal fraction is slightly wrong—the most common case.
Many songs labeled `150` are actually `149.9812`.

**Read the timestamp on a distant measure line and calculate:**

1. Pick an unmistakable late landmark (e.g., the first kick of measure 32).
2. Play at 0.25x to verify the exact timestamp in seconds (use the measure label near the waveform click).
3. Calculate:

$$\text{BPM} = \frac{240 \times \text{Measure Number}}{\text{Actual Timestamp of That Measure (s)}}$$

Example: If measure 32's kick lands at 51.20s → `240 × 32 ÷ 51.20 = 150.0`.
If it lands at 50.80s → `151.18`.

The `#BPM` box accepts **up to 4 decimal places**. Enter the calculated value directly.
Once entered, the grid flashes green and redraws.

> Further measures give higher accuracy. Measuring at measure 4 magnifies any error 8x.

### 3. Suddenly drifts **starting at a specific point**

Something at that point alters the time axis:

| Cause | Channel | Supported by This Editor? |
|------|------|------------------|
| BPM change (integer) | `#xxx03` | ✅ Supported. Grid, notes, and keysounds all update |
| BPM change (extended, decimals) | `#xxx08` + `#BPMxx` | ✅ Supported |
| Time signature change | `#xxx02` | ✅ Supported |
| **Stop (`#STOP`)** | `#xxx09` + `#STOPxx` | ❌ **Not yet read** |

The first three align automatically if present in the file.
**Only charts containing `#STOP` are an exception**: from the stop onward, the grid is drawn **early by the stop duration**.
(The file is unharmed—saving preserves the original lines untouched; only screen alignment shifts.)

For `#STOP` charts, align and verify sections **before and after each stop separately**.

### 4. Onset markers are missing or way too dense

Onset markers are **estimates from volume deltas**, not musical notation:

* Sections with pads, strings, or heavy reverb → gentle volume curves produce **almost no markers**
* Distorted guitars or noisy sections → **covered in markers**

Do not force alignment in noisy or soft sections; **move to a section with crisp kicks and align there**.
BPM applies globally, so tuning on a clean section works everywhere.

---

## 👀 Helpful Visual Settings

| Setting | Effect |
|------|-----------------|
| **Vertical Zoom** (4–8) | Stretches the time axis so each second spans more pixels |
| **Waveform Horizontal Zoom** (0.25–4) | **Amplitude scale** of the waveform; raise it to spot kicks in quiet tracks |
| **Beat / Measure** | Grid split. Change to `12/4` or `24/4` for tuplet sections |
| **Switch to Horizontal View** | Lays the time axis horizontally like a DAW/audio editor |

> Waveform bar time resolution caps at **80 bars/sec (= 12.5ms)**.
> Increasing vertical zoom beyond that cannot show finer visual detail.
> **That is why, when eyes hit their limit, you drop playback speed and switch to your ears.**

---

## ✅ Practical Checklist

1. Open the folder to load chart and audio together.
2. Enter the song's nominal `#BPM`.
3. Inspect the waveform to see **whether the first kick aligns with measure 0/1**.
   * Uniformly shifted → [Symptom 1](#1-shifted-by-a-constant-amount-from-start-to-finish) (audio offset)
4. **Jump to a late measure (32, 64…)** and check if kicks still sit on measure lines.
   * Drifting apart → [Symptom 2](#2-accurate-at-the-start-gradually-drifting-apart-later) (decimal BPM calculation)
5. Lower playback speed to **0.5x** and verify by ear.
6. If still unsure, drop to **0.25x → 0.1x**.
7. Once locked in, return speed to **1.0x** and play through once to confirm.
8. Begin placing notes.

> Editing BPM **after** placing notes moves all notes along with the grid.
> Positions relative to measures stay intact, but **finishing BPM tuning before charting is safer**.

---

## 📎 Note: Audio Offset Applies Only to the Editor Screen

Added in v0.1.3 (`48d334a`), reverted once (`0aec41c`), and re-added after unifying time-axis rules.

| Element | With Offset Set to +20ms |
|:---|:---|
| Grid lines · notes | **Do not move.** Stay true to the chart's time axis |
| Waveform · onset markers · playback cursor | Shifted **later** by 20ms |
| Keysounds | Follow the shifted audio (audio's `t`s = chart's `t + 0.02`s) |
| Clicking waveform to seek | Clicked spot = where the cursor draws |
| Middle-button dragging on grid | Applies the same offset so cursor lands where clicked (`TimelineControlBase.PositionToAudioRatio`) |
| Saved file | Writes `#BMSEDITER_OFFSET 20` (omitted when 0). **Games do not read this** |

* **[⚡ Auto-fit Offset]** collects onsets above intensity 0.45 **across the entire song** and scans ±half a 16th-note cell in 0.5ms steps against a single-`#BPM` grid from 0s.
  It ignores BPM changes (`#xxx03`/`#xxx08`) and measure lengths (`#xxx02`), so on variable-BPM/meter charts, later onsets pull against a wrong grid and **even the first section's result can be wrong**. Measure manually in the first BPM section for such songs.
* Treat offset safely as a **tool to measure how far the audio is shifted**. To fix alignment for games too, adjust the audio or chart as in Symptom 1 and reset offset to 0.
