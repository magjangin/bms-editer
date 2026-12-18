using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 함께 쓰는 뷰어 앱들이 내보내는 BMS 를 그대로 열고 저장할 수 있는지.
//
// 뷰어는 한 마디를 최대 768칸으로 나눈 데이터 줄을 쓰고, `#BMSEDITER_PROFILE` 바로 아래에
// `#BMSEDITER_OFFSET <ms>` 를 적는다. 에디터의 저장 격자는 1/1920 마디라 768 이 나누어떨어지지 않는
// 자리(같은 마디·레인에 다른 분할이 섞여 최소공배수가 1920 을 넘을 때)만 1/1920 안에서 반올림될 수 있다.
public sealed class ViewerExportCompatibilityTests : IDisposable
{
    private const int ViewerDivisions = 768;
    private const double WriterGrid = 1.0 / 1920;

    // 768칸 줄에 찍을 칸 번호. 1·5·767 은 768 의 약분이 안 되는 자리, 384 는 정확히 절반이다.
    private static readonly int[] ViewerSlots = [1, 5, 96, 383, 384, 767];

    private readonly string _directory = Directory.CreateTempSubdirectory("bms-viewer-export-").FullName;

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

    private static string BuildSlotLine(int divisions, IReadOnlyDictionary<int, string> keysBySlot)
    {
        var sb = new StringBuilder(divisions * 2);
        for (var i = 0; i < divisions; i++)
            sb.Append(keysBySlot.TryGetValue(i, out var key) ? key : "00");
        return sb.ToString();
    }

    private string WriteViewerExport()
    {
        var pureLine = BuildSlotLine(ViewerDivisions, ViewerSlots.ToDictionary(slot => slot, _ => "01"));

        // 같은 마디·레인에 768칸 줄과 5칸 줄이 함께 있으면 최소공배수가 3840 이라 저장 격자 1920 으로 반올림된다.
        var mixedLine = BuildSlotLine(ViewerDivisions, new Dictionary<int, string> { [1] = "02", [383] = "02", [767] = "02" });

        var lines = new[]
        {
            "#PLAYER 1",
            "#TITLE viewer export",
            "#BPM 150",
            "#BMSEDITER_PROFILE muse_dash",
            "#BMSEDITER_OFFSET -37.25",
            "#WAV01 a.wav",
            "#WAV02 b.wav",
            "",
            $"#00111:{pureLine}",
            $"#00212:{mixedLine}",
            "#00212:0000030000",
        };

        var path = Path.Combine(_directory, "viewer.bms");
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        return path;
    }

    private static List<BmsNote> NotesAt(BmsChart chart, int measure, string lane) =>
        chart.Notes.Where(n => n.Measure == measure && n.LaneId == lane).OrderBy(n => n.Position).ToList();

