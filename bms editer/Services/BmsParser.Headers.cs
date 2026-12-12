using System;
using System.Collections.Generic;
using System.Globalization;
using bms_editer.Models;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 조건 블록(#IF·#SWITCH)의 갈래 번호를 줄 순서대로 좇는다. 0 은 블록 밖.
    // 헤더를 읽는 1단계와 채보를 읽는 2단계가 같은 규칙으로 갈래를 가려야 해서 한 곳에 둔다.
    private sealed class BranchTracker
    {
        private readonly Stack<int> _branches = new();
        private readonly Stack<bool> _switches = new();
        private int _nextBranchId = 1;

        public int CurrentBranchId { get; private set; }

        // 제어 줄이면 갈래를 옮기고 true.
        public bool TryAdvance(string line)
        {
            // 제어어의 첫 글자가 아니면 정규식을 돌리지 않는다. 헤더의 대부분인 #WAVxx 가 여기서 걸러진다.
            if (line.Length < 2 || char.ToUpperInvariant(line[1]) is not ('R' or 'S' or 'E' or 'I' or 'C' or 'D'))
                return false;

            var match = ControlFlowRegex().Match(line);
            if (!match.Success)
                return false;

            switch (match.Groups[1].Value.ToUpperInvariant())
            {
                case "SWITCH":
                    _switches.Push(false);
                    break;

                case "CASE" or "DEF":
                    if (_switches.Count > 0 && _switches.Peek() && _branches.Count > 0)
                        _branches.Pop();

                    if (_switches.Count > 0)
                    {
                        _switches.Pop();
                        _switches.Push(true);
                    }

                    Enter();
                    break;

                case "ENDSW":
                    if (_switches.Count > 0)
                    {
                        if (_switches.Pop() && _branches.Count > 0)
                            _branches.Pop();
                    }
                    else if (_branches.Count > 0)
                    {
                        _branches.Pop();
                    }

                    Return();
                    break;

                case "IF":
                    Enter();
                    break;

                case "ELSEIF" or "ELSE":
                    if (_branches.Count > 0) _branches.Pop();
                    Enter();
                    break;

                case "ENDIF":
                    if (_branches.Count > 0) _branches.Pop();
                    Return();
                    break;

                // RANDOM·SETRANDOM·SKIP 등은 갈래를 바꾸지 않는다. 원문 보존만 한다.
            }

            return true;
        }

        private void Enter()
        {
            CurrentBranchId = _nextBranchId++;
            _branches.Push(CurrentBranchId);
        }

        private void Return() => CurrentBranchId = _branches.Count > 0 ? _branches.Peek() : 0;
    }

    private enum HeaderField
    {
        None,
        Title,
        Artist,
        Bpm,
        Genre,
        Player,
        Rank,
        Level,
        AudioOffset,
        Profile,
    }

    // 헤더 줄을 차트에 담는다.
    //
    // 갈래 안의 헤더는 원문을 그 자리에 보존하고(2단계), 화면·재생에 쓸 값으로는 **블록 밖에 같은 헤더가 없을 때만**
    // 처음 나온 갈래의 것을 쓴다. 첫 갈래를 대표로 삼는 규칙은 재생(ActivePlaybackBranchId)과 같다.
    // 블록 밖에서 같은 헤더가 두 번 나오면 예전처럼 마지막 것이 이긴다.
    private sealed class HeaderReader(BmsChart chart, List<BmsWavItem> wavItems, string directory, MediaLookup media)
    {
        private readonly HashSet<HeaderField> _seen = new();
        private readonly List<string> _conditionalLines = new();
        private readonly Dictionary<int, BmsWavItem> _conditionalWavs = new();
        private readonly List<BmsWavItem> _conditionalWavOrder = new();

        public double? Bpm { get; private set; }
        public bool Has3DigitWav { get; private set; }
        public bool Has2DigitWav { get; private set; }

        public BmsWavItem? GetConditionalWav(int lineIndex) =>
            _conditionalWavs.TryGetValue(lineIndex, out var item) ? item : null;

        public void Read(string line, int lineIndex, bool isConditional)
        {
            // #WAVxx 가 헤더 줄의 95% 이상을 차지하므로 가장 먼저 판별해 불필요한 정규식 검사를 피한다.
            if (line.Length > 1 && line[1] is 'W' or 'w')
            {
                if (ReadWav(line) is not { } item)
                    return;

                if (isConditional)
                {
                    item.IsConditional = true;
                    _conditionalWavs[lineIndex] = item;
                    _conditionalWavOrder.Add(item);
                }
                else
                {
                    AddWav(item);
                }

                return;
            }

            if (isConditional)
                _conditionalLines.Add(line);
            else
                ApplyField(line, onlyIfMissing: false);
        }

        public void ApplyConditionalFallbacks()
        {
            foreach (var item in _conditionalWavOrder)
            {
                if (!chart.WavTable.ContainsKey(item.Key))
                    AddWav(item);
            }

            foreach (var line in _conditionalLines)
                ApplyField(line, onlyIfMissing: true);
        }

        private void AddWav(BmsWavItem item)
        {
            chart.WavTable[item.Key] = item.FilePath;
            wavItems.Add(item);
        }

        private BmsWavItem? ReadWav(string line)
        {
            var wavMatch = WavRegex().Match(line);
            if (!wavMatch.Success)
                return null;

            var key = wavMatch.Groups[1].Value.ToUpperInvariant();
            var wavFile = wavMatch.Groups[2].Value.Trim();

            if (key.Length == 3)
                Has3DigitWav = true;
            else
                Has2DigitWav = true;

            var absoluteWavPath = ResolveMediaPath(directory, wavFile, media, out var pathGuessed, out var exists);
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

            return item;
        }

        private void ApplyField(string line, bool onlyIfMissing)
        {
            // #BPMxx 확장 표는 번호마다 따로 본다.
            var extendedBpmMatch = ExtendedBpmRegex().Match(line);
            if (extendedBpmMatch.Success)
            {
                var number = extendedBpmMatch.Groups[1].Value.ToUpperInvariant();
                if (TryParsePositive(extendedBpmMatch.Groups[2].Value, out var tableBpm)
                    && !(onlyIfMissing && chart.BpmTable.ContainsKey(number)))
                {
                    chart.BpmTable[number] = tableBpm;
                }
                return;
            }

            var (field, value) = MatchField(line);
            if (field == HeaderField.None || (onlyIfMissing && _seen.Contains(field)))
                return;

            if (TryStore(field, value))
                _seen.Add(field);
        }

        private static (HeaderField Field, string Value) MatchField(string line)
        {
            if (TitleRegex().Match(line) is { Success: true } title) return (HeaderField.Title, title.Groups[1].Value);
            if (ArtistRegex().Match(line) is { Success: true } artist) return (HeaderField.Artist, artist.Groups[1].Value);
            if (BpmRegex().Match(line) is { Success: true } bpm) return (HeaderField.Bpm, bpm.Groups[1].Value);
            if (GenreRegex().Match(line) is { Success: true } genre) return (HeaderField.Genre, genre.Groups[1].Value);
            if (PlayerRegex().Match(line) is { Success: true } player) return (HeaderField.Player, player.Groups[1].Value);
            if (RankRegex().Match(line) is { Success: true } rank) return (HeaderField.Rank, rank.Groups[1].Value);
            if (PlayLevelRegex().Match(line) is { Success: true } level) return (HeaderField.Level, level.Groups[1].Value);
            if (AudioOffsetRegex().Match(line) is { Success: true } offset) return (HeaderField.AudioOffset, offset.Groups[1].Value);
            if (ProfileRegex().Match(line) is { Success: true } profile) return (HeaderField.Profile, profile.Groups[1].Value);
            return (HeaderField.None, string.Empty);
        }

        private bool TryStore(HeaderField field, string value)
        {
            var header = chart.Header;
            switch (field)
            {
                case HeaderField.Title:
                    header.Title = value.Trim();
                    return true;

                case HeaderField.Artist:
                    header.Artist = value.Trim();
                    return true;

                case HeaderField.Genre:
                    header.Genre = value.Trim();
                    return true;

                case HeaderField.Level:
                    header.Level = value.Trim();
                    return true;

                case HeaderField.Profile:
                    header.ProfileId = value.Trim();
                    return true;

                case HeaderField.Bpm when TryParsePositive(value, out var bpm):
                    Bpm = bpm;
                    return true;

                // #PLAYER 는 1(Single)/2(Couple)/3(Double). 파일 값을 그대로 담아둔다.
                case HeaderField.Player when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var player):
                    header.Player = player;
                    return true;

                case HeaderField.Rank when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var rank):
                    header.Rank = rank;
                    return true;

                case HeaderField.AudioOffset when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset)
                                                  && double.IsFinite(offset):
                    header.AudioOffsetMs = offset;
                    return true;

                default:
                    return false;
            }
        }

        private static bool TryParsePositive(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value) && value > 0;
    }
}
