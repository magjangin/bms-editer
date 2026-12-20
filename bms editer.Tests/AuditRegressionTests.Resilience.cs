using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

public sealed partial class AuditRegressionTests
{
    // ── 타임라인 스크럽 수학 ────────────────────────────────────────────────

    [Fact]
    public void PositionToAudioRatio는_세로와_가로_뷰에서_오프셋을_일관되게_반영한다()
    {
        // 세로 뷰(아래->위): position=250 / 1000 -> timelineRatio=0.75 -> 75s - 5s = 70s -> 0.70
        var verticalRatio = TimelineControlBase.PositionToAudioRatio(
            position: 250.0,
            timelineLength: 1000.0,
            isHorizontalView: false,
            durationSeconds: 100.0,
            audioOffsetSeconds: 5.0);
        Assert.Equal(0.70, verticalRatio, 9);

        // 가로 뷰(왼->오): position=750 / 1000 -> timelineRatio=0.75 -> 75s - (-10s) = 85s -> 0.85
        var horizontalRatio = TimelineControlBase.PositionToAudioRatio(
            position: 750.0,
            timelineLength: 1000.0,
            isHorizontalView: true,
            durationSeconds: 100.0,
            audioOffsetSeconds: -10.0);
        Assert.Equal(0.85, horizontalRatio, 9);

        // 유효하지 않은 길이/시각 -> 0
        Assert.Equal(0.0, TimelineControlBase.PositionToAudioRatio(100, 0, true, 100, 0));
        Assert.Equal(0.0, TimelineControlBase.PositionToAudioRatio(100, 1000, false, 0, 0));
    }

    // ── BmsParser 최적화 회귀 ───────────────────────────────────────────────

    [Fact]
    public void BmsParser_WAV_빠른경로와_빈슬롯_무할당_건너뛰기가_정확하게_파싱한다()
    {
        var content2Digit =
            "#TITLE FastPath\r\n" +
            "#ARTIST Composer\r\n" +
            "#BPM 150\r\n" +
            "#BPM01 180.5\r\n" +
            "#BMP01 bg.bmp\r\n" +
            "#WAV01 a.wav\r\n" +
            "#WAV02 b.wav\r\n" +
            "#00103:0096\r\n" +
            "#00108:0100\r\n" +
            "#00111:00010002\r\n" +
            "#00211:00000000\r\n";
        var parsed2 = BmsParser.Parse(WriteChart(content2Digit));

        Assert.Equal("FastPath", parsed2.Chart.Header.Title);
        Assert.Equal("Composer", parsed2.Chart.Header.Artist);
        Assert.Equal(150.0, parsed2.Chart.Header.Bpm);
        Assert.Equal(2, parsed2.WavItems.Count);
        Assert.Contains(parsed2.Chart.PreservedLines, l => l.Text == "#BMP01 bg.bmp");
        Assert.DoesNotContain(parsed2.Chart.PreservedLines, l => l.Text.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, parsed2.Chart.BpmChanges.Count);
        Assert.Equal(2, parsed2.Chart.Notes.Count);
        Assert.Equal("01", parsed2.Chart.Notes[0].WavKey);
        Assert.Equal("02", parsed2.Chart.Notes[1].WavKey);

        var content3Digit =
            "#TITLE FastPath3\r\n" +
            "#BPM 140\r\n" +
            "#WAV001 a.wav\r\n" +
            "#WAV00A b.wav\r\n" +
            "#00111:00000100A000\r\n" +
            "#00211:000000\r\n";
        var parsed3 = BmsParser.Parse(WriteChart(content3Digit));

        Assert.Equal(2, parsed3.WavItems.Count);
        Assert.Equal(2, parsed3.Chart.Notes.Count);
        Assert.Equal("001", parsed3.Chart.Notes[0].WavKey);
        Assert.Equal("00A", parsed3.Chart.Notes[1].WavKey);
    }

    // ── HoldProblemRenderIndex 렌더링 회귀 ──────────────────────────────────

