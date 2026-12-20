using System;
using System.Collections.Generic;
using bms_editer.Models;

namespace bms_editer.Services;

// "마디 위치 <-> 시각(초)" 변환을 맡는 한 곳.
//
// 왜 따로 두는가:
// 예전에는 격자·노트·재생이 각자 `240.0 / Bpm` 을 써서 시각을 계산했다. 셋 다 단일 BPM
// 하나만 봤기 때문에
//   * #xxx02(박자 변경)가 섞인 차트는 그 마디부터 격자가 소리와 어긋나고,
//   * #xxx03/#xxx08(BPM 변화)이 있는 차트는 변화 지점 이후가 통째로 어긋났다.
// 파일은 보존줄로 살아남으니 저장해도 안 상하지만, "열어보면 틀리게 보이는" 상태라
// 그걸 믿고 씽크를 맞추는 순간 진짜로 상한다.
//
// 규칙을 한 곳에 두고 격자·노트·재생이 모두 여기에 물어보게 한다.
public sealed class ChartTimeline
{
    // 무한 루프 및 부동소수 발산 방지용 상한. 규격상 마디는 세 자리지만 여유를 둔다.
    private const int MaxMeasure = 10000;
    private const double MinValidBpm = 1e-6;
    private const double MaxMeasureLength = 1_000_000.0;

    private readonly double _baseBpm;
    private readonly Dictionary<int, double> _measureLengths;

    // 마디별 BPM 변화. 변화가 있는 마디만 담는다(대부분의 마디에는 없다).
    private readonly Dictionary<int, List<BpmChange>> _changesByMeasure;

    // 마디 경계의 누적 시각과 그 순간의 BPM. 필요한 만큼만 늘려 가며 채운다.
    private readonly List<double> _measureStartSeconds = new() { 0.0 };
    private readonly List<double> _bpmAtMeasureStart;

    private static readonly Dictionary<int, double> EmptyMeasureLengths = new();
    private static readonly Dictionary<int, List<BpmChange>> EmptyChangesByMeasure = new();

    public ChartTimeline(double baseBpm, IReadOnlyDictionary<int, double> measureLengths, IEnumerable<BpmChange> bpmChanges)
    {
        _baseBpm = double.IsFinite(baseBpm) && baseBpm >= MinValidBpm ? baseBpm : 120.0;
        _bpmAtMeasureStart = new List<double> { _baseBpm };

        if (measureLengths.Count > 0)
        {
            Dictionary<int, double>? filteredLengths = null;
            foreach (var kv in measureLengths)
            {
                if (!double.IsFinite(kv.Value) || kv.Value <= 0 || kv.Value > MaxMeasureLength)
                    continue;

                filteredLengths ??= new Dictionary<int, double>(measureLengths.Count);
                filteredLengths[kv.Key] = kv.Value;
            }
            _measureLengths = filteredLengths ?? EmptyMeasureLengths;
        }
        else
        {
            _measureLengths = EmptyMeasureLengths;
        }

        Dictionary<int, List<BpmChange>>? groupedChanges = null;
        foreach (var change in bpmChanges)
        {
            if (!double.IsFinite(change.Bpm) || change.Bpm < MinValidBpm || !double.IsFinite(change.Position))
                continue;

            groupedChanges ??= new Dictionary<int, List<BpmChange>>();
            if (!groupedChanges.TryGetValue(change.Measure, out var list))
            {
                list = new List<BpmChange>();
                groupedChanges.Add(change.Measure, list);
            }
            list.Add(change);
        }

        if (groupedChanges is not null)
        {
            // 같은 자리에 03 과 08 이 함께 있으면 뒤에 적힌 것이 이긴다. 순서를 지키는 정렬이어야 한다.
            foreach (var measure in new List<int>(groupedChanges.Keys))
                groupedChanges[measure] = StableSort.By(groupedChanges[measure], static change => change.Position);

            _changesByMeasure = groupedChanges;
        }
        else
        {
            _changesByMeasure = EmptyChangesByMeasure;
        }

        HasBpmChanges = _changesByMeasure.Count > 0;
        HasMeasureLengthChanges = _measureLengths.Count > 0;
    }

    // BPM 도 마디 길이도 바뀌지 않는 보통의 차트.
    public static ChartTimeline Uniform(double bpm) =>
        new(bpm, EmptyMeasureLengths, Array.Empty<BpmChange>());

    public static ChartTimeline FromChart(BmsChart chart, double baseBpm) =>
        new(baseBpm, chart.MeasureLengths, chart.BpmChanges);

    // 둘 다 false 면 예전의 단순 계산(240/BPM)과 결과가 완전히 같다.
    public bool HasBpmChanges { get; }
    public bool HasMeasureLengthChanges { get; }

    public double BaseBpm => _baseBpm;

    // 마디 하나의 길이 배율. 1.0 이 4/4다. (#xxx02)
    public double GetMeasureLength(int measure) =>
        _measureLengths.TryGetValue(measure, out var length) && double.IsFinite(length) && length > 0 && length <= MaxMeasureLength
            ? length
            : 1.0;

