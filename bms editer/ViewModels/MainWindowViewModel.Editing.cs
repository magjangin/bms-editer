using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel
{
    public BulkObservableCollection<BmsWavItem> WavList { get; } = new();
    [ObservableProperty] private BmsWavItem? _selectedWavItem;

    private IReadOnlyList<BmsNote>? _notesCache;
    public IReadOnlyList<BmsNote> Notes => _notesCache ??= Chart.Notes.ToArray();

    private readonly HashSet<BmsNote> _selectedNotes = new();
    private IReadOnlyList<BmsNote> _selectedNotesCache = Array.Empty<BmsNote>();
    public IReadOnlyList<BmsNote> SelectedNotes => _selectedNotesCache;

    // 시각 순으로 정렬한 노트. 재생 중 "지금 울릴 노트"를 이진 탐색으로 찾는 데 쓴다.
    // 노트가 바뀔 때만 다시 만든다. (NotifyNotesChanged 참고)
    private BmsNote[]? _sortedNotesCache;
    private double[]? _sortedNoteSecondsCache;

    // PlaceNote / RemoveNote 의 O(N) 선형 탐색을 (LaneId, Measure) 버킷 조회로 줄인다.
    private Dictionary<(string LaneId, int Measure), List<BmsNote>>? _noteLookupBuckets;

    private BmsNote[] GetSortedNotes()
    {
        if (_sortedNotesCache is not null && _sortedNoteSecondsCache is not null)
            return _sortedNotesCache;

        var sorted = SortByTimeStable(Chart.Notes);
        var timeline = Timeline;
        var seconds = new double[sorted.Length];
        for (var i = 0; i < sorted.Length; i++)
            seconds[i] = timeline.SecondsAt(sorted[i].Measure + sorted[i].Position);

        _sortedNotesCache = sorted;
        _sortedNoteSecondsCache = seconds;
        return sorted;
    }

    // 노트를 시각(마디 + 위치) 순으로 정렬한다. 같은 시각이면 원래 순서를 지킨다(OrderBy 와 같은 안정 정렬).
    //
    // 재생을 시작할 때와 재생 중 노트가 바뀔 때마다 부른다.
    // v0.2.25 에서 (시각, 원래 자리) 튜플을 Comparison 델리게이트로 정렬했더니 실측에서 OrderBy 보다 느렸다
    // (2만 개 기준 2.08ms vs 1.80ms). 지금은 시각(double[])을 키로, 원래 자리(int[])를 값으로 두고
    // Array.Sort(keys, items) 의 기본형 키 경로로 정렬한 뒤, 같은 시각끼리 묶인 짧은 구간만 원래 자리 순으로
    // 다시 맞춰 안정성을 되찾는다. 같은 시각 구간은 화음 몇 개라 이 보정은 거의 공짜다.
    internal static BmsNote[] SortByTimeStable(IReadOnlyList<BmsNote> notes)
    {
        var count = notes.Count;
        if (count == 0)
            return Array.Empty<BmsNote>();

        var keys = new double[count];
        var order = new int[count];
        for (var i = 0; i < count; i++)
        {
            keys[i] = notes[i].Measure + notes[i].Position;
            order[i] = i;
        }

        Array.Sort(keys, order);

        // 같은 시각 구간 안에서 원래 자리 순으로. NaN 끼리도 같은 구간으로 본다(OrderBy 와 같다).
        for (var start = 0; start < count;)
        {
            var end = start + 1;
            while (end < count && keys[end].CompareTo(keys[start]) == 0)
                end++;

            if (end - start > 1)
                Array.Sort(order, start, end - start);

            start = end;
        }

        var sorted = new BmsNote[count];
        for (var i = 0; i < count; i++)
            sorted[i] = notes[order[i]];
        return sorted;
    }

    private List<BmsNote>? GetNotesInBucket(string laneId, int measure)
    {
        if (_noteLookupBuckets is null)
        {
            var buckets = new Dictionary<(string LaneId, int Measure), List<BmsNote>>();
            foreach (var note in Chart.Notes)
            {
                var key = (note.LaneId, note.Measure);
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<BmsNote>(4);
                    buckets[key] = list;
                }
                list.Add(note);
            }
            _noteLookupBuckets = buckets;
        }

        return _noteLookupBuckets.TryGetValue((laneId, measure), out var bucket) ? bucket : null;
    }

    // 노트가 바뀌었다고 알린다. 화면 갱신과 정렬 캐시 무효화가 늘 짝이어야 해서 한곳에 모은다.
    private void NotifyNotesChanged()
    {
        _sortedNotesCache = null;
        _sortedNoteSecondsCache = null;
        _noteLookupBuckets = null;
        _chartMeasureCountCache = null;
        _notesCache = Chart.Notes.ToArray();
        if (IsPlaying)
        {
            _playbackNotes = GetSortedNotes();
            _playbackNoteSeconds = _sortedNoteSecondsCache ?? Array.Empty<double>();
        }
        MarkDirty();

        // 모든 편집 경로가 여기를 지난다. 홀드 짝도 여기서 한 번에 다시 읽는다.
        // (삭제·이동·키음 교체·복제 어느 것이든 짝을 깰 수 있다)
        RecomputeHolds();
        OnPropertyChanged(nameof(MinimumMeasureCount));
        OnPropertyChanged(nameof(Notes));
    }

    private void NotifySelectionChanged()
    {
        _selectedNotesCache = _selectedNotes.ToArray();
        OnPropertyChanged(nameof(SelectedNotes));
    }

    [RelayCommand]
    private void SelectNotes(NoteSelectionArgs args)
    {
        if (!args.Additive)
        {
            SetNoteSelection(args.Notes);
            return;
        }

        // 이미 고른 것에 더한다. 이미 들어 있는 것을 다시 고르면 빼서, 잘못 잡은 것을 되돌릴 수 있다.
        foreach (var note in args.Notes)
        {
            if (!_selectedNotes.Add(note))
                _selectedNotes.Remove(note);
        }

        NotifySelectionChanged();
    }

    // 격자 밖(검색/삭제/교체 창, 통계 창 등)에서 선택 집합을 통째로 교체한다.
    // source 는 격자가 강조 색을 고르는 데만 쓴다. 선택 자체의 의미는 같다.
    public void SetNoteSelection(IEnumerable<BmsNote> notes, NoteSelectionSource source = NoteSelectionSource.Grid)
    {
        _selectedNotes.Clear();
        foreach (var note in notes)
        {
            _selectedNotes.Add(note);
        }
        NotifySelectionChanged();

        // 격자 밖에서 고른 선택은 화면 밖에 있기 쉽다. 거기로 스크롤해 준다.
        if (source != NoteSelectionSource.Grid)
            RequestScrollToSelection();
    }

    // 선택한 자리로 격자를 스크롤해 달라고 뷰에 알린다. 0~1 비율로 넘긴다.
    //
    // 통계 창에서 키음 번호를 눌러도, 검색 창에서 조건 선택을 해도, 그 노트들이
    // 지금 보이는 구간 밖에 있으면 **화면에서는 아무 일도 안 일어난 것처럼 보인다.**
    // 선택은 됐는데 어디가 선택됐는지 알 길이 없어서 기능이 없는 줄 알게 된다.
    public event Action<double>? ScrollToRatioRequested;

    private void RequestScrollToSelection()
    {
        if (_selectedNotes.Count == 0)
            return;

        // 여러 개를 골랐으면 가장 앞선 노트를 기준으로 삼는다.
        var first = _selectedNotes.MinBy(n => n.Measure + n.Position);
        if (first is null)
            return;

        var measurePosition = first.Measure + first.Position;

        var ratio = TotalTimelineDurationSeconds > 0
            ? Timeline.SecondsAt(measurePosition) / TotalTimelineDurationSeconds
            : measurePosition / Math.Max(1, MeasureCount);

        ScrollToRatioRequested?.Invoke(Math.Clamp(ratio, 0, 1));
    }

    [RelayCommand]
    public void ClearNoteSelection() => SetNoteSelection(Array.Empty<BmsNote>());

    // 선택 여부와 관계없이 지정한 노트들을 지우고, 실제로 지워진 개수를 돌려준다.
    public int DeleteNotes(IReadOnlyList<BmsNote> notes)
    {
        if (notes.Count == 0) return 0;

        var (beforeNotes, beforeSelected) = CaptureNoteSnapshot();

        // 하나씩 List.Remove 하면 지울 때마다 앞에서부터 찾고 뒤를 당겨서 O(N²)이다.
        // 만 개 단위로 지우면 창이 수 초씩 멈췄다. 집합으로 만들어 한 번에 걷어낸다.
        var targets = new HashSet<BmsNote>(notes);
        var removed = Chart.Notes.RemoveAll(targets.Contains);

        if (removed > 0)
        {
            _selectedNotes.ExceptWith(targets);
            NotifyNotesChanged();
            NotifySelectionChanged();
            RecordNoteHistory(beforeNotes, beforeSelected, $"노트 {removed}개 삭제");
        }

        return removed;
    }

    // 지정한 노트들을 마디 단위로 옮긴 자리에 복제한다.
    //
    // 이미 노트가 있는 자리와 마디 범위 밖은 건너뛴다. 겹쳐 두면 저장할 때
    // BmsWriter 가 같은 슬롯을 덮어써서 한쪽이 조용히 사라지므로 아예 만들지 않는다.
    // 만든 노트를 선택 상태로 두어 결과를 바로 확인하고 이어서 손볼 수 있게 한다.
    public NoteCopyResult CopyNotesByMeasureOffset(IReadOnlyList<BmsNote> notes, int measureOffset)
    {
        if (notes.Count == 0 || measureOffset == 0)
            return new NoteCopyResult(0, 0, 0);

        // 원본뿐 아니라 이번에 새로 만든 것까지 함께 봐야 복제본끼리 겹치는 것도 막힌다.
        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var existing in Chart.Notes)
            occupied.Add(existing.LaneId, existing.Measure, existing.Position, existing.BranchId);

        var created = new List<BmsNote>();
        var blocked = 0;
        var outOfRange = 0;

        foreach (var note in notes)
        {
            var targetMeasure = note.Measure + measureOffset;
            if (targetMeasure < 0 || targetMeasure >= MeasureCount)
            {
                outOfRange++;
                continue;
            }

            if (occupied.IsTaken(note.LaneId, targetMeasure, note.Position, note.BranchId))
            {
                blocked++;
                continue;
            }

            occupied.Add(note.LaneId, targetMeasure, note.Position, note.BranchId);

            created.Add(new BmsNote
            {
                Measure = targetMeasure,
                LaneId = note.LaneId,
                Position = note.Position,
                WavKey = note.WavKey,
                Type = note.Type,

                // 갈래(#IF) 안의 노트는 복제본도 같은 갈래에 둔다. 예전에는 빠져서 복제본만 무조건 나오는 노트가 됐다.
                BranchId = note.BranchId,
            });
        }

        if (created.Count > 0)
        {
            var (beforeNotes, beforeSelected) = CaptureNoteSnapshot();
            Chart.Notes.AddRange(created);
            NotifyNotesChanged();
            SetNoteSelection(created, NoteSelectionSource.Search);
            RecordNoteHistory(beforeNotes, beforeSelected, $"노트 {created.Count}개 복제");
        }

        return new NoteCopyResult(created.Count, blocked, outOfRange);
    }

    // 노트가 이미 있는 자리 모음. 이동·복제가 겹치는 자리를 만들지 않으려고 쓴다.
    //
    // 서로 다른 갈래(#IF 1 과 #IF 2)의 노트는 한 판에 같이 나오지 않으므로 같은 자리에 있어도 겹친 것이 아니다.
    // 예전에는 갈래를 보지 않아서, 두 갈래가 같은 자리를 쓰는 차트에서는 이동이 조용히 거부됐다.
    // 블록 밖 노트(0)는 어느 갈래와도 같이 나오므로 겹친 것으로 본다.
    private sealed class OccupiedSlots(int capacity)
    {
        private readonly Dictionary<(string Lane, int Measure, long Slot), HashSet<int>> _branches = new(capacity);

        public void Add(string laneId, int measure, double position, int branchId)
        {
            var key = ToSlotKey(laneId, measure, position);
            if (!_branches.TryGetValue(key, out var branches))
                _branches[key] = branches = new HashSet<int>(1);

            branches.Add(branchId);
        }

        public bool IsTaken(string laneId, int measure, double position, int branchId) =>
            _branches.TryGetValue(ToSlotKey(laneId, measure, position), out var branches)
            && (branchId == 0 || branches.Contains(0) || branches.Contains(branchId));

        // 마디 내 위치를 0.0001 단위로 끊어 슬롯 키를 만든다.
        // BMS 위치는 최대 1/1920(≈0.00052) 간격이라 서로 다른 자리가 같은 칸에 들어가지 않고,
        // double 오차로 미세하게 다른 같은 자리는 하나로 묶인다.
        private static (string, int, long) ToSlotKey(string laneId, int measure, double position) =>
            (laneId, measure, (long)Math.Round(position * 10000));
    }

    // 지정한 노트들의 키음 번호를 한꺼번에 바꾸고, 실제로 바뀐 개수를 돌려준다.
    public int ReplaceWavKey(IReadOnlyList<BmsNote> notes, string wavKey)
    {
        if (notes.Count == 0 || string.IsNullOrWhiteSpace(wavKey)) return 0;

        NoteSnapshot[]? beforeNotes = null;
        int[]? beforeSelected = null;

        var changed = 0;
        foreach (var note in notes)
        {
            if (note.WavKey == wavKey) continue;

            if (beforeNotes is null)
                (beforeNotes, beforeSelected) = CaptureNoteSnapshot();

            note.WavKey = wavKey;
            changed++;
        }

        if (changed > 0)
        {
            NotifyNotesChanged();
            RecordNoteHistory(beforeNotes!, beforeSelected!, $"키음 {changed}개 교체");
        }

        return changed;
    }

    [RelayCommand]
    private void DeleteSelectedNotes()
    {
        if (_selectedNotes.Count == 0) return;

        // 바로 옆에 있는 DeleteNotes 가 같은 일을 한다. 루프를 두 벌 두면 한쪽만 고치게 된다.
        DeleteNotes(SelectedNotes);
    }
}
