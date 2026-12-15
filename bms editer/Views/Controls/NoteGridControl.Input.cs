using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Input;
using bms_editer.Models;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
    private enum EditDragKind
    {
        None,
        Place,
        Remove,
    }

    private Point? _dragStartPoint;
    private Point? _dragCurrentPoint;

    // 이번 드래그가 기존 선택에 더하는 것인지(Ctrl/Shift), 갈아끼우는 것인지.
    private bool _isAdditiveDrag;

    private EditDragKind _editDragKind;
    private NotePlacementArgs? _lastEditDragPlacement;

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Focus();

        var point = e.GetCurrentPoint(this);
        var lanes = Lanes;
        if (lanes is null || lanes.Count == 0 || Bpm <= 0)
            return;

        // Ctrl/Shift 를 누른 채 끌면 **편집 모드에서도** 범위 선택이 된다.
        //
        // 예전에는 모드로만 갈려서, 찍고 -> 고르고 -> 방향키로 옮기려면 매번 ✏️ 토글을
        // 왕복해야 했다. 게다가 토글을 누르는 순간 포커스가 격자를 떠나 방향키도 안 먹었다.
        var additive = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (!IsEditMode || additive)
        {
            if (point.Properties.IsLeftButtonPressed)
            {
                _dragStartPoint = point.Position;
                _dragCurrentPoint = point.Position;
                _isAdditiveDrag = additive;
                e.Pointer.Capture(this);
                InvalidateVisual();
            }
            return;
        }

        if (PlacementAt(point.Position) is not { } args)
            return;

        if (point.Properties.IsLeftButtonPressed)
        {
            if (PlaceNoteCommand?.CanExecute(args) == true)
            {
                if (!IsHoldPlacementMode)
                {
                    BeginEditBatchCommand?.Execute(null);
                    _editDragKind = EditDragKind.Place;
                    _lastEditDragPlacement = args;
                    e.Pointer.Capture(this);
                }

                PlaceNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            if (RemoveNoteCommand?.CanExecute(args) == true)
            {
                BeginEditBatchCommand?.Execute(null);
                _editDragKind = EditDragKind.Remove;
                _lastEditDragPlacement = args;
                e.Pointer.Capture(this);

                RemoveNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
    }

    // 격자 위의 한 점이 어느 레인·마디·위치인지. 찍을 수 없는 자리면 null.
    public NotePlacementArgs? PlacementAt(Point point)
    {
        var lanes = Lanes;
        if (lanes is null || lanes.Count == 0 || MeasureCount <= 0)
            return null;

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (laneThickness <= 0 || timelineLength <= 0)
            return null;

        var thicknessPos = IsHorizontalView ? point.Y : point.X;
        var clickedLaneIndex = (int)Math.Floor(thicknessPos / laneThickness);
        if (clickedLaneIndex < 0 || clickedLaneIndex >= lanes.Count)
            return null;

        var clickedLaneId = lanes[clickedLaneIndex].Id;

        var tPos = IsHorizontalView ? point.X : point.Y;
        var split = Math.Max(1, BeatSplit);

        int measure;
        double position;

        var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

        // 클릭한 자리를 마디 위치로 되돌린다. 그리는 쪽과 같은 시간축을 쓴다.
        var clickedMeasurePosition = DurationSeconds > 0
            ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
            : ratio * MeasureCount;

        // 마디 수 밖을 누르면 찍지 않는다.
        //
        // 예전에는 아래 당기기가 먼 곳까지 끌어와서, 음원이 마디 수보다 긴 차트에서 곡 뒤쪽을 누르면
        // 누른 자리가 아니라 마지막 마디 끝 칸에 노트가 생겼다. 화면 밖이라 찍힌 줄도 몰랐다.
        if (clickedMeasurePosition - MeasureCount > 1e-6)
            return null;

        if (SnapToGrid)
        {
            var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

            // 맨 끝을 클릭하면 반올림이 마디 경계를 딱 넘어서 measure == MeasureCount 가 된다.
            // 예전에는 그대로 거부해서 **곡 마지막 격자 칸에는 노트를 찍을 수 없었다.**
            // 거부하는 대신 마지막 칸으로 당겨준다.
            totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

            measure = totalStepIndex / split;
            position = (double)(totalStepIndex % split) / split;
        }
        else
        {
            // 자유 배치 시에는 현재 BeatSplit 과 무관하게 저장 최대 해상도(1/1920) 직전까지 허용한다.
            var clamped = Math.Clamp(clickedMeasurePosition, 0.0, MeasureCount - (1.0 / 1920.0));
            measure = (int)Math.Floor(clamped);
            position = clamped - measure;
        }

        if (measure < 0 || measure >= MeasureCount)
            return null;

        return new NotePlacementArgs(clickedLaneId, measure, position);
    }

    private void OnPointerMovedForSelection(object? sender, PointerEventArgs e)
    {
        if (_editDragKind != EditDragKind.None)
        {
            if (PlacementAt(e.GetCurrentPoint(this).Position) is { } args && !IsSamePlacementSlot(_lastEditDragPlacement, args))
            {
                _lastEditDragPlacement = args;
                if (_editDragKind == EditDragKind.Place && PlaceNoteCommand?.CanExecute(args) == true)
                {
                    PlaceNoteCommand.Execute(args);
                    InvalidateVisual();
                }
                else if (_editDragKind == EditDragKind.Remove && RemoveNoteCommand?.CanExecute(args) == true)
                {
                    RemoveNoteCommand.Execute(args);
                    InvalidateVisual();
                }
            }
            return;
        }

        if (_dragStartPoint is null)
            return;

        _dragCurrentPoint = e.GetCurrentPoint(this).Position;
        InvalidateVisual();
    }

    private static bool IsSamePlacementSlot(NotePlacementArgs? a, NotePlacementArgs b) =>
        a is not null
        && a.Measure == b.Measure
        && string.Equals(a.LaneId, b.LaneId, StringComparison.OrdinalIgnoreCase)
        && Math.Abs(a.Position - b.Position) < 0.0001;

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_editDragKind != EditDragKind.None)
        {
            FinishEditDrag(e.Pointer);
            e.Handled = true;
            return;
        }

        if (_dragStartPoint is not { } dragStart || _dragCurrentPoint is not { } dragEnd)
            return;

        _dragStartPoint = null;
        _dragCurrentPoint = null;
        e.Pointer.Capture(null);

        var selected = SelectNotesInRect(dragStart, dragEnd);
        var args = new NoteSelectionArgs(selected, _isAdditiveDrag);
        _isAdditiveDrag = false;

        if (SelectNotesCommand?.CanExecute(args) == true)
        {
            SelectNotesCommand.Execute(args);
        }

        InvalidateVisual();
    }

    internal List<BmsNote> SelectNotesInRect(Point dragStart, Point dragEnd)
    {
        var selected = new List<BmsNote>();
        var lanes = Lanes;
        var notes = Notes;
        if (lanes is null || lanes.Count == 0 || notes is null)
            return selected;

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0)
            return selected;

        var selectionRect = NormalizedRect(dragStart, dragEnd).Inflate(2);

        // 그리기 색인을 그대로 쓴다. 노트 위치·레인이 화면에 그린 것과 한 치도 다를 수 없고,
        // 사각형에 걸치는 구간만 이진 탐색으로 훑는다.
        // 예전에는 놓을 때마다 곡 전체 노트의 시각을 다시 계산하고 레인을 문자열로 찾았다.
        var noteIndex = GetNoteRenderIndex(notes, lanes);
        var axis = CreateNoteAxis(timelineLength);
        var (rangeLow, rangeHigh) = IsHorizontalView
            ? (selectionRect.Left, selectionRect.Right)
            : (selectionRect.Top, selectionRect.Bottom);

        var selectedSet = new HashSet<BmsNote>();
        for (var index = noteIndex.FirstVisible(axis, rangeLow, rangeHigh); index < noteIndex.Count; index++)
        {
            var noteTPos = axis.Position(noteIndex.MeasurePositions[index], noteIndex.Seconds[index]);
            if (IsHorizontalView ? noteTPos > rangeHigh : noteTPos < rangeLow)
                break;

            var laneOffset = noteIndex.LaneIndices[index] * laneThickness;
            var noteCenter = IsHorizontalView
                ? new Point(noteTPos, laneOffset + laneThickness / 2)
                : new Point(laneOffset + laneThickness / 2, noteTPos);

            if (selectionRect.Contains(noteCenter) && selectedSet.Add(noteIndex.Notes[index]))
                selected.Add(noteIndex.Notes[index]);
        }

        // 홀드 몸통(금색/분홍)을 클릭하거나 드래그로 걸치면 시작과 끝 노트를 함께 선택한다.
        // 양 끝점(Head/Tail)을 개별 클릭해 길이를 조절할 수 있도록 몸통 양 끝에서 살짝 안쪽 영역을 판정한다.
        var links = HoldLinks;
        if (links is { Count: > 0 })
        {
            var laneIndices = new Dictionary<string, int>(lanes.Count, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < lanes.Count; i++)
                laneIndices[lanes[i].Id] = i;

            var timeline = DurationSeconds > 0 && Bpm > 0 ? EffectiveTimeline : null;
            for (var i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (!laneIndices.TryGetValue(link.Head.LaneId, out var headLane)
                    || !laneIndices.TryGetValue(link.Tail.LaneId, out var tailLane)
                    || headLane != tailLane)
                    continue;

                var headMeasurePos = link.Head.Measure + link.Head.Position;
                var tailMeasurePos = link.Tail.Measure + link.Tail.Position;
                var headPos = axis.Position(headMeasurePos, timeline?.SecondsAt(headMeasurePos) ?? 0.0);
                var tailPos = axis.Position(tailMeasurePos, timeline?.SecondsAt(tailMeasurePos) ?? 0.0);

                var body = ComputeHoldBodyRect(headLane * laneThickness, laneThickness, headPos, tailPos, IsHorizontalView);
                var hitBody = TrimHoldBodyEnds(body, IsHorizontalView);
                if (!selectionRect.Intersects(hitBody))
                    continue;

                if (selectedSet.Add(link.Head))
                    selected.Add(link.Head);
                if (selectedSet.Add(link.Tail))
                    selected.Add(link.Tail);
            }
        }

        return selected;
    }

    private static Rect TrimHoldBodyEnds(Rect body, bool isHorizontal)
    {
        var length = isHorizontal ? body.Width : body.Height;
        if (length <= 0)
            return body;

        var trim = Math.Min(6.0, length * 0.25);
        return isHorizontal
            ? new Rect(body.X + trim, body.Y, Math.Max(1.0, body.Width - (trim * 2)), body.Height)
            : new Rect(body.X, body.Y + trim, body.Width, Math.Max(1.0, body.Height - (trim * 2)));
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_editDragKind != EditDragKind.None)
        {
            FinishEditDrag(null);
            return;
        }

        if (_dragStartPoint is null)
            return;

        _dragStartPoint = null;
        _dragCurrentPoint = null;
        _isAdditiveDrag = false;
        InvalidateVisual();
    }

    private void FinishEditDrag(IPointer? pointer)
    {
        var kind = _editDragKind;
        _editDragKind = EditDragKind.None;
        _lastEditDragPlacement = null;
        pointer?.Capture(null);

        var description = kind == EditDragKind.Place ? "노트 배치" : "노트 삭제";
        CommitEditBatchCommand?.Execute(description);
    }
}
