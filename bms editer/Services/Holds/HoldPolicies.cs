using System;
using System.Collections.Generic;
using bms_editer.Models;

namespace bms_editer.Services.Holds;

// 짝을 고르는 방식들. 전부 실제 게임 모드 코드를 옮긴 것이다.
//
// 비슷해 보여도 합치면 안 된다. 시작 두 개 뒤에 끝 하나가 오는 같은 배치를 두고
//   * NearestUnconsumedTail 은 앞 시작이 끝을 가져가고 뒤 시작이 고아가 되고,
//   * NearestTailShared 는 두 시작이 끝 하나를 같이 쓰고,
//   * ReplacePending 은 뒤 시작이 끝을 가져가고 앞 시작이 버려진다.
// 에디터가 게임과 다르게 짝지으면 화면의 몸통이 게임과 다른 곳을 가리킨다.
internal static class HoldPolicies
{
    // 같은 자리로 볼 허용오차. 위치는 index/count 로 계산돼 같은 칸이면 값도 같지만,
    // 서로 다른 분할의 줄에서 온 노트끼리는 부동소수 끝자리가 흔들릴 수 있다.
    private const double TimeEpsilon = 1e-9;

    public static void Apply(
        HoldRule rule,
        IReadOnlyList<HoldMember> ordered,
        List<HoldLink> links,
        List<HoldDiagnostic> diagnostics)
    {
        switch (rule.Policy)
        {
            case HoldPairingPolicy.NearestUnconsumedTail:
                NearestUnconsumedTail(rule, ordered, links, diagnostics);
                break;
            case HoldPairingPolicy.NearestTailShared:
                NearestTailShared(rule, ordered, links, diagnostics);
                break;
            case HoldPairingPolicy.FifoQueue:
                FifoQueue(rule, ordered, links, diagnostics);
                break;
            case HoldPairingPolicy.ReplacePending:
                ReplacePending(rule, ordered, links, diagnostics);
                break;
            case HoldPairingPolicy.Alternate:
                Alternate(rule, ordered, links, diagnostics);
                break;
        }
    }

    private static void NearestUnconsumedTail(
        HoldRule rule, IReadOnlyList<HoldMember> ordered, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        SplitHeadsAndTails(ordered, out var heads, out var tails);

        // 끝은 자리(tails 의 칸 번호)로 쓰였는지 적는다. 같은 BmsNote 를 해시로 찾을 필요가 없다.
        var consumed = new bool[tails.Count];

        // 시작은 시각 순으로 온다. 앞 시작이 건너뛴 끝(이미 쓰였거나 시작보다 앞선 것)은
        // 뒤 시작에게도 건너뛸 대상이라, 매번 처음부터 훑지 않고 이어서 본다.
        // 예전에는 시작마다 끝 전체를 처음부터 다시 훑어서 홀드가 많은 곡에서 O(N²)였다.
        // 쓰인 끝은 늘 next 앞에 있으므로 next 부터는 "시작보다 뒤인가"만 보면 된다.
        var next = 0;

        foreach (var head in heads)
        {
            while (next < tails.Count && tails[next].Time <= head.Time + TimeEpsilon)
                next++;

            // 같은 자리의 끝은 짝이 아니다. 게임 코드가 "시작보다 뒤"만 본다.
            if (next >= tails.Count)
            {
                diagnostics.Add(OrphanHead(rule, head.Note));
                continue;
            }

            consumed[next] = true;
            links.Add(new HoldLink(head.Note, tails[next].Note, rule.Kind));
            next++;
        }

        for (var i = 0; i < tails.Count; i++)
        {
            if (!consumed[i])
                diagnostics.Add(OrphanTail(rule, tails[i].Note));
        }
    }

