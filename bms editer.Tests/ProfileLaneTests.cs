using System;
using System.Linq;
using bms_editer.Models;
using bms_editer.Services.Holds;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 프로파일 기반 레인 구성(순서·라벨·색상·미사용 레인 숨김)과 미사용 채널 린터 진단 테스트.
public sealed class ProfileLaneTests
{
    [Fact]
    public void 내장_프로파일은_전부_중복_없는_레인_구성을_갖는다()
    {
        var catalog = GameProfileCatalog.Load(overrideDirectory: null);

        Assert.All(catalog.Profiles, profile =>
        {
            Assert.NotEmpty(profile.Lanes);
            Assert.Equal(
                profile.Lanes.Count,
                profile.Lanes.Select(l => l.Channel).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        });
    }

    [Fact]
    public void 펌프잇업라이즈_선택_시_5키_라벨과_색상_및_비활성_레인이_구성된다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = new MainWindowViewModel();
        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "pump_it_up_rise");

        Assert.True(vm.HasProfileLanes);
        Assert.Equal(new[] { "16", "11", "12", "13", "14", "15", "18" }, vm.DisplayLanes.Select(l => l.Id));
        Assert.Equal(new[] { "↙", "↖", "◎", "↗", "↘", "15", "18" }, vm.DisplayLanes.Select(l => l.Header));
        Assert.Equal(new[] { true, true, true, true, true, false, false }, vm.DisplayLanes.Select(l => l.IsActive));
        Assert.Equal("Blue", vm.DisplayLanes[0].ColorHint);
        Assert.Equal("Yellow", vm.DisplayLanes[2].ColorHint);
    });

    [Fact]
    public void 스타게이저_선택_시_화면_레인_순서만_바뀌고_저장용_표준_순서는_유지된다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = new MainWindowViewModel();
        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "stargazer");

        Assert.Equal(new[] { "16", "12", "13", "11", "14", "15", "18" }, vm.DisplayLanes.Select(l => l.Id));
        Assert.Equal(new[] { true, true, true, true, false, false, false }, vm.DisplayLanes.Select(l => l.IsActive));

        // 저장 라운드트립 순서를 깨지 않도록 Chart.Lanes 는 표준 7레인 순서를 유지해야 한다.
        Assert.Equal(new[] { "16", "11", "12", "13", "14", "15", "18" }, vm.Chart.Lanes.Select(l => l.Id));
    });

    [Fact]
    public void 안_쓰는_레인_숨기기는_빈_비활성_레인만_숨기고_노트가_있는_레인은_유지한다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = new MainWindowViewModel();
        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "deflate");
        vm.HideUnusedLanes = true;

        // 노트가 없을 때는 비활성 15, 18 모두 숨겨진다.
        Assert.Equal(new[] { "16", "11", "12", "13", "14" }, vm.DisplayLanes.Select(l => l.Id));

        // 비활성 레인 15에 노트가 생기면 안전을 위해 15는 다시 보이고 경고 진단이 뜬다.
        vm.SelectedWavItem = new BmsWavItem { Key = "01", FilePath = "test.wav" };
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("15", 1, 0.0));
        var unusedNote = Assert.Single(vm.Chart.Notes);

        Assert.Equal(new[] { "16", "11", "12", "13", "14", "15" }, vm.DisplayLanes.Select(l => l.Id));
        Assert.False(vm.DisplayLanes.Last().IsActive);
        var diag = Assert.Single(vm.HoldDiagnostics);
        Assert.Equal(HoldDiagnosticKind.UnusedChannel, diag.Kind);
        Assert.Equal(HoldDiagnosticSeverity.Warning, diag.Severity);
        Assert.Same(unusedNote, diag.Note);

        // 비활성 레인의 노트를 지우면 경고와 비활성 레인이 즉시 사라진다.
        vm.DeleteNotes(new[] { unusedNote });

        Assert.Equal(new[] { "16", "11", "12", "13", "14" }, vm.DisplayLanes.Select(l => l.Id));
        Assert.Empty(vm.HoldDiagnostics);
    });

    [Fact]
    public void 검색과_통계_보조창이_프로파일_레인_라벨을_동기화한다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = new MainWindowViewModel();
        using var search = new NoteSearchViewModel(vm);
        using var stats = new NoteStatsViewModel(vm);

        vm.SelectedWavItem = new BmsWavItem { Key = "01", FilePath = "test.wav" };
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("16", 1, 0.0));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("15", 1, 0.5));

        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "pump_it_up_rise");

        Assert.Equal("↙ (16)", search.Lanes[0].Header);
        Assert.Equal("↙ (16)", stats.Stats.Single(s => s.LaneId == "16").Header);
        Assert.Equal("15 [미사용]", stats.Stats.Single(s => s.LaneId == "15").Header);
    });
}
