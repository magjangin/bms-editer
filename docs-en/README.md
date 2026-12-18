[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> This is a translation of the Korean document.

# 📚 BMS Editer Documentation Index

Official documentation hub covering the BMS Editer project's design architecture, technical implementation principles, per-game modding guides, feature specifications, and issue trackers.

---

## 📁 Folder Structure

```
docs/
├── README.md                          # [Current file] Master documentation index and navigation guide
├── architecture/                      # Architecture and core engine implementation principles
│   ├── code_explanation.md            # Detailed source code structure and per-class/module reference
│   ├── bpm_sync_principles.md         # BPM change (#xxx03/#xxx08) and time signature (#xxx02) sync principles
│   ├── video_ogg_principles.md        # Low-level audio/video integration and onset detection principles
│   └── performance_measurements.md    # ⏱️ Before/after benchmark logs and measurement rules (tiered compilation notes)
├── guides/                            # 🎮 Workflow guides and per-game modding/chart-injection guides
│   ├── beat_sync_workflow.md          # Beat-syncing workflow using waveform, BPM, and playback speed
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) custom chart/keysound injection guide
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) metadata/chart injection guide
│   ├── muse_dash.md                   # [Unsupported] Muse Dash (Il2Cpp) custom chart guide (excluded due to authoring difficulty; archived)
│   ├── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6-lane chart & flick/fairy guide
│   ├── deflate.md                     # DEFLATE 4-lane (+drop) chart & filename-based hold authoring guide
│   └── pump_it_up_rise.md             # PUMP IT UP RISE (Il2Cpp) 5-key chart & filename-based hold authoring guide
├── specifications/                    # Specifications and standards
│   ├── grid_specification.md          # Measure grid subdivision rules and core behavior specification
│   ├── hold_pairing_spec.md           # 🔗 Hold pairing — 4 detection methods, 5 pairing policies, linter, rendering spec (game-agnostic)
│   └── game_profiles.md               # 🎮 Single per-game values table — lanes, key width, detection strategy, verification status
├── handover/                          # 🤝 Agent/human handover (AGENTS.md routing targets; Korean originals in docs/handover/)
│   ├── architecture-and-rationale.md  # Tech stack and design rationale
│   ├── dead-ends.md                   # Tried-and-discarded approaches
│   ├── games-bms-and-release.md       # Supported games, BMS formulas, build/CI/release procedures
│   └── update-resilience.md           # Update resilience, release safeguards, runtime resilience table
└── issues/                            # Quality assurance and issue tracking
    ├── known_issues.md                # Remaining tasks, inspection items needing confirmation, manual verification checklist
    ├── resolved_issues.md             # Resolved tasks, fix methods, and per-commit fix log
    └── authoring_time.md              # ⏱️ Chart authoring time warning, benchmark logs, and improvement candidates
```

---

## 📑 Document Summaries

### 1. System Architecture & Principles (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.md)**: Detailed code guide explaining the responsibilities of every source file in Models, Services, ViewModels, and Views/Controls along with architectural data flow.
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.md)**: Mathematical principles for unifying measure-position ↔ absolute-time conversion via `ChartTimeline` and precisely syncing grids, waveforms, and playback heads across time signature changes and variable BPM.
* **[video_ogg_principles.md](architecture/video_ogg_principles.md)**: Explains low-level Win32 `waveOut` audio streaming, `NVorbis` background decoding, energy-delta audio onset detection, and real-time `WebView2` video timeline locking.
* **[performance_measurements.md](architecture/performance_measurements.md)**: Before/after benchmark table (mixer, playback sorting, hold pairing, chart loading, waveform peaks) and measurement methodology disabling tiered compilation and taking best-of-N against old code. Also records reverted changes that proved slower.

