using System;
using System.Collections.Generic;
using System.Linq;
using bms_editer.Models;

namespace bms_editer.Services.Holds;

// 게임 프로파일의 규칙대로 노트에서 홀드 짝을 읽어낸다.
//
// Chart.Notes 를 바꾸지 않는다. 결과는 언제든 버리고 다시 만들 수 있는 파생 정보다.
// 편집할 때마다 통째로 다시 돈다. 부분 갱신은 캐시가 어긋나는 버그를 부르고,
// 실측 규모(수백 노트)에서는 전체 재계산이 눈에 띄지 않는다.
// (docs/specifications/hold_pairing_spec.md §3 불변식 I-3, §7)
public static class HoldPairingEngine
{
    public static HoldPairingResult Pair(
        IReadOnlyList<BmsNote> notes,
        IReadOnlyDictionary<string, string> wavTexts,
        GameProfile? profile)
    {
        if (profile is null || profile.IsNone || notes.Count == 0)
            return HoldPairingResult.Empty;

        var links = new List<HoldLink>();
        var diagnostics = new List<HoldDiagnostic>();

        // 프로파일이 사용하는 채널 목록이 명시되어 있으면, 그 밖의 채널에 놓인 노트를 경고한다.
        // 게임에서 조용히 무시되거나 연출용으로 쓰이는 채널에 실수로 찍는 것을 방지한다.
        if (profile.Lanes.Count > 0)
        {
            var activeChannels = new HashSet<string>(
                profile.Lanes.Select(l => l.Channel),
                StringComparer.OrdinalIgnoreCase);

            foreach (var note in notes)
            {
                if (!activeChannels.Contains(note.LaneId))
                {
                    diagnostics.Add(new HoldDiagnostic(
                        HoldDiagnosticKind.UnusedChannel,
                        HoldDiagnosticSeverity.Warning,
                        note,
                        "Channel",
                        $"{profile.DisplayName}에서 사용하지 않는 레인({note.LaneId})입니다. 게임에서 무시될 수 있습니다."));
                }
            }
        }

        foreach (var rule in profile.HoldRules)
        {
            var channels = rule.Channels.Count > 0
                ? new HashSet<string>(rule.Channels, StringComparer.OrdinalIgnoreCase)
                : null;

            // 역할은 노트의 키음 번호로만 정해진다. 편집할 때마다 전체를 다시 돌기 때문에
            // 같은 번호의 파일명 해석·정규식을 노트 수만큼 되풀이하지 않게 번호별로 기억해 둔다.
            var rolesByKey = new Dictionary<string, (HoldRole Role, HoldRole Label)>(StringComparer.Ordinal);

            var members = new List<HoldMember>();
            for (var index = 0; index < notes.Count; index++)
            {
                var note = notes[index];
                if (channels is not null && !channels.Contains(note.LaneId))
                    continue;

                if (!rolesByKey.TryGetValue(note.WavKey, out var classified))
                {
                    classified = HoldRoleClassifier.Classify(profile, rule, note.WavKey, wavTexts);
                    rolesByKey[note.WavKey] = classified;
                }

                var (role, label) = classified;
                if (role == HoldRole.None)
                    continue;

                members.Add(new HoldMember(note, role, label, index));
            }

            // 조건 블록(#RANDOM)의 갈래끼리는 절대 섞지 않는다. 한 번에 한 갈래만 연주되기 때문이다.
            //
            // 편집할 때마다 도는 길이라 GroupBy/OrderBy/ThenBy 대신 묶음 사전과 List.Sort 를 쓴다.
            // 묶음은 처음 나온 순서대로 처리하고(GroupBy 와 같다), Index 가 노트마다 달라서
            // (시각, 동시 순위, Index) 비교는 안정 정렬인 OrderBy 와 같은 순서를 낸다.
            // 레인 비교는 대소문자를 가리지 않는 비교자로 해서 노트마다 ToUpperInvariant 문자열을 만들지 않는다.
            var groupOrder = new List<List<HoldMember>>();
            var groups = new Dictionary<(int BranchId, string Lane), List<HoldMember>>(GroupKeyComparer.Instance);
            foreach (var member in members)
            {
                var key = (member.Note.BranchId, rule.Scope == HoldScope.Channel ? member.Note.LaneId : "");
                if (!groups.TryGetValue(key, out var group))
                {
                    group = new List<HoldMember>();
                    groups[key] = group;
                    groupOrder.Add(group);
                }

                group.Add(member);
            }

            foreach (var group in groupOrder)
            {
                group.Sort((a, b) =>
                {
                    var byTime = a.Time.CompareTo(b.Time);
                    if (byTime != 0)
                        return byTime;

                    var byRank = TieRank(rule, a).CompareTo(TieRank(rule, b));
                    return byRank != 0 ? byRank : a.Index.CompareTo(b.Index);
                });

                HoldPolicies.Apply(rule, group, links, diagnostics);
            }
        }

        return new HoldPairingResult(links, diagnostics);
    }

    // 같은 자리에 시작과 끝이 겹칠 때의 순서. 줄을 세우는 방식만 시작을 앞에 둔다
    // (게임 코드가 그렇게 정렬한다). 나머지는 파일에 적힌 순서를 따른다.
    private static int TieRank(HoldRule rule, HoldMember member) =>
        rule.Policy == HoldPairingPolicy.FifoQueue && member.Role == HoldRole.Head ? 0 : 1;

    // (갈래, 레인) 묶음 키. 레인 이름은 대소문자를 가리지 않는다.
    private sealed class GroupKeyComparer : IEqualityComparer<(int BranchId, string Lane)>
    {
        public static readonly GroupKeyComparer Instance = new();

        public bool Equals((int BranchId, string Lane) x, (int BranchId, string Lane) y) =>
            x.BranchId == y.BranchId && StringComparer.OrdinalIgnoreCase.Equals(x.Lane, y.Lane);

        public int GetHashCode((int BranchId, string Lane) obj) =>
            HashCode.Combine(obj.BranchId, StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Lane));
    }
}

internal enum HoldRole
{
    None,
    Head,
    Tail,

    // 순서로 짝짓는 규칙에서 "짝 수열에 들어가는 노트". 시작인지 끝인지는 순서가 정한다.
    Member,
}

internal readonly record struct HoldMember(BmsNote Note, HoldRole Role, HoldRole Label, int Index)
{
    public double Time => Note.Measure + Note.Position;
}
