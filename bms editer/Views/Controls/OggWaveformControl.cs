using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using bms_editer.Services;

namespace bms_editer.Views.Controls;

public sealed class WaveformScrubRequestedEventArgs : EventArgs
{
    public double Ratio { get; }
    public bool IsFinal { get; }

    public WaveformScrubRequestedEventArgs(double ratio, bool isFinal)
    {
        Ratio = ratio;
        IsFinal = isFinal;
    }
}

public sealed class OggWaveformControl : TimelineControlBase
{
    public static readonly StyledProperty<IReadOnlyList<float>?> PeaksProperty =
        AvaloniaProperty.Register<OggWaveformControl, IReadOnlyList<float>?>(nameof(Peaks));

    public static readonly StyledProperty<IReadOnlyList<float>?> OnsetsProperty =
        AvaloniaProperty.Register<OggWaveformControl, IReadOnlyList<float>?>(nameof(Onsets));

    public IReadOnlyList<float>? Peaks
    {
        get => GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    public IReadOnlyList<float>? Onsets
    {
        get => GetValue(OnsetsProperty);
        set => SetValue(OnsetsProperty, value);
    }

    public event EventHandler<WaveformScrubRequestedEventArgs>? ScrubRequested;

    static OggWaveformControl()
    {
        AffectsRender<OggWaveformControl>(PeaksProperty, OnsetsProperty);
    }

    public OggWaveformControl()
    {
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerReleased += OnPointerReleased;
        PointerCaptureLost += OnPointerCaptureLost;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TimelineProperty || change.Property == DurationSecondsProperty || change.Property == BpmProperty)
            _measureLabelCache.Clear();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var timelineLength = GetTimelineHeight();
        if (IsHorizontalView)
        {
            return new Size(timelineLength, double.IsNaN(Height) ? 220.0 : Height);
        }
        else
        {
            return new Size(double.IsNaN(Width) ? 220.0 : Width, timelineLength);
        }
    }

