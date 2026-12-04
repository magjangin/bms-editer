using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using bms_editer.Models;

namespace bms_editer.Views.Controls;

// 마디/레인 그리드를 직접 그리고 노트 배치·선택·범위 드래그 편집을 지원하는 커스텀 컨트롤.
public sealed partial class NoteGridControl : TimelineControlBase
{
    public static readonly StyledProperty<IReadOnlyList<LaneDefinition>?> LanesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<LaneDefinition>?>(nameof(Lanes));

    public static readonly StyledProperty<double> LaneWidthProperty =
        AvaloniaProperty.Register<NoteGridControl, double>(nameof(LaneWidth), 40.0);

    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> NotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(Notes));

    public static readonly StyledProperty<bool> IsCircleNoteShapeProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(IsCircleNoteShape));

    public static readonly StyledProperty<bool> IsEditModeProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(IsEditMode));

    public static readonly StyledProperty<bool> SnapToGridProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(SnapToGrid), true);

    public static readonly StyledProperty<IReadOnlyDictionary<string, string>?> WavTableProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyDictionary<string, string>?>(nameof(WavTable));

    public IReadOnlyDictionary<string, string>? WavTable
    {
        get => GetValue(WavTableProperty);
        set => SetValue(WavTableProperty, value);
    }

    // 끄면 클릭한 자리에 그대로 찍는다. 잇단음처럼 격자로 표현할 수 없는 자리를
    // 손으로 잡을 때 쓴다. 예전에는 이 값이 바인딩만 되어 있고 아무도 읽지 않아서,
    // 체크를 꺼도 언제나 격자에 반올림됐다.
    public bool SnapToGrid
    {
        get => GetValue(SnapToGridProperty);
        set => SetValue(SnapToGridProperty, value);
    }

    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> SelectedNotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(SelectedNotes));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> PlaceNoteCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(PlaceNoteCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> RemoveNoteCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(RemoveNoteCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> SelectNotesCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(SelectNotesCommand));

    // 게임 프로파일이 읽어낸 홀드 짝. 노트를 고치지 않고 위에 얹는 파생 정보라 따로 받는다.
    public static readonly StyledProperty<IReadOnlyList<HoldLink>?> HoldLinksProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<HoldLink>?>(nameof(HoldLinks));

    // 짝이 어긋난 노트. 몸통 없이 경고 테두리로 표시한다.
    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> HoldProblemNotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(HoldProblemNotes));

    public IReadOnlyList<LaneDefinition>? Lanes
    {
        get => GetValue(LanesProperty);
        set => SetValue(LanesProperty, value);
    }

    public double LaneWidth
    {
        get => GetValue(LaneWidthProperty);
        set => SetValue(LaneWidthProperty, value);
    }

    public IReadOnlyList<BmsNote>? Notes
    {
        get => GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    public bool IsCircleNoteShape
    {
        get => GetValue(IsCircleNoteShapeProperty);
        set => SetValue(IsCircleNoteShapeProperty, value);
    }

    public bool IsEditMode
    {
        get => GetValue(IsEditModeProperty);
        set => SetValue(IsEditModeProperty, value);
    }

    public IReadOnlyList<BmsNote>? SelectedNotes
    {
        get => GetValue(SelectedNotesProperty);
        set => SetValue(SelectedNotesProperty, value);
    }

    public System.Windows.Input.ICommand? PlaceNoteCommand
    {
        get => GetValue(PlaceNoteCommandProperty);
        set => SetValue(PlaceNoteCommandProperty, value);
    }

    public System.Windows.Input.ICommand? RemoveNoteCommand
    {
        get => GetValue(RemoveNoteCommandProperty);
        set => SetValue(RemoveNoteCommandProperty, value);
    }

    public System.Windows.Input.ICommand? SelectNotesCommand
    {
        get => GetValue(SelectNotesCommandProperty);
        set => SetValue(SelectNotesCommandProperty, value);
    }

    public IReadOnlyList<HoldLink>? HoldLinks
    {
        get => GetValue(HoldLinksProperty);
        set => SetValue(HoldLinksProperty, value);
    }

    public IReadOnlyList<BmsNote>? HoldProblemNotes
    {
        get => GetValue(HoldProblemNotesProperty);
        set => SetValue(HoldProblemNotesProperty, value);
    }

    // 노트 한 개마다 새로 만들면 프레임당 수천 개가 할당된다. 색이 고정이라 나눠 쓴다.
    // 백그라운드 스레드에서 정적 초기화되더라도 UI 스레드에서 접근할 수 있도록 ToImmutable()을 쓴다.
    private static readonly IPen NoteOutlinePen = new Pen(Brushes.Black, 1).ToImmutable();
    private static readonly IPen UnregisteredOutlinePen = new Pen(new SolidColorBrush(Color.FromRgb(255, 60, 60)), 1.5).ToImmutable();
    private static readonly IPen UnregisteredHatchPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 255, 60, 60)), 1.2).ToImmutable();

    private static readonly IBrush ScratchNoteBrush = new SolidColorBrush(Color.FromRgb(230, 40, 40)).ToImmutable();
    private static readonly IBrush BlackKeyNoteBrush = new SolidColorBrush(Color.FromRgb(40, 140, 230)).ToImmutable();
    private static readonly IBrush WhiteKeyNoteBrush = new SolidColorBrush(Color.FromRgb(240, 240, 240)).ToImmutable();
    private static readonly IBrush YellowNoteBrush = new SolidColorBrush(Color.FromRgb(245, 200, 45)).ToImmutable();
    private static readonly IBrush CyanNoteBrush = new SolidColorBrush(Color.FromRgb(55, 210, 235)).ToImmutable();
    private static readonly IBrush PinkNoteBrush = new SolidColorBrush(Color.FromRgb(245, 110, 185)).ToImmutable();
    private static readonly IBrush GreenNoteBrush = new SolidColorBrush(Color.FromRgb(85, 215, 105)).ToImmutable();
    private static readonly Dictionary<string, IBrush> CustomNoteBrushes = new(StringComparer.OrdinalIgnoreCase);

    // 노트 채움색도 정적 불변 브러시를 나눠 쓴다. 프로파일 색상 힌트가 있으면 우선 적용한다.
    private static IBrush GetNoteBrush(LaneDefinition lane)
    {
        if (!string.IsNullOrWhiteSpace(lane.ColorHint))
        {
            var hint = lane.ColorHint.Trim();
            switch (hint.ToUpperInvariant())
            {
                case "RED": return ScratchNoteBrush;
                case "BLUE": return BlackKeyNoteBrush;
                case "WHITE": return WhiteKeyNoteBrush;
                case "YELLOW": return YellowNoteBrush;
                case "CYAN": return CyanNoteBrush;
                case "PINK": return PinkNoteBrush;
                case "GREEN": return GreenNoteBrush;
            }

            lock (CustomNoteBrushes)
            {
                if (CustomNoteBrushes.TryGetValue(hint, out var cached))
                    return cached;

                if (Color.TryParse(hint, out var parsed))
                {
                    var brush = new SolidColorBrush(parsed).ToImmutable();
                    CustomNoteBrushes[hint] = brush;
                    return brush;
                }
            }
        }

        return GetNoteBrush(lane.Id);
    }

    private static IBrush GetNoteBrush(string laneId) => laneId switch
    {
        "16" => ScratchNoteBrush,                          // 스크래치는 빨강
        "12" or "14" or "18" => BlackKeyNoteBrush,         // 흑건은 파랑
        _ => WhiteKeyNoteBrush,                            // 백건은 백색
    };

    // 격자 펜과 배경도 매 프레임 새로 만들 이유가 없다.
    private static readonly IBrush GridBackgroundBrush = new SolidColorBrush(Color.FromArgb(40, 30, 60, 120)).ToImmutable();
    private static readonly IBrush InactiveLaneBrush = new SolidColorBrush(Color.FromArgb(145, 10, 12, 16)).ToImmutable();
    private static readonly IPen LanePen = new Pen(Brushes.DimGray, 1).ToImmutable();
    private static readonly IPen SubBeatPen = new Pen(new SolidColorBrush(Color.FromArgb(55, 150, 160, 170)), 1).ToImmutable();
    private static readonly IPen BeatPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 190, 200, 210)), 1).ToImmutable();
    private static readonly IPen MeasurePen = new Pen(Brushes.White, 1.5).ToImmutable();
    private static readonly IBrush LaneHeaderBrush = new SolidColorBrush(Color.FromArgb(165, 220, 220, 220)).ToImmutable();
    private static readonly IBrush InactiveLaneHeaderBrush = new SolidColorBrush(Color.FromArgb(80, 160, 160, 160)).ToImmutable();
    private static readonly IBrush DragFillBrush = new SolidColorBrush(Color.FromArgb(60, 255, 220, 60)).ToImmutable();
    private static readonly IPen DragOutlinePen = new Pen(Brushes.Yellow, 1).ToImmutable();
    private static readonly Typeface LaneHeaderTypeface = new("Inter, Arial, sans-serif");

    // 선택한 노트를 둘러 그리는 펜.
    //
    // 노트 자체보다 넓은 사각형이라 테두리는 노트 위가 아니라 **검은 바탕 위에** 그려진다.
    // 그래서 스크래치 레인(16)의 붉은 노트(230,40,40)와 색이 가까워도 테두리는 살아 있다.
    private static readonly IPen SelectionPen = new Pen(Brushes.Red, 2).ToImmutable();

    // 홀드 몸통 폭. 레인 폭 전체를 채우면 몸통 위에 겹친 다른 노트가 묻힌다.
    public const double HoldBodyWidthRatio = 0.44;

    // 짝이 어긋난 노트의 테두리. 선택 테두리(빨강 실선)와 헷갈리지 않게 주황 점선으로 둔다.
    private static readonly IPen HoldProblemPen = new Pen(new SolidColorBrush(Color.FromRgb(255, 120, 0)), 2, DashStyle.Dash).ToImmutable();

    private static readonly Dictionary<string, IBrush> HoldBodyBrushes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, IPen> HoldLinkPens = new(StringComparer.OrdinalIgnoreCase);

    // 종류마다 몸통 색이 달라야 샌드백·게이트·페어리가 홀드와 섞여 보이지 않는다.
    public static Color GetHoldColor(string kind) => kind.ToUpperInvariant() switch
    {
        "SANDBAG" => Color.FromArgb(220, 255, 105, 180),
        "GATE" => Color.FromArgb(210, 70, 220, 255),
        "FAIRY" => Color.FromArgb(220, 185, 120, 255),
        "DOUBLE" => Color.FromArgb(220, 120, 230, 110),
        "SPAM" => Color.FromArgb(220, 255, 140, 50),
        _ => Color.FromArgb(220, 255, 190, 40),
    };

    private static IBrush GetHoldBrush(string kind)
    {
        lock (HoldBodyBrushes)
        {
            if (!HoldBodyBrushes.TryGetValue(kind, out var brush))
            {
                brush = new SolidColorBrush(GetHoldColor(kind)).ToImmutable();
                HoldBodyBrushes[kind] = brush;
            }

            return brush;
        }
    }

    private static IPen GetHoldLinkPen(string kind)
    {
        lock (HoldLinkPens)
        {
            if (!HoldLinkPens.TryGetValue(kind, out var pen))
            {
                pen = new Pen(GetHoldBrush(kind), 4).ToImmutable();
                HoldLinkPens[kind] = pen;
            }

            return pen;
        }
    }

    static NoteGridControl()
    {
        AffectsRender<NoteGridControl>(LanesProperty, LaneWidthProperty, NotesProperty, IsCircleNoteShapeProperty,
            SelectedNotesProperty, HoldLinksProperty, HoldProblemNotesProperty, WavTableProperty);
        AffectsMeasure<NoteGridControl>(LanesProperty, LaneWidthProperty);
    }

    private readonly Dictionary<(string Text, bool IsActive), FormattedText> _laneHeaderFormattedTextCache = new();
    private HashSet<BmsNote>? _cachedSelectedSet;
    private IReadOnlyList<BmsNote>? _lastObservedSelectedNotes;

    private FormattedText GetOrCreateLaneHeaderFormattedText(LaneDefinition lane, bool isHorizontal)
    {
        var label = string.Equals(lane.Header, lane.Id, StringComparison.OrdinalIgnoreCase)
            ? lane.Header
            : isHorizontal
                ? $"{lane.Header} {lane.Id}"
                : $"{lane.Header}\n{lane.Id}";

        var key = (label, lane.IsActive);
        if (!_laneHeaderFormattedTextCache.TryGetValue(key, out var text))
        {
            text = new FormattedText(
                label,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                LaneHeaderTypeface,
                11.5,
                lane.IsActive ? LaneHeaderBrush : InactiveLaneHeaderBrush)
            {
                TextAlignment = TextAlignment.Center,
            };
            _laneHeaderFormattedTextCache[key] = text;
        }
        return text;
    }

    public NoteGridControl()
    {
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMovedForSelection;
        PointerReleased += OnPointerReleased;
        PointerCaptureLost += OnPointerCaptureLost;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var laneCount = Lanes?.Count ?? 0;
        var timelineLength = GetTimelineHeight();
        var lanesTotalThickness = laneCount * LaneWidth * HorizontalZoom;

        if (IsHorizontalView)
        {
            return new Size(timelineLength, lanesTotalThickness);
        }
        else
        {
            return new Size(lanesTotalThickness, timelineLength);
        }
    }

    public override void Render(DrawingContext context)
    {
        var lanes = Lanes;
        if (lanes is null || lanes.Count == 0)
            return;

        var laneThickness = LaneWidth * HorizontalZoom;
        var totalLanesThickness = lanes.Count * laneThickness;
        var timelineLength = GetTimelineHeight();

        var totalWidth = IsHorizontalView ? timelineLength : totalLanesThickness;
        var totalHeight = IsHorizontalView ? totalLanesThickness : timelineLength;

        var (minPos, maxPos) = GetVisibleTimelineRange(timelineLength);
        var visStart = Math.Max(0.0, minPos);
        var visEnd = Math.Min(timelineLength, maxPos);

        if (visEnd > visStart)
        {
            var visRect = IsHorizontalView
                ? new Rect(visStart, 0, visEnd - visStart, totalHeight)
                : new Rect(0, visStart, totalWidth, visEnd - visStart);
            context.FillRectangle(Brushes.Black, visRect);
            context.FillRectangle(GridBackgroundBrush, visRect);

            // 프로파일에서 사용하지 않는 비활성 레인은 어둡게 음영 처리해 실수 배치를 방지한다.
            for (var i = 0; i < lanes.Count; i++)
            {
                if (lanes[i].IsActive)
                    continue;

                var inactiveRect = IsHorizontalView
                    ? new Rect(visStart, i * laneThickness, visEnd - visStart, laneThickness)
                    : new Rect(i * laneThickness, visStart, laneThickness, visEnd - visStart);
                context.FillRectangle(InactiveLaneBrush, inactiveRect);
            }

            var thicknessOffset = 0.0;
            for (var i = 0; i <= lanes.Count; i++)
            {
                if (IsHorizontalView)
                {
                    context.DrawLine(LanePen, new Point(visStart, thicknessOffset), new Point(visEnd, thicknessOffset));
                }
                else
                {
                    context.DrawLine(LanePen, new Point(thicknessOffset, visStart), new Point(thicknessOffset, visEnd));
                }

                if (i < lanes.Count)
                    thicknessOffset += laneThickness;
            }
        }

        foreach (var line in EnumerateGridLines(timelineLength, minPos, maxPos))
        {
            var pen = line.Kind switch
            {
                GridLineKind.Measure => MeasurePen,
                GridLineKind.Beat => BeatPen,
                _ => SubBeatPen,
            };

            if (IsHorizontalView)
            {
                context.DrawLine(pen, new Point(line.Position, 0), new Point(line.Position, totalHeight));
            }
            else
            {
                context.DrawLine(pen, new Point(0, line.Position), new Point(totalWidth, line.Position));
            }
        }

        // 래인 번호(채널 번호·프로파일 라벨) 텍스트 그리기 (보이는 구간에 걸칠 때만)
        var headerPos = IsHorizontalView ? 8.0 : totalHeight - 8.0;
        if (headerPos >= minPos - 40 && headerPos <= maxPos + 40)
        {
            for (var i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                var formattedText = GetOrCreateLaneHeaderFormattedText(lane, IsHorizontalView);

                if (IsHorizontalView)
                {
                    var laneY = (i * laneThickness) + (laneThickness - formattedText.Height) / 2;
                    context.DrawText(formattedText, new Point(8, laneY));
                }
                else
                {
                    var laneX = (i * laneThickness) + (laneThickness - formattedText.Width) / 2;
                    context.DrawText(formattedText, new Point(laneX, totalHeight - formattedText.Height - 6));
                }
            }
        }

        // 홀드 몸통은 노트보다 먼저 그린다. 머리·꼬리 노트가 몸통 위에 올라와야 한다.
        DrawHoldBodies(context, lanes, laneThickness, timelineLength, minPos, maxPos);

        // 배치된 노트 그리기
        var notes = Notes;
        var selectedNotes = SelectedNotes;
        if (!ReferenceEquals(selectedNotes, _lastObservedSelectedNotes))
        {
            _lastObservedSelectedNotes = selectedNotes;
            _cachedSelectedSet = selectedNotes is { Count: > 0 } ? new HashSet<BmsNote>(selectedNotes) : null;
        }
        var selectedSet = _cachedSelectedSet;
        if (notes is not null)
        {
            var noteIndex = GetNoteRenderIndex(notes, lanes);
            var axis = CreateNoteAxis(timelineLength);
            var isHorizontal = IsHorizontalView;
            var isCircle = IsCircleNoteShape;

            for (var index = noteIndex.FirstVisible(axis, minPos - 20, maxPos + 20); index < noteIndex.Count; index++)
            {
                var noteTPos = axis.Position(noteIndex.MeasurePositions[index], noteIndex.Seconds[index]);

                // 시간 순으로 도는 중이라 화면을 지나면 뒤는 볼 필요가 없다.
                if (isHorizontal ? noteTPos > maxPos + 20 : noteTPos < minPos - 20)
                    break;

                var note = noteIndex.Notes[index];
                var laneIdx = noteIndex.LaneIndices[index];
                var noteBrush = GetNoteBrush(lanes[laneIdx]);
                var laneOffset = laneIdx * laneThickness;
                var isUnregistered = noteIndex.IsUnregisteredWav[index];
                var currentPen = isUnregistered ? UnregisteredOutlinePen : NoteOutlinePen;

                if (isHorizontal)
                {
                    if (isCircle)
                    {
                        var radius = Math.Min(7.5, (laneThickness - 4) / 2);
                        var center = new Point(noteTPos, laneOffset + laneThickness / 2);
                        context.DrawEllipse(noteBrush, currentPen, center, radius, radius);
                        if (isUnregistered)
                        {
                            var off = radius * 0.7;
                            context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y - off), new Point(center.X + off, center.Y + off));
                            context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y + off), new Point(center.X + off, center.Y - off));
                        }
                    }
                    else
                    {
                        var rect = new Rect(noteTPos - 3, laneOffset + 2, 6, laneThickness - 4);
                        context.FillRectangle(noteBrush, rect);
                        context.DrawRectangle(null, currentPen, rect);
                        if (isUnregistered)
                        {
                            context.DrawLine(UnregisteredHatchPen, rect.TopLeft, rect.BottomRight);
                            context.DrawLine(UnregisteredHatchPen, rect.BottomLeft, rect.TopRight);
                        }
                    }
                }
                else
                {
                    if (isCircle)
                    {
                        var radius = Math.Min(7.5, (laneThickness - 4) / 2);
                        var center = new Point(laneOffset + laneThickness / 2, noteTPos);
                        context.DrawEllipse(noteBrush, currentPen, center, radius, radius);
                        if (isUnregistered)
                        {
                            var off = radius * 0.7;
                            context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y - off), new Point(center.X + off, center.Y + off));
                            context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y + off), new Point(center.X + off, center.Y - off));
                        }
                    }
                    else
                    {
                        var rect = new Rect(laneOffset + 2, noteTPos - 3, laneThickness - 4, 6);
                        context.FillRectangle(noteBrush, rect);
                        context.DrawRectangle(null, currentPen, rect);
                        if (isUnregistered)
                        {
                            context.DrawLine(UnregisteredHatchPen, rect.TopLeft, rect.BottomRight);
                            context.DrawLine(UnregisteredHatchPen, rect.BottomLeft, rect.TopRight);
                        }
                    }
                }

                if (selectedSet is not null && selectedSet.Contains(note))
                {
                    var highlightPen = SelectionPen;
                    var highlightRect = isHorizontal
                        ? new Rect(noteTPos - 7, laneOffset + 1, 14, laneThickness - 2)
                        : new Rect(laneOffset + 1, noteTPos - 7, laneThickness - 2, 14);
                    context.DrawRectangle(null, highlightPen, highlightRect);
                }
            }
        }

        DrawHoldProblems(context, lanes, laneThickness, timelineLength, minPos, maxPos);

        if (_dragStartPoint is { } dragStart && _dragCurrentPoint is { } dragEnd)
        {
            var selectionRect = NormalizedRect(dragStart, dragEnd);
            context.FillRectangle(DragFillBrush, selectionRect);
            context.DrawRectangle(null, DragOutlinePen, selectionRect);
        }

        DrawGridSyncFlash(context, totalWidth, totalHeight);
    }

    // 홀드 몸통.
    //
    // 양 끝 좌표를 노트와 같은 NoteAxis 로 구한다. 노트와 같은 시간축을 써야 몸통 끝이 끝 노트와 만난다.
    // 마디 단위로 선형 보간해 늘리면 BPM 변화나 변박 구간을 지나는 홀드의 끝이 끝 노트와 어긋난다.
    private void DrawHoldBodies(
        DrawingContext context,
        IReadOnlyList<LaneDefinition> lanes,
        double laneThickness,
        double timelineLength,
        double minPos,
        double maxPos)
    {
        var links = HoldLinks;
        if (links is null || links.Count == 0)
            return;

        var holdIndex = GetHoldRenderIndex(links, lanes);
        var axis = CreateNoteAxis(timelineLength);
        var isHorizontal = axis.IsHorizontal;

        for (var i = 0; i < holdIndex.Count; i++)
        {
            var headPos = axis.Position(holdIndex.HeadMeasurePositions[i], holdIndex.HeadSeconds[i]);
            var tailPos = axis.Position(holdIndex.TailMeasurePositions[i], holdIndex.TailSeconds[i]);

            var linkMin = Math.Min(headPos, tailPos);
            var linkMax = Math.Max(headPos, tailPos);
            if (linkMax < minPos - 20 || linkMin > maxPos + 20)
                continue;

            var headLane = holdIndex.HeadLanes[i];
            var tailLane = holdIndex.TailLanes[i];

            if (headLane == tailLane)
            {
                var body = ComputeHoldBodyRect(headLane * laneThickness, laneThickness, headPos, tailPos, isHorizontal);
                context.FillRectangle(holdIndex.BodyBrushes[i], body);
            }
            else
            {
                // 채널을 건너 맺어지는 짝(게임이 여러 채널을 레인 하나로 모으는 게이트 같은 경우)은 선으로 잇는다.
                context.DrawLine(
                    holdIndex.LinkPens[i],
                    LaneCenter(headLane, headPos, laneThickness),
                    LaneCenter(tailLane, tailPos, laneThickness));
            }
        }
    }

    private void DrawHoldProblems(
        DrawingContext context,
        IReadOnlyList<LaneDefinition> lanes,
        double laneThickness,
        double timelineLength,
        double minPos,
        double maxPos)
    {
        var problems = HoldProblemNotes;
        if (problems is null || problems.Count == 0)
            return;

        var problemIndex = GetHoldProblemRenderIndex(problems, lanes);
        var axis = CreateNoteAxis(timelineLength);
        var isHorizontal = axis.IsHorizontal;

        for (var i = problemIndex.FirstVisible(axis, minPos - 20, maxPos + 20); i < problemIndex.Count; i++)
        {
            var tPos = axis.Position(problemIndex.MeasurePositions[i], problemIndex.Seconds[i]);
            if (isHorizontal ? tPos > maxPos + 20 : tPos < minPos - 20)
                break;

            var laneOffset = problemIndex.LaneIndices[i] * laneThickness;
            var rect = isHorizontal
                ? new Rect(tPos - 10, laneOffset - 1, 20, laneThickness + 2)
                : new Rect(laneOffset - 1, tPos - 10, laneThickness + 2, 20);

            context.DrawRectangle(null, HoldProblemPen, rect);
        }
    }

    // 홀드 몸통 사각형. 레인 가운데에 HoldBodyWidthRatio 폭으로, 머리에서 꼬리까지.
    public static Rect ComputeHoldBodyRect(double laneOffset, double laneThickness, double headPos, double tailPos, bool isHorizontalView)
    {
        var width = Math.Max(4.0, laneThickness * HoldBodyWidthRatio);
        var inset = (laneThickness - width) / 2;
        var start = Math.Min(headPos, tailPos);
        var length = Math.Abs(tailPos - headPos);

        return isHorizontalView
            ? new Rect(start, laneOffset + inset, length, width)
            : new Rect(laneOffset + inset, start, width, length);
    }

    private Point LaneCenter(int laneIndex, double tPos, double laneThickness) =>
        IsHorizontalView
            ? new Point(tPos, laneIndex * laneThickness + laneThickness / 2)
            : new Point(laneIndex * laneThickness + laneThickness / 2, tPos);

    private static Rect NormalizedRect(Point a, Point b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new Rect(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }
}
