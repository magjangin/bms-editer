using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using bms_editer.Models;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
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

        var crossThickness = IsHorizontalView ? totalHeight : totalWidth;
        DrawLoopBand(context, crossThickness, timelineLength, minPos, maxPos);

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

        // 글자는 파형 쪽에만 둔다. 격자에 두면 첫 레인의 노트를 가린다.
        DrawLoopEdges(context, crossThickness, timelineLength, minPos, maxPos, withLabels: false);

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
            var laneBrushes = GetLaneBrushes(lanes);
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
                var noteBrush = laneBrushes[laneIdx];
                var laneOffset = laneIdx * laneThickness;
                var isUnregistered = noteIndex.IsUnregisteredWav[index];
                var currentPen = isUnregistered ? UnregisteredOutlinePen : NoteOutlinePen;

                DrawSingleNote(context, noteBrush, currentPen, noteTPos, laneOffset, laneThickness, isHorizontal, isCircle, isUnregistered);

                if (selectedSet is not null && selectedSet.Contains(note))
                {
                    var highlightRect = isHorizontal
                        ? new Rect(noteTPos - 7, laneOffset + 1, 14, laneThickness - 2)
                        : new Rect(laneOffset + 1, noteTPos - 7, laneThickness - 2, 14);
                    context.DrawRectangle(null, SelectionPen, highlightRect);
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

    private static void DrawSingleNote(
        DrawingContext context,
        IBrush noteBrush,
        IPen outlinePen,
        double noteTPos,
        double laneOffset,
        double laneThickness,
        bool isHorizontal,
        bool isCircle,
        bool isUnregistered)
    {
        if (isCircle)
        {
            var radius = Math.Min(7.5, (laneThickness - 4) / 2);
            var center = isHorizontal
                ? new Point(noteTPos, laneOffset + laneThickness / 2)
                : new Point(laneOffset + laneThickness / 2, noteTPos);
            context.DrawEllipse(noteBrush, outlinePen, center, radius, radius);
            if (isUnregistered)
            {
                var off = radius * 0.7;
                context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y - off), new Point(center.X + off, center.Y + off));
                context.DrawLine(UnregisteredHatchPen, new Point(center.X - off, center.Y + off), new Point(center.X + off, center.Y - off));
            }
            return;
        }

        var rect = isHorizontal
            ? new Rect(noteTPos - 3, laneOffset + 2, 6, laneThickness - 4)
            : new Rect(laneOffset + 2, noteTPos - 3, laneThickness - 4, 6);
        context.FillRectangle(noteBrush, rect);
        context.DrawRectangle(null, outlinePen, rect);
        if (isUnregistered)
        {
            context.DrawLine(UnregisteredHatchPen, rect.TopLeft, rect.BottomRight);
            context.DrawLine(UnregisteredHatchPen, rect.BottomLeft, rect.TopRight);
        }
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
