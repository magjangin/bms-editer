using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using bms_editer.Models;
using bms_editer.Services.Holds;

namespace bms_editer.ViewModels;

// 지금 문서의 게임 프로파일이 어디서 왔는지.
public enum HoldProfileOrigin
{
    None,

    // 파일의 #BMSEDITER_PROFILE.
    Header,

    // 헤더에 적혀 있지만 이 에디터가 모르는 id. 헤더는 그대로 두고 짝은 읽지 않는다.
    UnknownHeader,

    // 파일 경로(게임 폴더 이름)로 추정했다. 파일에는 적지 않는다.
    Path,

    // 사용자가 골랐다. 저장하면 파일에 적힌다.
    User,
}

public sealed partial class MainWindowViewModel
{
    public IReadOnlyList<GameProfile> Profiles { get; } =
        new[] { GameProfile.None }.Concat(GameProfileCatalog.Default.Profiles).ToArray();

    // exe 옆 profiles 폴더에서 읽지 못한 프로파일. 카탈로그가 이유를 모아 두기만 하고 아무 데도 보여 주지 않아,
    // 직접 고친 JSON 에 쉼표 하나가 빠져도 "왜 이 게임이 목록에 없지"를 알 길이 없었다.
    public string ProfileLoadErrorText { get; } = DescribeProfileLoadErrors(GameProfileCatalog.Default.LoadErrors);

    public bool HasProfileLoadErrors => ProfileLoadErrorText.Length > 0;

