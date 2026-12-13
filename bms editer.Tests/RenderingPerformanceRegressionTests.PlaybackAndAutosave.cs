using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

public sealed partial class RenderingPerformanceRegressionTests
{
    [Theory]
    [InlineData(10)]
    [InlineData(44100)]
    [InlineData(44101)]
    public void 피크_버킷은_프레임_절대_위치로_잡힌다(int frames)
    {
        var pcm = new byte[frames * 4];
        var impulseFrame = frames * 3 / 5;
        pcm[impulseFrame * 4] = 0xFF;
        pcm[(impulseFrame * 4) + 1] = 0x7F;

        var data = new OggAudioData(pcm, 44100, 2, frames / 44100.0);
        var waveform = OggPeakLoader.Load(data);

        var expected = (int)Math.Min(waveform.Peaks.Length - 1, (long)impulseFrame * waveform.Peaks.Length / frames);
        Assert.True(waveform.Peaks[expected] > 0);

        for (var i = 0; i < waveform.Peaks.Length; i++)
        {
            if (i != expected)
                Assert.Equal(0f, waveform.Peaks[i]);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    public void 파형_피크는_예전_채널별_float_계산과_비트까지_같다(int channels)
    {
        // 피크 결과를 예전 루프(채널마다 Math.Abs(s / 32768f) 의 최댓값)와 비트까지 같게 고정한다.
        // 정수 최댓값·역수 곱셈으로 "빠르게" 바꾸는 시도는 실측에서 더 느렸다(docs/handover/dead-ends.md).
        // 다시 손댈 때 결과가 1비트라도 달라지면 여기서 걸린다.
        var random = new Random(1234 + channels);
        var frames = 44100 + 37;
        var samples = new short[frames * channels];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = (short)random.Next(short.MinValue, short.MaxValue + 1);
        samples[5] = short.MinValue;
        samples[^1] = short.MaxValue;

        foreach (var sample in samples)
        {
            var oldValue = Math.Abs(sample / 32768f);
            var magnitude = sample < 0 ? -(int)sample : sample;
            Assert.Equal(oldValue, magnitude / 32768f);
        }

        var pcm = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
        var waveform = OggPeakLoader.Load(new OggAudioData(pcm, 44100, channels, frames / 44100.0));

        // 참조: 예전 루프를 그대로 옮긴 것.
        var peakCount = waveform.Peaks.Length;
        var expected = new float[peakCount];
        var sums = new double[peakCount];
        var maxima = new float[peakCount];
        var counts = new int[peakCount];
        for (long frame = 0; frame < frames; frame++)
        {
            var bucket = (int)Math.Min(peakCount - 1, frame * peakCount / frames);
            var value = 0f;
            for (var c = 0; c < channels; c++)
                value = Math.Max(value, Math.Abs(samples[(frame * channels) + c] / 32768f));
            sums[bucket] += (double)value * value;
            maxima[bucket] = Math.Max(maxima[bucket], value);
            counts[bucket]++;
        }

        for (var i = 0; i < peakCount; i++)
        {
            if (counts[i] == 0)
                continue;
            var rms = (float)Math.Sqrt(sums[i] / counts[i]);
            expected[i] = MathF.Min(1f, (rms * 0.75f) + (maxima[i] * 0.30f));
        }

        Assert.Equal(expected, waveform.Peaks);
    }

    [Fact]
    public void 일괄_삭제는_지정한_노트만_지우고_선택에서도_뺀다()
    {
        using var vm = new MainWindowViewModel();
        var notes = Enumerable.Range(0, 2000)
            .Select(i => new BmsNote { LaneId = "11", Measure = i % 32, Position = i / 2000.0, WavKey = "01" })
            .ToList();
        vm.Chart.Notes.AddRange(notes);

        var doomed = notes.Where((_, i) => i % 2 == 0).ToList();
        var outsider = new BmsNote { LaneId = "11", WavKey = "01" };
        vm.SetNoteSelection(notes.Take(4));

        var removed = vm.DeleteNotes(doomed.Append(outsider).ToList());

        Assert.Equal(doomed.Count, removed);
        Assert.Equal(notes.Where((_, i) => i % 2 != 0), vm.Chart.Notes);
        Assert.Equal(new[] { notes[1], notes[3] }, vm.SelectedNotes.OrderBy(notes.IndexOf));
    }

    // 실제 창 + 실제 오디오 장치. 커서가 장치 시계를 따라가고 곡 끝에서 스스로 멈춰야 한다.
    //
    // DispatcherTimer 는 진짜 메인 루프에서만 돈다. 그래서 RunJobs 로 돌리지 않고 await 로 양보한다.
    [Fact]
    public Task 실제_창에서_재생하면_커서가_나아가고_곡_끝에서_멈춘다() => HeadlessUnitTestSession
        .GetOrStartForAssembly(typeof(HoldTestSupport).Assembly)
        .Dispatch(PlayThroughRealWindowAsync, CancellationToken.None);

    private static async Task<bool> PlayThroughRealWindowAsync()
    {
        const double seconds = 1.0;
        const int sampleRate = 8000;
        var audio = new OggAudioData(new byte[(int)(seconds * sampleRate) * 4], sampleRate, 2, seconds);

        var window = new MainWindow();
        var vm = (MainWindowViewModel)window.DataContext!;
        vm.DecodeOgg = _ => audio;
        window.Show();

        Assert.Equal(OggLoadResult.Loaded, await vm.LoadOggAsync("dummy.ogg"));

        vm.TogglePlaybackCommand.Execute(null);
        Assert.True(vm.IsPlaying, vm.LastErrorMessage);

        await WaitUntilAsync(() => vm.PlaybackPositionSeconds > 0.2, TimeSpan.FromSeconds(3));
        Assert.True(vm.PlaybackPositionSeconds > 0.2, $"커서가 나아가지 않았습니다: {vm.PlaybackPositionSeconds}");
        Assert.True(vm.IsPlaying);

        await WaitUntilAsync(() => !vm.IsPlaying, TimeSpan.FromSeconds(5));
        Assert.False(vm.IsPlaying);
        Assert.Equal(seconds, vm.PlaybackPositionSeconds, 3);

        window.Close();
        return true;
    }

    // 음원(0.5초)이 끝난 뒤에 노트가 있는 차트. 장치 시계는 음원 끝에서 멈추므로 벽시계로 이어 가야 한다.
    [Fact]
    public Task 음원이_끝난_뒤의_노트까지_재생하고_스스로_멈춘다() => HeadlessUnitTestSession
        .GetOrStartForAssembly(typeof(HoldTestSupport).Assembly)
        .Dispatch(PlayPastAudioEndAsync, CancellationToken.None);

    private static async Task<bool> PlayPastAudioEndAsync()
    {
        const double seconds = 0.5;
        const int sampleRate = 8000;
        var audio = new OggAudioData(new byte[(int)(seconds * sampleRate) * 4], sampleRate, 2, seconds);

        var window = new MainWindow();
        var vm = (MainWindowViewModel)window.DataContext!;
        vm.DecodeOgg = _ => audio;
        vm.Bpm = 240;

        // 240 BPM 한 마디 = 1초. 노트는 1.25초.
        vm.SelectedWavItem = new BmsWavItem { Key = "01" };
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.25));
        window.Show();

        Assert.Equal(OggLoadResult.Loaded, await vm.LoadOggAsync("dummy.ogg"));

        var clock = System.Diagnostics.Stopwatch.StartNew();
        vm.TogglePlaybackCommand.Execute(null);
        Assert.True(vm.IsPlaying, vm.LastErrorMessage);

        // 뒷부분에서 멈췄다 이어 틀면 처음이 아니라 그 자리에서 이어진다.
        await WaitUntilAsync(() => vm.PlaybackPositionSeconds > 0.8, TimeSpan.FromSeconds(3));
        vm.TogglePlaybackCommand.Execute(null);
        Assert.False(vm.IsPlaying);
        Assert.InRange(vm.PlaybackPositionSeconds, 0.8, 1.25);
        vm.TogglePlaybackCommand.Execute(null);
        Assert.InRange(vm.PlaybackPositionSeconds, 0.8, 1.25);

        await WaitUntilAsync(() => !vm.IsPlaying, TimeSpan.FromSeconds(5));
        Assert.False(vm.IsPlaying);
        Assert.InRange(vm.PlaybackPositionSeconds, 1.25, 1.31);
        Assert.InRange(clock.Elapsed.TotalSeconds, 1.1, 4.0);

        vm.MarkClean();
        window.Close();
        return true;
    }

