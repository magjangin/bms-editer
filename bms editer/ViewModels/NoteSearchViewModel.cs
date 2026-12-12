using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using bms_editer.Models;
using bms_editer.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace bms_editer.ViewModels;

// 검색/삭제/교체 창의 "열" 목록 한 칸. (레인 1개 = 토글 버튼 1개)
public sealed partial class LaneFilterItem : ObservableObject
{
    public string LaneId { get; }
    public string Header { get; }

    [ObservableProperty] private bool _isIncluded = true;

    public LaneFilterItem(LaneDefinition lane)
    {
        LaneId = lane.Id;
        Header = string.Equals(lane.Header, lane.Id, StringComparison.OrdinalIgnoreCase)
            ? lane.Header
            : $"{lane.Header} ({lane.Id})";
    }
}

// 조건에 맞는 노트를 한 번에 찾아 선택/삭제하거나 키음 번호를 바꾸는 창의 상태 모델.
//
// 대상 노트 필터는 세 그룹(선택 상태 / 노트 종류 / 표시 여부)으로 나뉘며,
// 노트는 각 그룹에서 최소 하나씩 일치해야 결과에 포함된다.
// 그룹 안의 두 항목을 모두 끄면 그 그룹은 아무것도 통과시키지 않는다.
//
// 메인 뷰모델을 구독해 홀드 짝이 바뀌면 "롱" 필터의 잠금을 다시 가린다. 예전에는 구독이 없어서,
// 프로파일을 고르기 전에 창을 열어 두면 짝이 생겨도 창을 다시 열 때까지 잠겨 있었다.
public sealed partial class NoteSearchViewModel : OwnerObservingViewModel
{
    // BmsParser가 2자리/3자리 키음 배치를 모두 지원하므로,
    // 이 차트가 실제로 쓰는 자릿수에 맞춰 번호 범위의 기본값과 최댓값을 정한다.
    //
    // **매번 다시 본다.** 예전에는 창을 만들 때 한 번 정하고 굳혀서, 창을 띄워둔 채
    // 3자리 차트를 열면 번호 범위가 2자리에 머물러 3자리 키음을 아예 찾을 수 없었다.
    private int KeyWidth => Owner.WavKeyWidth;

    private int MaxKeyValue => WavKey.MaxValue(KeyWidth);

    private int _lastKeyWidth;
    private bool _areNoteTypeFiltersUsable;
    private bool _isHiddenFilterUsable;

    public NoteSearchViewModel(MainWindowViewModel owner) : base(owner)
    {
        SyncLanes();

        _lastKeyWidth = KeyWidth;
        _wavKeyFrom = ToBase36(1);
        _wavKeyTo = new string('Z', _lastKeyWidth);
        _replacementWavKey = ToBase36(1);
        RecomputeFilterUsability(notify: false);
    }

    public ObservableCollection<LaneFilterItem> Lanes { get; } = new();

    public bool AreNoteTypeFiltersUsable
    {
        get
        {
            RecomputeFilterUsability(notify: false);
            return _areNoteTypeFiltersUsable;
        }
    }

    public string NoteTypeFilterHint => AreNoteTypeFiltersUsable
        ? "노트 종류로 거릅니다 (롱 = 게임 프로파일로 짝지어진 홀드의 시작·끝)"
        : "짝지어진 홀드가 없어 잠겨 있습니다. 오른쪽 패널에서 게임 프로파일을 고르면 홀드 짝을 읽습니다";

    // 숨긴 노트(NoteType.Invisible)가 실제로 있을 때만 쓸 수 있다. 이 에디터는 숨긴 노트를 만들지 않으므로 보통은 잠겨 있다.
    public bool IsHiddenFilterUsable
    {
        get
        {
            RecomputeFilterUsability(notify: false);
            return _isHiddenFilterUsable;
        }
    }

    public string HiddenFilterHint => IsHiddenFilterUsable
        ? "숨긴 노트로 거릅니다"
        : "숨긴 노트가 없어 잠겨 있습니다";

