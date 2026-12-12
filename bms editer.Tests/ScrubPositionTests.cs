using bms_editer.Models;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

// 화면의 자리와 곡의 시각을 오가는 길이 모두 같은 길이(TotalTimelineDurationSeconds)를 쓰는지.
//
// v0.2.0 에서 타임라인이 차트의 마디 끝까지 늘어났는데, 스크럽·스크롤은 음원 길이를 그대로 써서
// 누른 자리와 커서·재생 자리가 어긋났다.
public sealed class ScrubPositionTests
{
    // 180 BPM 32마디 = 42.67초. 음원은 42초라 타임라인이 음원보다 조금 길다(마디 수는 올림이라 흔한 모양이다).
    private static MainWindowViewModel CreateVm() => new() { Bpm = 180, OggDurationSeconds = 42.0 };

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.5)]
    [InlineData(0.9)]
    public void 누른_자리에_커서가_선다(double ratio)
    {
        using var vm = CreateVm();

        vm.ScrubPreview(ratio);

        Assert.Equal(ratio, vm.PlaybackCursorRatio, 9);
        Assert.Equal(ratio * vm.TotalTimelineDurationSeconds, vm.PlaybackPositionSeconds, 9);
    }

    [Fact]
    public void 오프셋이_있어도_파형에서_누른_자리에_커서가_선다()
    {
        using var vm = CreateVm();
        vm.AudioOffsetMs = 500;
        const double length = 4000;

        var ratio = TimelineControlBase.PositionToAudioRatio(
            1000, length, isHorizontalView: true, vm.TotalTimelineDurationSeconds, vm.AudioOffsetSeconds);
        vm.ScrubPreview(ratio);

        Assert.Equal(1000 / length, vm.PlaybackCursorRatio, 9);
    }

    [Fact]
    public void 재생할_것이_없는_뒤쪽_빈_마디를_누르면_곡_끝에_선다()
    {
        using var vm = new MainWindowViewModel { Bpm = 120, OggDurationSeconds = 10.0 };

        vm.ScrubPreview(0.9);

        Assert.Equal(10.0, vm.PlaybackPositionSeconds, 9);
    }

    [Fact]
    public void 검색에서_고른_노트로_스크롤하는_비율도_화면_타임라인_기준이다()
    {
        using var vm = new MainWindowViewModel { Bpm = 120, OggDurationSeconds = 10.0 };
        var note = new BmsNote { LaneId = "11", Measure = 16, WavKey = "01" };
        vm.Chart.Notes.Add(note);
        double? requested = null;
        vm.ScrollToRatioRequested += r => requested = r;

        vm.SetNoteSelection([note], NoteSelectionSource.Search);

        // 32마디 타임라인의 16마디째 = 정확히 가운데. 예전에는 음원 길이(10초)로 나눠 맨 끝으로 갔다.
        Assert.Equal(0.5, requested!.Value, 9);
    }
}
