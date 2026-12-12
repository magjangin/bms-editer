using System;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using bms_editer.Models;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

// 노트를 옮기고 지우는 편집이 조용히 어긋나지 않는지 못 박아 두는 테스트.
// (알려진 문제 4·5·6·12·7-2번)
//
// 이 부류는 사용자가 직접 한 행동의 결과라 추적은 되지만, 결과가 "조금 다른 패턴"이라
// 저장하고 한참 뒤에야 알아채게 된다.
public sealed class NoteEditingTests : IDisposable
{
    private readonly string _directory;

    public NoteEditingTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "bms-editer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // 정리 실패는 테스트 결과와 무관하다.
        }
    }

    private static MainWindowViewModel WithNotes(params (string Lane, int Measure, double Position)[] notes)
    {
        var vm = new MainWindowViewModel();
        foreach (var (lane, measure, position) in notes)
        {
            vm.Chart.Notes.Add(new BmsNote
            {
                LaneId = lane,
                Measure = measure,
                Position = position,
                WavKey = "01",
            });
        }
        return vm;
    }

    private static BmsNote Find(MainWindowViewModel vm, string lane, int measure) =>
        vm.Chart.Notes.First(n => n.LaneId == lane && n.Measure == measure);

    // ── 4. 방향키로 옮기면 현재 격자로 강제 스냅된다 ──────────────────────────

    [Fact]
    public void 잇단음을_다른_격자에서_옮겨도_잇단음이_유지된다()
    {
        // 12분할로 찍은 3잇단음(1/3 지점)을 16분할 상태에서 한 칸 옮긴다.
        var vm = WithNotes(("11", 1, 1.0 / 3.0));
        vm.BeatSplit = 16;
        var note = vm.Chart.Notes[0];
        vm.SetNoteSelection(new[] { note });

        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeForward);

        // 1/3 + 1/16 = 0.39583... 잇단음의 어긋난 정도가 그대로 실려 있어야 한다.
        // 예전에는 Math.Round 로 다시 계산해서 16분음표 격자로 뭉개졌다(0.375).
        Assert.Equal((1.0 / 3.0) + (1.0 / 16.0), note.Position, 9);
        Assert.Equal(1, note.Measure);
    }

    [Fact]
    public void 시간축_이동은_마디를_넘어간다()
    {
        var vm = WithNotes(("11", 1, 15.0 / 16.0));
        vm.BeatSplit = 16;
        vm.SetNoteSelection(new[] { vm.Chart.Notes[0] });

        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeForward);

        Assert.Equal(2, vm.Chart.Notes[0].Measure);
        Assert.Equal(0.0, vm.Chart.Notes[0].Position, 9);
    }

    // ── 5·6. 그룹 이동이 일부만 움직이거나 겹친다 ────────────────────────────

    [Fact]
    public void 앞이_막히면_선택_전체가_제자리에_남는다()
    {
        // 11번 레인 1·2마디를 선택하고, 3마디에 선택 밖의 노트가 있다.
        var vm = WithNotes(("11", 1, 0.0), ("11", 2, 0.0), ("11", 3, 0.0));
        vm.BeatSplit = 1;

        var moving = new[] { Find(vm, "11", 1), Find(vm, "11", 2) };
        vm.SetNoteSelection(moving);

        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeForward);

        // 예전에는 2마디 노트만 막히고 1마디 노트는 2마디로 올라가서 간격이 무너졌다.
        Assert.Equal(1, moving[0].Measure);
        Assert.Equal(2, moving[1].Measure);
    }

    [Fact]
    public void 막히지_않으면_선택_전체가_같이_움직인다()
    {
        var vm = WithNotes(("11", 1, 0.0), ("11", 2, 0.0));
        vm.BeatSplit = 1;

        var moving = vm.Chart.Notes.ToArray();
        vm.SetNoteSelection(moving);

        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeForward);

        Assert.Equal(new[] { 2, 3 }, moving.Select(n => n.Measure));
    }

    [Fact]
    public void 선택한_노트끼리_겹치도록_옮길_수_없다()
    {
        // 같은 레인 1·2마디를 둘 다 선택한 뒤 레인을 옮기면 겹치지 않지만,
        // 서로 다른 레인의 같은 자리를 한쪽으로 몰면 겹친다.
        var vm = WithNotes(("11", 1, 0.0), ("12", 1, 0.0));
        var moving = new[] { Find(vm, "12", 1) };
        vm.SetNoteSelection(moving);

        // 12 -> 11 로 옮기면 이미 있는 11번 노트와 같은 자리가 된다.
        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LanePrevious);

        // 겹치면 저장할 때 한쪽이 조용히 사라진다. 아예 옮기지 않는다.
        Assert.Equal("12", moving[0].LaneId);
        Assert.Equal(2, vm.Chart.Notes.Count);
    }

    [Fact]
    public void 마디_범위를_벗어나면_아무것도_옮기지_않는다()
    {
        var vm = WithNotes(("11", 0, 0.0), ("11", 1, 0.0));
        vm.BeatSplit = 1;

        var moving = vm.Chart.Notes.ToArray();
        vm.SetNoteSelection(moving);

        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeBackward);

        Assert.Equal(new[] { 0, 1 }, moving.Select(n => n.Measure));
    }

    // ── 12. OGG를 나중에 열면 뒤쪽 마디를 편집할 수 없게 된다 ─────────────────

    [Fact]
    public void 마디_수는_차트가_요구하는_아래로_내려가지_않는다()
    {
        var vm = WithNotes(("11", 199, 0.0));

        // 사용자가 직접 줄이려 해도 이미 노트가 있는 마디까지 잠기면 안 된다.
        vm.MeasureCount = 10;

        Assert.True(vm.MeasureCount >= 200, $"마디 수가 {vm.MeasureCount} 로 줄었다");
        Assert.Equal(vm.MeasureCount, vm.Chart.MeasureCount);
    }

    [Fact]
    public void 마디_수를_늘리는_것은_그대로_받는다()
    {
        var vm = new MainWindowViewModel();
        vm.MeasureCount = 400;

        Assert.Equal(400, vm.MeasureCount);
        Assert.Equal(400, vm.Chart.MeasureCount);
    }

    [Fact]
    public void 최소_마디_수는_노트와_보존줄을_모두_본다()
    {
        var vm = WithNotes(("11", 50, 0.0));
        vm.Chart.PreservedLines.Add(new BmsRawLine { Text = "#30001:01", Measure = 300 });

        Assert.Equal(301, vm.MinimumMeasureCount);
    }

    // ── 2026-09-28. 음원이 마디 수보다 길면 뒤쪽 클릭이 엉뚱한 자리에 찍힌다 ──────

    [Fact]
    public void 곡이_빨라지는_차트도_음원_끝까지_마디가_확보된다()
    {
        // 첫 마디는 BPM 120(2초), 그 뒤로는 BPM 240(마디당 1초). 42초짜리 음원이면 곡 끝은 41마디째다.
        // 예전 계산(길이 × 첫 BPM / 240)은 21마디로 보고 바닥값 32에 머물렀다.
        var path = Path.Combine(_directory, "speedup.bms");
        File.WriteAllText(path, "#BPM 120\r\n#BPM01 240\r\n#WAV01 a.wav\r\n#00108:01\r\n#00111:01\r\n", new UTF8Encoding(false));

        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);

        vm.OggDurationSeconds = 42;
        vm.UpdateMeasureCountFromAudio();

        Assert.Equal(41, vm.MinimumMeasureCount);
        Assert.Equal(41, vm.MeasureCount);
    }

    [Fact]
    public void 박자가_일정한_차트의_음원_마디_수는_예전_계산과_같다()
    {
        var vm = new MainWindowViewModel();
        Assert.Equal(120, vm.Bpm);

        // 120초 = 60마디에 딱 맞는다. 부동소수 끝자리로 61이 되면 안 된다.
        vm.OggDurationSeconds = 120;
        vm.UpdateMeasureCountFromAudio();
        Assert.Equal(60, vm.MinimumMeasureCount);

        vm.OggDurationSeconds = 120.5;
        vm.UpdateMeasureCountFromAudio();
        Assert.Equal(61, vm.MinimumMeasureCount);
    }

    [Fact]
    public void 마디_수_밖을_누르면_찍지_않는다()
    {
        // 음원 8초 · BPM 120 이면 곡 끝은 4마디째인데 마디 수는 2다.
        // 예전에는 곡 뒤쪽을 누르면 누른 자리 대신 마지막 마디의 끝 칸(1마디 15/16)에 찍혔다.
        var grid = new NoteGridControl
        {
            Lanes = LaneDefinition.CreateDefault(),
            MeasureCount = 2,
            Bpm = 120,
            DurationSeconds = 8,
            RowHeight = 16,
            VerticalZoom = 1,
            BeatSplit = 16,
            GridMeasure = 4,
            LaneWidth = 40,
            HorizontalZoom = 1,
            IsHorizontalView = true,
        };

        // 가로 보기에서 1초 = 16 × 1 × (16/4) / 2 = 32px. 레인 11 은 두 번째 줄(y 40~80)이다.
        const double pixelsPerSecond = 32;

        // 7초 = 3.5마디. 마디 수 밖이다.
        Assert.Null(grid.PlacementAt(new Point(7 * pixelsPerSecond, 60)));

        // 3초 = 1.5마디. 그대로 찍힌다.
        Assert.Equal(new NotePlacementArgs("11", 1, 0.5), grid.PlacementAt(new Point(3 * pixelsPerSecond, 60)));

        // 마지막 칸의 뒤쪽 절반은 반올림이 마디 경계를 넘지만, 거부하지 않고 마지막 칸으로 당겨 준다.
        Assert.Equal(new NotePlacementArgs("11", 1, 15.0 / 16), grid.PlacementAt(new Point(3.98 * pixelsPerSecond, 60)));
    }

    // ── 23. 키음을 지워도 그 번호를 쓰던 노트가 그대로 남는다 ─────────────────

    [Fact]
    public void 쓰이는_키음을_지우려_하면_확인을_받는다()
    {
        var vm = WithNotes(("11", 1, 0.0));
        var wavPath = Path.Combine(_directory, "a.wav");
        File.WriteAllText(wavPath, "x");
        Assert.True(vm.AddWav(wavPath));

        // 방금 추가한 키음(01)을 노트가 쓰고 있다.
        Assert.Equal("01", vm.WavList[0].Key);
        Assert.Equal(1, vm.CountNotesUsingWavKey("01"));

        var asked = false;
        vm.ConfirmAsync = _ => { asked = true; return System.Threading.Tasks.Task.FromResult(false); };

        vm.RemoveWavCommand.Execute(null);

        Assert.True(asked, "확인을 받지 않고 지웠다");
        Assert.Single(vm.WavList);
        Assert.True(vm.Chart.WavTable.ContainsKey("01"));
    }

    [Fact]
    public void 쓰이지_않는_키음은_묻지_않고_지운다()
    {
        var vm = new MainWindowViewModel();
        var wavPath = Path.Combine(_directory, "a.wav");
        File.WriteAllText(wavPath, "x");
        Assert.True(vm.AddWav(wavPath));

        var asked = false;
        vm.ConfirmAsync = _ => { asked = true; return System.Threading.Tasks.Task.FromResult(true); };

        vm.RemoveWavCommand.Execute(null);

        Assert.False(asked);
        Assert.Empty(vm.WavList);
    }

    [Fact]
    public void 갈래_안에서만_정의된_키음을_지우면_저장_후_다시_열어도_없다()
    {
        var path = Path.Combine(_directory, "cond.bms");
        File.WriteAllText(path, "#BPM 120\n#RANDOM 2\n#IF 1\n#WAV01 a.wav\n#ENDIF\n#IF 2\n#WAV01 b.wav\n#ENDIF\n#ENDRANDOM\n");

        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        vm.SelectedWavItem = Assert.Single(vm.WavList);
        vm.RemoveWavCommand.Execute(null);
        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);

        Assert.DoesNotContain("#WAV", File.ReadAllText(path));
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        Assert.Empty(vm.WavList);
    }

    // ── 갈래(#IF) 안 노트의 이동·복제 (v0.2.48) ───────────────────────────────

    private MainWindowViewModel LoadBranchChart(string body)
    {
        var path = Path.Combine(_directory, "branch.bms");
        File.WriteAllText(path, "#BPM 120\n#WAV01 a.wav\n" + body);
        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        return vm;
    }

    private const string TwoBranches = "#RANDOM 2\n#IF 1\n#00111:01\n#ENDIF\n#IF 2\n#00111:01\n#ENDIF\n#ENDRANDOM\n";

    [Fact]
    public void 복제한_노트는_원본과_같은_갈래에_남는다()
    {
        var vm = LoadBranchChart(TwoBranches);

        var result = vm.CopyNotesByMeasureOffset(vm.Notes, 2);

        // 두 갈래의 같은 자리는 겹친 것이 아니므로 둘 다 복제된다.
        Assert.Equal(new NoteCopyResult(2, 0, 0), result);
        var path = Path.Combine(_directory, "saved.bms");
        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);
        var text = File.ReadAllText(path).Replace("\r\n", "\n");
        Assert.Contains("#IF 1\n#00111:01\n#00311:01\n#ENDIF", text);
        Assert.Contains("#IF 2\n#00111:01\n#00311:01\n#ENDIF", text);
    }

    [Fact]
    public void 두_갈래가_같은_자리를_써도_함께_옮길_수_있다()
    {
        var vm = LoadBranchChart(TwoBranches);

        vm.SetNoteSelection(vm.Notes);
        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.All(vm.Notes, note => Assert.Equal("12", note.LaneId));
    }

    [Fact]
    public void 갈래_노트는_블록_밖_노트_위로는_옮기지_않는다()
    {
        var vm = LoadBranchChart("#00112:01\n#RANDOM 2\n#IF 1\n#00111:01\n#ENDIF\n#ENDRANDOM\n");

        vm.SetNoteSelection(vm.Notes.Where(note => note.BranchId > 0).ToArray());
        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.Equal("11", vm.Notes.Single(note => note.BranchId > 0).LaneId);
        Assert.Equal(new NoteCopyResult(1, 0, 0), vm.CopyNotesByMeasureOffset(vm.SelectedNotes, 1));
    }

    [Fact]
    public void 파일에서부터_겹쳐_있던_노트가_섞여도_선택을_옮길_수_있다()
    {
        var vm = LoadBranchChart("#00111:01\n#00111:01\n#00211:01\n");

        vm.SetNoteSelection(vm.Notes);
        vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.Equal(3, vm.Notes.Count(note => note.LaneId == "12"));
    }

    // ── 29. 노트 배치·삭제 시 Notes 컬렉션 참조가 갱신되어 UI가 다시 그려진다 ───

    [Fact]
    public void 노트_배치시_Notes_참조가_바뀌어_Avalonia_바인딩이_갱신된다()
    {
        var vm = new MainWindowViewModel();
        var wavPath = Path.Combine(_directory, "hit.wav");
        File.WriteAllText(wavPath, "dummy");
        vm.AddWav(wavPath);
        Assert.NotNull(vm.SelectedWavItem);

        var initialNotes = vm.Notes;
        var propertyChangedFired = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.Notes))
                propertyChangedFired = true;
        };

        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));

        Assert.True(propertyChangedFired, "Notes PropertyChanged 알림이 발생하지 않았습니다");
        Assert.Single(vm.Notes);
        Assert.NotSame(initialNotes, vm.Notes);
    }

    [Fact]
    public void 노트_삭제시_Notes_참조가_바뀌어_Avalonia_바인딩이_갱신된다()
    {
        var vm = WithNotes(("11", 1, 0.0));
        var initialNotes = vm.Notes;
        var propertyChangedFired = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.Notes))
                propertyChangedFired = true;
        };

        vm.RemoveNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));

        Assert.True(propertyChangedFired, "Notes PropertyChanged 알림이 발생하지 않았습니다");
        Assert.Empty(vm.Notes);
        Assert.NotSame(initialNotes, vm.Notes);
    }

    [Fact]
    public void 재생용_시각_정렬은_같은_시각이면_원래_순서를_지킨다()
    {
        var notes = new[]
        {
            new BmsNote { Measure = 2, Position = 0.5, LaneId = "11", WavKey = "01" },
            new BmsNote { Measure = 1, Position = 0.25, LaneId = "12", WavKey = "02" },
            new BmsNote { Measure = 2, Position = 0.5, LaneId = "13", WavKey = "03" },
            new BmsNote { Measure = 0, Position = 0.0, LaneId = "14", WavKey = "04" },
            new BmsNote { Measure = 1, Position = 0.25, LaneId = "15", WavKey = "05" },
        };

        var sorted = MainWindowViewModel.SortByTimeStable(notes);
        var expected = notes.OrderBy(n => n.Measure + n.Position).ToArray();

        Assert.Equal(expected, sorted);
        Assert.Equal(new[] { "04", "02", "05", "01", "03" }, sorted.Select(n => n.WavKey));
        Assert.Empty(MainWindowViewModel.SortByTimeStable(Array.Empty<BmsNote>()));
    }

    [Fact]
    public void 새_키음_번호는_자릿수나_대소문자만_다른_기존_번호와_겹치지_않는다()
    {
        // 3자리 차트에 2자리 "01" 과 소문자 "00a" 가 섞여 있다. 문자열로만 보면 "001"·"00A" 가 비어 보이지만
        // 저장하면 폭·대문자가 맞춰져 같은 번호가 된다.
        var vm = new MainWindowViewModel();
        vm.Chart.WavTable["01"] = "one.wav";
        vm.Chart.WavTable["002"] = "two.wav";
        for (var value = 3; value <= 9; value++)
            vm.Chart.WavTable[$"00{value}"] = $"{value}.wav";
        vm.Chart.WavTable["00a"] = "ten.wav";

        var wavPath = Path.Combine(_directory, "new.wav");
        File.WriteAllText(wavPath, "x");
        Assert.True(vm.AddWav(wavPath));

        Assert.Equal("00B", vm.WavList[^1].Key);
    }

    [Fact]
    public void 재생용_시각_정렬은_동률이_많은_큰_차트에서도_OrderBy_와_순서가_같다()
    {
        // 화음(같은 시각)이 잔뜩 있는 2만 개. 키 정렬 뒤 동률 구간만 원래 순서로 맞추는 방식이
        // 안정 정렬인 OrderBy 와 한 칸도 다르지 않아야 한다. NaN·-0.0 도 섞는다.
        var random = new Random(42);
        var notes = Enumerable.Range(0, 20000)
            .Select(i => new BmsNote
            {
                Measure = random.Next(0, 200),
                Position = random.Next(0, 8) / 8.0,
                LaneId = "11",
                WavKey = i.ToString(System.Globalization.CultureInfo.InvariantCulture),
            })
            .ToList();
        notes[10].Measure = 0; notes[10].Position = -0.0;
        notes[11].Measure = 0; notes[11].Position = 0.0;
        notes[12].Position = double.NaN;
        notes[13].Position = double.NaN;

        var expected = notes.OrderBy(n => n.Measure + n.Position).ToArray();
        var sorted = MainWindowViewModel.SortByTimeStable(notes);

        Assert.Equal(expected, sorted);
    }

    // ── v0.2.52: 조용히 틀리는 자리 ────────────────────────────────────────────

    private MainWindowViewModel LoadText(string content)
    {
        var path = Path.Combine(_directory, "text.bms");
        File.WriteAllText(path, content);
        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        return vm;
    }

    [Theory]
    [InlineData("ㅁ1", "ZZ")]
    [InlineData("01", "0!")]
    [InlineData("0001", "ZZ")]
    public void 번호_범위를_잘못_적으면_검색_창이_아무것도_지우거나_바꾸지_않는다(string from, string to)
    {
        using var vm = LoadText("#BPM 120\r\n#WAV01 a.wav\r\n#WAV02 b.wav\r\n#00111:01020102\r\n");
        using var search = new NoteSearchViewModel(vm) { WavKeyFrom = from, WavKeyTo = to, ReplacementWavKey = "02" };

        search.DeleteMatchesCommand.Execute(null);
        Assert.Contains("읽을 수 없습니다", search.StatusMessage);
        search.ReplaceWavKeyCommand.Execute(null);
        search.CopyMatchesCommand.Execute(null);
        search.SelectMatchesCommand.Execute(null);

        Assert.Equal(new[] { "01", "02", "01", "02" }, vm.Chart.Notes.Select(n => n.WavKey));
        Assert.Empty(vm.SelectedNotes);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void 번호_범위를_비워_두면_제한_없이_찾는다()
    {
        using var vm = LoadText("#BPM 120\r\n#WAV01 a.wav\r\n#00111:01020102\r\n");
        using var search = new NoteSearchViewModel(vm) { WavKeyFrom = " ", WavKeyTo = "01" };

        Assert.Equal(2, search.FindMatches().Count);

        search.WavKeyTo = "";
        Assert.Equal(4, search.FindMatches().Count);
    }

    [Fact]
    public void 같은_번호가_두_번_정의된_키음을_하나_지워도_남은_정의가_소리를_낸다()
    {
        using var vm = LoadText("#BPM 120\r\n#WAV01 old.wav\r\n#WAV01 new.wav\r\n#00111:01\r\n");
        Assert.Equal(2, vm.WavList.Count);

        // 물어볼 길이 없어도(ConfirmAsync 없음) 지워진다. 유령 노트가 생기지 않기 때문이다.
        vm.SelectedWavItem = vm.WavList[1];
        vm.RemoveWavCommand.Execute(null);

        Assert.Equal("old.wav", Path.GetFileName(vm.Chart.WavTable["01"]));
        Assert.Equal("old.wav", Assert.Single(vm.WavList).FileName);

        // 마지막 하나는 예전처럼 확인 없이는 지우지 않는다.
        vm.SelectedWavItem = vm.WavList[0];
        vm.RemoveWavCommand.Execute(null);
        Assert.Single(vm.WavList);
    }
}
