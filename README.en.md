[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# rhythm bms editer

A rhythm game chart editor built on **Avalonia UI** that lets you view and edit BMS (Be-Music Source) charts visually. 
It provides OGG background audio waveform loading, grid sync visualization based on onset analysis, and WAV keysound preview.

> [!NOTE]
> **v0.1.8 release**: Full file audit and stronger update resilience — fixed a missing save confirmation when dragging and dropping a folder (lost work), charts opened with `Ctrl+O` now automatically link the audio and video in the same folder (the same audio is not decoded again), **fixed the background music volume also lowering keysounds** (background music now uses per-sample volume), fixed two very close notes being merged into one on save, and limited the keysound path search depth (all **552** unit/smoke tests pass, 100%). → [resolved_issues Q](docs-en/issues/resolved_issues.md#-q-full-file-audit-update-resilience--v018-release-2026-11-25)
>
> Previous v0.1.7: 100-step **Undo / Redo**, PUMP IT UP RISE 5-key (`16, 11~14`) profile, fixed a playback crash after a BPM change, WebView2 clipping (25-2), automatic recovery from `waveOut` errors → [resolved_issues P](docs-en/issues/resolved_issues.md#-p-full-file-audit-update-resilience--v017-release-2026-11-24)

> [!NOTE]
> **v0.1.6 release**: Rebranded as **rhythm bms editer** with a fully redesigned app icon (1024x1024 PNG / 16–256px multi-size ICO). Added separate volume sliders for BGM and keysounds, status badges in the keysound list for missing (⚠️) and guessed paths (🔍), file/folder drag and drop, and remembering the last folder in dialogs; fixed a `#SWITCH`/`#CASE` branch isolation bug; added automatic AppData migration. → [resolved_issues M](docs-en/issues/resolved_issues.md#-m-rhythm-bms-editer-rebranding-app-icon-redesign--full-audit-bug-fixes-2026-11)

> [!NOTE]
> **v0.1.5 release**: An urgent playback and editing safety patch (preventing note corruption when clicking to stop playback P-1, playback not stopping when switching charts S-8, stopping keysound tails on stop S-9, returning to the start when pressing Space at the end of a song P-8, stabilizing render brush thread concurrency), plus 10 fixes found in a full review (a parsing error for measure numbers on a single line, key mismatches under the Turkish culture, the measure range and hide filters in the search window, menu Alt keys, and more). → [resolved_issues J](docs-en/issues/resolved_issues.md#-j-urgent-playback--editing-safety-patch) · [resolved_issues I](docs-en/issues/resolved_issues.md#-i-small-issues-found-and-fixed-in-the-2026-10-01-inspection)

> [!NOTE]
> **v0.1.4 release**: Added profile-based automatic pairing of holds/gates/fairies per game, and rendering of their body on the grid.
> Based on the `#WAV` number or file name, the start and end of a long note are drawn connected on the grid, and pair checks run in real time.
> (※ However, *Muse Dash*, where propagation by order of appearance makes the work extremely difficult, has been excluded from official support.)
> Detailed specifications and verification history → **[🎮 Single game profile table](docs-en/specifications/game_profiles.md)** · **[🔗 Hold pairing specification](docs-en/specifications/hold_pairing_spec.md)**


---

## 🚀 Key Features

1. **BMS chart parsing and loading**
   - Supports files with the `.bms`, `.bme` and `.bml` extensions.
   - **Automatic encoding detection**: checked in the order BOM → UTF-8 (strict) → Shift_JIS (CP932) / Korean Wansung (CP949).
     Because CP932 and CP949 each accept the other's bytes without errors, whether the `#WAV` file names actually exist in the folder is used as the primary evidence.
     The detected encoding is carried through to saving, so the original is not silently converted to UTF-8.
   - Automatically parses chart data that mixes 2-digit and 3-digit keysound placement.

2. **Real-time low-level audio playback**
   - OGG decoding based on `NVorbis` VorbisReader.
   - Controls the Win32 `waveOut` API directly via P/Invoke to reduce resource usage and audio latency, and supports real-time playback/scrubbing.

3. **Fast audio analysis and waveform visualization**
   - Analyzes sample density per second to draw the waveform of the entire background audio.
   - Detects sudden spikes in volume and displays them visually as onset markers (making it easy to align beats and measures).

4. **Flexible custom grid controls**
   - `NoteGridControl` and `OggWaveformControl` share a single base class (`TimelineControlBase`), which optimizes re-rendering and layout processing.
   - Switch between horizontal view and vertical view layouts.
   - Measure proportions adapt to BPM changes, and the view scrolls automatically to follow the playback bar.
   - **`ChartTimeline` handles "measure position ↔ time" conversion in one place.** BPM changes in the middle of a song (`#xxx03`/`#xxx08`) and
     measures that are not 4/4 (`#xxx02`) are calculated on the same basis by the grid, notes, clicks and playback.

5. **Keyboard shortcuts**
   - `Space` play/stop · `Delete` delete selection · `Esc` clear selection · arrow keys move notes
   - `Ctrl+Z` undo · `Ctrl+Y` / `Ctrl+Shift+Z` redo (up to 100 steps)
   - `G` toggle snap to grid · `D` toggle vertical position lock
   - `[` loop start (A) · `]` loop end (B) · `L` toggle A-B loop on/off (see item 16 below)
   - `Ctrl+N` new · `Ctrl+O` open · `Ctrl+S` save · `Ctrl+Shift+S` save as
   - `Ctrl`/`Shift` + drag adds to the existing selection (this also works in edit mode)
   - Menus open with `Alt+F` (File) · `Alt+E` (Edit) · `Alt+P` (Playback) · `Alt+M` (Media).

6. **Multi-channel (polyphonic) keysound mixing playback**
   - When seeking, the "notes to sound now" are found by binary search, so the cost of picking notes stays constant even in dense charts with thousands of notes.
   - **Pre-decoded PCM & real-time mixing**: WAV (8/16/24/32-bit PCM, IEEE Float) and OGG files are pre-decoded in the background to 44100Hz Stereo PCM (`WavDecoder`) and cached in memory.
   - Through a background streaming mixer based on Win32 `waveOut` (`KeySoundPlayer`), chords at the same position and fast consecutive hits are summed smoothly (Saturation Clamping Mix) and sound together without cutting off earlier sounds.

7. **BGA (background video) preview integration**
   - Loads and previews background videos such as MP4/WebM/MOV/AVI/MKV through the `WebView2`-based `VideoPreviewControl`.
   - Synchronizes the chart playback position and the video timeline in real time on play/pause/seek.

8. **Folder-based automatic media loading**
   - When you select a folder, the BMS charts, OGG background music and video files inside it are found by extension and loaded all at once.
   - Files whose name matches the folder name are matched first.

9. **Improved keysound (WAV) path search**
   - If a file is not found at the path relative to the BMS file, a file with the same name is searched for recursively in the same folder (including subfolders) and matched automatically.
   - Keysounds load without loss even when the chart author moved the WAV files into another subfolder.
   - If `#WAV` says `.wav` but only an `.ogg` with the same name exists, that file is used (LR2/beatoraja convention). Keysounds found this way are marked with 🔍, and the original name is kept when saving.
   - Subfolder search goes only up to 4 levels deep (`MediaIndexMaxDepth = 4`).

10. **BMS saving**
   - Serializes the edited `Chart` (header/WAV table/notes) to the `.bms` text format and saves it.
   - Note positions per measure and lane are calculated with least-common-multiple subdivision to produce data lines that can be restored identically to the original.
   - The first save shows a save dialog; after that, you can save immediately to the same path ("저장", Save) or save under another name.
   - **Atomic save**: the file is replaced only after it has been fully written to a temporary file in the same folder. Even if writing fails, the original stays intact, and the previous content is left as `.bak`.
   - **Save history**: since there is only one `.bak`, the file just before it is overwritten is also kept separately, up to the 10 most recent copies (see item 15 below).
   - **Branch preservation for conditional blocks (`#RANDOM`/`#IF`/`#SWITCH`)**: the branch identifier (`BranchId`) and the original line order (`Order`) are tracked so that notes are saved separately per branch.
     Lines outside blocks are written first in measure order, then lines inside blocks and control lines (including headers inside blocks such as `#WAV`, `#BMP`, and `#BPM`) are written after them in their original order.
     → [known_issues](docs-en/issues/known_issues.md#-findings-from-the-2026-09-22-inspection-needs-confirmation)

11. **Note search/delete/replace**
   - A conditional search window opened with the 🧰 button on the toolbar. It is modeless, so you can see the results directly on the grid.
   - Conditions: target notes (selected/unselected · normal/long · hidden/visible), measure range, keysound number range (base-36 `01`–`ZZ`), and column (lane) selection.
   - You can **select / delete** all matching notes at once, or **batch change the keysound number**.
   - Before deleting or changing numbers, if there are 20 or more targets, the count is shown and you are asked first (you can undo with `Ctrl+Z` afterwards).

12. **Real-time note statistics (📊) and control panel (🎛️)**
   - **📊** on the toolbar is a **view-only** statistics window. Use it when you only want to check the numbers.
   - **🎛️** on the toolbar inherits the same counts and is a **toolbox that carries you through to making changes**. Both are modeless, so the counts update immediately while you edit.
   - Lanes and keysounds with a count of 0 are left out of the list, and only the numbers that notes actually point to are counted. (Both windows use the same counts, so the numbers never diverge.)
   - **Batch select and focus by lane/keysound**: pick a row and press [레인 노트 선택] (Select lane notes) or [키음 노트 선택] (Select keysound notes) (or double-click the row) to select those notes on the grid at once; if the notes are off screen, the view **scrolls to them**.
   - **Keysound preview**: picking a row plays it right away (with the [고르면 미리듣기] (Preview on select) checkbox), and you can listen again with [미리듣기 ▶] (Preview ▶).
   - **Batch number replace · batch delete**: changes or removes the keysound number of every note that uses the chosen number at once. To prevent mistakes, **deletion asks for confirmation first** (undo with `Ctrl+Z` is supported), and after a replace the row with the new number stays selected so you can continue working right away.
   - Even when the counts are recalculated after an edit, the row you had picked is reselected by its number, so the selection is not lost.

13. **Playback speed control (0.1x – 1.0x) and keysounds off/on**
   - The **playback speed** slider in the right panel lets you slow the background music down. Use it to catch by ear
     offsets of 10–30ms that cannot be distinguished from the waveform alone. Lowering the speed stretches the absolute length of the offset accordingly.
   - Because it slows down by **lowering the sample rate of the playback device**, the background music also drops in pitch.
     Keysounds (`#WAV`) go out through a separate mixer, so they play at **their original speed and original pitch**.
   - With the **🔊 키음 소리 켜짐 (Keysounds on) / 🔇 끄기 (Off)** toggle, you can listen with only the BGM left.
   - The step-by-step procedure is in the [beat sync workflow guide](docs-en/guides/beat_sync_workflow.md).
   - **Audio offset (-200 – +200ms) and ⚡ automatic offset fitting**: shifts only the waveform, onsets and playback cursor, and leaves the grid and notes as they are. It automatically finds the value at which the onsets fit the 16th-note grid best.
     When saved, it is kept as `#BMSEDITER_OFFSET`, but **games do not read this header**, so to align the game as well, trim the audio.
   - **Precise keysound scheduling**: the keysound mixer schedules samples 0.25 seconds ahead, at sample accuracy, based on the device's playback position (`waveOutGetPosition`) (measured latency about 0.9ms).

14. **Profile-based automatic pairing of holds/gates/fairies per game and body rendering (v0.1.4)**
   - According to per-game rules (JSON profiles), the start and end of long notes and gates/arcs are detected automatically from the slot keysound value (`KeyValue`) or a file name keyword (`FileNameKeyword`).
   - A semi-transparent **body and connecting line** joining two notes is rendered on the grid (`NoteGridControl`) so the start and end can be identified at a glance.
   - A non-destructive derived link design (`HoldLink`) that never modifies the chart's original notes guarantees the integrity of saved files.
   - Switch profiles instantly with the `#BMSEDITER_PROFILE <id>` header in the chart or the dropdown on the main screen.
   - Each profile shows its verification status (✅ confirmed in play · 🔶 confirmed in code · ⚠️ assumed), and an orange warning appears when the rules are assumed. Pair mismatches are checked on every edit and shown in a list and on the grid (orange dotted lines).

15. **🛟 Safeguards: autosave · crash recovery · save history · error log**
   - If there are unsaved changes, the editor **autosaves every 2 minutes**. If the app crashes, the next time you start it you are asked about **"작업 복구" (Recover work)**, and the last autosave is restored as an "저장 안 됨 (`*`)" (unsaved) document at the original file's location. The original file only changes when you press [저장] (Save).
   - Even when an unexpected error occurs, the app does not shut down. It makes an emergency save on the spot and then asks [계속 작업] (Continue working) / [끄기] (Quit).
   - Every time you press [저장] (Save), the file just before it is overwritten is kept as **save history** (the 10 most recent copies per document).
   - All files are in the `rhythm bms editer` folder (`recovery` · `logs`) under `%LocalAppData%`, and can be opened directly from **File menu → [자동 저장·오류 기록 폴더 열기] (Open autosave & error log folder)**. Snapshots record paths relative to the original song folder, so if you copy one into the song folder it opens as is.
   - Detailed behavior: [resolved_issues G. Safeguards](docs-en/issues/resolved_issues.md#-g-safeguards) · Limitations: [known_issues 🛟 Limits of the safeguards](docs-en/issues/known_issues.md#-limits-of-the-safeguards)

16. **🔁 A-B loop playback**
   - Removes the back-and-forth of scrubbing back every time you review a few measures. When playback reaches the loop end (B), it returns to the start (A) and keeps playing without stopping.
   - **How to set it**: at the playback cursor, press `[` to set the start and `]` to set the end (if snap to grid is on, they snap to the nearest grid cell). Once both are set, looping turns on by itself.
     If you press `L` without a loop range, it loops the measures spanned by the selected notes if notes are selected, or otherwise the single measure where the cursor is.
   - The same commands are in the **🔁 A-B loop** section of the right panel and in the **Playback menu**, and the range (`#001 +1/2 ~ #002 +3/4 (2.24초)` (초 = seconds)) is shown in the panel and the status bar.
   - The loop is drawn on the waveform and grid as an orange band with boundary lines (a faint gray dotted line when turned off). The loop is stored as **measure positions**, so it points to the same measures even if you change the BPM or the audio offset.
   - If you play with the loop on while the cursor is outside the loop, playback starts from the start (A). Playback started by clicking after the loop is not pulled back.
   - The loop is not saved to the chart file. It is cleared when you open a new document.

---

## 🛠 Build & Run

### Requirements
- **.NET 10.0 SDK** or later
- Windows OS (the audio playback engine uses Win32 P/Invoke APIs)

### Build command
Run the command below from the project root folder.

```powershell
dotnet build "bms editer/bms editer.csproj"
```

### Run command
```powershell
dotnet run --project "bms editer/bms editer.csproj"
```

### Publish command
Creates a self-contained single executable that comes out as just `publish/win-x64/bms editer.exe`.
It does not need the .NET runtime, so copying this exe alone is enough to run it.

```powershell
dotnet publish "bms editer/bms editer.csproj" -p:PublishProfile=win-x64
```

The publish settings (`RuntimeIdentifier`, `SelfContained`, `PublishSingleFile`,
`IncludeNativeLibrariesForSelfExtract`) are in `bms editer/Properties/PublishProfiles/win-x64.pubxml`.
Do not add the flags directly on the command line — in particular, if you leave out
`IncludeNativeLibrariesForSelfExtract`, you get not a single exe but
4 native DLLs and a `runtimes` folder scattered alongside it.

> Removing PDB/XML files from the published output is handled by the `ExcludeSymbolsFromPublish` target in the csproj.
> The PDBs in `bin/` remain as they are, so symbol analysis of crash stacks is not affected.

---

## 📂 Project Structure
- **`Profiles`**: JSON definition files for each game's lanes and hold/gate/fairy pairing rules (`startrail`, `stargazer`, `gunvolt`, `deflate`, `pump_it_up_rise`, `unbeatable`, `muse_dash`).
- **`Models`**: Chart and profile data models such as `BmsChart`, `BmsNote`, `LaneDefinition`, `GameProfile` and `HoldModels`.
- **`ViewModels`**: Main window state management and action flow control based on the MVVM architecture (split into files such as `MainWindowViewModel.Holds.cs` and `MainWindowViewModel.UndoRedo.cs`).
- **`Services`**:
  - `BmsParser`: Analyzer for BMS chart data files.
  - `BmsWriter`: Save engine that serializes `Chart` data to the `.bms` text format.
  - `SafeFileWriter`: Atomic save that replaces the file only after it has been fully written to a temporary file.
  - `DocumentSnapshotStore` · `ErrorLog`: Autosaves, save history, crash detection and error logging (under `%LocalAppData%\rhythm bms editer`).
  - `ChartTimeline`: Measure position ↔ time conversion. BPM changes and measure lengths are handled only here.
  - `WavDecoder`: Decodes WAV/OGG files uniformly to 44100Hz 16-bit Stereo PCM.
  - `KeySoundPlayer`: Real-time multi-channel (polyphonic) keysound mixer player based on Win32 `waveOut`.
  - `WinMmNative`: Native bridge to Win32 `winmm.dll` shared by `KeySoundPlayer` and `OggAudioPlayer`.
  - `WavKey`: Rules for parsing, formatting and determining the digit count of keysound numbers (base-36). The view models all look only at this one place.
  - `OggDecoder`: Where OGG is decoded to PCM16 just once. Playback and the waveform share the result.
  - `OggAudioPlayer`: Low-level PCM background music playback engine based on `winmm.dll`.
  - `OggPeakLoader`: Downsampled peak and onset calculator.
  - **`Holds`**: `GameProfileCatalog` (profile catalog), `HoldPairingEngine` (pairing engine), `HoldPolicies` (matching policies), `HoldRoleClassifier` (role classifier based on keysound/file name).
- **`Views/Controls` & `Views`**:
  - `TimelineControlBase`: Base class that holds common timeline control parameters and the `PlaybackCursorLayer`.
  - `NoteGridControl` (`NoteGridControl.cs`, `NoteGridControl.Indexing.cs`, `NoteGridControl.Input.cs`, `NoteGridControl.Rendering.cs`): Chart grid; renderer, indexing and input for short notes and hold bodies.
  - `OggWaveformControl`: Renderer for the background waveform and onset guide lines.
  - `VideoPreviewControl`: WebView2-based BGA video sync preview control.
  - `ToolWindowInputHelper`: Helper for shortcuts and input focus decisions shared by the main window and auxiliary windows.

---

## 📖 Documents

An overview and table of contents of all documents can be found in **[docs-en/README.md](docs-en/README.md)**.

| Category | Document | Contents |
|------|------|------|
| **Index** | [README.md](docs-en/README.md) | Index of all documents and directory guide. |
| **Workflow guide** | [beat_sync_workflow.md](docs-en/guides/beat_sync_workflow.md) | **The procedure for syncing beats using the waveform, BPM and playback speed.** When the offset cannot be seen from the waveform alone, lower the speed and check by ear. |
| **Modding guide** | [sixtar_gate_startrail.md](docs-en/guides/sixtar_gate_startrail.md) | Custom chart/keysound injection guide for Sixtar Gate: STARTRAIL (Mono). |
| **Modding guide** | [sixtar_gate_stargazer.md](docs-en/guides/sixtar_gate_stargazer.md) | Metadata and chart injection guide for Sixtar Gate: STARGAZER (Il2Cpp). |
| **Modding guide** | [muse_dash.md](docs-en/guides/muse_dash.md) | Custom chart mapping and permanent preservation (Archive) guide for Muse Dash (Il2Cpp). |
| **Modding guide** | [gunvolt_records_cychronicle.md](docs-en/guides/gunvolt_records_cychronicle.md) | 6-lane chart and flick/fairy guide for GUNVOLT RECORDS Cychronicle (Mono). |
| **Modding guide** | [deflate.md](docs-en/guides/deflate.md) | Guide to DEFLATE charts with 4 play lanes + a drop lane, and to writing holds based on `#WAV` file name keywords. |
| **Modding guide** | [pump_it_up_rise.md](docs-en/guides/pump_it_up_rise.md) | Guide to PUMP IT UP RISE (Il2Cpp) 5-key (`16, 11~14`) charts and to writing holds based on file name keywords. |
| **Code reference** | [code_explanation.md](docs-en/architecture/code_explanation.md) | Detailed description of each source file's role, structure and components. |
| **Quality/issues** | [known_issues.md](docs-en/issues/known_issues.md) | **What remains.** Tasks still left (placing holds by dragging, etc.) and a checklist for verification in the real games. |
| **Quality/issues** | [resolved_issues.md](docs-en/issues/resolved_issues.md) | **What has been solved.** How solved tasks such as conditional blocks, keysound mixing playback, the 🎛️ control panel and the 🛟 safeguards were handled, and a per-commit record of fixes. |
| **Quality/issues** | [authoring_time.md](docs-en/issues/authoring_time.md) | ⚠️ **Authoring time warning.** Charts can be made, but it takes a long time (Muse Dash, 340 notes = about 4 hours). Measured records, cause analysis, and **improvement candidates we are looking for**. |
| **Specifications** | [grid_specification.md](docs-en/specifications/grid_specification.md) | Grid subdivision rules within a measure and basic behavior specification. |
| **Specifications** | [hold_pairing_spec.md](docs-en/specifications/hold_pairing_spec.md) | 🔗 **Hold pairing.** 4 detection methods × 5 pairing policies, the pair checker, and body display. The non-destructive design that never touches `Chart.Notes`, implementation status and acceptance criteria. |
| **Specifications** | [game_profiles.md](docs-en/specifications/game_profiles.md) | 🎮 **Single table of per-game values.** Lanes, key widths, detection methods, pairing policies, verification status, and results of comparison against real game charts. When adding a game, this is the one place to change. |
| **Principles** | [bpm_sync_principles.md](docs-en/architecture/bpm_sync_principles.md) | How the grid and waveform stay in sync with BPM changes. |
| **Principles** | [video_ogg_principles.md](docs-en/architecture/video_ogg_principles.md) | How video and OGG are linked. |
