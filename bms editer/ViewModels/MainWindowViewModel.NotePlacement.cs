using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel
{
    // 선택한 노트를 통째로 옮긴다. **하나라도 못 가면 아무것도 옮기지 않는다.**
    //
    // 예전에는 노트마다 따로 판단해서, 앞이 막히면 막힌 것만 제자리에 남고 나머지는
    // 움직였다. 선택의 상대 간격이 무너져서 패턴 모양이 깨졌다(6번). 게다가
    // 자리 검사가 선택된 노트를 통째로 제외해서, 남은 노트 위로 겹쳐 올라갈 수도 있었다.
    // 겹치면 저장할 때 BmsWriter 가 같은 슬롯을 덮어써 한쪽이 조용히 사라진다(5번).
    [RelayCommand]
    private void MoveSelectedNotes(NoteMoveDirection direction)
    {
        if (_selectedNotes.Count == 0) return;

        var split = Math.Max(1, BeatSplit);
        var lanes = DisplayLanes;

        // "수직위치 고정"이 켜져 있으면 시간 위치는 건드리지 않는다. 레인만 옮긴다.
        // (세로 뷰에서 세로축이 곧 시간축이라 체크박스 이름이 이렇게 붙어 있다)
        if (LockVerticalPosition && direction is NoteMoveDirection.TimeForward or NoteMoveDirection.TimeBackward)
            return;

        // 1단계: 옮길 자리를 전부 미리 구한다. 하나라도 못 구하면 그만둔다.
        var moves = new List<(BmsNote Note, int Measure, double Position, string LaneId)>(_selectedNotes.Count);

        foreach (var note in _selectedNotes)
        {
            var target = direction switch
            {
                NoteMoveDirection.TimeForward => OffsetInTime(note, 1, split),
                NoteMoveDirection.TimeBackward => OffsetInTime(note, -1, split),
                NoteMoveDirection.LanePrevious => OffsetInLane(note, -1, lanes),
                NoteMoveDirection.LaneNext => OffsetInLane(note, 1, lanes),
                _ => null,
            };

            if (target is not { } t)
                return;

            moves.Add((note, t.Measure, t.Position, t.LaneId));
        }

        // 2단계: 선택 밖의 노트와 부딪히는지 확인한다.
        //
        // 옮긴 것끼리는 보지 않는다. 전부 같은 만큼 움직이므로 새로 겹칠 수 없고, 겹쳤다면 파일에서부터 겹쳐 있던 것이다
        // (같은 채널 줄이 두 번 나오는 차트). 예전에는 그런 노트가 하나라도 섞이면 방향키가 아무 반응이 없었다.
        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var note in Chart.Notes)
        {
            if (!_selectedNotes.Contains(note))
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
        }

        foreach (var move in moves)
        {
            if (occupied.IsTaken(move.LaneId, move.Measure, move.Position, move.Note.BranchId))
                return;
        }

        // 3단계: 확인이 끝났으니 한꺼번에 옮긴다.
        var (beforeNotes, beforeSelected) = CaptureNoteSnapshot();
        foreach (var (note, measure, position, laneId) in moves)
        {
            note.Measure = measure;
            note.Position = position;
            note.LaneId = laneId;
        }

        NotifyNotesChanged();
        RecordNoteHistory(beforeNotes, beforeSelected, "노트 이동");
    }

    // 노트를 시간축으로 격자 한 칸만큼 **옮긴다.** 격자에 붙이지 않는다.
    //
    // 예전에는 Math.Round((Measure + Position) * split) 으로 위치를 다시 계산해서,
    // 현재 격자로 표현할 수 없는 노트는 옮기는 순간 자리가 바뀌었다.
    // 12분할로 찍은 3잇단음을 16분할 상태에서 건드리면 잇단음이 뭉개졌다.
    private (int Measure, double Position, string LaneId)? OffsetInTime(BmsNote note, int steps, int split)
    {
        var total = note.Measure + note.Position + ((double)steps / split);
        if (total < 0)
            return null;

        // 부동소수 오차로 마디 경계에서 한 칸 밀리지 않도록 여유를 두고 자른다.
        var measure = (int)Math.Floor(total + PositionEpsilon);
        var position = total - measure;
        if (position < PositionEpsilon)
            position = 0.0;

        if (measure < 0 || measure >= MeasureCount)
            return null;

        return (measure, position, note.LaneId);
    }

    private static (int Measure, double Position, string LaneId)? OffsetInLane(
        BmsNote note, int steps, IReadOnlyList<LaneDefinition> lanes)
    {
        var currentIndex = -1;
        for (var i = 0; i < lanes.Count; i++)
        {
            if (lanes[i].Id == note.LaneId)
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex == -1)
            return null;

        var newIndex = currentIndex + steps;
        if (newIndex < 0 || newIndex >= lanes.Count)
            return null;

        return (note.Measure, note.Position, lanes[newIndex].Id);
    }

    // 마디 내 위치를 같은 자리로 볼 허용오차. OccupiedSlots.ToSlotKey 의 1/10000 눈금과 짝이다.
    private const double PositionEpsilon = 0.0001;

    // 이 차트가 쓰는 키 자릿수. 규칙은 WavKey 한 곳에 있고, 검색 창과 컨트롤 패널도
    // 번호 범위의 최댓값을 여기서 받아 간다.
    public int WavKeyWidth => WavKey.WidthOf(Chart);

    // 비어 있는 다음 키음 번호. **차트가 쓰는 자릿수에 맞춰서** 만든다.
    //
    // 예전에는 항상 2자리만 만들었다. 기존 키가 전부 3자리인 차트에서는 2자리 "01" 이
    // "비어 있는" 키로 보이는데, 저장할 때 BmsWriter 가 폭을 3으로 맞추면서 "001" 이 되어
    // 기존 001번 키음을 조용히 덮어썼다. 001을 쓰던 노트가 전부 다른 소리로 바뀌었다.
    //
    // 번호는 문자열이 아니라 **값**으로 비교한다. 테이블 키는 대소문자·자릿수를 가리는 문자열이라
    // "01" 이 있는데 3자리 차트에서 "001" 을 빈 번호로 보거나, "0a" 가 있는데 "0A" 를 빈 번호로 봤다.
    // 저장하면 BmsWriter 가 폭·대문자를 맞추면서 두 정의가 한 번호로 겹친다.
    // 노트만 가리키고 #WAV 정의가 없는 번호는 일부러 빈 번호로 둔다. 정의가 빠진 채 열린 차트에 그 키음을
    // 다시 담으면 소리 없던 노트들이 되살아나는 흐름을 사용자가 쓴다.
    // 예전에는 후보 번호마다 Format 으로 문자열을 만들어 찾았다. 쓰인 값을 한 번 표시해 두고 첫 빈칸을 고른다.
    private string GetNextWavKey()
    {
        var width = WavKeyWidth;
        var limit = WavKey.MaxValue(width);
        var used = new bool[limit + 1];

        foreach (var key in Chart.WavTable.Keys)
        {
            if (WavKey.TryParse(key, out var value) && value <= limit)
                used[value] = true;
        }

        // 00 / 000 은 "빈 자리"를 뜻하므로 1부터 시작한다.
        for (var value = 1; value <= limit; value++)
        {
            if (!used[value])
                return WavKey.Format(value, width);
        }

        throw new InvalidOperationException("WAV 키 한도를 초과했습니다.");
    }

    // 실패하면 false. 예전에는 예외를 삼켜서 [키음 추가]가 조용히 아무 일도 안 했다.
    public bool AddWav(string filePath)
    {
        if (!File.Exists(filePath))
        {
            LastErrorMessage = "파일을 찾을 수 없습니다.";
            return false;
        }

        try
        {
            var key = GetNextWavKey();
            Chart.WavTable[key] = filePath;
            _keySoundPlayer.PreloadAsync(new[] { filePath });
            var item = new BmsWavItem { Key = key, FilePath = filePath };
            WavList.Add(item);
            SelectedWavItem = item;
            LastErrorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            LastErrorMessage = ex.Message;
            System.Diagnostics.Debug.WriteLine($"WAV 추가 실패: {ex.Message}");
            return false;
        }
    }

    // 이 번호를 쓰는 노트 개수.
    public int CountNotesUsingWavKey(string key) =>
        Chart.Notes.Count(n => string.Equals(n.WavKey, key, StringComparison.OrdinalIgnoreCase));

    // 키음을 지운다. 그 번호를 쓰는 노트가 있으면 먼저 확인을 받는다.
    //
    // 예전에는 테이블에서만 지우고 노트는 그대로 뒀다. 남은 노트는 소리가 나지 않는
    // 유령 노트가 되고, 저장하면 #WAV 정의가 없는 번호를 가리키는 파일이 나온다.
    // 게다가 새 키음을 추가하면 비어 있는 그 번호가 다시 쓰여서,
    // 유령 노트들이 갑자기 엉뚱한 소리를 내기 시작한다.
    [RelayCommand]
    private async Task RemoveWavAsync()
    {
        // 확인 창이 떠 있는 동안 키음 팔레트에서 다른 항목을 고를 수 있다. 처음 고른 것을 붙잡아 둔다.
        if (SelectedWavItem is not { } target) return;

        var key = target.Key;
        var usedBy = CountNotesUsingWavKey(key);

        // 같은 번호가 두 번 정의된 차트면 하나를 지워도 남은 정의가 소리를 낸다. 유령 노트가 되지 않으니 묻지 않는다.
        if (usedBy > 0 && FindOtherDefinition(target) is null)
        {
            if (ConfirmAsync is not { } confirm)
                return;

            var proceed = await confirm(
                $"#WAV{key} 를 쓰는 노트가 {usedBy}개 있습니다.\n\n" +
                "지우면 그 노트들은 소리가 나지 않는 유령 노트가 됩니다.\n" +
                "나중에 키음을 추가하면 이 번호가 다시 쓰여서, 그 노트들이 엉뚱한 소리를 내게 됩니다.\n\n" +
                "그래도 지울까요?");

            if (!proceed)
                return;
        }

        // 예전에는 번호를 표에서 무조건 지워서, 목록에 같은 번호가 남아 있는데도 그 노트들이 소리를 잃었다.
        if (FindOtherDefinition(target) is { } remaining)
            Chart.WavTable[key] = remaining.FilePath;
        else
            Chart.WavTable.Remove(key);

        WavList.Remove(target);

        // 갈래 안에서만 정의된 키음은 정의 줄이 보존 줄로 남아 있다. 같이 지우지 않으면 저장 후 다시 열 때 되살아난다.
        if (target.IsConditional)
            Chart.PreservedLines.RemoveAll(raw => raw.Wav is { } wav && string.Equals(wav.Key, key, StringComparison.OrdinalIgnoreCase));

        if (ReferenceEquals(SelectedWavItem, target))
            SelectedWavItem = null;
    }

    // 같은 번호의 다른 정의. 여럿이면 저장·재생과 같은 규칙으로 마지막 것을 고른다.
    private BmsWavItem? FindOtherDefinition(BmsWavItem item) =>
        WavList.LastOrDefault(other =>
            !ReferenceEquals(other, item) && string.Equals(other.Key, item.Key, StringComparison.OrdinalIgnoreCase));

    private (NoteSnapshot[] Notes, int[] SelectedIndices)? _batchBeforeSnapshot;
    private int _batchEditCount;

    [RelayCommand]
    public void BeginNoteEditBatch()
    {
        if (IsPlaying || _batchBeforeSnapshot is not null)
            return;

        _batchBeforeSnapshot = CaptureNoteSnapshot();
        _batchEditCount = 0;
    }

    [RelayCommand]
    public void CommitNoteEditBatch(string? description)
    {
        if (_batchBeforeSnapshot is not { } before)
            return;

        _batchBeforeSnapshot = null;
        if (_batchEditCount > 0)
            RecordNoteHistory(before.Notes, before.SelectedIndices, string.IsNullOrWhiteSpace(description) ? "노트 일괄 편집" : description);
        _batchEditCount = 0;
    }

    [RelayCommand]
    private void PlaceNote(NotePlacementArgs args) => PlaceNoteCore(args, recordHistory: _batchBeforeSnapshot is null);

    public bool PlaceNoteInBatch(NotePlacementArgs args) => PlaceNoteCore(args, recordHistory: false);

    private bool PlaceNoteCore(NotePlacementArgs args, bool recordHistory)
    {
        if (IsPlaying)
        {
            StopPlaybackAtCurrentPosition();
            return false;
        }

        if (SelectedWavItem is null) return false;
        if (args.Measure < 0 || args.Measure >= MeasureCount) return false;

        var wavKey = SelectedWavItem.Key;

        // P4: 홀드 2클릭 배치 모드
        if (IsHoldPlacementMode)
        {
            if (_pendingHoldHead is { } pendingHead && Chart.Notes.Contains(pendingHead))
            {
                var headPos = pendingHead.Measure + pendingHead.Position;
                var tailPos = args.Measure + args.Position;
                var sameLane = string.Equals(pendingHead.LaneId, args.LaneId, StringComparison.OrdinalIgnoreCase);

                if (!sameLane && !AllowsGlobalHoldScope(pendingHead.WavKey))
                {
                    DocumentNotice = "홀드 끝은 시작과 같은 레인에 찍어 주세요 (Esc: 취소).";
                    return false;
                }

                if (tailPos <= headPos + PositionEpsilon)
                {
                    DocumentNotice = "홀드 끝은 시작보다 뒤쪽에 찍어 주세요 (Esc: 취소).";
                    return false;
                }

                if (FindMatchingTailWavKey(pendingHead.WavKey) is { } tailKey)
                {
                    var placedTail = PlaceSingleNote(args, tailKey, recordHistory);
                    _pendingHoldHead = null;
                    if (placedTail is not null)
                        DocumentNotice = "홀드 쌍을 배치했습니다.";
                    return placedTail is not null;
                }

                _pendingHoldHead = null;
                DocumentNotice = "짝이 되는 홀드 끝(#WAV) 키음을 찾을 수 없습니다.";
                return false;
            }

            if (FindMatchingTailWavKey(wavKey) is not null)
            {
                var placedHead = PlaceSingleNote(args, wavKey, recordHistory);
                if (placedHead is not null)
                {
                    _pendingHoldHead = placedHead;
                    DocumentNotice = "홀드 끝 위치를 클릭하세요 (Esc: 취소).";
                }
                return placedHead is not null;
            }
        }

        return PlaceSingleNote(args, wavKey, recordHistory) is not null;
    }

    private BmsNote? PlaceSingleNote(NotePlacementArgs args, string wavKey, bool recordHistory)
    {
        var targetBranch = ActivePlaybackBranchId > 0 ? ActivePlaybackBranchId : 0;

        BmsNote? existing = null;
        if (GetNotesInBucket(args.LaneId, args.Measure) is { } bucket)
        {
            foreach (var candidate in bucket)
            {
                // 서로 다른 조건 갈래(#IF 1 vs #IF 2) 노트는 덮어쓰지 않는다.
                // 무조건 줄(BranchId == 0)은 모든 갈래와 겹치므로 대상에 포함한다.
                var sameScope = targetBranch == 0
                    ? candidate.BranchId == 0
                    : candidate.BranchId == 0 || candidate.BranchId == targetBranch;
                if (!sameScope)
                    continue;

                if (Math.Abs(candidate.Position - args.Position) < PositionEpsilon)
                {
                    existing = candidate;
                    break;
                }
            }
        }

        if (existing is not null)
        {
            if (existing.WavKey != wavKey)
            {
                var (beforeNotes, beforeSelected) = recordHistory ? CaptureNoteSnapshot() : default;
                existing.WavKey = wavKey;
                PlayWavSound(wavKey);
                NotifyNotesChanged();
                if (recordHistory)
                    RecordNoteHistory(beforeNotes, beforeSelected, "노트 키음 변경");
                else
                    _batchEditCount++;
                return existing;
            }

            PlayWavSound(wavKey);
            return existing;
        }

        var (addBeforeNotes, addBeforeSelected) = recordHistory ? CaptureNoteSnapshot() : default;
        var note = new BmsNote
        {
            Measure = args.Measure,
            LaneId = args.LaneId,
            Position = args.Position,
            WavKey = wavKey,
            Type = NoteType.Normal,
            BranchId = targetBranch
        };
        Chart.Notes.Add(note);

        PlayWavSound(wavKey);
        NotifyNotesChanged();
        if (recordHistory)
            RecordNoteHistory(addBeforeNotes, addBeforeSelected, "노트 추가");
        else
            _batchEditCount++;

        return note;
    }

    // 우클릭한 자리에서 가장 가까운 노트 하나를 지운다.
    //
    // 예전에는 허용오차가 0.005 로 고정이었다. 배치 허용오차(0.0001)의 50배라
    // 192분할처럼 촘촘하게 찍어두면 엉뚱한 옆 노트가 지워졌다. 게다가 Find 는
    // "가장 가까운"이 아니라 "처음 찾은" 것을 골라서 어느 게 지워질지 예측할 수 없었다.
    [RelayCommand]
    private void RemoveNote(NotePlacementArgs args) => RemoveNoteCore(args, recordHistory: _batchBeforeSnapshot is null);

    public bool RemoveNoteInBatch(NotePlacementArgs args) => RemoveNoteCore(args, recordHistory: false);

    private bool RemoveNoteCore(NotePlacementArgs args, bool recordHistory)
    {
        if (IsPlaying)
        {
            StopPlaybackAtCurrentPosition();
            return false;
        }

        // 격자 한 칸의 절반. 격자로 표현 못 하는 자리(잇단음)의 노트도 집을 수 있으면서,
        // 옆 칸까지 넘어가지는 않는 폭이다.
        var tolerance = Math.Max(PositionEpsilon, 0.5 / Math.Max(1, BeatSplit));
        var activeBranch = ActivePlaybackBranchId > 0 ? ActivePlaybackBranchId : 0;

        BmsNote? nearest = null;
        var nearestDistance = double.MaxValue;

        if (GetNotesInBucket(args.LaneId, args.Measure) is { } removeBucket)
        {
            foreach (var note in removeBucket)
            {
                if (activeBranch > 0 && note.BranchId != 0 && note.BranchId != activeBranch)
                    continue;

                var distance = Math.Abs(note.Position - args.Position);
                if (distance > tolerance)
                    continue;

                // 활성 갈래가 지정되지 않았을 때는 같은 거리면 무조건 줄(0)을 우선한다.
                if (distance < nearestDistance - 1e-9
                    || (Math.Abs(distance - nearestDistance) <= 1e-9 && nearest is not null && note.BranchId == 0 && nearest.BranchId != 0))
                {
                    nearest = note;
                    nearestDistance = distance;
                }
            }
        }

        if (nearest is null)
            return false;

        if (ReferenceEquals(_pendingHoldHead, nearest))
            _pendingHoldHead = null;

        var (beforeNotes, beforeSelected) = recordHistory ? CaptureNoteSnapshot() : default;

        if (SyncHoldPairEditing && HoldLinks.Count > 0)
        {
            var partners = GetHoldPartners(nearest);
            if (partners.Count > 0)
            {
                var toRemove = new HashSet<BmsNote>(partners) { nearest };
                Chart.Notes.RemoveAll(toRemove.Contains);
                _selectedNotes.ExceptWith(toRemove);
                NotifyNotesChanged();
                NotifySelectionChanged();
                if (recordHistory)
                    RecordNoteHistory(beforeNotes, beforeSelected, $"홀드 쌍 {toRemove.Count}개 삭제");
                else
                    _batchEditCount++;
                return true;
            }
        }

        Chart.Notes.Remove(nearest);
        _selectedNotes.Remove(nearest);
        NotifyNotesChanged();
        NotifySelectionChanged();
        if (recordHistory)
            RecordNoteHistory(beforeNotes, beforeSelected, "노트 삭제");
        else
            _batchEditCount++;
        return true;
    }
}
