using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 문서 단위에서 홀드 짝이 어떻게 붙고, 무엇이 파일에 남는지.
//
// 가장 조심할 것은 "추정이 파일에 박히는 것"이다. 경로로 게임을 알아보는 건 화면에만 쓰고,
// 열었다 바로 저장한 파일은 원본과 같아야 한다. 사용자가 직접 고른 것만 #BMSEDITER_PROFILE 로 남긴다.
public sealed class HoldDocumentTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "bms-editer-tests", Guid.NewGuid().ToString("N"));

    // DEFLATE 차트의 모양 그대로(3자리 키, 홀드 쌍은 시작이 뒤 글자).
    private const string DeflateChart =
        "#PLAYER 2\r\n#TITLE test\r\n#BPM 134\r\n" +
        "#WAV001 hihat_1.wav\r\n#WAV00A hihat_1 홀드 끝.wav\r\n#WAV00B hihat_1 홀드 시작.wav\r\n" +
        "#00116:00B000000000\r\n" +
        "#00216:00A000001000\r\n";

    public HoldDocumentTests()
    {
        Directory.CreateDirectory(_root);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // 정리 실패는 테스트 결과와 무관하다.
        }
    }

    private string WriteChart(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    private string GamePath() => WriteChart(Path.Combine("DEFLATE", "hwa", "곡", "hwa2.bms"), DeflateChart);

    private string PlainPath(string content = DeflateChart) => WriteChart(Path.Combine("plain", "chart.bms"), content);

    private static MainWindowViewModel Loaded(string path)
    {
        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        return vm;
    }

    [Fact]
    public void 헤더의_프로파일을_읽고_한_번만_다시_쓴다()
    {
        var path = PlainPath("#BMSEDITER_PROFILE deflate\r\n" + DeflateChart);

        var parsed = BmsParser.Parse(path);
        var header = parsed.Chart.Header;
        var text = BmsWriter.Write(
            parsed.Chart, header.Title, header.Artist, header.Genre, header.Bpm,
            header.Player - 1, header.Rank, header.Level, parsed.WavItems, path);

        Assert.Equal("deflate", header.ProfileId);

        // 원문 보존 줄로도 들어가면 저장할 때 두 줄이 된다.
        Assert.DoesNotContain(parsed.Chart.PreservedLines, l => l.Text.Contains("BMSEDITER_PROFILE", StringComparison.OrdinalIgnoreCase));
        Assert.Single(text.Split('\n'), l => l.StartsWith("#BMSEDITER_PROFILE deflate", StringComparison.Ordinal));
    }

    [Fact]
    public void 경로로_추정한_프로파일은_홀드를_그리지만_파일에_적지_않는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var path = GamePath();
        using var vm = Loaded(path);

        Assert.Equal("deflate", vm.SelectedProfile.Id);
        Assert.Equal(HoldProfileOrigin.Path, vm.ProfileOrigin);
        Assert.Single(vm.HoldLinks);
        Assert.False(vm.IsDirty);

        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);
        Assert.DoesNotContain("BMSEDITER_PROFILE", File.ReadAllText(path), StringComparison.Ordinal);
    });

    [Fact]
    public void 직접_고른_프로파일은_저장하면_파일에_적히고_다시_열면_헤더에서_읽는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var path = PlainPath();
        using var vm = Loaded(path);

        Assert.Equal(HoldProfileOrigin.None, vm.ProfileOrigin);
        Assert.Empty(vm.HoldLinks);

        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "deflate");

        Assert.True(vm.IsDirty);
        Assert.Equal(HoldProfileOrigin.User, vm.ProfileOrigin);
        Assert.Single(vm.HoldLinks);

        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);
        Assert.Contains("#BMSEDITER_PROFILE deflate", File.ReadAllText(path), StringComparison.Ordinal);

        using var reopened = Loaded(path);
        Assert.Equal(HoldProfileOrigin.Header, reopened.ProfileOrigin);
        Assert.Single(reopened.HoldLinks);
    });

    [Fact]
    public void 모르는_프로파일_헤더는_경로_추정보다_우선하고_저장해도_지워지지_않는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var path = WriteChart(Path.Combine("DEFLATE", "hwa", "곡2", "hwa2.bms"), "#BMSEDITER_PROFILE someday_game\r\n" + DeflateChart);
        using var vm = Loaded(path);

        Assert.Equal(HoldProfileOrigin.UnknownHeader, vm.ProfileOrigin);
        Assert.True(vm.SelectedProfile.IsNone);
        Assert.Empty(vm.HoldLinks);

        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);
        Assert.Contains("#BMSEDITER_PROFILE someday_game", File.ReadAllText(path), StringComparison.Ordinal);
    });

    [Fact]
    public void 편집하면_홀드_짝을_다시_읽는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = Loaded(GamePath());
        var link = Assert.Single(vm.HoldLinks);

        // 끝 노트를 지우면 시작이 고아가 되고, 격자에 경고 테두리가 붙는다.
        vm.DeleteNotes(new[] { link.Tail });

        Assert.Empty(vm.HoldLinks);
        Assert.Equal(HoldDiagnosticKind.OrphanHead, Assert.Single(vm.HoldDiagnostics).Kind);
        Assert.Contains(link.Head, vm.HoldProblemNotes);

        // 시작 노트의 키음을 일반 키음으로 바꾸면 더는 홀드가 아니다.
        vm.ReplaceWavKey(new[] { link.Head }, "001");

        Assert.Empty(vm.HoldDiagnostics);
        Assert.Empty(vm.HoldProblemNotes);
    });

    [Fact]
    public void 검사기_항목을_고르면_그_노트가_선택된다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = Loaded(GamePath());
        var link = Assert.Single(vm.HoldLinks);
        vm.DeleteNotes(new[] { link.Tail });

        vm.SelectedHoldDiagnostic = vm.HoldDiagnostics[0];

        Assert.Equal(new[] { link.Head }, vm.SelectedNotes);
    });

    [Fact]
    public void 새로_만들기는_프로파일과_짝을_비운다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = Loaded(GamePath());
        Assert.Single(vm.HoldLinks);

        vm.NewFileCommand.Execute(null);

        Assert.True(vm.SelectedProfile.IsNone);
        Assert.Equal(HoldProfileOrigin.None, vm.ProfileOrigin);
        Assert.Empty(vm.HoldLinks);
        Assert.Equal("", vm.HoldSummaryText);
    });

    [Fact]
    public void 검색_창의_롱_필터는_홀드_짝으로_가른다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = Loaded(GamePath());
        var search = new NoteSearchViewModel(vm);

        Assert.True(search.AreNoteTypeFiltersUsable);

        search.IncludeNormal = false;
        Assert.Equal(2, search.FindMatches().Count);

        search.IncludeNormal = true;
        search.IncludeLong = false;
        Assert.Equal("001", Assert.Single(search.FindMatches()).WavKey);
    });

    [Fact]
    public void 검색_창을_먼저_열어_둬도_프로파일을_고르면_롱_필터가_풀린다() => HoldTestSupport.RunOnUiThread(() =>
    {
        // 예전에는 창을 만들 때의 잠금이 굳어서, 창을 다시 열 때까지 "롱" 을 누를 수 없었다.
        using var vm = Loaded(PlainPath());
        using var search = new NoteSearchViewModel(vm);
        Assert.False(search.AreNoteTypeFiltersUsable);

        var raised = 0;
        search.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(NoteSearchViewModel.AreNoteTypeFiltersUsable))
                raised++;
        };

        vm.SelectedProfile = vm.Profiles.First(p => p.Id == "deflate");

        Assert.True(raised > 0, "잠금이 바뀌었다고 창에 알리지 않았다");
        Assert.True(search.AreNoteTypeFiltersUsable);
    });

    // ── 2026-10-01. "숨기기" 필터 ──────────────────────────────────────────────

    [Fact]
    public void 홀드가_잡혀도_숨기기_필터는_숨긴_노트가_있을_때만_풀린다() => HoldTestSupport.RunOnUiThread(() =>
    {
        // 예전에는 "롱" 과 같은 잠금을 써서, 홀드가 잡히면 "숨기기" 도 켜졌지만 숨긴 노트는 만들 방법이 없어 늘 0개였다.
        using var vm = Loaded(GamePath());
        using var search = new NoteSearchViewModel(vm);

        Assert.True(search.AreNoteTypeFiltersUsable);
        Assert.False(search.IsHiddenFilterUsable);

        vm.Chart.Notes.Add(new BmsNote { LaneId = "11", Measure = 5, Position = 0, WavKey = "001", Type = NoteType.Invisible });

        Assert.True(search.IsHiddenFilterUsable);
    });

    [Fact]
    public void 기본_마디_범위가_네_자리_마디까지_덮는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        // 파서는 4자리 마디도 받는데, 기본 범위가 999 에서 끊겨 1000마디 이상은 검색·일괄 삭제에서 빠졌다.
        using var vm = Loaded(PlainPath());
        vm.Chart.Notes.Add(new BmsNote { LaneId = "11", Measure = 1500, Position = 0, WavKey = "001" });
        using var search = new NoteSearchViewModel(vm);

        Assert.Equal(NoteSearchViewModel.MaxMeasure, search.MeasureTo);
        Assert.Contains(search.FindMatches(), note => note.Measure == 1500);
    });

    // ── 키음 목록의 홀드 역할 뱃지 (v0.2.50) ────────────────────────────────────

    private static string Badge(MainWindowViewModel vm, string key) =>
        vm.WavList.Single(item => item.Key == key).RoleBadge;

    [Fact]
    public void 시작이_뒤_번호인_게임도_키음_목록에_역할이_바르게_붙는다()
    {
        using var vm = Loaded(GamePath());

        Assert.Equal("▶ 홀드 시작", Badge(vm, "00B"));
        Assert.Equal("■ 홀드 끝", Badge(vm, "00A"));
        Assert.Equal("", Badge(vm, "001"));
        Assert.Contains("[▶ 홀드 시작]", vm.WavList.Single(item => item.Key == "00B").DisplayText);
    }

    [Fact]
    public void 프로파일을_바꾸면_역할_뱃지도_바뀐다()
    {
        using var vm = Loaded(PlainPath());
        Assert.All(vm.WavList, item => Assert.False(item.HasRoleBadge));

        var start = vm.WavList.Single(item => item.Key == "00B");
        var changed = new System.Collections.Generic.List<string?>();
        start.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "deflate");
        Assert.Equal("▶ 홀드 시작", start.RoleBadge);
        Assert.Contains(nameof(BmsWavItem.DisplayText), changed);

        vm.SelectedProfile = GameProfile.None;
        Assert.False(start.HasRoleBadge);
    }

    [Fact]
    public void 번호로_역할을_정하는_게임은_두_자리와_세_자리_번호를_같게_본다()
    {
        using var vm = Loaded(PlainPath(
            "#BPM 120\r\n#BMSEDITER_PROFILE startrail\r\n#WAV002 a.wav\r\n#WAV003 b.wav\r\n#WAV004 c.wav\r\n#WAV005 d.wav\r\n#WAV006 e.wav\r\n"));

        Assert.Equal(
            new[] { "▶ 홀드 시작", "■ 홀드 끝", "▶ 게이트 시작", "■ 게이트 끝", "" },
            vm.WavList.Select(item => item.RoleBadge));
    }

    [Fact]
    public void 순서로_짝짓는_게임에는_역할_뱃지를_붙이지_않는다()
    {
        using var vm = Loaded(PlainPath(
            "#BPM 120\r\n#BMSEDITER_PROFILE unbeatable\r\n#WAV01 Hold.wav\r\n#WAV02 Hold end.wav\r\n"));

        Assert.Equal("unbeatable", vm.SelectedProfile.Id);
        Assert.All(vm.WavList, item => Assert.False(item.HasRoleBadge));
    }

    [Fact]
    public void 팔레트에서_역할로_키음을_찾을_수_있다()
    {
        using var vm = Loaded(PlainPath());
        using var palette = new WavPaletteViewModel(vm) { Filter = "홀드 시작" };

        // 파일명에도 "홀드 시작" 이 있어 프로파일이 없어도 하나는 걸린다.
        Assert.Single(palette.Items);

        palette.Filter = "■";
        Assert.Empty(palette.Items);

        vm.SelectedProfile = vm.Profiles.Single(p => p.Id == "deflate");
        Assert.Equal("00A", Assert.Single(palette.Items).Key);
    }
}
