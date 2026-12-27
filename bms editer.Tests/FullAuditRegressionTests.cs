using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using bms_editer.Views;
using Xunit;

namespace bms_editer.Tests;

// 2026-12-18 전체 감사에서 찾아 고친 결함의 회귀 테스트.
// 고친 코드를 되돌리면 창·격자 정렬·폴더 열기 테스트가 실패하는 것을 확인했다.
public sealed class FullAuditRegressionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "bms-editer-tests", Path.GetRandomFileName());

    public FullAuditRegressionTests() => Directory.CreateDirectory(_directory);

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

    private static void RunOnUiThread(Action body) =>
        HeadlessUnitTestSession
            .GetOrStartForAssembly(typeof(FullAuditRegressionTests).Assembly)
            .Dispatch(body, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

    private static void Pump()
    {
        for (var i = 0; i < 5; i++)
            Dispatcher.UIThread.RunJobs();
    }

    private string WriteChart(string name, string text)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    // ── 오프셋 슬라이더가 ±200ms 밖의 값을 잘라 쓰던 문제 ─────────────────────
    //
    // 슬라이더가 AudioOffsetMs 에 바로 묶여 있었다. Avalonia 슬라이더는 범위(±200) 밖 값을 끝으로 잘라
    // 바인딩으로 되돌려 쓴다. 그래서 뷰어가 적은 #BMSEDITER_OFFSET 350 을 열면 창이 뜨자마자 200 으로 바뀌고,
    // 아무것도 안 고쳤는데 "저장 안 한 변경"이 생겼다. 저장하면 오프셋이 조용히 150ms 어긋났다.
    [Fact]
    public void 슬라이더_범위_밖_오프셋을_열어도_값이_바뀌지_않고_더러워지지_않는다() => RunOnUiThread(() =>
    {
        var path = WriteChart("offset.bms",
            "#TITLE 오프셋\n#BPM 120\n#BMSEDITER_OFFSET 350\n#WAV01 a.wav\n#00111:01000000\n");

        var window = new MainWindow();
        var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);
        window.Show();
        Pump();

        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        Pump();

        Assert.Equal(350, vm.AudioOffsetMs, 6);
        Assert.Equal(350, vm.Chart.Header.AudioOffsetMs, 6);
        Assert.False(vm.IsDirty);

        // 슬라이더는 끝에 머문다.
        var slider = window.GetVisualDescendants().OfType<Slider>()
            .Single(s => s.Minimum == -MainWindowViewModel.AudioOffsetSliderLimitMs && s.Maximum == MainWindowViewModel.AudioOffsetSliderLimitMs);
        Assert.Equal(MainWindowViewModel.AudioOffsetSliderLimitMs, slider.Value, 6);

        // 음수 쪽도 같다.
        vm.AudioOffsetMs = -1234.5;
        Pump();
        Assert.Equal(-1234.5, vm.AudioOffsetMs, 6);
        Assert.Equal(-MainWindowViewModel.AudioOffsetSliderLimitMs, slider.Value, 6);

        // 슬라이더를 범위 안으로 움직이면 실제 값이 그대로 따라간다.
        slider.Value = 42;
        Pump();
        Assert.Equal(42, vm.AudioOffsetMs, 6);

        vm.MarkClean();
        window.Close();
        vm.Dispose();
    });

    [Fact]
    public void 오프셋_슬라이더_대리_속성은_잘라_보여주고_범위_밖_입력은_무시하지_않는다()
    {
        using var vm = new MainWindowViewModel { AudioOffsetMs = 250 };

        Assert.Equal(MainWindowViewModel.AudioOffsetSliderLimitMs, vm.AudioOffsetSliderMs);

        // 슬라이더가 잘린 값을 되돌려 써도 실제 값은 그대로다.
        vm.AudioOffsetSliderMs = MainWindowViewModel.AudioOffsetSliderLimitMs;
        Assert.Equal(250, vm.AudioOffsetMs);

        vm.AudioOffsetSliderMs = double.NaN;
        Assert.Equal(250, vm.AudioOffsetMs);

        vm.AudioOffsetSliderMs = -10;
        Assert.Equal(-10, vm.AudioOffsetMs);
        Assert.Equal(-10, vm.AudioOffsetSliderMs);
    }

    // ── 격자 정렬이 선택 노트끼리 겹쳐 쌓던 문제 ─────────────────────────────
    //
    // 선택 노트를 시각 순으로 돌며 자리를 잡았는데, 이미 격자 위에 있는 선택 노트는 그 차례가 와야 자리를 잡았다.
    // 그보다 앞선 선택 노트가 같은 자리로 반올림되면 그대로 겹쳐 올라갔고, 같은 자리의 두 노트는 저장 때 하나만 남았다.
    [Fact]
    public void 격자_정렬은_이미_격자_위에_있는_선택_노트_위로_겹치지_않는다()
    {
        using var vm = new MainWindowViewModel();
        vm.Chart.WavTable["01"] = "a.wav";
        vm.WavList.Add(new BmsWavItem { Key = "01", FilePath = "a.wav" });
        var early = new BmsNote { Measure = 1, LaneId = "11", Position = 0.055, WavKey = "01" };
        var onGrid = new BmsNote { Measure = 1, LaneId = "11", Position = 0.0625, WavKey = "01" };
        var other = new BmsNote { Measure = 1, LaneId = "11", Position = 0.26, WavKey = "01" };
        vm.Chart.Notes.Add(early);
        vm.Chart.Notes.Add(onGrid);
        vm.Chart.Notes.Add(other);
        vm.MeasureCount = 32;
        vm.BeatSplit = 16;
        vm.MarkClean();

        vm.SetNoteSelection(new[] { early, onGrid, other });
        vm.QuantizeSelectedNotesCommand.Execute(null);

        // 겹칠 노트는 제자리에 남고, 나머지는 격자로 간다.
        Assert.Equal(0.055, early.Position, 12);
        Assert.Equal(0.0625, onGrid.Position, 12);
        Assert.Equal(0.25, other.Position, 12);
        Assert.Contains("겹침 1개", vm.DocumentNotice);

        var positions = vm.Chart.Notes.Select(n => (n.Measure, n.LaneId, Math.Round(n.Position, 9))).ToList();
        Assert.Equal(positions.Count, positions.Distinct().Count());

        // 저장했다 다시 열어도 세 노트가 모두 남는다.
        var path = Path.Combine(_directory, "quantized.bms");
        Assert.True(vm.SaveBms(path), vm.LastErrorMessage);
        Assert.Equal(3, BmsParser.Parse(path).Chart.Notes.Count);

        // 되돌리기로 원래 자리로 돌아간다.
        Assert.True(vm.UndoCommand.CanExecute(null));
        vm.UndoCommand.Execute(null);
        Assert.Equal(new[] { 0.055, 0.0625, 0.26 }, vm.Chart.Notes.Select(n => n.Position).OrderBy(p => p).ToArray());
    }

    // ── 읽을 수 없는 폴더를 열면 아무 안내 없이 끝나던 문제 ───────────────────
    //
    // 폴더 목록을 읽다 난 예외가 처리기의 catch 까지 올라가 오류 기록에만 남았다. 화면에는 아무것도 뜨지 않았다.
    [Fact]
    public async Task 읽을_수_없는_폴더를_열면_이유를_알리고_작업을_그대로_둔다() =>
        await HeadlessUnitTestSession
            .GetOrStartForAssembly(typeof(FullAuditRegressionTests).Assembly)
            .Dispatch(async () =>
            {
                var original = WriteChart("work.bms", "#TITLE 작업 중\n#BPM 120\n#WAV01 a.wav\n#00111:01\n");
                var vm = new MainWindowViewModel();
                Assert.True(vm.LoadBms(original), vm.LastErrorMessage);

                var window = new MainWindow { DataContext = vm };
                var store = new DocumentSnapshotStore(Path.Combine(_directory, "recovery"), "audit", _ => false, () => DateTime.UtcNow);
                window.EnableSafety(store);
                window.Show();
                Pump();

                var missing = Path.Combine(_directory, "지워진 폴더");
                var opening = window.LoadFolderMediaAsync(vm, missing);
                Pump();

                var dialog = Assert.Single(window.OwnedWindows.OfType<ConfirmWindow>());
                var text = string.Join("\n", dialog.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
                Assert.Contains("폴더를 읽지 못했습니다", text);
                Assert.Contains(missing, text);
                dialog.Close();
                await opening;

                Assert.Equal(original, vm.CurrentFilePath);
                Assert.Equal("작업 중", vm.Title);
                Assert.NotEmpty(Directory.EnumerateFiles(store.LogDirectory, "*", SearchOption.AllDirectories));

                vm.MarkClean();
                window.Close();
                vm.Dispose();
                return true;
            }, CancellationToken.None);

    // ── 곡 제목이 Windows 예약 장치명·끝 점일 때 저장 파일명 회피 ────────────
    [Theory]
    [InlineData(null, "chart")]
    [InlineData("   ", "chart")]
    [InlineData("...", "chart")]
    [InlineData("CON", "_CON")]
    [InlineData("prn", "_prn")]
    [InlineData("AUX", "_AUX")]
    [InlineData("NUL", "_NUL")]
    [InlineData("CONIN$", "_CONIN$")]
    [InlineData("CONOUT$", "_CONOUT$")]
    [InlineData("COM1", "_COM1")]
    [InlineData("LPT9", "_LPT9")]
    [InlineData("con.mix", "_con.mix")]
    [InlineData("COM1 .live", "_COM1 .live")]
    [InlineData("song. ", "song")]
    [InlineData("a:b?c/d", "a_b_c_d")]
    [InlineData("COM0", "COM0")]
    public void 저장_파일명은_Windows_예약_장치명과_끝_점을_안전하게_정규화한다(string? title, string expected)
    {
        Assert.Equal(expected, MainWindow.ToSafeFileName(title));
    }

    // ── 맥이 USB·네트워크 폴더에 남기는 부속 파일(._song.ogg)을 진짜 음원·차트로 고르지 않는다 ─────
    [Fact]
    public void 폴더를_열_때_맥_부속_파일은_고르지_않는다()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bms-editer-mac-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var name in new[] { "._song.ogg", "song.ogg", "._a.bms" })
                File.WriteAllText(Path.Combine(folder, name), "");

            Assert.Equal(new[] { Path.Combine(folder, "song.ogg") }, MainWindow.FindFilesInFolder(folder, new[] { ".ogg" }));
            Assert.Empty(MainWindow.FindFilesInFolder(folder, new[] { ".bms" }));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // ── 비그레고리력 로캘에서도 오류·스냅숏 파일명 연도는 그레고리력 기준 ─────
    [Fact]
    public void 오류_기록과_스냅숏_파일명은_현재_문화권과_무관하게_InvariantCulture_타임스탬프를_쓴다()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("th-TH");

            var logDir = Path.Combine(_directory, "logs");
            var logPath = ErrorLog.Write(logDir, new InvalidOperationException("th-test-" + Guid.NewGuid()), "audit");
            Assert.NotNull(logPath);
            Assert.StartsWith("error-20", Path.GetFileName(logPath!));

            var fixedUtc = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
            var store = new DocumentSnapshotStore(Path.Combine(_directory, "snap-th"), "audit", _ => false, () => fixedUtc);
            var snapshot = store.WriteSnapshot(null, "#TITLE test\n", new UTF8Encoding(false));
            Assert.StartsWith("2026", Path.GetFileName(snapshot.SnapshotPath));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
