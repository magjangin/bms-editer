using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using bms_editer.Models;

namespace bms_editer.Services;

// 파일 하나를 읽어낸 결과. BPM 과 마디 수는 Chart 안에 들어 있다.
// 키음 목록만 따로 나오는데, 정의된 순서를 그대로 지켜야 해서
// 순서가 없는 Chart.WavTable 로는 대신할 수 없기 때문이다.
//
// Encoding 은 이 파일을 어떤 인코딩으로 읽어냈는지다. 저장할 때 같은 인코딩으로
// 되돌려 써야 원본이 갈아치워지지 않는다.
public sealed record BmsParseResult(BmsChart Chart, IReadOnlyList<BmsWavItem> WavItems, Encoding Encoding)
{
    public double Bpm => Chart.Header.Bpm;
    public int MeasureCount => Chart.MeasureCount;
}

public static partial class BmsParser
{
    private static readonly HashSet<string> SupportedChannels = new(StringComparer.OrdinalIgnoreCase)
    {
        "16", "11", "12", "13", "14", "15", "18"
    };

    // 에디터가 다룰 수 있는 마디 번호의 위쪽 한계. 규격은 세 자리지만 네 자리 차트도 있어 여유를 둔다.
    // 화면의 마디 수 칸(최대 9999)에 맞춘다.
    private const int MaxSupportedMeasure = 9999;

    private static bool TryParseMeasure(string text, out int measure) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out measure)
        && measure <= MaxSupportedMeasure;

    private const double DefaultBpm = 120.0;
    private const int DefaultMeasureCount = 32;

    // 예전에는 반환값 하나에 out 3개였다. 그중 BPM 과 마디 수는 차트 안에도 같은 값이
    // 들어 있어서, 호출한 쪽이 어느 쪽을 믿어야 하는지 매번 헷갈렸다.
    // 이제 차트를 다 채워서 하나로 돌려준다.
    public static BmsParseResult Parse(string filePath) => Parse(filePath, filePath);

    // 내용은 filePath 에서 읽되, #WAV 같은 상대 경로는 documentPath 의 폴더를 기준으로 찾는다.
    //
    // 자동 저장본은 %LocalAppData% 에 있지만 내용은 원래 곡 폴더를 기준으로 적혀 있다.
    // 그 자리에서 읽으면 키음을 하나도 못 찾으므로, 원래 자리에 있는 것처럼 읽는다.
    public static BmsParseResult Parse(string filePath, string documentPath)
    {
        var chart = new BmsChart();
        var wavItems = new List<BmsWavItem>();

        if (!File.Exists(filePath))
        {
            chart.Header.Bpm = DefaultBpm;
            chart.MeasureCount = DefaultMeasureCount;
            return new BmsParseResult(chart, wavItems, DefaultEncoding);
        }

        var directory = Path.GetDirectoryName(documentPath) ?? "";

        // 하위 폴더 전체를 훑는 일이라 필요할 때만 만든다. 대부분의 차트는 #WAV 가 적힌 자리에 그대로 있다.
        var media = new MediaLookup(directory);

        // 파일을 바이트로 한 번만 읽고 인코딩을 가려낸다. 어느 인코딩으로 읽었는지는
        // 결과에 실어 보내, 저장할 때 그대로 되돌려 쓴다.
        var (rawLines, encoding) = ReadAllLines(filePath, media);

        ThrowIfCaseSensitiveKeys(rawLines);

        // 1단계: WAV 정의 및 기본 메타데이터 수집
        var headers = new HeaderReader(chart, wavItems, directory, media);
        var headerBranch = new BranchTracker();
        for (var lineIndex = 0; lineIndex < rawLines.Length; lineIndex++)
        {
            var line = rawLines[lineIndex].Trim();
            if (string.IsNullOrEmpty(line) || !line.StartsWith('#')) continue;

            // #00111:... 같은 데이터 줄이 파일의 대부분이다. 아래 헤더들은 전부 # 뒤가 글자로 시작한다.
            if (line.Length > 1 && char.IsAsciiDigit(line[1])) continue;

            if (headerBranch.TryAdvance(line)) continue;

            headers.Read(line, lineIndex, headerBranch.CurrentBranchId > 0);
        }

        headers.ApplyConditionalFallbacks();

        // 2단계: 채보 데이터(노트) 및 제어문 파싱 (BmsParser.Data.cs)
        var data = new DataReader(chart, headers);
        for (var lineIndex = 0; lineIndex < rawLines.Length; lineIndex++)
            data.Read(rawLines[lineIndex].Trim(), lineIndex);

        chart.Header.Bpm = headers.Bpm ?? DefaultBpm;
        chart.MeasureCount = Math.Max(DefaultMeasureCount, data.MaxMeasure + 1);
        return new BmsParseResult(chart, wavItems, encoding);
    }

    private static bool IsPlainData(string data)
    {
        foreach (var c in data)
        {
            if (!char.IsAsciiLetterOrDigit(c))
                return false;
        }

        return true;
    }

    // #BASE 62 는 번호의 대소문자를 구분한다(aa 와 AA 가 다른 키음). 에디터는 36진 번호만 알아서 전부 대문자로 읽는다.
    //
    // 그대로 열면 aa 와 AA 가 한 키음으로 합쳐지고, 저장하면 #WAV·노트는 대문자가 되는데 BGM 같은 보존 줄은
    // 소문자로 남아 없는 번호를 가리킨다. 편집한 뒤에 저장을 막으면 작업이 날아가므로 여는 자리에서 알린다.
    // #BASE 62 라고 적혀 있어도 소문자 번호를 안 쓰면 36진 차트와 같으니 그대로 연다.
    private static void ThrowIfCaseSensitiveKeys(string[] rawLines)
    {
        if (!Array.Exists(rawLines, static line => Base62Regex().IsMatch(line)))
            return;

        foreach (var rawLine in rawLines)
        {
            if (!LowercaseKeyRegex().IsMatch(rawLine))
                continue;

            throw new NotSupportedException(
                "이 차트는 번호의 대소문자를 구분하는 #BASE 62 형식입니다. 이 에디터는 36진 번호(01~ZZ)만 다룰 수 있어, " +
                "열어서 저장하면 서로 다른 키음이 하나로 합쳐집니다. 원본을 지키려고 열지 않았습니다.");
        }
    }
}
