using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using bms_editer.Services;

namespace bms_editer.Views.Controls;

public abstract partial class TimelineControlBase : Control
{
    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(RowHeight), 16.0);

    public static readonly StyledProperty<double> VerticalZoomProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(VerticalZoom), 1.0);

    public static readonly StyledProperty<double> HorizontalZoomProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(HorizontalZoom), 1.0);

    public static readonly StyledProperty<int> MeasureCountProperty =
        AvaloniaProperty.Register<TimelineControlBase, int>(nameof(MeasureCount), 32);

    public static readonly StyledProperty<int> BeatSplitProperty =
        AvaloniaProperty.Register<TimelineControlBase, int>(nameof(BeatSplit), 16);

    public static readonly StyledProperty<int> GridMeasureProperty =
        AvaloniaProperty.Register<TimelineControlBase, int>(nameof(GridMeasure), 4);

    public static readonly StyledProperty<double> BpmProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(Bpm), 120.0);

    public static readonly StyledProperty<double> DurationSecondsProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(DurationSeconds));

    public static readonly StyledProperty<double> PlaybackPositionSecondsProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(PlaybackPositionSeconds));

    public static readonly StyledProperty<double> AudioOffsetSecondsProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(AudioOffsetSeconds));

    public static readonly StyledProperty<double> AudioDurationSecondsProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(AudioDurationSeconds));

    public static readonly StyledProperty<bool> IsPlaybackCursorVisibleProperty =
        AvaloniaProperty.Register<TimelineControlBase, bool>(nameof(IsPlaybackCursorVisible));

    public static readonly StyledProperty<bool> IsGridSyncFlashVisibleProperty =
        AvaloniaProperty.Register<TimelineControlBase, bool>(nameof(IsGridSyncFlashVisible));

    public static readonly StyledProperty<bool> IsHorizontalViewProperty =
        AvaloniaProperty.Register<TimelineControlBase, bool>(nameof(IsHorizontalView));

    public static readonly StyledProperty<ChartTimeline?> TimelineProperty =
        AvaloniaProperty.Register<TimelineControlBase, ChartTimeline?>(nameof(Timeline));

    // 마디 위치 <-> 시각 변환. 뷰모델이 넣어준다.
    // 비어 있으면 Bpm 하나만 쓰는 균일 시간축으로 대신한다(디자이너 미리보기 등).
    public ChartTimeline? Timeline
    {
        get => GetValue(TimelineProperty);
        set => SetValue(TimelineProperty, value);
    }

    // 실제로 쓸 시간축. BPM 이 바뀌면 균일 시간축도 따라 바뀌어야 해서 캐시해 둔다.
    private ChartTimeline? _fallbackTimeline;
    private double _fallbackTimelineBpm;

    protected ChartTimeline EffectiveTimeline
    {
        get
        {
            if (Timeline is { } timeline)
                return timeline;

            if (_fallbackTimeline is null || _fallbackTimelineBpm != Bpm)
            {
                _fallbackTimeline = ChartTimeline.Uniform(Bpm);
                _fallbackTimelineBpm = Bpm;
            }

            return _fallbackTimeline;
        }
    }

    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    public double VerticalZoom
    {
        get => GetValue(VerticalZoomProperty);
        set => SetValue(VerticalZoomProperty, value);
    }

    public double HorizontalZoom
    {
        get => GetValue(HorizontalZoomProperty);
        set => SetValue(HorizontalZoomProperty, value);
    }

    public int MeasureCount
    {
        get => GetValue(MeasureCountProperty);
        set => SetValue(MeasureCountProperty, value);
    }

    public int BeatSplit
    {
        get => GetValue(BeatSplitProperty);
        set => SetValue(BeatSplitProperty, value);
    }

    public int GridMeasure
    {
        get => GetValue(GridMeasureProperty);
        set => SetValue(GridMeasureProperty, value);
    }

    public double Bpm
    {
        get => GetValue(BpmProperty);
        set => SetValue(BpmProperty, value);
    }

    public double DurationSeconds
    {
        get => GetValue(DurationSecondsProperty);
        set => SetValue(DurationSecondsProperty, value);
    }

    public double PlaybackPositionSeconds
    {
        get => GetValue(PlaybackPositionSecondsProperty);
        set => SetValue(PlaybackPositionSecondsProperty, value);
    }

    // 음원을 타임라인에서 뒤로 미는 양(초).
    // 격자와 노트는 차트 시간축 위에 그대로 두고, 음원에서 나온 것만(파형, 온셋, 재생 커서) 이 값만큼 민다.
    public double AudioOffsetSeconds
    {
        get => GetValue(AudioOffsetSecondsProperty);
        set => SetValue(AudioOffsetSecondsProperty, value);
    }

    public double AudioDurationSeconds
    {
        get => GetValue(AudioDurationSecondsProperty);
        set => SetValue(AudioDurationSecondsProperty, value);
    }

    public double AudioRatio(double audioSeconds) =>
        DurationSeconds <= 0 ? 0.0 : (audioSeconds + AudioOffsetSeconds) / DurationSeconds;

    public double AudioSecondsAtRatio(double ratio) =>
        (ratio * DurationSeconds) - AudioOffsetSeconds;

    public static double PositionToAudioRatio(
        double position,
        double timelineLength,
        bool isHorizontalView,
        double durationSeconds,
        double audioOffsetSeconds)
    {
        if (timelineLength <= 0 || durationSeconds <= 0)
            return 0;

        double timelineRatio = isHorizontalView
            ? Math.Clamp(position / timelineLength, 0, 1)
            : Math.Clamp(1.0 - (position / timelineLength), 0, 1);

        double timelineSeconds = timelineRatio * durationSeconds;
        double audioSeconds = timelineSeconds - audioOffsetSeconds;
        return Math.Clamp(audioSeconds / durationSeconds, 0, 1);
    }

    public bool IsPlaybackCursorVisible
    {
        get => GetValue(IsPlaybackCursorVisibleProperty);
        set => SetValue(IsPlaybackCursorVisibleProperty, value);
    }

    public bool IsGridSyncFlashVisible
    {
        get => GetValue(IsGridSyncFlashVisibleProperty);
        set => SetValue(IsGridSyncFlashVisibleProperty, value);
    }

    public bool IsHorizontalView
    {
        get => GetValue(IsHorizontalViewProperty);
        set => SetValue(IsHorizontalViewProperty, value);
    }

    static TimelineControlBase()
    {
        // PlaybackPositionSeconds 와 IsPlaybackCursorVisible 은 일부러 뺐다. 커서는 PlaybackCursorLayer 가 그린다.
        AffectsRender<TimelineControlBase>(
            RowHeightProperty, VerticalZoomProperty, HorizontalZoomProperty, MeasureCountProperty,
            BeatSplitProperty, GridMeasureProperty, BpmProperty, DurationSecondsProperty,
            IsGridSyncFlashVisibleProperty,
            IsHorizontalViewProperty, TimelineProperty, AudioOffsetSecondsProperty,
            LoopStartPositionProperty, LoopEndPositionProperty, IsLoopEnabledProperty);

        // HorizontalZoom 이 여기 빠져 있어서, 가로 줌을 바꾸면 다시 그려지기만 하고
        // 컨트롤 크기는 그대로였다. 레인이 잘리거나 오른쪽에 빈 자리가 남았다.
        AffectsMeasure<TimelineControlBase>(
            RowHeightProperty, VerticalZoomProperty, HorizontalZoomProperty, MeasureCountProperty,
            BeatSplitProperty, GridMeasureProperty, DurationSecondsProperty, IsHorizontalViewProperty);
    }

    protected double GetTimelineHeight() =>
        ComputeTimelineLength(DurationSeconds, MeasureCount, RowHeight, VerticalZoom, BeatSplit, GridMeasure);

    protected double GetGridSpacingScale() => ComputeGridSpacingScale(BeatSplit, GridMeasure);

    // 타임라인 길이(px)를 정하는 공식. **이 한 곳에만 둔다.**
    //
    // 컨트롤 밖(창의 스크롤·스크럽 좌표 계산)도 같은 값이 필요한데, 예전에는 그쪽이 식을 따로 베껴 갖고 있었다.
    // 식이 한쪽만 바뀌면 파형·격자는 멀쩡한데 스크럽한 자리와 소리가 어긋난다(알려진 문제 32번).
    public static double ComputeTimelineLength(
        double durationSeconds, int measureCount, double rowHeight, double verticalZoom, int beatSplit, int gridMeasure)
    {
        var spacingScale = ComputeGridSpacingScale(beatSplit, gridMeasure);
        var measureLength = measureCount * rowHeight * verticalZoom * spacingScale;
        if (durationSeconds > 0)
        {
            var audioLength = durationSeconds * rowHeight * verticalZoom * spacingScale / 2.0;
            return Math.Max(1.0, Math.Max(audioLength, measureLength));
        }

        return measureLength;
    }

    public static double ComputeGridSpacingScale(int beatSplit, int gridMeasure) =>
        Math.Max(1.0, beatSplit / (double)Math.Max(1, gridMeasure));

    protected static int Mod(int value, int divisor) => ((value % divisor) + divisor) % divisor;

    protected static bool IsMeasureBeatLine(int index, int split, int gridMeasure)
    {
        if (gridMeasure <= 0 || split < gridMeasure || split % gridMeasure != 0)
            return false;

        return Mod(index, split / gridMeasure) == 0;
    }

    protected enum GridLineKind
    {
        SubBeat,
        Beat,
        Measure,
    }

    protected readonly record struct GridLine(double Position, GridLineKind Kind, int Measure, double Seconds);

    public const double DefaultViewportBuffer = 800.0;

    private ScrollViewer? _observedScrollViewer;

    // 마지막 Render 가 실제로 그려 둔 타임라인 구간. 처음에는 비어 있어서 무조건 그리게 된다.
    private double _renderedMinPos = 1.0;
    private double _renderedMaxPos;

    // 스크롤 시 자식 렌더링은 다시 호출되지 않으므로, 컬링 범위가 바뀌도록 직접 다시 그린다.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _observedScrollViewer = this.FindAncestorOfType<ScrollViewer>();
        if (_observedScrollViewer is not null)
            _observedScrollViewer.ScrollChanged += OnObservedScrollChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_observedScrollViewer is not null)
            _observedScrollViewer.ScrollChanged -= OnObservedScrollChanged;
        _observedScrollViewer = null;
        base.OnDetachedFromVisualTree(e);
    }

    // 지금 보이는 구간이 이미 그려 둔 구간(뷰포트 + 버퍼) 안이면 다시 그릴 게 없다.
    //
    // 예전에는 스크롤 이벤트마다 노트·격자·파형을 전부 다시 기록했다. 휠을 굴리거나
    // 재생바를 따라가는 동안 프레임이 밀리는 주된 원인이었다. 버퍼를 벗어날 때만 다시 그린다.
    private void OnObservedScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var timelineLength = GetTimelineHeight();
        if (TryGetViewportInControl(out var viewport))
        {
            var (viewStart, viewEnd) = CalculateVisibleTimelineRange(viewport, timelineLength, IsHorizontalView, buffer: 0);
            if (viewStart >= _renderedMinPos && viewEnd <= _renderedMaxPos)
                return;
        }

        InvalidateVisual();
    }
}
