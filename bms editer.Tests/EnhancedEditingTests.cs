using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using bms_editer.Models;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

public sealed class EnhancedEditingTests
{
    private static MainWindowViewModel CreateVmWithWavs(params string[] keys)
    {
        var vm = new MainWindowViewModel();
        foreach (var key in keys)
        {
            vm.Chart.WavTable[key] = $"{key}.wav";
            vm.WavList.Add(new BmsWavItem { Key = key, FilePath = $"{key}.wav" });
        }

        if (vm.WavList.Count > 0)
            vm.SelectedWavItem = vm.WavList[0];

        return vm;
    }

    private static GameProfile CreateKeyValueHoldProfile() => new()
    {
        Id = "test-hold",
        DisplayName = "Test Hold",
        HoldRules = new List<HoldRule>
        {
            new HoldRule
            {
                Kind = "Hold",
                Scope = HoldScope.Channel,
                Policy = HoldPairingPolicy.FifoQueue,
                Role = new HoldRoleRule
                {
                    Type = HoldRoleSource.KeyValue,
                    HeadKeys = new List<string> { "01" },
                    TailKeys = new List<string> { "02" },
                }
            }
        }
    };

    [Fact]
    public void PlaceNote_And_RemoveNote_Respect_ActivePlaybackBranchId()
    {
        var vm = CreateVmWithWavs("01", "02");
        vm.Chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "11", Position = 0.0, WavKey = "01", BranchId = 1 });
        vm.Chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "11", Position = 0.0, WavKey = "01", BranchId = 2 });

        vm.ActivePlaybackBranchId = 2;
        vm.SelectedWavItem = vm.WavList[1]; // "02"

        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));

        Assert.Equal("01", vm.Chart.Notes.First(n => n.BranchId == 1).WavKey);
        Assert.Equal("02", vm.Chart.Notes.First(n => n.BranchId == 2).WavKey);

        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("12", 1, 0.5));
        var added = vm.Chart.Notes.Single(n => n.LaneId == "12");
        Assert.Equal(2, added.BranchId);

        vm.RemoveNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));
        Assert.Single(vm.Chart.Notes, n => n.LaneId == "11" && n.BranchId == 1);
        Assert.DoesNotContain(vm.Chart.Notes, n => n.LaneId == "11" && n.BranchId == 2);
    }

    [Fact]
    public void FreePlacement_Allows_LastMeasure_End_Beyond_OneSplit()
    {
        var grid = new NoteGridControl
        {
            Lanes = LaneDefinition.CreateDefault(),
            MeasureCount = 4,
            BeatSplit = 4,
            SnapToGrid = false,
            RowHeight = 120,
            VerticalZoom = 1.0,
            HorizontalZoom = 1.0,
            LaneWidth = 40,
            Bpm = 120,
            IsHorizontalView = false,
        };

        // 세로 뷰에서 y=0 근처는 마지막 마디(3번 마디)의 끝(100%)에 가깝다.
        var timelineHeight = 4 * 120.0;
        var nearEndY = timelineHeight * 0.025; // 97.5% 지점 -> 마디 3의 0.90 위치
        var placed = grid.PlacementAt(new Point(20, nearEndY));

        Assert.NotNull(placed);
        Assert.Equal(3, placed.Measure);
        Assert.True(placed.Position > 0.85, $"기대: > 0.85, 실제: {placed.Position}");
    }

    [Fact]
    public void Clipboard_Copy_Cut_Paste_And_SelectAll_Work_With_Undo()
    {
        var vm = CreateVmWithWavs("01");
        vm.Bpm = 120; // 1마디 = 2초
        vm.MeasureCount = 8;
        vm.BeatSplit = 4;
        vm.Chart.Notes.Add(new BmsNote { Measure = 0, LaneId = "11", Position = 0.0, WavKey = "01" });
        vm.Chart.Notes.Add(new BmsNote { Measure = 0, LaneId = "12", Position = 0.25, WavKey = "01" });

        vm.SelectAllNotesCommand.Execute(null);
        Assert.Equal(2, vm.SelectedNotes.Count);

        vm.CopySelectedNotesCommand.Execute(null);
        Assert.True(vm.CanPasteNotes);

        // 커서를 2마디 시작(4.0초)으로 이동 후 붙여넣기
        vm.PlaybackPositionSeconds = 4.0;
        vm.PasteNotesAtCursorCommand.Execute(null);

        Assert.Equal(4, vm.Chart.Notes.Count);
        Assert.Contains(vm.Chart.Notes, n => n.Measure == 2 && n.LaneId == "11" && Math.Abs(n.Position - 0.0) < 1e-6);
        Assert.Contains(vm.Chart.Notes, n => n.Measure == 2 && n.LaneId == "12" && Math.Abs(n.Position - 0.25) < 1e-6);

        // Undo 시 붙여넣기 취소
        vm.UndoCommand.Execute(null);
        Assert.Equal(2, vm.Chart.Notes.Count);

        // Cut 후 다른 마디로 Paste
        vm.SelectAllNotesCommand.Execute(null);
        vm.CutSelectedNotesCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);

        vm.PlaybackPositionSeconds = 2.0; // 1마디 시작
        vm.PasteNotesAtCursorCommand.Execute(null);
        Assert.Equal(2, vm.Chart.Notes.Count);
        Assert.All(vm.Chart.Notes, n => Assert.Equal(1, n.Measure));
    }

    [Theory]
    [InlineData(100.0)]
    [InlineData(-150.0)]
    public void Paste_Lands_Where_The_Cursor_Is_Drawn_With_Audio_Offset(double offsetMs)
    {
        var vm = CreateVmWithWavs("01");
        vm.Bpm = 120; // 1마디 = 2초
        vm.MeasureCount = 8;
        vm.SnapToGrid = false; // 격자에 붙으면 어긋남이 가려진다
        vm.AudioOffsetMs = offsetMs;
        vm.Chart.Notes.Add(new BmsNote { Measure = 0, LaneId = "11", Position = 0.0, WavKey = "01" });
        vm.SelectAllNotesCommand.Execute(null);
        vm.CopySelectedNotesCommand.Execute(null);

        // 커서는 `음원 시각 + 오프셋` 자리에 그려진다. 음원 4.0초 - 오프셋 이면 화면에서 차트 4.0초(2마디) 위다.
        vm.PlaybackPositionSeconds = 4.0 - (offsetMs / 1000.0);
        vm.PasteNotesAtCursorCommand.Execute(null);

        var pasted = Assert.Single(vm.Chart.Notes, n => n.Measure != 0);
        Assert.Equal(2, pasted.Measure);
        Assert.Equal(0.0, pasted.Position, 6);
    }

    [Fact]
    public void Mirror_And_Quantize_Transform_SelectedNotes_Safely()
    {
        var vm = CreateVmWithWavs("01");
        var n1 = new BmsNote { Measure = 1, LaneId = "11", Position = 0.26, WavKey = "01" };
        var n2 = new BmsNote { Measure = 1, LaneId = "16", Position = 0.51, WavKey = "01" };
        vm.Chart.Notes.Add(n1);
        vm.Chart.Notes.Add(n2);
        vm.BeatSplit = 4;
        vm.SetNoteSelection(new[] { n1, n2 });

        // 16(스크래치)은 고정, 11은 대칭 끝인 18로 반전
        vm.MirrorSelectedNotesCommand.Execute(null);
        Assert.Equal("18", n1.LaneId);
        Assert.Equal("16", n2.LaneId);

        // 1/4 격자로 정렬
        vm.QuantizeSelectedNotesCommand.Execute(null);
        Assert.Equal(0.25, n1.Position, 6);
        Assert.Equal(0.50, n2.Position, 6);

        vm.UndoCommand.Execute(null);
        Assert.Equal(0.26, vm.Chart.Notes.First(n => n.LaneId == "18").Position, 6);
        vm.UndoCommand.Execute(null);
        Assert.Equal("11", vm.Chart.Notes.First(n => Math.Abs(n.Position - 0.26) < 1e-6).LaneId);
    }

    [Fact]
    public void HoldPairEditing_And_ExpandSelection_Work()
    {
        var vm = CreateVmWithWavs("01", "02");
        vm.SelectedProfile = CreateKeyValueHoldProfile();

        vm.SelectedWavItem = vm.WavList[0]; // "01" (Head)
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.0));
        vm.SelectedWavItem = vm.WavList[1]; // "02" (Tail)
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 1, 0.5));

        Assert.Equal(2, vm.Chart.Notes.Count);
        Assert.Single(vm.HoldLinks);
        Assert.Equal("01", vm.HoldLinks[0].Head.WavKey);
        Assert.Equal("02", vm.HoldLinks[0].Tail.WavKey);

        // 홀드 쌍 함께 편집 ON -> Head만 선택해도 Tail까지 함께 선택되고 함께 삭제됨
        vm.SyncHoldPairEditing = true;
        vm.SelectNotesCommand.Execute(new NoteSelectionArgs(new[] { vm.HoldLinks[0].Head }));
        Assert.Equal(2, vm.SelectedNotes.Count);

        vm.DeleteSelectedNotesCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);
    }

    [Fact]
    public void BatchDragEdit_Records_Single_UndoStep()
    {
        var vm = CreateVmWithWavs("01");
        vm.BeginNoteEditBatchCommand.Execute(null);
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("11", 0, 0.0));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("12", 0, 0.25));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 0, 0.5));
        vm.CommitNoteEditBatchCommand.Execute("노트 배치");

        Assert.Equal(3, vm.Chart.Notes.Count);
        Assert.True(vm.CanUndo);

        // Undo 1번으로 3개 모두 취소되어야 한다.
        vm.UndoCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);
        Assert.False(vm.CanUndo);
    }

    [Fact]
    public void HoldBodySelection_Selects_Head_And_Tail_While_Endpoint_Selects_Single()
    {
        var head = new BmsNote { Measure = 1, LaneId = "13", Position = 0.0, WavKey = "01" };
        var tail = new BmsNote { Measure = 1, LaneId = "13", Position = 0.5, WavKey = "02" };
        var grid = new NoteGridControl
        {
            Lanes = LaneDefinition.CreateDefault(),
            Notes = new[] { head, tail },
            HoldLinks = new[] { new HoldLink(head, tail, "Hold") },
            MeasureCount = 4,
            BeatSplit = 4,
            RowHeight = 120,
            VerticalZoom = 1.0,
            HorizontalZoom = 1.0,
            LaneWidth = 40,
            Bpm = 120,
            IsHorizontalView = true,
        };

        var bodyClick = new Point(150, 140);
        var fromBody = grid.SelectNotesInRect(bodyClick, bodyClick);
        Assert.Equal(2, fromBody.Count);
        Assert.Contains(head, fromBody);
        Assert.Contains(tail, fromBody);

        var headClick = new Point(120, 140);
        var fromHead = grid.SelectNotesInRect(headClick, headClick);
        Assert.Single(fromHead);
        Assert.Same(head, fromHead[0]);
    }
}