    private static async Task WaitUntilAsync(Func<bool> done, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!done() && DateTime.UtcNow < deadline)
            await Task.Delay(10);
    }

    private static string NewTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "bms-editer-tests", Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public async Task 백그라운드_자동_저장은_스냅숏과_세션을_남긴다()
    {
        var directory = NewTempDirectory();
        var store = new DocumentSnapshotStore(directory, "session-a", _ => false);

        using var vm = new MainWindowViewModel { Snapshots = store };
        store.BeginSession();

        vm.Title = "자동 저장";
        var snapshot = await vm.AutoSaveInBackgroundAsync();

        Assert.NotNull(snapshot);
        Assert.Contains("자동 저장", File.ReadAllText(snapshot!.SnapshotPath));

        var other = new DocumentSnapshotStore(directory, "session-b", _ => false);
        var abandoned = Assert.Single(other.FindAbandonedSessions());
        Assert.Equal(snapshot.SnapshotPath, abandoned.Snapshot.SnapshotPath);

        // 그 뒤로 바뀐 게 없으면 또 쓰지 않는다.
        var again = await vm.AutoSaveInBackgroundAsync();
        Assert.Equal(snapshot.SnapshotPath, again!.SnapshotPath);
        Assert.Single(store.ListSnapshots(null, SnapshotKind.Auto));
    }

    [Fact]
    public async Task 고친_것이_없으면_백그라운드_자동_저장은_아무것도_쓰지_않는다()
    {
        var directory = NewTempDirectory();
        using var vm = new MainWindowViewModel { Snapshots = new DocumentSnapshotStore(directory, "s", _ => false) };

        Assert.Null(await vm.AutoSaveInBackgroundAsync());
        Assert.False(Directory.Exists(Path.Combine(directory, "snapshots")));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void 사용자_색상_힌트_레인의_노트가_가로세로와_원사각_모양으로_정상_렌더된다(bool isHorizontal, bool isCircle) => HoldTestSupport.RunOnUiThread(() =>
    {
        var lanes = new[]
        {
            new LaneDefinition("11", "K1", ColorHint: "#12AB34"),
            new LaneDefinition("12", "K2", ColorHint: "CYAN"),
        };
        var grid = new NoteGridControl
        {
            Lanes = lanes,
            Notes = new[]
            {
                new BmsNote { LaneId = "11", Measure = 0, Position = 0.25, WavKey = "01" },
                new BmsNote { LaneId = "12", Measure = 0, Position = 0.5, WavKey = "ZZ" },
            },
            WavTable = new Dictionary<string, string> { ["01"] = "a.wav" },
            IsHorizontalView = isHorizontal,
            IsCircleNoteShape = isCircle,
            MeasureCount = 4,
            BeatSplit = 4,
            GridMeasure = 4,
            RowHeight = 16,
            VerticalZoom = 1,
            Bpm = 120,
        };

        var snapshot = GridSnapshot.Capture(grid);
        Assert.True(snapshot.Width > 0 && snapshot.Height > 0);
    });
}