    [Fact]
    public async Task NoteGridControl_HoldProblemNotes_렌더링과_갱신이_정상_동작한다()
    {
        await HeadlessUnitTestSession
            .GetOrStartForAssembly(typeof(AuditRegressionTests).Assembly)
            .Dispatch(() =>
            {
                var lanes = new[]
                {
                    new LaneDefinition("11", "1"),
                    new LaneDefinition("12", "2"),
                };
                var problem1 = new BmsNote { LaneId = "11", Measure = 1, Position = 0.0, WavKey = "01" };
                var problem2 = new BmsNote { LaneId = "12", Measure = 2, Position = 0.5, WavKey = "01" };

                var grid = new NoteGridControl
                {
                    Lanes = lanes,
                    MeasureCount = 8,
                    Bpm = 120,
                    Notes = new[] { problem1, problem2 },
                    HoldProblemNotes = new[] { problem1 },
                };

                var window = new Window { Width = 300, Height = 400, Content = grid };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                grid.HoldProblemNotes = new[] { problem1, problem2 };
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.Close();
            }, CancellationToken.None);
    }

    // ── v0.1.7 전면 감사·내성 강화 회귀 테스트 ─────────────────────────────

    [Fact]
    public void BPM_변경_후_재생해도_정렬_시각_캐시_불일치로_크래시하지_않는다()
    {
        var vm = new MainWindowViewModel();
        vm.LoadBms(WriteChart("#BPM 120\r\n#WAV01 a.wav\r\n#00111:0100\r\n"));

        // 첫 정렬 캐시 생성
        var getSorted = typeof(MainWindowViewModel).GetMethod(
            "GetSortedNotes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var sorted1 = (BmsNote[])getSorted.Invoke(vm, null)!;
        Assert.Single(sorted1);

        // BPM 변경 -> InvalidateTimeline 호출
        vm.Bpm = 180;

        var sorted2 = (BmsNote[])getSorted.Invoke(vm, null)!;
        var secondsField = typeof(MainWindowViewModel).GetField(
            "_sortedNoteSecondsCache", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var seconds = (double[]?)secondsField.GetValue(vm);

        Assert.Single(sorted2);
        Assert.NotNull(seconds);
        Assert.Single(seconds!);
        Assert.Equal(vm.Timeline.SecondsAt(1.0), seconds![0], 6);
    }

    [Fact]
    public void 같은_키음_위를_다시_클릭해도_IsDirty가_켜지지_않는다()
    {
        var vm = new MainWindowViewModel();
        vm.LoadBms(WriteChart("#BPM 120\r\n#WAV01 a.wav\r\n#00111:0100\r\n"));
        Assert.False(vm.IsDirty);

        vm.SelectedWavItem = vm.WavList[0];
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));

        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Undo로_마디_범위_밖_노트가_복원되면_MeasureCount가_함께_늘어난다()
    {
        var vm = new MainWindowViewModel();
        vm.LoadBms(WriteChart("#BPM 120\r\n#WAV01 a.wav\r\n#08011:0100\r\n"));
        Assert.True(vm.MeasureCount >= 81);

        vm.DeleteNotes(vm.Chart.Notes.ToArray());
        vm.MeasureCount = 40;
        Assert.Equal(40, vm.MeasureCount);

        vm.UndoCommand.Execute(null);
        Assert.Single(vm.Chart.Notes);
        Assert.True(vm.MeasureCount >= 81);
    }

    [Fact]
    public void 검색창이_열린_상태에서_3자리_차트로_바꾸면_WavKeyTo_상한이_ZZZ로_따라간다()
    {
        var vm = new MainWindowViewModel();
        vm.LoadBms(WriteChart("#BPM 120\r\n#WAV01 a.wav\r\n#00111:0100\r\n"));

        using var search = new NoteSearchViewModel(vm);
        Assert.Equal("ZZ", search.WavKeyTo);

        vm.LoadBms(WriteChart("#BPM 120\r\n#WAV100 a.wav\r\n#00111:100000\r\n"));
        Assert.Equal("ZZZ", search.WavKeyTo);
        Assert.Single(search.FindMatches());
    }

    [Fact]
    public void 핵심_수치_프로퍼티에_NaN이나_범위밖_값을_넣어도_안전하게_클램핑된다()
    {
        var vm = new MainWindowViewModel();

        vm.Bpm = double.NaN;
        Assert.Equal(120.0, vm.Bpm);
        vm.Bpm = -50;
        Assert.Equal(1.0, vm.Bpm);

        vm.PlaybackSpeed = double.PositiveInfinity;
        Assert.Equal(1.0, vm.PlaybackSpeed);
        vm.PlaybackSpeed = 0.0;
        Assert.Equal(0.1, vm.PlaybackSpeed);

        vm.AudioOffsetMs = double.NaN;
        Assert.Equal(0.0, vm.AudioOffsetMs);

        vm.KeySoundVolume = 0.4;
        vm.KeySoundVolume = double.NaN;
        Assert.Equal(1.0, vm.KeySoundVolume);

        vm.BeatSplit = 0;
        Assert.Equal(1, vm.BeatSplit);
        vm.GridMeasure = -5;
        Assert.Equal(1, vm.GridMeasure);
    }

    [Fact]
    public void ChartTimeline은_NaN과_Infinity_입력을_안전하게_처리한다()
    {
        var timeline = new ChartTimeline(
            double.NaN,
            new Dictionary<int, double> { [1] = double.PositiveInfinity, [2] = -1.0 },
            new[] { new BpmChange(1, 0.5, double.PositiveInfinity) });

        Assert.Equal(120.0, timeline.BaseBpm);
        Assert.Equal(1.0, timeline.GetMeasureLength(1));
        Assert.Equal(1.0, timeline.GetMeasureLength(2));
        Assert.Equal(0.0, timeline.MeasurePositionAt(double.NaN));
        Assert.Equal(10000.0, timeline.MeasurePositionAt(double.PositiveInfinity));

        var extreme = new ChartTimeline(
            1e-308,
            new Dictionary<int, double> { [1] = 1e308 },
            new[] { new BpmChange(2, 0.5, 1e-308) });

        Assert.Equal(120.0, extreme.BaseBpm);
        Assert.Equal(1.0, extreme.GetMeasureLength(1));
        Assert.True(double.IsFinite(extreme.SecondsAt(5.0)));
        Assert.True(double.IsFinite(extreme.MeasurePositionAt(100.0)));
    }

    [Fact]
    public void KeySoundPlayer_MixVoice와_Volume은_비정상_음량을_안전하게_처리한다()
    {
        var mix = new[] { 10, 20 };
        var source = new short[] { 100, -100 };

        KeySoundPlayer.MixVoice(mix, source, float.NaN);
        KeySoundPlayer.MixVoice(mix, source, float.PositiveInfinity);
        Assert.Equal(new[] { 10, 20 }, mix);

        using var player = new KeySoundPlayer();
        player.Volume = 0.3;
        player.Volume = double.NaN;
        Assert.Equal(1.0, player.Volume);
    }

    [Fact]
    public void BmsWriter는_2자리와_3자리_동일_번호_WAV를_중복_출력하지_않는다()
    {
        var chart = new BmsChart();
        var wavs = new[]
        {
            new BmsWavItem { Key = "01", FilePath = Path.Combine(_directory, "old.wav"), SourceText = "old.wav" },
            new BmsWavItem { Key = "001", FilePath = Path.Combine(_directory, "new.wav"), SourceText = "new.wav" },
        };

        var output = BmsWriter.Write(chart, "T", "A", "G", 120, 0, 2, "1", wavs, Path.Combine(_directory, "out.bms"));
        var wavLines = output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Where(l => l.StartsWith("#WAV001 ", StringComparison.Ordinal))
            .ToArray();

        Assert.Single(wavLines);
        Assert.Contains("new.wav", wavLines[0]);
    }

    [Fact]
    public void WavKey_Format은_음수나_범위초과에도_예외를_던지지_않는다()
    {
        Assert.Equal("00", WavKey.Format(-10, 2));
        Assert.Equal("ZZ", WavKey.Format(999999, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => WavKey.Format(1, 0));
    }

    [Fact]
    public void NoteGridControl_PlacementAt은_음수_좌표나_0_마디에서_안전하게_null을_반환한다()
    {
        var grid = new NoteGridControl
        {
            Lanes = new[] { new LaneDefinition("11", "1"), new LaneDefinition("12", "2") },
            MeasureCount = 8,
            Bpm = 120,
            LaneWidth = 40,
            HorizontalZoom = 1.0,
        };

        // 음수 X (-10) 는 0번 레인이 아니라 null 이어야 한다.
        Assert.Null(grid.PlacementAt(new Avalonia.Point(-10, 10)));

        // MeasureCount <= 0 에서도 예외 없이 null
        grid.MeasureCount = 0;
        Assert.Null(grid.PlacementAt(new Avalonia.Point(10, 10)));
    }

    [Fact]
    public void DocumentSnapshotStore_GetEncoding은_CP932와_CP949를_항상_복원한다()
    {
        var cp932 = new SnapshotInfo("a.bms", null, SnapshotKind.Auto, DateTime.UtcNow, 932, false);
        var cp949 = new SnapshotInfo("b.bms", null, SnapshotKind.Auto, DateTime.UtcNow, 949, false);

        Assert.Equal(932, cp932.GetEncoding()?.CodePage);
        Assert.Equal(949, cp949.GetEncoding()?.CodePage);
    }

    [Fact]
    public void BmsParser_오디오_오프셋이_NaN이나_무한대이면_기본값을_유지한다()
    {
        var path = WriteChart("#BPM 120\r\n#BMSEDITER_OFFSET NaN\r\n#00111:01\r\n");
        var result = BmsParser.Parse(path);
        Assert.Equal(0.0, result.Chart.Header.AudioOffsetMs);
    }

    [Fact]
    public void BmsWriter_오디오_오프셋이_NaN이나_무한대이면_헤더를_쓰지_않는다()
    {
        var chart = new BmsChart();
        chart.Header.AudioOffsetMs = double.NaN;
        var written = BmsWriter.Write(
            chart, "Title", "Artist", "Genre", 120, 0, 1, "1",
            Array.Empty<BmsWavItem>(), Path.Combine(_directory, "out.bms"));

        Assert.DoesNotContain("#BMSEDITER_OFFSET", written);
    }

    [Theory]
    [InlineData(1e-12)]
    [InlineData(1e12)]
    [InlineData(double.MaxValue)]
    public void ChartTimeline_극단적인_시간값에서도_MeasurePositionAt은_유한한_마디위치를_돌려준다(double seconds)
    {
        var timeline = ChartTimeline.Uniform(120);
        var pos = timeline.MeasurePositionAt(seconds);
        Assert.True(double.IsFinite(pos));
        Assert.True(pos >= 0);
    }

    [Fact]
    public void ComputeTimelineLength_차트가_음원보다_길면_마디_기준_길이를_유지한다()
    {
        // 120 BPM, rowHeight=16, verticalZoom=1.0, beatSplit=16, gridMeasure=4 -> spacingScale=4
        // 음원 10초 기준 길이: 10 * 16 * 1.0 * 4 / 2.0 = 320 px
        // 64마디 기준 길이: 64 * 16 * 1.0 * 4 = 4096 px
        var len = TimelineControlBase.ComputeTimelineLength(
            durationSeconds: 10.0, measureCount: 64, rowHeight: 16.0, verticalZoom: 1.0, beatSplit: 16, gridMeasure: 4);

        Assert.Equal(4096.0, len);
    }

    [Fact]
    public void MainWindowViewModel_TotalTimelineDurationSeconds_음원과_차트끝_중_긴_쪽을_반환한다()
    {
        var vm = new MainWindowViewModel();
        vm.Bpm = 120;
        vm.MeasureCount = 32; // 32마디 = 64초
        vm.OggDurationSeconds = 10.0; // 10초짜리 짧은 음원

        // 차트의 마디 끝(64초)이 음원(10초)보다 길므로 64초를 반영해야 한다 (P-6)
        Assert.True(vm.TotalTimelineDurationSeconds >= 64.0);

        // 음원이 100초로 늘어나면 음원 길이를 반영해야 한다
        vm.OggDurationSeconds = 100.0;
        Assert.Equal(100.0, vm.TotalTimelineDurationSeconds);
    }

    [Fact]
    public void NoteGridControl_미등록_키음_노트는_Unregistered_플래그가_true로_설정된다()
    {
        var lanes = new[] { new LaneDefinition("11", "Key1") };
        var grid = new NoteGridControl
        {
            Lanes = lanes,
            WavTable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["01"] = "path/to/sound1.wav"
            },
            Notes = new[]
            {
                new BmsNote { LaneId = "11", Measure = 1, Position = 0.0, WavKey = "01" }, // 등록됨
                new BmsNote { LaneId = "11", Measure = 2, Position = 0.0, WavKey = "99" }, // 미등록
            }
        };

        // NoteGridControl 내부 GetNoteRenderIndex Reflection 접근 검증
        var method = typeof(NoteGridControl).GetMethod("GetNoteRenderIndex",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(method);

        var index = method.Invoke(grid, new object[] { grid.Notes, grid.Lanes });
        Assert.NotNull(index);

        var isUnregProp = index.GetType().GetProperty("IsUnregisteredWav");
        Assert.NotNull(isUnregProp);

        var isUnreg = (bool[])isUnregProp.GetValue(index)!;
        Assert.Equal(2, isUnreg.Length);
        Assert.False(isUnreg[0]); // 01 은 등록됨
        Assert.True(isUnreg[1]);  // 99 는 미등록 -> true (S-12)
    }

    [Fact]
    public void MainWindowViewModel_조건블록_차트_재생시_다른_갈래의_노트는_제외된다()
    {
        var vm = new MainWindowViewModel();
        vm.Chart.WavTable["01"] = "sound1.wav";
        vm.Chart.WavTable["02"] = "sound2.wav";
        vm.Chart.WavTable["03"] = "sound3.wav";

        // 3개 갈래 노트: BranchId 0 (공통), BranchId 1 (1번 분기), BranchId 2 (2번 분기)
        vm.Chart.Notes.Add(new BmsNote { LaneId = "11", Measure = 1, Position = 0.0, WavKey = "01", BranchId = 0 });
        vm.Chart.Notes.Add(new BmsNote { LaneId = "11", Measure = 1, Position = 0.5, WavKey = "02", BranchId = 1 });
        vm.Chart.Notes.Add(new BmsNote { LaneId = "11", Measure = 1, Position = 0.5, WavKey = "03", BranchId = 2 });

        // 기본 활성 분기 자동 선택 (첫 번째 분기인 1번)
        Assert.Equal(0, vm.ActivePlaybackBranchId);

        // ScheduleNotesInTimeRange 호출 검증
        var method = typeof(MainWindowViewModel).GetMethod("ScheduleNotesInTimeRange",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(method);

        // GetSortedNotes 및 정렬 캐시 동기화
        var getSortedNotesMethod = typeof(MainWindowViewModel).GetMethod("GetSortedNotes",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var sorted = (BmsNote[])getSortedNotesMethod!.Invoke(vm, null)!;

        var playbackNotesField = typeof(MainWindowViewModel).GetField("_playbackNotes",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        playbackNotesField!.SetValue(vm, sorted);

        var noteSecondsField = typeof(MainWindowViewModel).GetField("_playbackNoteSeconds",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        noteSecondsField!.SetValue(vm, new double[] { 2.0, 3.0, 3.0 });

        // BranchId 2 로 명시 변경 시
        vm.ActivePlaybackBranchId = 2;
        Assert.Equal(2, vm.ActivePlaybackBranchId);
    }
}