    private static readonly IPen CenterLinePen = new Pen(Brushes.DimGray, 1).ToImmutable();
    private static readonly IPen WavePen = new Pen(new SolidColorBrush(Color.FromRgb(150, 170, 160)), 1).ToImmutable();
    private static readonly IBrush WaveFillBrush = new SolidColorBrush(Color.FromArgb(125, 120, 150, 135)).ToImmutable();
    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.FromRgb(15, 20, 20)).ToImmutable();
    private static readonly IPen SubBeatPen = new Pen(new SolidColorBrush(Color.FromArgb(45, 150, 160, 170)), 1).ToImmutable();
    private static readonly IPen BeatPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 200, 210, 220)), 1).ToImmutable();
    private static readonly IPen MeasurePen = new Pen(new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)), 1.5).ToImmutable();

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        var timelineLength = GetTimelineHeight();

        if (width <= 0 || height <= 0 || timelineLength <= 0)
            return;

        var waveformThickness = IsHorizontalView ? height : width;
        var center = waveformThickness / 2.0;

        var maxAmplitude = (center - 8) * 0.58 * Math.Clamp(HorizontalZoom, 0.1, 4.0);
        var peaks = Peaks;
        var (minPos, maxPos) = GetVisibleTimelineRange(timelineLength);

        var bgStart = Math.Max(0.0, minPos);
        var bgEnd = Math.Min(timelineLength, maxPos);
        if (bgEnd > bgStart)
        {
            var bgRect = IsHorizontalView
                ? new Rect(bgStart, 0, bgEnd - bgStart, height)
                : new Rect(0, bgStart, width, bgEnd - bgStart);
            context.FillRectangle(BackgroundBrush, bgRect);

            if (IsHorizontalView)
                context.DrawLine(CenterLinePen, new Point(bgStart, center), new Point(bgEnd, center));
            else
                context.DrawLine(CenterLinePen, new Point(center, bgStart), new Point(center, bgEnd));
        }

        DrawLoopBand(context, waveformThickness, timelineLength, minPos, maxPos);

        if (peaks is { Count: > 1 })
        {
            DrawBlockWaveform(context, peaks, timelineLength, center, maxAmplitude, WaveFillBrush, WavePen, IsHorizontalView, AudioOffsetSeconds, DurationSeconds, AudioDurationSeconds, minPos, maxPos);
            DrawOnsetMarkers(context, waveformThickness, timelineLength, Onsets, IsHorizontalView, minPos, maxPos);
        }
        else
        {
            var rowHeight = RowHeight * VerticalZoom * GetGridSpacingScale();
            var startTPos = Math.Max(0.0, Math.Floor(minPos / 2.0) * 2.0);
            var endTPos = Math.Min(timelineLength, Math.Ceiling(maxPos / 2.0) * 2.0);
            for (var tPos = startTPos; tPos <= endTPos; tPos += 2.0)
            {
                if (IsHorizontalView)
                {
                    var fMeasurePosition = rowHeight > 0 ? tPos / rowHeight : 0;
                    var ft = fMeasurePosition * 6.0;
                    var fAmplitude = Math.Abs(Math.Sin(ft) * 0.6 + Math.Sin(ft * 2.7 + 1.3) * 0.3 + Math.Sin(ft * 5.3) * 0.1);
                    var fHalf = fAmplitude * maxAmplitude;
                    context.DrawLine(WavePen, new Point(tPos, center - fHalf), new Point(tPos, center + fHalf));
                }
                else
                {
                    var measurePosition = rowHeight > 0 ? (timelineLength - tPos) / rowHeight : 0;
                    var t = measurePosition * 6.0;
                    var amplitude = Math.Abs(Math.Sin(t) * 0.6 + Math.Sin(t * 2.7 + 1.3) * 0.3 + Math.Sin(t * 5.3) * 0.1);
                    var half = amplitude * maxAmplitude;
                    context.DrawLine(WavePen, new Point(center - half, tPos), new Point(center + half, tPos));
                }
            }
        }

        DrawBeatGrid(context, waveformThickness, timelineLength, IsHorizontalView, minPos, maxPos);
        DrawLoopEdges(context, waveformThickness, timelineLength, minPos, maxPos, withLabels: true);
        DrawGridSyncFlash(context, width, height);
    }

    private bool _isScrubbing;

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed || DurationSeconds <= 0)
            return;

        _isScrubbing = true;
        e.Pointer.Capture(this);
        RequestScrub(PositionAlongTimeline(point.Position), isFinal: false, e);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isScrubbing)
            return;

        RequestScrub(PositionAlongTimeline(e.GetCurrentPoint(this).Position), isFinal: false, e);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isScrubbing)
            return;

        _isScrubbing = false;
        e.Pointer.Capture(null);
        RequestScrub(PositionAlongTimeline(e.GetCurrentPoint(this).Position), isFinal: true, e);
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _isScrubbing = false;
    }

    private double PositionAlongTimeline(Point position) => IsHorizontalView ? position.X : position.Y;

    private void RequestScrub(double pos, bool isFinal, PointerEventArgs e)
    {
        if (DurationSeconds <= 0)
            return;

        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0)
            return;

        var ratio = PositionToAudioRatio(pos, timelineLength, IsHorizontalView, DurationSeconds, AudioOffsetSeconds);
        ScrubRequested?.Invoke(this, new WaveformScrubRequestedEventArgs(ratio, isFinal));
        e.Handled = true;
    }

    private static void DrawBlockWaveform(
        DrawingContext context,
        IReadOnlyList<float> peaks,
        double timelineLength,
        double center,
        double maxAmplitude,
        IBrush fillBrush,
        IPen outlinePen,
        bool isHorizontal,
        double audioOffsetSeconds,
        double durationSeconds,
        double audioDurationSeconds,
        double minPos,
        double maxPos)
    {
        var blockLength = 2.0;
        var displayPointCount = Math.Max(2, (int)Math.Ceiling(timelineLength / blockLength));
        var actualAudioDuration = audioDurationSeconds > 0 ? audioDurationSeconds : durationSeconds;

        var startIndex = Math.Max(0, (int)Math.Floor((minPos - 2.0) / blockLength));
        var endIndex = Math.Min(displayPointCount, (int)Math.Ceiling((maxPos + 2.0) / blockLength));

        for (var i = startIndex; i < endIndex; i++)
        {
            var tPos = i * blockLength;

            // 이 칸이 덮는 시간 구간을 픽셀 위치에서 곧바로 구한다.
            var startTimelineRatio = tPos / timelineLength;
            var endTimelineRatio = (tPos + blockLength) / timelineLength;

            // 세로 뷰는 아래가 0초다.
            if (!isHorizontal)
                (startTimelineRatio, endTimelineRatio) = (1.0 - endTimelineRatio, 1.0 - startTimelineRatio);

            var startSec = startTimelineRatio * durationSeconds - audioOffsetSeconds;
            var endSec = endTimelineRatio * durationSeconds - audioOffsetSeconds;

            if (endSec <= 0 || startSec >= actualAudioDuration || actualAudioDuration <= 0)
                continue;

            var startRatio = Math.Clamp(startSec / actualAudioDuration, 0.0, 1.0);
            var endRatio = Math.Clamp(endSec / actualAudioDuration, 0.0, 1.0);

            if (endRatio <= startRatio)
                continue;

            var half = GetDisplayPeak(peaks, startRatio, endRatio) * maxAmplitude;
            if (half < 0.5)
                continue;

            if (isHorizontal)
            {
                var rect = new Rect(tPos, center - half, Math.Max(1, blockLength - 0.35), half * 2);
                context.FillRectangle(fillBrush, rect);
                if (i % 3 == 0)
                    context.DrawLine(outlinePen, new Point(tPos, center - half), new Point(tPos, center + half));
            }
            else
            {
                var rect = new Rect(center - half, tPos, half * 2, Math.Max(1, blockLength - 0.35));
                context.FillRectangle(fillBrush, rect);
                if (i % 3 == 0)
                    context.DrawLine(outlinePen, new Point(center - half, tPos), new Point(center + half, tPos));
            }
        }
    }

    private static readonly IPen[] OnsetPens = CreateOnsetPens();

    private static IPen[] CreateOnsetPens()
    {
        var pens = new IPen[146];
        for (var alpha = 25; alpha < pens.Length; alpha++)
            pens[alpha] = new Pen(new SolidColorBrush(Color.FromArgb((byte)alpha, 230, 230, 210)), 1).ToImmutable();
        return pens;
    }

    private static IPen GetOnsetPen(byte alpha) => OnsetPens[Math.Clamp((int)alpha, 25, 145)];

    private void DrawOnsetMarkers(
        DrawingContext context,
        double thickness,
        double timelineLength,
        IReadOnlyList<float>? onsets,
        bool isHorizontal,
        double minPos,
        double maxPos)
    {
        if (onsets is null || onsets.Count == 0 || timelineLength <= 0 || DurationSeconds <= 0)
            return;

        var startOffset = isHorizontal ? 20.0 : 6.0;
        var endOffset = thickness - (isHorizontal ? 6.0 : 20.0);
        var center = thickness / 2.0;

        var actualAudioDuration = AudioDurationSeconds > 0 ? AudioDurationSeconds : DurationSeconds;
        var (firstOnset, lastOnset) = VisibleOnsetRange(
            onsets.Count, timelineLength, DurationSeconds, actualAudioDuration, AudioOffsetSeconds, isHorizontal, minPos, maxPos);

        for (var i = firstOnset; i < lastOnset; i++)
        {
            var alphaVal = onsets[i];
            if (alphaVal <= 0.01f) continue;

            var audioSeconds = OggPeakLoader.GetBucketRatio(i, onsets.Count) * actualAudioDuration;
            var ratio = AudioRatio(audioSeconds);
            if (ratio < 0 || ratio > 1)
                continue;

            var alpha = (byte)Math.Clamp((int)(alphaVal * 135f + 10f), 25, 145);
            var pen = GetOnsetPen(alpha);
            var tPos = ToTimelinePosition(ratio, timelineLength);

            if (tPos < -0.5 || tPos > timelineLength + 0.5)
                continue;

            if (tPos < minPos - 10 || tPos > maxPos + 10)
                continue;

            if (alphaVal > 0.45f)
            {
                if (isHorizontal)
                    context.DrawLine(pen, new Point(tPos, startOffset), new Point(tPos, endOffset));
                else
                    context.DrawLine(pen, new Point(startOffset, tPos), new Point(endOffset, tPos));
            }
            else
            {
                var halfLen = (thickness * 0.28) * (alphaVal / 0.45f);
                if (isHorizontal)
                    context.DrawLine(pen, new Point(tPos, center - halfLen), new Point(tPos, center + halfLen));
                else
                    context.DrawLine(pen, new Point(center - halfLen, tPos), new Point(center + halfLen, tPos));
            }
        }
    }

    // 화면에 걸치는 온셋 버킷 범위 [From, To). 위치 -> 시각 -> 버킷으로 되짚고, 양쪽에 한 칸씩 여유를 둔다.
    // 차트 마디 길이가 오디오 길이보다 길면(DurationSeconds > actualAudioDuration) 버킷 비율에 배율을 곱해 되짚어야
    // 후반부 온셋 마커가 범위 밖으로 잘려 사라지지 않는다.
    internal static (int From, int To) VisibleOnsetRange(
        int count,
        double timelineLength,
        double durationSeconds,
        double actualAudioDuration,
        double audioOffsetSeconds,
        bool isHorizontal,
        double minPos,
        double maxPos)
    {
        if (count <= 0 || timelineLength <= 0 || durationSeconds <= 0 || actualAudioDuration <= 0)
            return (0, 0);

        double RatioOf(double position) => isHorizontal ? position / timelineLength : 1.0 - (position / timelineLength);

        var startRatio = RatioOf(isHorizontal ? minPos - 10 : maxPos + 10);
        var endRatio = RatioOf(isHorizontal ? maxPos + 10 : minPos - 10);
        var offsetRatio = audioOffsetSeconds / durationSeconds;
        var durationScale = durationSeconds / actualAudioDuration;

        var from = (int)Math.Clamp(Math.Floor((startRatio - offsetRatio) * durationScale * count) - 1, 0, count);
        var to = (int)Math.Clamp(Math.Ceiling((endRatio - offsetRatio) * durationScale * count) + 2, 0, count);
        return (from, to);
    }

    private const int MaxMeasureLabelCacheEntries = 512;
    private static readonly Typeface MeasureLabelTypeface = new("Inter, Arial, sans-serif");
    private readonly Dictionary<int, (double Seconds, FormattedText Formatted)> _measureLabelCache = new();

    private FormattedText GetOrCreateMeasureLabel(int measure, double seconds)
    {
        if (_measureLabelCache.TryGetValue(measure, out var cached) && cached.Seconds == seconds)
            return cached.Formatted;

        if (_measureLabelCache.Count >= MaxMeasureLabelCacheEntries)
            _measureLabelCache.Clear();

        var text = $"#{measure:D3} ({seconds:F4}s)";
        var formatted = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            MeasureLabelTypeface,
            11.0,
            Brushes.LightGray);

        _measureLabelCache[measure] = (seconds, formatted);
        return formatted;
    }

    private void DrawBeatGrid(
        DrawingContext context,
        double thickness,
        double timelineLength,
        bool isHorizontal,
        double minPos,
        double maxPos)
    {
        if (timelineLength <= 0 || Bpm <= 0)
            return;

        foreach (var line in EnumerateGridLines(timelineLength, minPos, maxPos))
        {
            var pen = line.Kind switch
            {
                GridLineKind.Measure => MeasurePen,
                GridLineKind.Beat => BeatPen,
                _ => SubBeatPen,
            };

            if (isHorizontal)
                context.DrawLine(pen, new Point(line.Position, 0), new Point(line.Position, thickness));
            else
                context.DrawLine(pen, new Point(0, line.Position), new Point(thickness, line.Position));

            if (line.Kind != GridLineKind.Measure)
                continue;

            // 마디 번호와 그 지점의 초. BPM 을 맞출 때 소리와 대조하는 기준이 된다.
            var label = GetOrCreateMeasureLabel(line.Measure, line.Seconds);

            if (isHorizontal)
                context.DrawText(label, new Point(line.Position + 3, 8));
            else
                context.DrawText(label, new Point(8, line.Position - label.Height - 2));
        }
    }

    // 화면 칸 하나가 덮는 시간 구간에 걸린 버킷들 중 가장 큰 값.
    //
    // 버킷 <-> 시각 규칙은 OggPeakLoader 한 곳에만 둔다. 여기서 다시 쓰다가
    // 온셋 마커와 최대 17ms 어긋났다. (OggPeakLoader.GetBucketRange 주석 참고)
    //
    // 최댓값을 고르는 것도 규칙의 일부다. 예전처럼 최근접 버킷 하나만 집어 오면,
    // 세로 줌이 낮아 화면 칸이 버킷보다 성길 때 킥 같은 순간 피크가 통째로 빠졌다.
    private static double GetDisplayPeak(IReadOnlyList<float> peaks, double startRatio, double endRatio)
    {
        var (from, to) = OggPeakLoader.GetBucketRange(startRatio, endRatio, peaks.Count);

        var peak = 0.0;
        for (var i = from; i < to; i++)
            peak = Math.Max(peak, peaks[i]);

        return peak;
    }
}
