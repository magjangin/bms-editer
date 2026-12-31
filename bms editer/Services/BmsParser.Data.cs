using System;
using bms_editer.Models;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 2단계: 채보 데이터(노트)와 제어 줄을 읽고, 에디터가 다루지 않는 줄은 원문 그대로 보관한다.
    private sealed class DataReader
    {
        private readonly BmsChart _chart;
        private readonly HeaderReader _headers;
        private readonly bool _has3DigitWav;
        private readonly BranchTracker _branch = new();

        // 마지막으로 읽은 데이터 줄의 마디. 제어 줄이 어느 마디 뒤에 있었는지 적어 둔다.
        private int _currentMeasure;

        public DataReader(BmsChart chart, HeaderReader headers)
        {
            _chart = chart;
            _headers = headers;
            _has3DigitWav = headers.Has3DigitWav;
        }

        public int MaxMeasure { get; private set; }

        // line 은 앞뒤 공백을 뺀 줄이다.
        public void Read(string line, int lineIndex)
        {
            if (line.Length == 0)
                return;

            // '#' 로 시작하지 않는 줄은 주석이다(`*----` 같은 구분선이 흔하다).
            // 예전에는 원문 보존 대상에서 빠져 저장할 때 통째로 사라졌다.
            if (!line.StartsWith('#'))
            {
                Preserve(line, -1, lineIndex);
                return;
            }

            var match = DataRegex().Match(line);
            if (!match.Success)
            {
                ReadCommandLine(line, lineIndex);
                return;
            }

            // 마디 번호가 int 범위를 넘거나 터무니없이 크면 데이터 줄로 읽지 않고 원문만 보관한다.
            // 예전에는 int.Parse 가 던져서 줄 하나 때문에 차트를 아예 열지 못했고,
            // 범위 안이라도 큰 값은 마디 수·시간표를 끝없이 늘렸다.
            if (!TryParseMeasure(match.Groups[1].Value, out var measure))
            {
                Preserve(line, -1, lineIndex);
                return;
            }

            // 채널은 "11", "12" 처럼 두 글자다.
            ReadDataLine(line, lineIndex, measure, match.Groups[2].Value, match.Groups[3].Value.Trim());
        }

        private void Preserve(string line, int measure, int lineIndex) =>
            _chart.PreservedLines.Add(new BmsRawLine
            {
                Text = line,
                Measure = measure,
                Order = lineIndex,
                BranchId = _branch.CurrentBranchId,
            });

        private void ReadCommandLine(string line, int lineIndex)
        {
            // 갈래를 나누는 제어 줄
            if (_branch.TryAdvance(line))
            {
                _chart.HasConditionalBlocks = true;
                _chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = _currentMeasure,
                    Order = lineIndex,
                    BranchId = _branch.CurrentBranchId,
                    IsControlFlow = true,
                });
                return;
            }

            // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
            // 저장할 때 그대로 되돌려 놓으려고 원문을 보관한다.
            //
            // 갈래 안의 헤더는 읽어간 것이라도 원문을 그 자리에 보관한다. 예전에는 #IF 안의 #WAV·#BMP·#TITLE 이
            // 저장할 때 블록 밖 헤더 영역으로 옮겨지고 같은 번호는 마지막 갈래 것만 남아,
            // 갈래마다 다른 키음·BGA 를 쓰는 차트가 열었다 저장만 해도 망가졌다.
            if (_branch.CurrentBranchId > 0 || !IsConsumedHeader(line))
            {
                _chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = -1,
                    Order = lineIndex,
                    BranchId = _branch.CurrentBranchId,
                    Wav = _headers.GetConditionalWav(lineIndex),
                });
            }
        }

        private void ReadDataLine(string line, int lineIndex, int measure, string channel, string data)
        {
            _currentMeasure = measure;

            // 건반이 없는 뒷마디까지 그리드가 이어지도록 보관만 하는 줄도 마디 수에 반영한다.
            MaxMeasure = Math.Max(MaxMeasure, measure);

            // 편집 대상은 1P 건반 채널(16-11-12-13-14-15-18)뿐이다.
            // 나머지(BGM·마디 길이·BPM 변화·STOP·BGA·롱노트·2P 등)는 원문 그대로 보관한다.
            if (!SupportedChannels.Contains(channel))
            {
                Preserve(line, measure, lineIndex);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(_chart, measure, channel, data);
                return;
            }

            // 데이터에 영숫자 아닌 글자가 섞인 줄(#00113:0101 뒤에 붙은 글, 01 02 처럼 띄어 쓴 데이터)은
            // 노트로 읽지 않고 원문 그대로 둔다. 예전에는 두 자리씩 잘라 "0 "·"뒤에" 같은 번호의 노트를 만들어서,
            // 저장하면 그 쓰레기 노트가 다시 써지며 원래 줄의 노트 자리까지 바뀌었다(무작위 왕복 시험이 찾음).
            // 원문 그대로 두면 게임이 그 줄을 읽는 방식도 바뀌지 않는다.
            if (!IsPlainData(data))
            {
                Preserve(line, measure, lineIndex);
                return;
            }

            AddNotes(data, measure, channel, lineIndex);
        }

        private void AddNotes(string data, int measure, string channel, int lineIndex)
        {
            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(data, _has3DigitWav, _headers.Has2DigitWav, _chart.WavTable);
            var totalChunks = data.Length / chunkSize;

            for (var index = 0; index < totalChunks; index++)
            {
                var slot = data.AsSpan(index * chunkSize, chunkSize);

                // 빈 데이터("00", "000")는 문자열을 할당하지 않고 건너뛴다.
                if (IsZeroSlot(slot))
                    continue;

                _chart.Notes.Add(new BmsNote
                {
                    Measure = measure,
                    LaneId = channel,
                    Position = (double)index / totalChunks,
                    WavKey = slot.ToString().ToUpperInvariant(),
                    Type = NoteType.Normal,
                    BranchId = _branch.CurrentBranchId,
                    SourceLineOrder = lineIndex,
                });
            }
        }
    }
}
