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
        var parsedBpm = 120.0;
        var measureCount = 32;
        var wavItems = new List<BmsWavItem>();

        if (!File.Exists(filePath))
        {
            chart.Header.Bpm = parsedBpm;
            chart.MeasureCount = measureCount;
            return new BmsParseResult(chart, wavItems, DefaultEncoding);
        }

        var directory = Path.GetDirectoryName(documentPath) ?? "";

        // 하위 폴더 전체를 훑는 일이라 필요할 때만 만든다. 대부분의 차트는 #WAV 가 적힌 자리에 그대로 있다.
        var media = new MediaLookup(directory);

        // 파일을 바이트로 한 번만 읽고 인코딩을 가려낸다. 어느 인코딩으로 읽었는지는
        // 결과에 실어 보내, 저장할 때 그대로 되돌려 쓴다.
        var (rawLines, encoding) = ReadAllLines(filePath, media);

        ThrowIfCaseSensitiveKeys(rawLines);

        var maxMeasure = 0;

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
        parsedBpm = headers.Bpm ?? parsedBpm;
        var has3DigitWav = headers.Has3DigitWav;

        // 2단계: 채보 데이터(노트) 및 제어문 파싱
        var currentMeasure = 0;
        var branch = new BranchTracker();

        for (var lineIndex = 0; lineIndex < rawLines.Length; lineIndex++)
        {
            var rawLine = rawLines[lineIndex];
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            // '#' 로 시작하지 않는 줄은 주석이다(`*----` 같은 구분선이 흔하다).
            // 예전에는 원문 보존 대상에서 빠져 저장할 때 통째로 사라졌다.
            if (!line.StartsWith('#'))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = -1,
                    Order = lineIndex,
                    BranchId = branch.CurrentBranchId,
                });
                continue;
            }

            var dataMatch = DataRegex().Match(line);
            if (!dataMatch.Success)
            {
                // 갈래를 나누는 제어 줄
                if (branch.TryAdvance(line))
                {
                    chart.HasConditionalBlocks = true;
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = currentMeasure,
                        Order = lineIndex,
                        BranchId = branch.CurrentBranchId,
                        IsControlFlow = true,
                    });
                    continue;
                }

                // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
                // 저장할 때 그대로 되돌려 놓으려고 원문을 보관한다.
                //
                // 갈래 안의 헤더는 읽어간 것이라도 원문을 그 자리에 보관한다. 예전에는 #IF 안의 #WAV·#BMP·#TITLE 이
                // 저장할 때 블록 밖 헤더 영역으로 옮겨지고 같은 번호는 마지막 갈래 것만 남아,
                // 갈래마다 다른 키음·BGA 를 쓰는 차트가 열었다 저장만 해도 망가졌다.
                var branchId = branch.CurrentBranchId;
                if (branchId > 0 || !IsConsumedHeader(line))
                {
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = -1,
                        Order = lineIndex,
                        BranchId = branchId,
                        Wav = headers.GetConditionalWav(lineIndex),
                    });
                }
                continue;
            }

            // 마디 번호가 int 범위를 넘거나 터무니없이 크면 데이터 줄로 읽지 않고 원문만 보관한다.
            // 예전에는 int.Parse 가 던져서 줄 하나 때문에 차트를 아예 열지 못했고,
            // 범위 안이라도 큰 값은 마디 수·시간표를 끝없이 늘렸다.
            if (!TryParseMeasure(dataMatch.Groups[1].Value, out var measureNum))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = -1,
                    Order = lineIndex,
                    BranchId = branch.CurrentBranchId,
                });
                continue;
            }

            var channel = dataMatch.Groups[2].Value; // 예: "11", "12" ...
            var dataStr = dataMatch.Groups[3].Value.Trim();
            currentMeasure = measureNum;

            // 편집 대상은 1P 건반 채널(16-11-12-13-14-15-18)뿐이다.
            // 나머지(BGM·마디 길이·BPM 변화·STOP·BGA·롱노트·2P 등)는 원문 그대로 보관한다.
            if (!SupportedChannels.Contains(channel))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = measureNum,
                    Order = lineIndex,
                    BranchId = branch.CurrentBranchId,
                });

                // 건반이 없는 뒷마디까지 그리드가 이어지도록 마디 수에도 반영한다.
                maxMeasure = Math.Max(maxMeasure, measureNum);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(chart, measureNum, channel, dataStr);
                continue;
            }

            maxMeasure = Math.Max(maxMeasure, measureNum);

            // 데이터에 영숫자 아닌 글자가 섞인 줄(#00113:0101 뒤에 붙은 글, 01 02 처럼 띄어 쓴 데이터)은
            // 노트로 읽지 않고 원문 그대로 둔다. 예전에는 두 자리씩 잘라 "0 "·"뒤에" 같은 번호의 노트를 만들어서,
            // 저장하면 그 쓰레기 노트가 다시 써지며 원래 줄의 노트 자리까지 바뀌었다(무작위 왕복 시험이 찾음).
            // 원문 그대로 두면 게임이 그 줄을 읽는 방식도 바뀌지 않는다.
            if (!IsPlainData(dataStr))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = measureNum,
                    Order = lineIndex,
                    BranchId = branch.CurrentBranchId,
                });
                continue;
            }

            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(dataStr, has3DigitWav, headers.Has2DigitWav, chart.WavTable);

            var totalChunks = dataStr.Length / chunkSize;
            var dataSpan = dataStr.AsSpan();
            for (var index = 0; index < totalChunks; index++)
            {
                var slot = dataSpan.Slice(index * chunkSize, chunkSize);

                // 빈 데이터("00", "000")는 문자열을 할당하지 않고 건너뛴다.
                if (IsZeroSlot(slot))
                    continue;

                var code = slot.ToString().ToUpperInvariant();
                var position = (double)index / totalChunks;
                chart.Notes.Add(new BmsNote
                {
                    Measure = measureNum,
                    LaneId = channel,
                    Position = position,
                    WavKey = code,
                    Type = NoteType.Normal,
                    BranchId = branch.CurrentBranchId,
                    SourceLineOrder = lineIndex,
                });
            }
        }

        measureCount = Math.Max(32, maxMeasure + 1);
        chart.Header.Bpm = parsedBpm;
        chart.MeasureCount = measureCount;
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
