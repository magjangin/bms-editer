using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 2026-11-23 감사에서 고친 것들.
// 1) 여러 마디에 걸친 #IF 블록 사이로 블록 밖 줄이 끼어들어 조건부가 되던 저장 순서.
// 2) #WAV 에 .wav 로 적혀 있지만 실제로는 .ogg 만 있는 키음(BMS 플레이어 관례).
public sealed class ConditionalAndMediaFallbackTests : IDisposable
{
    private readonly string _directory;

    public ConditionalAndMediaFallbackTests()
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
        }
    }

    private string WriteChart(string content)
    {
        var path = Path.Combine(_directory, "chart.bms");
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    private static string[] Lines(string text) =>
        text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();

    [Fact]
    public void 여러_마디에_걸친_IF_블록_안으로_블록_밖_줄이_끼어들지_않는다()
    {
        var path = WriteChart(
            "#TITLE t\n#BPM 120\n#WAV01 a.wav\n" +
            "#00101:01\n#00201:01\n" +
            "#RANDOM 2\n#IF 1\n#00211:01\n#00311:01\n#ENDIF\n#ENDRANDOM\n" +
            "#00301:01\n");

        var parsed = BmsParser.Parse(path);
        var text = BmsWriter.Write(parsed.Chart, "t", "", "", 120, 0, 2, "", parsed.WavItems, path);
        var lines = Lines(text);

        var ifIndex = Array.IndexOf(lines, "#IF 1");
        var endIfIndex = Array.IndexOf(lines, "#ENDIF");
        Assert.True(ifIndex >= 0 && endIfIndex > ifIndex, text);

        // 블록 밖 BGM 줄은 블록 안에 있으면 안 된다.
        var bgmIndex = Array.IndexOf(lines, "#00301:01");
        Assert.True(bgmIndex >= 0, text);
        Assert.False(bgmIndex > ifIndex && bgmIndex < endIfIndex, text);

        // 갈래 노트는 블록 안에 남는다.
        var branchNote = Array.FindIndex(lines, l => l.StartsWith("#00311:", StringComparison.Ordinal));
        Assert.True(branchNote > ifIndex && branchNote < endIfIndex, text);
        Assert.True(Array.IndexOf(lines, "#ENDRANDOM") > endIfIndex, text);
    }

    [Fact]
    public void 갈래_노트를_다른_마디로_옮겨도_블록_안에_남는다()
    {
        var path = WriteChart(
            "#TITLE t\n#BPM 120\n#WAV01 a.wav\n" +
            "#RANDOM 2\n#IF 1\n#00111:01\n#ENDIF\n#ENDRANDOM\n");

        var parsed = BmsParser.Parse(path);
        var note = Assert.Single(parsed.Chart.Notes);
        note.Measure = 7;
        note.SourceLineOrder = 0;

        var text = BmsWriter.Write(parsed.Chart, "t", "", "", 120, 0, 2, "", parsed.WavItems, path);
        var lines = Lines(text);

        var ifIndex = Array.IndexOf(lines, "#IF 1");
        var endIfIndex = Array.IndexOf(lines, "#ENDIF");
        var moved = Array.FindIndex(lines, l => l.StartsWith("#00711:", StringComparison.Ordinal));
        Assert.True(moved > ifIndex && moved < endIfIndex, text);
    }

    [Fact]
    public void wav로_적힌_키음이_ogg로만_있으면_ogg를_쓰되_저장은_원문을_지킨다()
    {
        File.WriteAllText(Path.Combine(_directory, "kick.ogg"), "not really audio");
        var path = WriteChart("#TITLE t\n#BPM 120\n#WAV01 kick.wav\n#00111:01\n");

        var parsed = BmsParser.Parse(path);
        var wav = Assert.Single(parsed.WavItems);

        Assert.Equal(Path.Combine(_directory, "kick.ogg"), wav.FilePath);
        Assert.True(wav.IsPathGuessed);

        var text = BmsWriter.Write(parsed.Chart, "t", "", "", 120, 0, 2, "", parsed.WavItems, path);
        Assert.Contains("#WAV01 kick.wav", text);
    }

    [Fact]
    public void 적힌_파일이_있으면_확장자를_바꿔_찾지_않는다()
    {
        File.WriteAllText(Path.Combine(_directory, "kick.wav"), "a");
        File.WriteAllText(Path.Combine(_directory, "kick.ogg"), "b");
        var path = WriteChart("#TITLE t\n#BPM 120\n#WAV01 kick.wav\n");

        var wav = Assert.Single(BmsParser.Parse(path).WavItems);

        Assert.Equal(Path.Combine(_directory, "kick.wav"), wav.FilePath);
        Assert.False(wav.IsPathGuessed);
    }

    [Fact]
    public void 오디오가_아닌_확장자는_다른_이름으로_바꿔_찾지_않는다()
    {
        File.WriteAllText(Path.Combine(_directory, "intro.ogg"), "a");
        var path = WriteChart("#TITLE t\n#BPM 120\n#WAV01 intro.mp4\n");

        var wav = Assert.Single(BmsParser.Parse(path).WavItems);

        Assert.EndsWith("intro.mp4", wav.FilePath);
    }

    [Fact]
    public void 차트_폴더_파일_목록으로_찾은_키음_경로는_예전_File_Exists_결과와_같다()
    {
        // 차트 폴더 바로 아래 파일은 한 번 나열한 목록에서 찾는다. 대소문자·하위 폴더·확장자 대체·
        // 하위 폴더 색인·없는 파일이 모두 예전과 같은 경로로 풀려야 한다.
        File.WriteAllText(Path.Combine(_directory, "Kick.WAV"), "x");
        File.WriteAllText(Path.Combine(_directory, "snare.ogg"), "x");
        Directory.CreateDirectory(Path.Combine(_directory, "sub"));
        File.WriteAllText(Path.Combine(_directory, "sub", "hat.wav"), "x");
        File.WriteAllText(Path.Combine(_directory, "sub", "deep.wav"), "x");

        var parsed = BmsParser.Parse(WriteChart(
            "#WAV01 kick.wav\r\n#WAV02 snare.wav\r\n#WAV03 sub/hat.wav\r\n#WAV04 deep.wav\r\n#WAV05 none.wav\r\n"));
        var items = parsed.WavItems.ToDictionary(item => item.Key);

        Assert.Equal(Path.Combine(_directory, "kick.wav"), items["01"].FilePath, ignoreCase: true);
        Assert.False(items["01"].IsPathGuessed);
        Assert.Equal(Path.Combine(_directory, "snare.ogg"), items["02"].FilePath);
        Assert.True(items["02"].IsPathGuessed);
        Assert.Equal(Path.GetFullPath(Path.Combine(_directory, "sub/hat.wav")), items["03"].FilePath);
        Assert.False(items["03"].IsPathGuessed);
        Assert.Equal(Path.Combine(_directory, "sub", "deep.wav"), items["04"].FilePath);
        Assert.True(items["04"].IsPathGuessed);
        Assert.Equal(Path.Combine(_directory, "none.wav"), items["05"].FilePath);
        Assert.False(items["05"].IsPathGuessed);

        // 파서가 넘긴 존재 여부(IsMissing)도 FilePath 세터가 File.Exists 로 구하던 값과 같아야 한다.
        foreach (var item in parsed.WavItems)
            Assert.Equal(!File.Exists(item.FilePath), item.IsMissing);
        Assert.True(items["05"].IsMissing);
        Assert.False(items["04"].IsMissing);
    }

    [Fact]
    public void 키음_목록의_파일_없음_표시는_다시_확인하면_실제_상태를_따른다()
    {
        // 파서가 넣은 존재 여부는 열 때의 값이다. 나중에 파일이 생기면 RefreshFileStatus 로 갱신된다.
        var parsed = BmsParser.Parse(WriteChart("#WAV01 later.wav\r\n"));
        var item = Assert.Single(parsed.WavItems);
        Assert.True(item.IsMissing);

        File.WriteAllText(Path.Combine(_directory, "later.wav"), "x");
        item.RefreshFileStatus();

        Assert.False(item.IsMissing);
    }

    // ── 갈래 안의 헤더(v0.2.44) ────────────────────────────────────────────────

    private string[] SaveLines(BmsParseResult parsed, string path) =>
        Lines(BmsWriter.Write(parsed.Chart, parsed.Chart.Header.Title, "", "", parsed.Bpm, 0, 2, "", parsed.WavItems, path));

    private static string[] Between(string[] lines, string start, string end)
    {
        var from = Array.IndexOf(lines, start);
        var to = Array.IndexOf(lines, end, from + 1);
        Assert.True(from >= 0 && to > from, string.Join("\n", lines));
        return lines[(from + 1)..to];
    }

    [Fact]
    public void 갈래마다_다른_키음과_BGA_정의가_저장해도_제자리에_남는다()
    {
        File.WriteAllText(Path.Combine(_directory, "b.wav"), "b");
        var path = WriteChart(
            "#TITLE t\n#BPM 120\n#WAV02 b.wav\n" +
            "#RANDOM 2\n" +
            "#IF 1\n#WAV01 a1.wav\n#BMP01 one.bmp\n#BPM01 150\n#00111:01\n#ENDIF\n" +
            "#IF 2\n#WAV01 a2.wav\n#BMP01 two.bmp\n#BPM01 180\n#00111:0001\n#ENDIF\n" +
            "#ENDRANDOM\n");

        var parsed = BmsParser.Parse(path);

        // 화면·재생에는 첫 갈래의 정의를 쓴다.
        Assert.Equal(Path.Combine(_directory, "a1.wav"), parsed.Chart.WavTable["01"]);
        Assert.Equal(150, parsed.Chart.BpmTable["01"]);
        Assert.Equal(["02", "01"], parsed.WavItems.Select(w => w.Key));

        var lines = SaveLines(parsed, path);
        Assert.Equal(["#WAV01 a1.wav", "#BMP01 one.bmp", "#BPM01 150", "#00111:01"], Between(lines, "#IF 1", "#ENDIF"));

        var second = lines[Array.IndexOf(lines, "#IF 2")..];
        Assert.Equal(["#WAV01 a2.wav", "#BMP01 two.bmp", "#BPM01 180", "#00111:0001"], Between(second, "#IF 2", "#ENDIF"));

        // 블록 밖으로 새어 나간 정의가 없다.
        var outside = lines[..Array.IndexOf(lines, "#RANDOM 2")];
        Assert.Contains("#WAV02 b.wav", outside);
        Assert.DoesNotContain(outside, l => l.StartsWith("#WAV01", StringComparison.Ordinal) || l.StartsWith("#BMP01", StringComparison.Ordinal) || l.StartsWith("#BPM01", StringComparison.Ordinal));

        // 한 번 더 열었다 저장해도 같다.
        var again = WriteChart(string.Join("\n", lines));
        Assert.Equal(lines, SaveLines(BmsParser.Parse(again), again));
    }

    [Fact]
    public void 블록_밖_헤더가_갈래_안의_같은_헤더보다_우선한다()
    {
        var path = WriteChart(
            "#TITLE outer\n#BPM 120\n#WAV01 outer.wav\n" +
            "#RANDOM 2\n#IF 2\n#TITLE inner\n#BPM 200\n#WAV01 inner.wav\n#ENDIF\n#ENDRANDOM\n");

        var parsed = BmsParser.Parse(path);
        Assert.Equal("outer", parsed.Chart.Header.Title);
        Assert.Equal(120, parsed.Bpm);
        Assert.Equal("outer.wav", Assert.Single(parsed.WavItems).SourceText);

        var lines = SaveLines(parsed, path);
        Assert.Equal(["#TITLE inner", "#BPM 200", "#WAV01 inner.wav"], Between(lines, "#IF 2", "#ENDIF"));
        Assert.Contains("#TITLE outer", lines);
        Assert.Contains("#WAV01 outer.wav", lines);
    }

    [Fact]
    public void 블록_밖에_없는_헤더는_첫_갈래의_값을_보여_준다()
    {
        var path = WriteChart("#RANDOM 2\n#IF 1\n#TITLE one\n#BPM 150\n#ENDIF\n#IF 2\n#TITLE two\n#BPM 180\n#ENDIF\n#ENDRANDOM\n");

        var parsed = BmsParser.Parse(path);

        Assert.Equal("one", parsed.Chart.Header.Title);
        Assert.Equal(150, parsed.Bpm);
        Assert.Contains("#TITLE two", SaveLines(parsed, path));
    }

    [Fact]
    public void 세_자리로_늘어난_차트는_갈래_안_키음_번호도_같은_자릿수로_쓴다()
    {
        var path = WriteChart("#BPM 120\n#WAV100 x.wav\n#RANDOM 1\n#IF 1\n#WAV01 a.wav\n#ENDIF\n#ENDRANDOM\n");

        Assert.Equal(["#WAV001 a.wav"], Between(SaveLines(BmsParser.Parse(path), path), "#IF 1", "#ENDIF"));
    }

    // ── #WAV 경로 원문(v0.2.45) ────────────────────────────────────────────────

    [Fact]
    public void 같은_폴더에_저장하면_상대_경로는_적힌_그대로_절대_경로는_상대로_쓴다()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "sounds"));
        File.WriteAllText(Path.Combine(_directory, "sounds", "kick.wav"), "x");
        var absolute = Path.Combine(_directory, "sounds", "kick.wav");
        var path = WriteChart($"#BPM 120\n#WAV01 sounds/kick.wav\n#WAV02 {absolute}\n#WAV03 ./missing.wav\n");

        var lines = SaveLines(BmsParser.Parse(path), path);

        Assert.Contains("#WAV01 sounds/kick.wav", lines);
        Assert.Contains(@"#WAV02 sounds\kick.wav", lines);
        Assert.Contains("#WAV03 ./missing.wav", lines);
    }

    [Fact]
    public void 다른_폴더에_저장하면_키음을_계속_가리키는_상대_경로로_바꾼다()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "sounds"));
        File.WriteAllText(Path.Combine(_directory, "sounds", "kick.wav"), "x");
        var path = WriteChart("#BPM 120\n#WAV01 sounds/kick.wav\n");

        var lines = SaveLines(BmsParser.Parse(path), Path.Combine(_directory, "charts", "chart.bms"));

        Assert.Contains(@"#WAV01 ..\sounds\kick.wav", lines);
    }
}