### 2. Workflow & Per-Game Modding Guides (`guides/`)
* **[beat_sync_workflow.md](guides/beat_sync_workflow.md)**: Workflow guide for aligning the grid onto a fixed waveform. Covers **lowering playback speed (0.1x–1.0x) to verify by ear when the waveform alone cannot reveal offsets**, audio offset and ⚡ auto-fit (editor-only), and diagnosing causes by symptom (audio offset / fractional BPM / BPM & meter changes & `#STOP` / onset reliability).
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.md)**: Guide for mapping BMS Editer lanes to Solar (4K) / Lunar (5K+Gate) modes and injecting long notes (`02`/`03`) and gate open/close (`04`/`05`) in Unity Mono-based *Sixtar Gate: STARTRAIL* (`sxtg2`).
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.md)**: Guide for 4-way rotating lanes (`16, 12, 13, 11`), `#WAV` filename-based long-note detection, and lossless fractional `Area/BeatInfo` injection in Il2Cpp-based *Sixtar Gate: STARGAZER*.
* **[muse_dash.md](guides/muse_dash.md)**: **[Unsupported]** Muse Dash 2-lane mapping and modding archive guide. Excluded from official support due to extreme authoring difficulty caused by its 6-digit UID scheme and order-of-appearance cascade (kept for archival reference).
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.md)**: Guide for left/right 6-lane mapping (`16, 11, 12` vs `14, 15, 18`), 8-way flicks (`03~0A`), and fairy arcs (`11~18`, `1A/1B`) in Unity Mono-based *GUNVOLT RECORDS Cychronicle* (`GRC2`).
* **[deflate.md](guides/deflate.md)**: Guide for *DEFLATE*'s 4 play lanes (`16, 11, 12, 13`) + drop lane (`14`), shared physical lanes across `DrumMode` (HiHat/KickSnare), **`#WAV` filename keyword hold detection** (substring match · tail-first · nearest tail), and 3,840-tick-per-measure timing.
* **[pump_it_up_rise.md](guides/pump_it_up_rise.md)**: Guide for *PUMP IT UP RISE* (`PIURiseCustom`) 5-key (`16, 11~14` → `↙↖◎↗↘`) mapping, automatic 2/3-digit keysound switching, `#WAV` filename keyword (head-first) + `ReplacePending` hold pairing, and the `hwa/` folder layout.

### 3. Specifications & Behavior (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.md)**: Defines default 16-subdivision (16th-note snap) grid rendering rules per measure, zoom scaling, and beat-line classification logic.
* **[hold_pairing_spec.md](specifications/hold_pairing_spec.md)**: 🔗 **Hold pairing specification.** Pairs hold heads and tails by reading the "role" carried by keysounds, draws connecting bodies on the grid, and flags mismatches while editing. Reads roles from **4 sources** (slot code value · filename keyword · filename base · filename UID) and pairs with **5 policies**. Core decision: **"the game consumes, the editor preserves"** — a derived link table that never touches `Chart.Notes`, keeping save round-trips safe. **No game names appear in this doc.**
* **[game_profiles.md](specifications/game_profiles.md)**: 🎮 **Single per-game values table.** Centralizes lanes, key widths, detection methods, pairing policies, verification status (✅ Playtested / 🔶 Source / ⚠️ Assumed), and real game chart comparison results. Profile JSONs are the source of truth; this table mirrors them. Adding a game = one row here + one JSON + one guide.

### 4. Issues & Quality Management (`issues/`)
* **[known_issues.md](issues/known_issues.md)**: Collects **only what remains**. Includes unit/smoke test counts, remaining tasks (dragging to place holds, etc.), and the manual verification checklist.
* **[resolved_issues.md](issues/resolved_issues.md)**: Archive of **resolved tasks** moved from `known_issues`. Documents key solved milestones (conditional blocks, keysound mixing playback, 🎛️ control panel, 🛟 safeguards, frame-drop/playback bottlenecks L, rebranding M, full audit/bottlenecks N, refactoring & Undo/Redo O, v0.1.7 update resilience P, v0.1.8 lost-work/volume separation Q) and per-commit fix history.
* **[authoring_time.md](issues/authoring_time.md)**: ⏱️ **Authoring time analysis and improvement tasks.** Measured timings (Muse Dash 340 notes ≈ 4 hours), bottleneck analysis, profile-based hold auto-pairing/body rendering added in v0.1.4 to cut verification time, and upcoming improvements. Authoring time since v0.1.4 has not been re-measured yet.
