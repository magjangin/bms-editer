using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.Services.Holds;
using Xunit;

namespace bms_editer.Tests;

// 들어 있는 모든 게임 프로파일에 무작위 노트를 넣어 홀드 짝짓기의 성질을 본다.
//   * 노트 순서를 섞어도 같은 짝·같은 진단이 나온다(시각이 모두 다를 때. 같은 시각은 파일 순서가 정한다)
//   * 한 노트는 짝 하나에만 든다
//   * 시작이 끝보다 앞이고, 둘은 같은 갈래다. 레인 단위 규칙이면 같은 레인이다
// 키음 이름은 프로파일의 키워드·기본 이름·UID 표에서 뽑아서 규칙이 실제로 걸리게 만든다.
public sealed class HoldPairingFuzzTests
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 300;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    public static IEnumerable<object[]> ProfileIds() =>
        GameProfileCatalog.Default.Profiles.Where(p => !p.IsNone && p.HoldRules.Count > 0).Select(p => new object[] { p.Id });

    [Theory]
    [MemberData(nameof(ProfileIds))]
    public void 무작위_노트의_홀드_짝은_순서를_섞어도_같고_성질을_지킨다(string profileId)
    {
        var profile = GameProfileCatalog.Default.Find(profileId)!;
        var totalLinks = 0;

        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var wavTexts = BuildWavTexts(profile, random);
            var notes = BuildNotes(profile, wavTexts.Keys.ToList(), random);
            var context = $"{profileId} 씨앗 {seed}";

            var result = HoldPairingEngine.Pair(notes, wavTexts, profile);
            totalLinks += result.Links.Count;

            var used = new HashSet<BmsNote>(ReferenceEqualityComparer.Instance);
            var sharedTails = new HashSet<BmsNote>(ReferenceEqualityComparer.Instance);
            foreach (var link in result.Links)
            {
                var rule = profile.HoldRules.First(r => r.Kind == link.Kind);
                Assert.True(used.Add(link.Head), $"{context}: 노트 {Show(link.Head)} 가 짝 두 개에 들었다");

                // 끝을 공유하는 규칙(GRC 홀드: 게임이 끝 노트를 소비하지 않는다)은 여러 시작이 같은 끝을 쓴다.
                // 그래도 그 끝이 다른 짝의 시작이거나, 공유하지 않는 규칙의 끝이 되면 안 된다.
                if (rule.Policy == HoldPairingPolicy.NearestTailShared)
                {
                    if (sharedTails.Add(link.Tail))
                        Assert.True(used.Add(link.Tail), $"{context}: 노트 {Show(link.Tail)} 가 짝 두 개에 들었다");
                }
                else
                {
                    Assert.True(used.Add(link.Tail), $"{context}: 노트 {Show(link.Tail)} 가 짝 두 개에 들었다");
                }

                Assert.True(Time(link.Head) < Time(link.Tail), $"{context}: 시작 {Show(link.Head)} 이 끝 {Show(link.Tail)} 보다 앞이 아니다");
                Assert.True(link.Head.BranchId == link.Tail.BranchId, $"{context}: 갈래가 다른 짝 {Show(link.Head)}-{Show(link.Tail)}");

                if (rule.Scope == HoldScope.Channel && profile.HoldRules.Count(r => r.Kind == link.Kind) == 1)
                    Assert.True(link.Head.LaneId == link.Tail.LaneId, $"{context}: 레인이 다른 짝 {Show(link.Head)}-{Show(link.Tail)}");
            }

            var shuffled = notes.OrderBy(_ => random.Next()).ToList();
            var again = HoldPairingEngine.Pair(shuffled, wavTexts, profile);
            Assert.True(Links(result).SetEquals(Links(again)), $"{context}: 순서를 섞으니 짝이 달라졌다\n전: {string.Join(" ", Links(result).Order())}\n후: {string.Join(" ", Links(again).Order())}");
            Assert.True(Diagnostics(result).SetEquals(Diagnostics(again)), $"{context}: 순서를 섞으니 진단이 달라졌다");
        }

        Assert.True(totalLinks > Rounds, $"{profileId}: {Rounds}번에 짝이 {totalLinks}개뿐이라 규칙이 거의 안 걸렸다");
    }

    private static double Time(BmsNote note) => note.Measure + note.Position;

    private static string Show(BmsNote n) =>
        string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2:0.####}:{3}@{4}", n.Measure, n.LaneId, n.Position, n.WavKey, n.BranchId);

    private static HashSet<string> Links(HoldPairingResult r) =>
        r.Links.Select(l => $"{Show(l.Head)}>{Show(l.Tail)}/{l.Kind}").ToHashSet();

    private static HashSet<string> Diagnostics(HoldPairingResult r) =>
        r.Diagnostics.Select(d => $"{d.Kind}/{d.Severity}/{(d.Note is null ? "" : Show(d.Note))}/{d.Message}").ToHashSet();

    private static Dictionary<string, string> BuildWavTexts(GameProfile profile, Random random)
    {
        var names = new List<string> { "plain.wav", "bgm loop.wav" };
        var keys = new List<string>();

        foreach (var rule in profile.HoldRules)
        {
            var role = rule.Role;
            foreach (var word in role.HeadKeywords.Concat(role.TailKeywords))
                names.Add($"{AnyWord(role.RequiredKeyword, random)} {word} {random.Next(9)}.wav".Trim());
            foreach (var baseName in role.BaseNames)
            {
                names.Add(baseName + ".wav");
                foreach (var suffix in role.StripSuffixes)
                    names.Add(baseName + suffix + ".wav");
            }

            keys.AddRange(role.HeadKeys);
            keys.AddRange(role.TailKeys);
        }

        if (profile.UidTable is { } uid)
        {
            foreach (var prefix in uid.PrefixTypes.Keys)
                names.Add(prefix.PadRight(6, '0')[..6] + "_p.wav");
            foreach (var code in uid.TypeCodes.Keys)
                names.Add(("10" + code).PadRight(6, '0')[..6] + "_t.wav");
            foreach (var fallback in uid.NameFallbacks)
            {
                foreach (var word in fallback.Keywords)
                    names.Add($"{word} {random.Next(9)}.wav");
            }
        }

        var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
            texts[key.ToUpperInvariant()] = names[random.Next(names.Count)];

        for (var i = 1; texts.Count < 24; i++)
        {
            var key = WavKey.Format(i, 2);
            if (!texts.ContainsKey(key))
                texts[key] = names[random.Next(names.Count)];
        }

        return texts;
    }

    private static List<BmsNote> BuildNotes(GameProfile profile, List<string> keys, Random random)
    {
        var lanes = profile.Lanes.Count > 0
            ? profile.Lanes.Select(l => l.Channel).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : ["11", "12", "13", "14", "15", "16"];

        // 시각이 모두 다르게. 같은 시각의 순서는 파일 순서가 정하는 것이 규칙이라 섞기 시험에서 뺀다.
        var slots = Enumerable.Range(0, 12 * 48).OrderBy(_ => random.Next()).Take(random.Next(20, 160)).ToList();
        var branched = random.Next(3) == 0;
        return slots.Select(slot => new BmsNote
        {
            Measure = slot / 48,
            Position = slot % 48 / 48.0,
            LaneId = lanes[random.Next(Math.Min(lanes.Length, random.Next(2) == 0 ? 2 : lanes.Length))],
            WavKey = keys[random.Next(keys.Count)],
            BranchId = branched ? random.Next(0, 3) : 0,
        }).ToList();
    }

    // "hold|홀드"처럼 여러 낱말이면 그중 하나를 고른다.
    private static string AnyWord(string words, Random random)
    {
        var list = words.Split('|');
        return list[random.Next(list.Length)];
    }
}
