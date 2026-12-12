using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using bms_editer.Models;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 무작위 편집(찍기·지우기·고르기·옮기기·복사·키음 교체)을 이어서 하고,
//   * 노트가 바뀐 편집은 모두 되돌리기 기록을 남기는지
//   * 끝까지 되돌리면 단계마다 정확히 그 전 상태가 되는지, 다시 실행하면 정확히 그 뒤 상태가 되는지
//   * 고른 노트가 늘 차트 안의 노트인지
// 를 본다. 편집 경로를 새로 만들 때 기록 연결을 빠뜨리면(AGENTS 규칙 2) 여기서 걸린다.
public sealed class EditUndoFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 40;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private static readonly string[] Lanes = ["11", "12", "13", "14", "15", "16", "18"];

    private readonly string _dir = Directory.CreateTempSubdirectory("bms-edit-fuzz-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void 무작위_편집을_끝까지_되돌리고_다시_실행해도_단계마다_상태가_같다()
    {
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            using var vm = new MainWindowViewModel();
            Assert.True(vm.LoadBms(WriteChart(random)), vm.LastErrorMessage);

            var states = new List<string> { Describe(vm) };
            var log = new List<string>();
            for (var step = 0; step < 80; step++)
            {
                var before = Describe(vm);
                var undoCount = UndoCount(vm);
                log.Add(Apply(vm, random));

                var after = Describe(vm);
                var recorded = UndoCount(vm) - undoCount;
                var context = $"씨앗 {seed} 단계 {step}\n{string.Join("\n", log.TakeLast(5))}";

                Assert.True(recorded is 0 or 1, $"{context}: 기록이 {recorded}개 늘었다");
                if (before != after)
                    Assert.True(recorded == 1, $"{context}: 노트가 바뀌었는데 되돌리기 기록이 없다\n전: {before}\n후: {after}");
                if (recorded == 1)
                    states.Add(after);

                Assert.All(vm.SelectedNotes, note => Assert.Contains(note, vm.Chart.Notes));
            }

            for (var i = states.Count - 2; i >= 0; i--)
            {
                Assert.True(vm.CanUndo, $"씨앗 {seed}: {states.Count - 1 - i}번째 되돌리기를 못 한다");
                vm.UndoCommand.Execute(null);
                Assert.True(states[i] == Describe(vm), $"씨앗 {seed}: 되돌린 상태 {i} 가 다르다\n기대: {states[i]}\n실제: {Describe(vm)}");
                Assert.All(vm.SelectedNotes, note => Assert.Contains(note, vm.Chart.Notes));
            }

            Assert.False(vm.CanUndo);

            for (var i = 1; i < states.Count; i++)
            {
                vm.RedoCommand.Execute(null);
                Assert.True(states[i] == Describe(vm), $"씨앗 {seed}: 다시 실행한 상태 {i} 가 다르다\n기대: {states[i]}\n실제: {Describe(vm)}");
            }

            Assert.False(vm.CanRedo);
            vm.MarkClean();
        }
    }

    private string WriteChart(Random random)
    {
        var lines = new List<string> { "#TITLE edit fuzz", "#BPM 150" };
        for (var i = 1; i <= 4; i++)
            lines.Add($"#WAV{i:00} k{i}.wav");

        lines.Add("#00111:01020304");
        lines.Add("#00213:0100");
        if (random.Next(2) == 0)
            lines.AddRange(["#RANDOM 2", "#IF 1", "#00312:0102", "#ENDIF", "#IF 2", "#00312:0300", "#ENDIF", "#ENDRANDOM"]);
        if (random.Next(2) == 0)
            lines.Add("#00402:0.75");

        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
        return path;
    }

    private static string Apply(MainWindowViewModel vm, Random random)
    {
        var notes = vm.Chart.Notes;
        IReadOnlyList<BmsNote> Subset() => notes.Where(_ => random.Next(3) == 0).ToList();
        NotePlacementArgs Spot() => new(Lanes[random.Next(Lanes.Length)], random.Next(0, 6), random.Next(0, 16) / 16.0);

        switch (random.Next(9))
        {
            case 0:
            case 1:
            {
                vm.SelectedWavItem = vm.WavList[random.Next(vm.WavList.Count)];
                var spot = Spot();
                vm.PlaceNoteCommand.Execute(spot);
                return $"찍기 {spot} {vm.SelectedWavItem.Key}";
            }
            case 2:
            {
                var spot = notes.Count > 0 && random.Next(2) == 0
                    ? notes[random.Next(notes.Count)] is var n ? new NotePlacementArgs(n.LaneId, n.Measure, n.Position) : Spot()
                    : Spot();
                vm.RemoveNoteCommand.Execute(spot);
                return $"지우기 {spot}";
            }
            case 3:
                vm.SetNoteSelection(Subset());
                return $"고르기 {vm.SelectedNotes.Count}개";
            case 4:
            {
                var direction = (NoteMoveDirection)random.Next(Enum.GetValues<NoteMoveDirection>().Length);
                vm.MoveSelectedNotesCommand.Execute(direction);
                return $"옮기기 {direction} ({vm.SelectedNotes.Count}개)";
            }
            case 5:
                vm.DeleteSelectedNotesCommand.Execute(null);
                return "고른 것 지우기";
            case 6:
            {
                var offset = random.Next(-3, 4);
                var result = vm.CopyNotesByMeasureOffset(Subset(), offset);
                return $"복사 {offset}마디 {result}";
            }
            case 7:
            {
                var key = vm.WavList[random.Next(vm.WavList.Count)].Key;
                var changed = vm.ReplaceWavKey(Subset(), key);
                return $"키음 교체 {key} {changed}개";
            }
            default:
                vm.ClearNoteSelection();
                return "선택 해제";
        }
    }

    private static int UndoCount(MainWindowViewModel vm) =>
        ((ICollection)typeof(MainWindowViewModel).GetField("_undoStack", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(vm)!).Count;

    private static string Describe(MainWindowViewModel vm) =>
        string.Join(" ", vm.Chart.Notes
            .Select(n => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2:R}:{3}:{4}:{5}", n.Measure, n.LaneId, n.Position, n.WavKey, n.BranchId, n.Type))
            .Order(StringComparer.Ordinal));
}