    internal static string DescribeProfileLoadErrors(IReadOnlyList<string> errors) =>
        errors.Count == 0
            ? ""
            : $"⚠️ 읽지 못한 게임 프로파일 {errors.Count}개\n" + string.Join("\n", errors);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileVerificationText))]
    [NotifyPropertyChangedFor(nameof(IsProfileAssumed))]
    [NotifyPropertyChangedFor(nameof(HasProfileLanes))]
    private GameProfile _selectedProfile = GameProfile.None;

    // 선택한 프로파일에서 쓰지 않는 레인을 격자에서 숨길지 여부.
    // 노트가 이미 배치된 비활성 레인은 실수로 보이지 않게 되지 않도록 숨김이 켜져 있어도 유지한다.
    [ObservableProperty]
    private bool _hideUnusedLanes;

    public bool HasProfileLanes => SelectedProfile is { IsNone: false, Lanes.Count: > 0 };

    public IReadOnlyList<LaneDefinition> DisplayLanes { get; private set; } = LaneDefinition.CreateDefault();

    partial void OnHideUnusedLanesChanged(bool value)
    {
        RebuildDisplayLanes();
    }

    public HoldProfileOrigin ProfileOrigin { get; private set; }

    // 불러오는 중에 프로파일을 맞추는 것은 사용자가 고친 것이 아니다.
    // 이 표시 없이 SelectedProfile 을 바꾸면, 경로로 추정한 프로파일까지 헤더에 박혀 저장된다.
    private bool _isApplyingProfile;

    partial void OnSelectedProfileChanged(GameProfile value)
    {
        // 콤보박스가 템플릿을 갈아끼우는 순간 null 을 밀어 넣는 일이 있다. 빈 프로파일로 되돌린다.
        if (value is null)
        {
            SelectedProfile = GameProfile.None;
            return;
        }

        if (!_isApplyingProfile)
        {
            Chart.Header.ProfileId = value.Id;
            SetProfileOrigin(value.IsNone ? HoldProfileOrigin.None : HoldProfileOrigin.User);
            MarkDirty();
        }

        RebuildDisplayLanes();
        RefreshWavRoleBadges();
        RecomputeHolds();
    }

    // 키음 목록·팔레트에 붙는 홀드 역할 뱃지를 다시 채운다. 프로파일이나 키음 목록이 바뀔 때만 부른다.
    private void RefreshWavRoleBadges()
    {
        if (WavList.Count == 0)
            return;

        var texts = BuildWavTexts();
        foreach (var item in WavList)
        {
            var (role, kind) = HoldRoleClassifier.DescribeKey(SelectedProfile, item.Key, texts);
            item.RoleBadge = role switch
            {
                HoldRole.Head => $"▶ {HoldPolicies.KindName(kind)} 시작",
                HoldRole.Tail => $"■ {HoldPolicies.KindName(kind)} 끝",
                _ => string.Empty,
            };
        }
    }

    // 프로파일의 레인 구성과 HideUnusedLanes 설정에 맞춰 격자·검색·통계에 보여줄 레인 목록을 만든다.
    // Chart.Lanes(표준 저장 순서)는 건드리지 않아 저장 라운드트립 순서를 보존한다.
    // 구성이 실제로 바뀔 때만 새 배열로 교체해 NoteRenderIndex 캐시 무효화를 최소화한다.
    private void RebuildDisplayLanes()
    {
        var baseLanes = Chart.Lanes;
        var profile = SelectedProfile;
        List<LaneDefinition> next;

        if (profile is null || profile.IsNone || profile.Lanes.Count == 0)
        {
            next = new List<LaneDefinition>(baseLanes);
        }
        else
        {
            next = new List<LaneDefinition>(profile.Lanes.Count + baseLanes.Count);
            var activeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var pl in profile.Lanes)
            {
                if (string.IsNullOrWhiteSpace(pl.Channel))
                    continue;

                var id = pl.Channel.Trim().ToUpperInvariant();
                if (!activeIds.Add(id))
                    continue;

                var header = string.IsNullOrWhiteSpace(pl.Label) ? id : pl.Label;
                var color = string.IsNullOrWhiteSpace(pl.Color) ? null : pl.Color;
                next.Add(new LaneDefinition(id, header, IsActive: true, ColorHint: color));
            }

            HashSet<string>? occupiedUnused = null;
            if (HideUnusedLanes && Chart.Notes.Count > 0)
            {
                occupiedUnused = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var note in Chart.Notes)
                {
                    if (!activeIds.Contains(note.LaneId))
                        occupiedUnused.Add(note.LaneId);
                }
            }

            foreach (var lane in baseLanes)
            {
                if (activeIds.Contains(lane.Id))
                    continue;

                if (HideUnusedLanes && (occupiedUnused is null || !occupiedUnused.Contains(lane.Id)))
                    continue;

                next.Add(new LaneDefinition(lane.Id, lane.Header, IsActive: false));
            }
        }

        if (DisplayLanes.Count == next.Count)
        {
            var same = true;
            for (var i = 0; i < next.Count; i++)
            {
                if (DisplayLanes[i] != next[i])
                {
                    same = false;
                    break;
                }
            }

            if (same)
                return;
        }

        DisplayLanes = next.ToArray();
        OnPropertyChanged(nameof(DisplayLanes));
    }

    // 문서를 열거나 비울 때 프로파일을 정한다.
    //
    // 파일에 #BMSEDITER_PROFILE 이 있으면 그것을 따르고, 없으면 경로로 추정한다.
    // 실제 게임 차트는 게임 폴더 아래(…\DEFLATE\hwa\곡\hwa2.bms)에 있어서 헤더 없이도 알아볼 수 있다.
    // 추정은 화면에만 쓰고 헤더에는 넣지 않는다 — 열었다 바로 저장한 파일이 원본과 같아야 한다.
    private void ApplyProfileForDocument(string? filePath)
    {
        var headerId = Chart.Header.ProfileId;
        var profile = GameProfile.None;
        HoldProfileOrigin origin;

        if (!string.IsNullOrWhiteSpace(headerId))
        {
            var found = FindProfile(headerId);
            profile = found ?? GameProfile.None;
            origin = found is null ? HoldProfileOrigin.UnknownHeader : HoldProfileOrigin.Header;
        }
        else if (GameProfileCatalog.Default.DetectFromPath(filePath) is { } detected)
        {
            profile = FindProfile(detected.Id) ?? detected;
            origin = HoldProfileOrigin.Path;
        }
        else
        {
            origin = HoldProfileOrigin.None;
        }

        _isApplyingProfile = true;
        try
        {
            SelectedProfile = profile;
        }
        finally
        {
            _isApplyingProfile = false;
        }

        SetProfileOrigin(origin);

        // 같은 프로파일이면 위 대입이 변경 알림을 내지 않는다. 노트는 바뀌었으니 직접 다시 읽는다.
        RebuildDisplayLanes();
        RecomputeHolds();
    }

    private GameProfile? FindProfile(string id) =>
        Profiles.FirstOrDefault(p => !p.IsNone && string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    private void SetProfileOrigin(HoldProfileOrigin origin)
    {
        ProfileOrigin = origin;
        OnPropertyChanged(nameof(ProfileOrigin));
        OnPropertyChanged(nameof(ProfileOriginText));
    }

    public string ProfileOriginText => ProfileOrigin switch
    {
        HoldProfileOrigin.Header => "파일의 #BMSEDITER_PROFILE 에서 읽었습니다.",
        HoldProfileOrigin.UnknownHeader =>
            $"파일에 적힌 프로파일 '{Chart.Header.ProfileId}' 을 이 에디터가 모릅니다. 헤더는 그대로 두고 홀드는 읽지 않습니다.",
        HoldProfileOrigin.Path => "차트 경로로 게임을 추정했습니다. 저장해도 파일에 적지 않습니다.",
        HoldProfileOrigin.User => "직접 골랐습니다. 저장하면 #BMSEDITER_PROFILE 로 파일에 적힙니다.",
        _ => "게임을 고르면 그 게임의 규칙으로 홀드 짝을 읽어 격자에 몸통으로 그립니다.",
    };

    // 규칙을 얼마나 믿을 수 있는지. 틀린 프로파일은 "아무것도 안 보임"보다 나쁜 "자신 있게 틀린 몸통"을 그린다.
    public string ProfileVerificationText => SelectedProfile?.Verification switch
    {
        _ when SelectedProfile is null || SelectedProfile.IsNone => "",
        ProfileVerification.Playtested => "✅ 실제 채보를 만들어 게임에서 확인한 규칙입니다.",
        ProfileVerification.Source => "게임 모드 코드로 확인한 규칙입니다. 실제 플레이로는 아직 확인 전입니다.",
        _ => "⚠️ 짝 규칙이 게임 코드로 확인되지 않았습니다. 화면의 홀드 몸통을 그대로 믿지 마십시오.",
    };

    public bool IsProfileAssumed =>
        SelectedProfile is { IsNone: false, Verification: ProfileVerification.Assumed };

    public HoldPairingResult HoldResult { get; private set; } = HoldPairingResult.Empty;

    public IReadOnlyList<HoldLink> HoldLinks => HoldResult.Links;

    public IReadOnlyList<HoldDiagnostic> HoldDiagnostics => HoldResult.Diagnostics;

    public bool HasHoldDiagnostics => HoldResult.Diagnostics.Count > 0;

    // 격자에 경고 테두리를 칠 노트. 오류 수준만 칠한다. 주의까지 칠하면 경고가 풍경이 된다.
    public IReadOnlyList<BmsNote> HoldProblemNotes { get; private set; } = Array.Empty<BmsNote>();

    public string HoldSummaryText { get; private set; } = "";

    private HashSet<BmsNote> _holdNotes = new();

    // 검색 창의 "롱" 필터가 쓴다. 노트 종류가 아니라 짝으로 판정한다.
    public bool IsHoldNote(BmsNote note) => _holdNotes.Contains(note);

    // 켜면 홀드 한쪽을 선택·삭제할 때 짝지어진 다른 쪽 노트도 함께 처리한다.
    [ObservableProperty] private bool _syncHoldPairEditing;

    // P4: 홀드 시작 키음으로 1클릭(시작) → 2클릭(끝)을 찍으면 짝 끝 키음을 자동 배치한다.
    [ObservableProperty] private bool _isHoldPlacementMode;

    private BmsNote? _pendingHoldHead;

    partial void OnIsHoldPlacementModeChanged(bool value)
    {
        if (!value)
            _pendingHoldHead = null;
    }

    internal void CancelPendingHoldPlacement()
    {
        if (_pendingHoldHead is null)
            return;

        _pendingHoldHead = null;
        DocumentNotice = "홀드 2클릭 배치를 취소했습니다.";
    }

    internal IReadOnlyList<BmsNote> GetHoldPartners(BmsNote note)
    {
        if (HoldLinks.Count == 0)
            return Array.Empty<BmsNote>();

        List<BmsNote>? partners = null;
        foreach (var link in HoldLinks)
        {
            if (ReferenceEquals(link.Head, note))
                (partners ??= new List<BmsNote>(1)).Add(link.Tail);
            else if (ReferenceEquals(link.Tail, note))
                (partners ??= new List<BmsNote>(1)).Add(link.Head);
        }

        return partners is null ? Array.Empty<BmsNote>() : partners;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ExpandSelectionToHoldPartners()
    {
        if (_selectedNotes.Count == 0 || HoldLinks.Count == 0)
            return;

        var added = 0;
        foreach (var note in _selectedNotes.ToArray())
        {
            foreach (var partner in GetHoldPartners(note))
            {
                if (_selectedNotes.Add(partner))
                    added++;
            }
        }

        if (added > 0)
        {
            NotifySelectionChanged();
            DocumentNotice = $"홀드 짝 노트 {added}개를 선택에 추가했습니다.";
        }
    }

    // 시작 키음에 대응하는 홀드 끝 키음을 프로파일 규칙에서 찾는다(P4).
    internal string? FindMatchingTailWavKey(string headWavKey)
    {
        var profile = SelectedProfile;
        if (profile is null || profile.IsNone || string.IsNullOrEmpty(headWavKey))
            return null;

        var texts = BuildWavTexts();

        foreach (var rule in profile.HoldRules)
        {
            if (rule.Role.Type == HoldRoleSource.KeyValue)
            {
                var normalizedHead = headWavKey.Trim().ToUpperInvariant();
                var idx = -1;
                for (var i = 0; i < rule.Role.HeadKeys.Count; i++)
                {
                    if (string.Equals(rule.Role.HeadKeys[i].Trim(), normalizedHead, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
                if (idx < 0)
                    continue;

                if (idx < rule.Role.TailKeys.Count)
                {
                    var candidate = rule.Role.TailKeys[idx].Trim();
                    var match = WavList.FirstOrDefault(w => string.Equals(w.Key, candidate, StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                        return match.Key;
                }

                foreach (var tailKey in rule.Role.TailKeys)
                {
                    var match = WavList.FirstOrDefault(w => string.Equals(w.Key, tailKey.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                        return match.Key;
                }
            }
            else if (rule.Role.Type == HoldRoleSource.FileNameKeyword)
            {
                var (role, _) = HoldRoleClassifier.Classify(profile, rule, headWavKey, texts);
                if (role != HoldRole.Head)
                    continue;

                foreach (var item in WavList)
                {
                    var (candidateRole, _) = HoldRoleClassifier.Classify(profile, rule, item.Key, texts);
                    if (candidateRole == HoldRole.Tail)
                        return item.Key;
                }
            }
        }

        return null;
    }

    internal bool AllowsGlobalHoldScope(string headWavKey)
    {
        var profile = SelectedProfile;
        if (profile is null || profile.IsNone)
            return false;

        var texts = BuildWavTexts();
        foreach (var rule in profile.HoldRules)
        {
            if (rule.Role.Type is not (HoldRoleSource.KeyValue or HoldRoleSource.FileNameKeyword))
                continue;

            var (role, _) = HoldRoleClassifier.Classify(profile, rule, headWavKey, texts);
            if (role == HoldRole.Head)
                return rule.Scope == HoldScope.AllChannels;
        }

        return false;
    }

    // 검사기 목록에서 고른 항목. 고르면 그 노트를 선택하고 격자를 그 자리로 옮긴다.
    [ObservableProperty] private HoldDiagnostic? _selectedHoldDiagnostic;

    partial void OnSelectedHoldDiagnosticChanged(HoldDiagnostic? value)
    {
        if (value is not null && Chart.Notes.Contains(value.Note))
            SetNoteSelection(new[] { value.Note }, NoteSelectionSource.Search);
    }

    // 문서를 여는 동안에는 짝 읽기를 미뤘다가 끝에 한 번만 한다.
    //
    // 여는 한 번에 노트 알림·키음 목록 교체·프로파일 적용이 각자 RecomputeHolds 를 불러서
    // 곡 전체 짝짓기가 네다섯 번 돌았다. 중간 결과는 아무도 보지 않는다.
    private int _holdRecomputeDeferrals;
    private bool _isHoldRecomputePending;

    private HoldRecomputeDeferral DeferHoldRecompute()
    {
        _holdRecomputeDeferrals++;
        return new HoldRecomputeDeferral(this);
    }

    private readonly struct HoldRecomputeDeferral(MainWindowViewModel owner) : IDisposable
    {
        public void Dispose()
        {
            if (--owner._holdRecomputeDeferrals > 0 || !owner._isHoldRecomputePending)
                return;

            owner._isHoldRecomputePending = false;
            owner.RecomputeHolds();
        }
    }

    private void RecomputeHolds()
    {
        if (_holdRecomputeDeferrals > 0)
        {
            _isHoldRecomputePending = true;
            return;
        }

        if (HideUnusedLanes && HasProfileLanes)
            RebuildDisplayLanes();

        if ((SelectedProfile is null || SelectedProfile.IsNone)
            && HoldResult.Links.Count == 0
            && HoldResult.Diagnostics.Count == 0
            && _holdNotes.Count == 0
            && HoldProblemNotes.Count == 0
            && string.IsNullOrEmpty(HoldSummaryText))
        {
            return;
        }

        var result = HoldPairingEngine.Pair(Chart.Notes, BuildWavTexts(), SelectedProfile);

        HoldResult = result;
        var holdNotes = new HashSet<BmsNote>(result.Links.Count * 2);
        foreach (var link in result.Links)
        {
            holdNotes.Add(link.Head);
            holdNotes.Add(link.Tail);
        }
        _holdNotes = holdNotes;
        HoldProblemNotes = result.Diagnostics
            .Where(d => d.Severity == HoldDiagnosticSeverity.Error)
            .Select(d => d.Note)
            .Distinct()
            .ToArray();
        HoldSummaryText = BuildHoldSummary(result);

        OnPropertyChanged(nameof(HoldResult));
        OnPropertyChanged(nameof(HoldLinks));
        OnPropertyChanged(nameof(HoldDiagnostics));
        OnPropertyChanged(nameof(HasHoldDiagnostics));
        OnPropertyChanged(nameof(HoldProblemNotes));
        OnPropertyChanged(nameof(HoldSummaryText));
    }

    private string BuildHoldSummary(HoldPairingResult result)
    {
        if (SelectedProfile is null || SelectedProfile.IsNone)
            return "";

        var errors = result.Diagnostics.Count(d => d.Severity == HoldDiagnosticSeverity.Error);
        var warnings = result.Diagnostics.Count - errors;

        var text = $"홀드 짝 {result.Links.Count}개";
        text += errors > 0 ? $" · 🔴 문제 {errors}" : " · 문제 없음";
        if (warnings > 0)
            text += $" · 🟡 주의 {warnings}";

        return text;
    }

    private Dictionary<string, string>? _wavTextsCache;

    internal void InvalidateWavTextsCache() => _wavTextsCache = null;

    // 키 -> #WAV 에 적힌 글자 그대로. 파일명 규칙은 게임마다 폴더를 떼기도 하고 안 떼기도 해서
    // 원문을 넘기고 떼는 일은 규칙 쪽에 맡긴다.
    // WavList 가 바뀌지 않는 한 매 노트 편집마다 Dictionary 를 다시 만들지 않는다.
    private IReadOnlyDictionary<string, string> BuildWavTexts()
    {
        if (_wavTextsCache is not null)
            return _wavTextsCache;

        var texts = new Dictionary<string, string>(WavList.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var item in WavList)
            texts[item.Key] = string.IsNullOrEmpty(item.SourceText) ? item.FileName : item.SourceText;

        _wavTextsCache = texts;
        return texts;
    }
}