    private void RecomputeFilterUsability(bool notify)
    {
        var hasLong = Owner.HoldLinks.Count > 0;
        var hasHidden = false;

        if (!hasLong || !hasHidden)
        {
            foreach (var note in Owner.Chart.Notes)
            {
                if (!hasLong && note.Type is NoteType.LongStart or NoteType.LongEnd)
                    hasLong = true;
                if (!hasHidden && note.Type == NoteType.Invisible)
                    hasHidden = true;
                if (hasLong && hasHidden)
                    break;
            }
        }

        if (notify)
        {
            if (_areNoteTypeFiltersUsable != hasLong)
            {
                _areNoteTypeFiltersUsable = hasLong;
                OnPropertyChanged(nameof(AreNoteTypeFiltersUsable));
                OnPropertyChanged(nameof(NoteTypeFilterHint));
            }

            if (_isHiddenFilterUsable != hasHidden)
            {
                _isHiddenFilterUsable = hasHidden;
                OnPropertyChanged(nameof(IsHiddenFilterUsable));
                OnPropertyChanged(nameof(HiddenFilterHint));
            }
        }
        else
        {
            _areNoteTypeFiltersUsable = hasLong;
            _isHiddenFilterUsable = hasHidden;
        }
    }

    // 짝은 프로파일을 바꾸거나 노트를 고칠 때마다 다시 읽힌다(메인 뷰모델의 RecomputeHolds).
    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(MainWindowViewModel.HoldLinks) or nameof(MainWindowViewModel.Notes))
        {
            RecomputeFilterUsability(notify: true);
            SyncKeyWidthRangeIfDefault();
        }
        else if (propertyName == nameof(MainWindowViewModel.DisplayLanes))
        {
            SyncLanes();
        }
    }

    private void SyncLanes()
    {
        var previous = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Lanes)
            previous[item.LaneId] = item.IsIncluded;

        Lanes.Clear();
        foreach (var lane in Owner.DisplayLanes)
        {
            var item = new LaneFilterItem(lane);
            if (previous.TryGetValue(lane.Id, out var included))
                item.IsIncluded = included;
            Lanes.Add(item);
        }
    }

    protected override void OnWavListChanged() => SyncKeyWidthRangeIfDefault();

    // 창을 연 채 2자리 <-> 3자리 차트로 전환했을 때 기본 상한("ZZ" <-> "ZZZ")을 따라가게 한다.
    private void SyncKeyWidthRangeIfDefault()
    {
        var currentWidth = KeyWidth;
        if (currentWidth == _lastKeyWidth)
            return;

        var previousDefaultMax = new string('Z', _lastKeyWidth);
        if (string.Equals(WavKeyTo.Trim(), previousDefaultMax, StringComparison.OrdinalIgnoreCase))
            WavKeyTo = new string('Z', currentWidth);

        _lastKeyWidth = currentWidth;
    }

    // 대상 노트 - 선택 상태
    [ObservableProperty] private bool _includeSelected = true;
    [ObservableProperty] private bool _includeUnselected = true;

    // 대상 노트 - 노트 종류
    [ObservableProperty] private bool _includeNormal = true;
    [ObservableProperty] private bool _includeLong = true;

    // 대상 노트 - 표시 여부
    [ObservableProperty] private bool _includeHidden = true;
    [ObservableProperty] private bool _includeVisible = true;

    [ObservableProperty] private int _measureFrom;
    // 마디 수 칸의 최대(9999)와 같다. 파서가 네 자리 마디도 받으므로 1000마디 이상도 기본 조건에 든다.
    public const int MaxMeasure = 9999;

    [ObservableProperty] private int _measureTo = MaxMeasure;

    [ObservableProperty] private string _wavKeyFrom = string.Empty;
    [ObservableProperty] private string _wavKeyTo = string.Empty;

    [ObservableProperty] private string _replacementWavKey = string.Empty;

    // 복사할 때 옮길 마디 수. 음수면 앞쪽으로 복사한다.
    [ObservableProperty] private int _copyMeasureOffset = 1;

    [ObservableProperty] private string _statusMessage = "조건을 정한 뒤 아래 작업 버튼을 누르세요.";

    // 번호 범위를 읽을 수 없으면 그 이유. 비워 둔 칸은 "제한 없음"이라 잘못이 아니다.
    //
    // 예전에는 읽을 수 없는 글자가 들어 있으면 그쪽 끝을 조용히 열어 뒀다. 한글 입력 상태로 잘못 친 한 글자 때문에
    // [삭제]·[번호 일괄 변경]이 고르려던 몇 개가 아니라 차트 전체에 걸렸다.
    private string? KeyRangeError
    {
        get
        {
            foreach (var text in new[] { WavKeyFrom, WavKeyTo })
            {
                if (!string.IsNullOrWhiteSpace(text) && !TryParseBase36(text, out _))
                    return $"번호 범위의 '{text.Trim()}' 을(를) 읽을 수 없습니다. {ToBase36(1)} ~ {new string('Z', KeyWidth)} 로 적거나 비워 두세요.";
            }

            return null;
        }
    }

    private bool ReportKeyRangeError()
    {
        if (KeyRangeError is not { } error)
            return false;

        StatusMessage = error;
        return true;
    }

    // 조건에 맞는 노트를 차트 순서 그대로 모아 돌려준다. 번호 범위를 읽을 수 없으면 아무것도 맞지 않는다.
    public IReadOnlyList<BmsNote> FindMatches()
    {
        var laneIds = Lanes
            .Where(lane => lane.IsIncluded)
            .Select(lane => lane.LaneId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (laneIds.Count == 0 || KeyRangeError is not null)
            return Array.Empty<BmsNote>();

        var measureLow = Math.Min(MeasureFrom, MeasureTo);
        var measureHigh = Math.Max(MeasureFrom, MeasureTo);

        // 번호 범위는 base-36 값으로 비교한다. 비워 두면 그쪽 끝을 열어 둔다.
        var keyLow = TryParseBase36(WavKeyFrom, out var parsedLow) ? parsedLow : 0;
        var keyHigh = TryParseBase36(WavKeyTo, out var parsedHigh) ? parsedHigh : MaxKeyValue;
        if (keyLow > keyHigh)
            (keyLow, keyHigh) = (keyHigh, keyLow);

        var selected = new HashSet<BmsNote>(Owner.SelectedNotes);
        var matches = new List<BmsNote>();

        foreach (var note in Owner.Chart.Notes)
        {
            if (!laneIds.Contains(note.LaneId))
                continue;

            if (note.Measure < measureLow || note.Measure > measureHigh)
                continue;

            if (!TryParseBase36(note.WavKey, out var noteKey) || noteKey < keyLow || noteKey > keyHigh)
                continue;

            var isSelected = selected.Contains(note);
            if (!(isSelected ? IncludeSelected : IncludeUnselected))
                continue;

            // 롱노트는 노트 종류가 아니라 게임 프로파일이 읽어낸 홀드 짝으로 판정한다.
            var isLong = note.Type is NoteType.LongStart or NoteType.LongEnd || Owner.IsHoldNote(note);
            if (!(isLong ? IncludeLong : IncludeNormal))
                continue;

            var isHidden = note.Type == NoteType.Invisible;
            if (!(isHidden ? IncludeHidden : IncludeVisible))
                continue;

            matches.Add(note);
        }

        return matches;
    }

    [RelayCommand]
    private void SelectMatches()
    {
        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        Owner.SetNoteSelection(matches, NoteSelectionSource.Search);
        StatusMessage = matches.Count == 0
            ? "조건에 맞는 노트가 없습니다."
            : $"{matches.Count}개를 선택했습니다.";
    }

    // 이 개수 이상을 한 번에 지우거나 바꿀 때는 먼저 묻는다. (알려진 문제 S-5)
    //
    // 되돌리기(Ctrl+Z)가 생기기 전에는 조건을 넓게 잡은 채 누르면 수백 개가 한 번에 사라졌다.
    // 지금은 되돌릴 수 있지만, 화면 밖 노트까지 바뀌어 알아채기 어려우므로 많을 때는 여전히 묻는다.
    // 몇 개만 손볼 때까지 매번 물으면 번거로우므로 많을 때만 묻는다.
    public const int ConfirmThreshold = 20;

    [RelayCommand]
    private async Task DeleteMatchesAsync()
    {
        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();

        if (matches.Count >= ConfirmThreshold && !await ConfirmBulkAsync(
                $"조건에 맞는 노트 {matches.Count}개를 한꺼번에 지웁니다.\n\n" +
                "(실행 후 Ctrl+Z로 되돌릴 수 있습니다.)\n\n" +
                "진행할까요?",
                "지우지 않았습니다."))
        {
            return;
        }

        var removed = Owner.DeleteNotes(matches);
        StatusMessage = removed == 0
            ? "조건에 맞는 노트가 없습니다."
            : $"{removed}개를 삭제했습니다.";
    }

    // 물어볼 길이 없으면 진행하지 않는다. 되돌릴 수 없는 쪽으로 흘러가면 안 된다.
    // notDone 은 진행하지 않았을 때 알릴 말("지우지 않았습니다." 등)이다.
    private async Task<bool> ConfirmBulkAsync(string message, string notDone)
    {
        if (Owner.ConfirmAsync is not { } confirm)
        {
            StatusMessage = $"확인 창을 띄울 수 없어 {notDone}";
            return false;
        }

        if (await confirm(message))
            return true;

        StatusMessage = notDone;
        return false;
    }

    // 조건에 맞는 노트를 지정한 마디 수만큼 옮긴 자리에 복제한다.
    // 후렴 패턴을 뒤쪽 마디로 옮겨 붙일 때 쓴다.
    [RelayCommand]
    private void CopyMatches()
    {
        if (CopyMeasureOffset == 0)
        {
            StatusMessage = "옮길 마디 수가 0이면 제자리라 복사할 수 없습니다.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        if (matches.Count == 0)
        {
            StatusMessage = "조건에 맞는 노트가 없습니다.";
            return;
        }

        var result = Owner.CopyNotesByMeasureOffset(matches, CopyMeasureOffset);

        var skipped = new List<string>();
        if (result.Blocked > 0)
            skipped.Add($"이미 노트가 있는 자리 {result.Blocked}개");
        if (result.OutOfRange > 0)
            skipped.Add($"마디 범위 밖 {result.OutOfRange}개");

        var tail = skipped.Count > 0 ? $" (건너뜀: {string.Join(", ", skipped)})" : string.Empty;
        var direction = CopyMeasureOffset > 0 ? "뒤" : "앞";
        var distance = Math.Abs(CopyMeasureOffset);

        StatusMessage = result.Copied == 0
            ? $"복사된 노트가 없습니다.{tail}"
            : $"{result.Copied}개를 {distance}마디 {direction}로 복사하고 선택했습니다.{tail}";
    }

    [RelayCommand]
    private void ClearSelection()
    {
        Owner.ClearNoteSelection();
        StatusMessage = "선택을 해제했습니다.";
    }

    [RelayCommand]
    private async Task ReplaceWavKeyAsync()
    {
        if (!TryParseBase36(ReplacementWavKey, out var parsed) || parsed == 0 || parsed > MaxKeyValue)
        {
            StatusMessage = $"바꿀 번호는 {ToBase36(1)} ~ {new string('Z', KeyWidth)} 사이여야 합니다.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var normalizedKey = ToBase36(parsed);
        var matches = FindMatches();

        // 이미 그 번호인 노트는 바뀌지 않으므로 세지 않는다.
        var toChange = matches.Count(note => !string.Equals(note.WavKey, normalizedKey, StringComparison.OrdinalIgnoreCase));
        if (toChange >= ConfirmThreshold && !await ConfirmBulkAsync(
                $"조건에 맞는 노트 {toChange}개의 키음 번호를 {normalizedKey}(으)로 한꺼번에 바꿉니다.\n\n" +
                "(실행 후 Ctrl+Z로 되돌릴 수 있습니다.)\n\n" +
                "진행할까요?",
                "바꾸지 않았습니다."))
        {
            return;
        }

        var changed = Owner.ReplaceWavKey(matches, normalizedKey);
        ReplacementWavKey = normalizedKey;

        if (matches.Count == 0)
        {
            StatusMessage = "조건에 맞는 노트가 없습니다.";
            return;
        }

        var unregistered = Owner.Chart.WavTable.ContainsKey(normalizedKey)
            ? string.Empty
            : $" (경고: #WAV{normalizedKey}가 등록돼 있지 않습니다)";

        StatusMessage = changed == 0
            ? $"{matches.Count}개가 이미 {normalizedKey}입니다.{unregistered}"
            : $"{changed}개를 {normalizedKey}(으)로 바꿨습니다.{unregistered}";
    }

    [RelayCommand]
    private void IncludeAllLanes() => SetAllLanes(true);

    [RelayCommand]
    private void ExcludeAllLanes() => SetAllLanes(false);

    [RelayCommand]
    private void InvertLanes()
    {
        foreach (var lane in Lanes)
        {
            lane.IsIncluded = !lane.IsIncluded;
        }
    }

    private void SetAllLanes(bool isIncluded)
    {
        foreach (var lane in Lanes)
        {
            lane.IsIncluded = isIncluded;
        }
    }

    // base-36 키 변환 규칙은 Services/WavKey 한 곳에 있다.
    private static bool TryParseBase36(string? text, out int value) => WavKey.TryParse(text, out value);

    // 차트가 쓰는 자릿수(2자리 또는 3자리)에 맞춰 키 문자열을 만든다.
    private string ToBase36(int value) => WavKey.Format(value, KeyWidth);
}