    private static void NearestTailShared(
        HoldRule rule, IReadOnlyList<HoldMember> ordered, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        SplitHeadsAndTails(ordered, out var heads, out var tails);

        // 끝마다 몇 개의 시작이 붙었는지. 칸 번호로 센다. (NearestUnconsumedTail 참고)
        var usage = new int[tails.Count];

        // 시작이 시각 순으로 오므로 "시작보다 뒤인 첫 끝"도 앞으로만 움직인다. (NearestUnconsumedTail 참고)
        var next = 0;

        foreach (var head in heads)
        {
            while (next < tails.Count && tails[next].Time <= head.Time + TimeEpsilon)
                next++;

            if (next >= tails.Count)
            {
                diagnostics.Add(OrphanHead(rule, head.Note));
                continue;
            }

            usage[next]++;
            links.Add(new HoldLink(head.Note, tails[next].Note, rule.Kind));
        }

        for (var i = 0; i < tails.Count; i++)
        {
            var tail = tails[i];
            var count = usage[i];
            if (count == 0)
            {
                diagnostics.Add(OrphanTail(rule, tail.Note));
            }
            else if (count > 1)
            {
                diagnostics.Add(new HoldDiagnostic(
                    HoldDiagnosticKind.SharedTail,
                    HoldDiagnosticSeverity.Warning,
                    tail.Note,
                    rule.Kind,
                    $"끝 노트 하나를 {KindName(rule.Kind)} 시작 {count}개가 같이 씁니다. " +
                    "게임은 모두 이 끝에 붙이지만, 의도한 배치인지 확인하십시오."));
            }
        }
    }

