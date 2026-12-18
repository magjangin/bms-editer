[한국어](../../docs/architecture/performance_measurements.md) · [English](../../docs-en/architecture/performance_measurements.md) · [日本語](../../docs-ja/architecture/performance_measurements.md) · [简体中文](../../docs-zh-CN/architecture/performance_measurements.md)

> This is a translation of the Korean document.

# ⏱️ Performance Measurements

Measured records verifying whether changes labeled "faster" actually improved speed. One unmeasured optimization (v0.2.25 playback note sorting)
turned out to be **slower** than the original when measured, and an "optimization" to the waveform peak loop ran three times slower and was discarded ([dead-ends.md](../../docs/handover/dead-ends.md)).
Measure any new optimization before and after using the procedure below, and append the results to this table.

---

## 1. Measurement Methodology

* **Compare optimized code against optimized code.** Because .NET tiered compilation (Tier0 → OSR → Tier1) causes the first few dozen calls to fluctuate 2–3x even for identical code,
  run with `DOTNET_TieredCompilation=0` or warm up with 30+ iterations before timing.
* **Use the minimum (best-of-N).** Averages are skewed by background OS activity. Run the same benchmark at least twice to verify the ranking does not flip.
* **Verify identical results first.** Pull the old code via `git show <commit>:<file>`, rename it inside the test project, `Assert` that outputs
  (pairs, diagnostics, samples) match identically on the same input, and only then measure timing. Do not commit temporary benchmark files.
* Build the harness as a single xUnit test (printing via `ITestOutputHelper`) and run
  `dotnet test -c Release --filter "FullyQualifiedName~<Name>" --logger "console;verbosity=detailed"`.

## 2. Measured Results (2026-12-12, local Windows 11 / SSD, Release)

| Version | Target | Input | Before | After | Verdict |
|---|---|---|---|---|---|
| v0.2.24 | `KeySoundPlayer.MixVoice` integer summation at 100% volume | 3,528 samples × 20,000 calls | 51–64ms | 42ms | Kept |
| v0.2.25 | `SortByTimeStable` (tuple + `Comparison` delegate) | 20,000 notes | `OrderBy` 1.80ms | 2.08ms | **Slower → replaced in v0.2.41** |
| v0.2.41 | `SortByTimeStable` (`Array.Sort(double[], int[])` + tie-preserving pass) | 20,000 notes | `OrderBy` 1.9ms | 1.4ms | Kept (identical to `OrderBy`, locked by test) |
| v0.2.26·27 | `HoldPairingEngine`·`HoldPolicies` LINQ removal | Synthetic DEFLATE: 20k notes · 10k pairs | 4.6ms | 3.3ms | Kept (verified identical output) |
| v0.2.26·27 | Same change | Real Muse Dash charts (572 & 946 notes) | 0.23–0.32ms | 0.23–0.31ms | No difference (real charts are already tiny) |
| v0.2.39 | Single directory listing for keysound existence checks | Opening 1,728-keysound chart | ~20ms | ~20ms | Within noise on SSD; cuts ~5,000 FS calls → 1 for HDD/network drives |
| v0.2.43 | Populate `BmsWavItem.IsMissing` from parser result (drop per-item `File.Exists`) | Opening 1,728- & 946-keysound charts | 21–25ms | 13.5–16.5ms | Kept (`IsMissing` identical, locked by test) |
| v0.2.40 | Integer max for waveform peaks | 5-min stereo, 13M frames | ~50ms | 128–159ms | **Discarded** (kept original, added bit-exact regression test) |
| v0.2.40 | Waveform peaks `* (1f / 32768f)` | Same | 50–55ms | 58ms | No improvement, discarded |

## 3. Not Yet Measured

* v0.2.34 OGG keysound 44.1kHz lossless path (`WavDecoder.FromOggPcm`): structurally cannot be slower since it removes float array allocation and two conversions per sample, but unbenchmarked.
* Physical device `VAD\Process_Loopback` measurements for rounds that changed audio output paths (v0.2.24, v0.2.34) ([AGENTS.md](../../AGENTS.md) Rule 3).
