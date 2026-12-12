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

        var maxMeasure = 0;
        var has3DigitWav = false;

        // 1단계: WAV 정의 및 기본 메타데이터 수집
        foreach (var rawLine in rawLines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || !line.StartsWith('#')) continue;

            // #00111:... 같은 데이터 줄이 파일의 대부분이다. 아래 헤더들은 전부 # 뒤가 글자로 시작한다.
            if (line.Length > 1 && char.IsAsciiDigit(line[1])) continue;

            // #WAVxx 가 헤더 줄의 95% 이상을 차지하므로 가장 먼저 판별해 불필요한 정규식 검사를 피한다.
            if (line.Length > 1 && line[1] is 'W' or 'w')
            {
                var wavMatch = WavRegex().Match(line);
                if (wavMatch.Success)
                {
                    var key = wavMatch.Groups[1].Value.ToUpperInvariant();
                    var wavFile = wavMatch.Groups[2].Value.Trim();

                    if (key.Length == 3)
                    {
                        has3DigitWav = true;
                    }

                    var absoluteWavPath = ResolveMediaPath(directory, wavFile, media, out var pathGuessed, out var exists);
                    chart.WavTable[key] = absoluteWavPath;

                    var item = new BmsWavItem
                    {
                        Key = key,
                        SourceText = wavFile,
                        IsPathGuessed = pathGuessed,
                    };

                    // 존재 여부를 이미 알면 그대로 쓴다. FilePath 세터는 키음마다 File.Exists 를 다시 불러서
                    // 키음 1,728개 차트 열기 시간(약 25ms)의 절반 가까이가 이 중복 확인이었다.
                    if (exists is { } known)
                        item.SetFilePath(absoluteWavPath, known);
                    else
                        item.FilePath = absoluteWavPath;

                    wavItems.Add(item);
                }
                continue;
            }

            var titleMatch = TitleRegex().Match(line);
            if (titleMatch.Success)
            {
                chart.Header.Title = titleMatch.Groups[1].Value.Trim();
                continue;
            }

            var artistMatch = ArtistRegex().Match(line);
            if (artistMatch.Success)
            {
                chart.Header.Artist = artistMatch.Groups[1].Value.Trim();
                continue;
            }

            var bpmMatch = BpmRegex().Match(line);
            if (bpmMatch.Success)
            {
                if (double.TryParse(bpmMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tempBpm)
                    && double.IsFinite(tempBpm) && tempBpm > 0)
                {
                    parsedBpm = tempBpm;
                }
                continue;
            }

            var extendedBpmMatch = ExtendedBpmRegex().Match(line);
            if (extendedBpmMatch.Success)
            {
                if (double.TryParse(extendedBpmMatch.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tableBpm)
                    && double.IsFinite(tableBpm) && tableBpm > 0)
                {
                    chart.BpmTable[extendedBpmMatch.Groups[1].Value.ToUpperInvariant()] = tableBpm;
                }
                continue;
            }

            var genreMatch = GenreRegex().Match(line);
            if (genreMatch.Success)
            {
                chart.Header.Genre = genreMatch.Groups[1].Value.Trim();
                continue;
            }

            // #PLAYER 는 1(Single)/2(Couple)/3(Double). 파일 값을 그대로 담아둔다.
            var playerMatch = PlayerRegex().Match(line);
            if (playerMatch.Success)
            {
                if (int.TryParse(playerMatch.Groups[1].Value, out var tempPlayer))
                    chart.Header.Player = tempPlayer;
                continue;
            }

            var rankMatch = RankRegex().Match(line);
            if (rankMatch.Success)
            {
                if (int.TryParse(rankMatch.Groups[1].Value, out var tempRank))
                    chart.Header.Rank = tempRank;
                continue;
            }

            var playLevelMatch = PlayLevelRegex().Match(line);
            if (playLevelMatch.Success)
            {
                chart.Header.Level = playLevelMatch.Groups[1].Value.Trim();
                continue;
            }

            var audioOffsetMatch = AudioOffsetRegex().Match(line);
            if (audioOffsetMatch.Success)
            {
                if (double.TryParse(audioOffsetMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tempOffset)
                    && double.IsFinite(tempOffset))
                    chart.Header.AudioOffsetMs = tempOffset;
                continue;
            }

            var profileMatch = ProfileRegex().Match(line);
            if (profileMatch.Success)
            {
                chart.Header.ProfileId = profileMatch.Groups[1].Value.Trim();
            }
        }

        // 2단계: 채보 데이터(노트) 및 제어문 파싱
        var currentMeasure = 0;
        var currentBranchId = 0;
        var nextBranchId = 1;
        var branchStack = new Stack<int>();
        var switchStack = new Stack<bool>();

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
                    BranchId = currentBranchId,
                });
                continue;
            }

            var dataMatch = DataRegex().Match(line);
            if (!dataMatch.Success)
            {
                // 갈래를 나누는 제어 줄
                var controlMatch = ControlFlowRegex().Match(line);
                if (controlMatch.Success)
                {
                    chart.HasConditionalBlocks = true;

                    switch (controlMatch.Groups[1].Value.ToUpperInvariant())
                    {
                        case "SWITCH":
                            switchStack.Push(false);
                            break;

                        case "CASE" or "DEF":
                            if (switchStack.Count > 0 && switchStack.Peek())
                            {
                                if (branchStack.Count > 0) branchStack.Pop();
                            }
                            if (switchStack.Count > 0)
                            {
                                switchStack.Pop();
                                switchStack.Push(true);
                            }
                            currentBranchId = nextBranchId++;
                            branchStack.Push(currentBranchId);
                            break;

                        case "ENDSW":
                            if (switchStack.Count > 0)
                            {
                                var hadCase = switchStack.Pop();
                                if (hadCase && branchStack.Count > 0)
                                    branchStack.Pop();
                            }
                            else if (branchStack.Count > 0)
                            {
                                branchStack.Pop();
                            }
                            currentBranchId = branchStack.Count > 0 ? branchStack.Peek() : 0;
                            break;

                        case "IF":
                            currentBranchId = nextBranchId++;
                            branchStack.Push(currentBranchId);
                            break;

                        case "ELSEIF" or "ELSE":
                            if (branchStack.Count > 0) branchStack.Pop();
                            currentBranchId = nextBranchId++;
                            branchStack.Push(currentBranchId);
                            break;

                        case "ENDIF":
                            if (branchStack.Count > 0) branchStack.Pop();
                            currentBranchId = branchStack.Count > 0 ? branchStack.Peek() : 0;
                            break;

                        // RANDOM·SETRANDOM·SKIP 등은 갈래를 바꾸지 않는다. 원문 보존만 한다.
                    }

                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = currentMeasure,
                        Order = lineIndex,
                        BranchId = currentBranchId,
                        IsControlFlow = true,
                    });
                    continue;
                }

                // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
                // 저장할 때 그대로 되돌려 놓으려고 원문을 보관한다.
                if (!IsConsumedHeader(line))
                {
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = -1,
                        Order = lineIndex,
                        BranchId = 0,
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
                    BranchId = currentBranchId,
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
                    BranchId = currentBranchId,
                });

                // 건반이 없는 뒷마디까지 그리드가 이어지도록 마디 수에도 반영한다.
                maxMeasure = Math.Max(maxMeasure, measureNum);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(chart, measureNum, channel, dataStr);
                continue;
            }

            maxMeasure = Math.Max(maxMeasure, measureNum);

            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(dataStr, has3DigitWav, chart.WavTable);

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
                    BranchId = currentBranchId,
                    SourceLineOrder = lineIndex,
                });
            }
        }

        measureCount = Math.Max(32, maxMeasure + 1);
        chart.Header.Bpm = parsedBpm;
        chart.MeasureCount = measureCount;
        return new BmsParseResult(chart, wavItems, encoding);
    }
}