    // 시각 순 목록을 시작과 끝으로 한 번에 나눈다. 순서는 그대로 지킨다.
    // 예전에는 Where(...).ToList() 와 Where(...) 열거를 따로 돌려 목록을 두 번 훑었다.
    private static void SplitHeadsAndTails(
        IReadOnlyList<HoldMember> ordered, out List<HoldMember> heads, out List<HoldMember> tails)
    {
        heads = new List<HoldMember>();
        tails = new List<HoldMember>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var member = ordered[i];
            if (member.Role == HoldRole.Head)
                heads.Add(member);
            else if (member.Role == HoldRole.Tail)
                tails.Add(member);
        }
    }

    private static void FifoQueue(
        HoldRule rule, IReadOnlyList<HoldMember> ordered, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        var open = new Queue<HoldMember>();

        foreach (var member in ordered)
        {
            if (member.Role == HoldRole.Head)
            {
                open.Enqueue(member);
                continue;
            }

            if (open.Count == 0)
            {
                diagnostics.Add(OrphanTail(rule, member.Note));
                continue;
            }

            // 게임 코드는 먼저 꺼내고 나서 자리를 확인한다. 끝이 시작보다 앞서지 않으면
            // 꺼낸 시작은 되돌려 놓지 않고 버린다. 그래서 둘 다 고아가 된다.
            var start = open.Dequeue();
            if (member.Time <= start.Time + TimeEpsilon)
            {
                diagnostics.Add(OrphanHead(rule, start.Note));
                diagnostics.Add(OrphanTail(rule, member.Note));
                continue;
            }

            links.Add(new HoldLink(start.Note, member.Note, rule.Kind));
        }

        foreach (var left in open)
            diagnostics.Add(OrphanHead(rule, left.Note));
    }

    private static void ReplacePending(
        HoldRule rule, IReadOnlyList<HoldMember> ordered, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        HoldMember? pending = null;

        foreach (var member in ordered)
        {
            if (member.Role == HoldRole.Head)
            {
                if (pending is { } replaced)
                {
                    diagnostics.Add(new HoldDiagnostic(
                        HoldDiagnosticKind.ReplacedHead,
                        HoldDiagnosticSeverity.Error,
                        replaced.Note,
                        rule.Kind,
                        $"끝이 오기 전에 같은 레인에서 {KindName(rule.Kind)} 시작이 또 나왔습니다. " +
                        $"게임은 이 시작을 버리고 다음 시작으로 짝을 맞춥니다. {rule.OrphanHeadOutcome}".TrimEnd()));
                }

                pending = member;
                continue;
            }

            if (pending is not { } head)
            {
                diagnostics.Add(OrphanTail(rule, member.Note));
                continue;
            }

            AddLink(rule, head.Note, member, links, diagnostics);
            pending = null;
        }

        if (pending is { } left)
            diagnostics.Add(OrphanHead(rule, left.Note));
    }

    private static void Alternate(
        HoldRule rule, IReadOnlyList<HoldMember> ordered, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        HoldMember? open = null;
        var breakReported = false;

        foreach (var member in ordered)
        {
            if (open is not { } head)
            {
                if (!breakReported && member.Label == HoldRole.Tail)
                {
                    diagnostics.Add(ParityBreak(rule, member.Note, labelSaysTail: true));
                    breakReported = true;
                }

                open = member;
                continue;
            }

            if (!breakReported && member.Label == HoldRole.Head)
            {
                diagnostics.Add(ParityBreak(rule, member.Note, labelSaysTail: false));
                breakReported = true;
            }

            AddLink(rule, head.Note, member, links, diagnostics);
            open = null;
        }

        if (open is { } left)
            diagnostics.Add(OrphanHead(rule, left.Note));
    }

    private static void AddLink(
        HoldRule rule, BmsNote head, HoldMember tail, List<HoldLink> links, List<HoldDiagnostic> diagnostics)
    {
        if (tail.Time <= head.Measure + head.Position + TimeEpsilon)
        {
            diagnostics.Add(new HoldDiagnostic(
                HoldDiagnosticKind.ZeroLength,
                HoldDiagnosticSeverity.Warning,
                tail.Note,
                rule.Kind,
                $"{KindName(rule.Kind)} 시작과 끝이 같은 자리에 있습니다. 길이 0짜리가 됩니다."));
        }

        links.Add(new HoldLink(head, tail.Note, rule.Kind));
    }

    private static HoldDiagnostic OrphanHead(HoldRule rule, BmsNote note) =>
        new(HoldDiagnosticKind.OrphanHead, HoldDiagnosticSeverity.Error, note, rule.Kind,
            $"{KindName(rule.Kind)} 시작의 짝이 되는 끝 노트가 없습니다. {rule.OrphanHeadOutcome}".TrimEnd());

    private static HoldDiagnostic OrphanTail(HoldRule rule, BmsNote note) =>
        new(HoldDiagnosticKind.OrphanTail, HoldDiagnosticSeverity.Error, note, rule.Kind,
            $"{KindName(rule.Kind)} 끝 노트의 짝이 되는 시작이 없습니다. {rule.OrphanTailOutcome}".TrimEnd());

    // 게임은 파일명 표식이 아니라 순서로 짝짓는다. 표식과 순서가 처음 어긋난 자리를 알린다.
    // 그 뒤로는 짝이 전부 뒤집혀 있으니 뒤쪽을 잔뜩 늘어놓아 봐야 원인은 이 한 곳이다.
    private static HoldDiagnostic ParityBreak(HoldRule rule, BmsNote note, bool labelSaysTail) =>
        new(HoldDiagnosticKind.ParityBreak, HoldDiagnosticSeverity.Error, note, rule.Kind,
            $"파일명은 '{(labelSaysTail ? "끝" : "시작")}'인데 순서상 {(labelSaysTail ? "시작" : "끝")}으로 짝지어집니다. " +
            "게임은 파일명이 아니라 순서로 짝을 맞추므로, 이 앞에서 하나가 어긋나 여기부터 뒤의 짝이 전부 뒤집혔을 가능성이 큽니다.");

    // 진단 문구마다 불린다. ToUpperInvariant 로 새 문자열을 만들지 않고 대소문자 무시로 비교한다.
    internal static string KindName(string kind) =>
        kind.Equals("HOLD", StringComparison.OrdinalIgnoreCase) ? "홀드"
        : kind.Equals("SANDBAG", StringComparison.OrdinalIgnoreCase) ? "샌드백"
        : kind.Equals("GATE", StringComparison.OrdinalIgnoreCase) ? "게이트"
        : kind.Equals("FAIRY", StringComparison.OrdinalIgnoreCase) ? "페어리"
        : kind.Equals("DOUBLE", StringComparison.OrdinalIgnoreCase) ? "더블"
        : kind.Equals("SPAM", StringComparison.OrdinalIgnoreCase) ? "연타"
        : kind;
}