    // 마디 위치(마디 + 마디 안 0~1)를 곡 시작부터의 초로 바꾼다.
    public double SecondsAt(double measurePosition)
    {
        if (measurePosition <= 0 || double.IsNaN(measurePosition))
            return 0;

        // 경계 표는 앞에서부터 채워 가므로 터무니없이 큰 값이 오면 그만큼 끝없이 늘어난다.
        // MeasurePositionAt 과 같은 상한에서 멈춘다. 그 너머는 차트가 담을 수 없는 자리다.
        if (measurePosition >= MaxMeasure)
            measurePosition = MaxMeasure;

        var measure = (int)Math.Floor(measurePosition);
        var position = measurePosition - measure;

        EnsureBoundary(measure);

        var seconds = _measureStartSeconds[measure];
        var bpm = _bpmAtMeasureStart[measure];
        var cursor = 0.0;

        if (_changesByMeasure.TryGetValue(measure, out var changes))
        {
            foreach (var change in changes)
            {
                var at = Math.Clamp(change.Position, 0.0, 1.0);
                if (at >= position)
                    break;

                if (at > cursor)
                {
                    seconds += SpanSeconds(measure, at - cursor, bpm);
                    cursor = at;
                }

                bpm = change.Bpm;
            }
        }

        return seconds + SpanSeconds(measure, position - cursor, bpm);
    }

    // 곡 시작부터의 초를 마디 위치로 되돌린다. 클릭한 자리를 마디로 옮길 때 쓴다.
    public double MeasurePositionAt(double seconds)
    {
        if (double.IsNaN(seconds) || seconds <= 0)
            return 0;

        if (double.IsPositiveInfinity(seconds))
            return MaxMeasure;

        var measure = FindMeasureContaining(seconds);

        var remaining = seconds - _measureStartSeconds[measure];
        var bpm = _bpmAtMeasureStart[measure];
        var cursor = 0.0;

        if (_changesByMeasure.TryGetValue(measure, out var changes))
        {
            foreach (var change in changes)
            {
                var at = Math.Clamp(change.Position, 0.0, 1.0);
                if (at > cursor)
                {
                    var span = SpanSeconds(measure, at - cursor, bpm);
                    if (span > remaining)
                        break;

                    remaining -= span;
                    cursor = at;
                }

                bpm = change.Bpm;
            }
        }

        // 남은 시간을 지금 BPM 으로 마디 비율로 되돌린다.
        var wholeMeasureSeconds = SpanSeconds(measure, 1.0, bpm);
        if (wholeMeasureSeconds <= 0 || !double.IsFinite(wholeMeasureSeconds))
            return measure + cursor;

        var fraction = remaining / wholeMeasureSeconds;
        if (!double.IsFinite(fraction) || fraction < 0)
            fraction = 0;

        return measure + Math.Min(1.0, cursor + fraction);
    }

    // 시작 시각이 seconds 이하인 마지막 마디. 경계는 뒤로 갈수록 커지므로 이분 탐색으로 찾는다.
    // 격자를 그릴 때마다 불리는 자리라 앞에서부터 세면 곡이 길수록 프레임이 늘어진다.
    private int FindMeasureContaining(double seconds)
    {
        var high = Math.Clamp(_measureStartSeconds.Count, 1, MaxMeasure);
        EnsureBoundary(high);

        while (high < MaxMeasure && _measureStartSeconds[high] <= seconds)
        {
            high = Math.Min(MaxMeasure, high * 2);
            EnsureBoundary(high);
        }

        if (_measureStartSeconds[high] <= seconds)
            return high;

        var low = 0;
        while (high - low > 1)
        {
            var middle = low + ((high - low) / 2);
            if (_measureStartSeconds[middle] <= seconds)
                low = middle;
            else
                high = middle;
        }

        return low;
    }

    // 마디 안에서 measureFraction 만큼이 차지하는 시간. BPM 이 일정한 구간에서만 쓴다.
    private double SpanSeconds(int measure, double measureFraction, double bpm)
    {
        if (measureFraction <= 0 || bpm <= 0)
            return 0;

        // 4/4 한 마디 = 4박. 마디 길이 배율이 그 박 수를 늘리고 줄인다.
        var beats = 4.0 * GetMeasureLength(measure) * measureFraction;
        var seconds = beats * 60.0 / bpm;
        return double.IsFinite(seconds) ? seconds : 0;
    }

    // 아직 안 구한 마디 경계까지 이어서 채운다.
    private void EnsureBoundary(int measure)
    {
        while (_measureStartSeconds.Count <= measure)
        {
            var previous = _measureStartSeconds.Count - 1;
            var start = _measureStartSeconds[previous];
            var bpm = _bpmAtMeasureStart[previous];
            var cursor = 0.0;

            if (_changesByMeasure.TryGetValue(previous, out var changes))
            {
                foreach (var change in changes)
                {
                    var at = Math.Clamp(change.Position, 0.0, 1.0);
                    if (at > cursor)
                    {
                        start += SpanSeconds(previous, at - cursor, bpm);
                        cursor = at;
                    }

                    bpm = change.Bpm;
                }
            }

            start += SpanSeconds(previous, 1.0 - cursor, bpm);

            _measureStartSeconds.Add(start);
            _bpmAtMeasureStart.Add(bpm);
        }
    }
}