    [Fact]
    public void 뷰어가_내보낸_768칸_줄과_오프셋_헤더를_정확히_읽는다()
    {
        var parsed = BmsParser.Parse(WriteViewerExport());

        Assert.Equal(-37.25, parsed.Chart.Header.AudioOffsetMs, 6);
        Assert.Equal("muse_dash", parsed.Chart.Header.ProfileId);

        var pure = NotesAt(parsed.Chart, 1, "11");
        Assert.Equal(ViewerSlots.Length, pure.Count);
        for (var i = 0; i < ViewerSlots.Length; i++)
            Assert.Equal((double)ViewerSlots[i] / ViewerDivisions, pure[i].Position, 12);

        var mixed = NotesAt(parsed.Chart, 2, "12");
        Assert.Equal(new[] { 1.0 / 768, 383.0 / 768, 2.0 / 5, 767.0 / 768 }.OrderBy(p => p), mixed.Select(n => n.Position), new ToleranceComparer(1e-12));

        // 오프셋·프로파일 헤더가 모르는 줄로 남아 저장할 때 두 번 쓰이지 않아야 한다.
        Assert.DoesNotContain(parsed.Chart.PreservedLines, raw => raw.Text.Contains("BMSEDITER_", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void 뷰어가_내보낸_차트를_저장했다_다시_열어도_위치와_오프셋이_유지된다()
    {
        var path = WriteViewerExport();
        var first = BmsParser.Parse(path);
        var header = first.Chart.Header;

        var text = BmsWriter.Write(
            first.Chart, header.Title, header.Artist, header.Genre, first.Bpm, header.Player - 1, header.Rank, header.Level,
            first.WavItems, path);

        // 뷰어가 쓰는 순서대로 프로파일 바로 아래에 오프셋을 둔다. 뷰어 내보내기를 열었다 저장해도 줄이 뒤바뀌지 않는다.
        var lines = text.Split(["\r\n", "\n"], StringSplitOptions.None);
        var profileLine = Array.FindIndex(lines, l => l.StartsWith("#BMSEDITER_PROFILE", StringComparison.Ordinal));
        Assert.True(profileLine >= 0, text);
        Assert.Equal("#BMSEDITER_OFFSET -37.25", lines[profileLine + 1]);
        Assert.Single(lines, l => l.StartsWith("#BMSEDITER_OFFSET", StringComparison.Ordinal));

        var savedPath = Path.Combine(_directory, "saved.bms");
        File.WriteAllText(savedPath, text, new UTF8Encoding(false));
        var second = BmsParser.Parse(savedPath);

        Assert.Equal(-37.25, second.Chart.Header.AudioOffsetMs, 6);
        Assert.Equal("muse_dash", second.Chart.Header.ProfileId);

        // 768칸만 있는 줄은 저장 격자 안에서 정확히 나타낼 수 있다. 반올림 없이 그대로 돌아와야 한다.
        var pureBefore = NotesAt(first.Chart, 1, "11");
        var pureAfter = NotesAt(second.Chart, 1, "11");
        Assert.Equal(pureBefore.Count, pureAfter.Count);
        for (var i = 0; i < pureBefore.Count; i++)
        {
            Assert.Equal(pureBefore[i].Position, pureAfter[i].Position, 12);
            Assert.Equal(pureBefore[i].WavKey, pureAfter[i].WavKey);
        }

        // 다른 분할이 섞인 줄은 1/1920 격자로 반올림될 수 있지만 그 안에 머물러야 하고, 노트 수와 순서는 그대로다.
        var mixedBefore = NotesAt(first.Chart, 2, "12");
        var mixedAfter = NotesAt(second.Chart, 2, "12");
        Assert.Equal(mixedBefore.Count, mixedAfter.Count);
        for (var i = 0; i < mixedBefore.Count; i++)
        {
            Assert.InRange(Math.Abs(mixedBefore[i].Position - mixedAfter[i].Position), 0, WriterGrid + 1e-12);
            Assert.Equal(mixedBefore[i].WavKey, mixedAfter[i].WavKey);
        }

        // 한 번 저장 격자에 맞춘 뒤로는 다시 저장해도 더 움직이지 않는다.
        // (글자는 달라질 수 있다. 반올림된 자리가 더 작은 분할로 나타내지면 저장기는 그 분할을 고른다.)
        var h2 = second.Chart.Header;
        var again = BmsWriter.Write(
            second.Chart, h2.Title, h2.Artist, h2.Genre, second.Bpm, h2.Player - 1, h2.Rank, h2.Level, second.WavItems, savedPath);
        var againPath = Path.Combine(_directory, "saved-again.bms");
        File.WriteAllText(againPath, again, new UTF8Encoding(false));
        var third = BmsParser.Parse(againPath);
        Assert.Equal(-37.25, third.Chart.Header.AudioOffsetMs, 6);
        foreach (var (measure, lane) in new[] { (1, "11"), (2, "12") })
        {
            var before = NotesAt(second.Chart, measure, lane);
            var after = NotesAt(third.Chart, measure, lane);
            Assert.Equal(before.Count, after.Count);
            for (var i = 0; i < before.Count; i++)
            {
                Assert.Equal(before[i].Position, after[i].Position, 12);
                Assert.Equal(before[i].WavKey, after[i].WavKey);
            }
        }
    }

    [Fact]
    public void 뷰어_내보내기를_문서로_열고_저장해도_오프셋이_유지된다()
    {
        var path = WriteViewerExport();

        var owner = new MainWindowViewModel();
        try
        {
            Assert.True(owner.LoadBms(path), owner.LastErrorMessage);
            Assert.Equal(-37.25, owner.AudioOffsetMs, 6);
            Assert.False(owner.IsDirty);

            var savedPath = Path.Combine(_directory, "saved-from-document.bms");
            Assert.True(owner.SaveBms(savedPath), owner.LastErrorMessage);

            var reloaded = new MainWindowViewModel();
            try
            {
                Assert.True(reloaded.LoadBms(savedPath), reloaded.LastErrorMessage);
                Assert.Equal(-37.25, reloaded.AudioOffsetMs, 6);
                Assert.Equal(owner.Chart.Notes.Count, reloaded.Chart.Notes.Count);
                reloaded.MarkClean();
            }
            finally
            {
                reloaded.Dispose();
            }

            owner.MarkClean();
        }
        finally
        {
            owner.Dispose();
        }
    }

    private sealed class ToleranceComparer(double tolerance) : IEqualityComparer<double>
    {
        public bool Equals(double x, double y) => Math.Abs(x - y) <= tolerance;
        public int GetHashCode(double obj) => 0;
    }
}
