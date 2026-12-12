using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.Services.Holds;
using Xunit;

namespace bms_editer.Tests;

// 사용자가 %LocalAppData% 에 넣는 프로파일 JSON 은 손으로 고친 것이라 무엇이든 올 수 있다.
// 내장 프로파일의 값 몇 개를 null·음수·아주 큰 수·빈 값·다른 형으로 바꿔서,
//   * 읽기(GameProfileCatalog.Parse)는 FormatException/JsonException 으로만 거절하고
//   * 읽기를 통과한 프로파일로 짝을 읽을 때(편집할 때마다 UI 스레드에서 돈다)는 예외가 없어야 한다.
public sealed class ProfileFuzzTests
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 300;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private static readonly JsonNode?[] OddValues =
    [
        null, -1, 0, int.MaxValue, int.MinValue, 1e300, "", " ", "(", "[", ".*", "^(", "zz", true,
        new JsonArray(), new JsonObject(), new JsonArray(null, ""), new JsonObject { ["x"] = null },
    ];

    [Fact]
    public void 값을_망가뜨린_프로파일은_읽기에서_거절되거나_짝_계산에서_예외가_없다()
    {
        var sources = GameProfileCatalog.ReadEmbedded().Select(e => e.Json).ToList();
        var accepted = 0;

        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var root = JsonNode.Parse(sources[random.Next(sources.Count)])!;
            var mutations = new List<string>();
            for (var i = random.Next(1, 4); i > 0; i--)
                mutations.Add(Mutate(root, random));

            var json = root.ToJsonString();
            var context = $"씨앗 {seed}: {string.Join(", ", mutations)}";

            GameProfile profile;
            try
            {
                profile = GameProfileCatalog.Parse(json);
            }
            catch (Exception ex) when (ex is FormatException or JsonException)
            {
                continue;
            }
            catch (Exception ex)
            {
                Assert.Fail($"{context}: 읽기가 {ex.GetType().Name} 를 던졌다 {ex.Message}");
                return;
            }

            accepted++;
            var (notes, wavTexts) = Notes(profile, random);
            try
            {
                HoldPairingEngine.Pair(notes, wavTexts, profile);
                foreach (var key in wavTexts.Keys)
                    HoldRoleClassifier.DescribeKey(profile, key, wavTexts);
            }
            catch (Exception ex)
            {
                Assert.Fail($"{context}: 짝 계산이 {ex.GetType().Name} 를 던졌다 {ex.Message}\n{ex.StackTrace}");
            }
        }

        Assert.True(accepted > Rounds / 10, $"{Rounds}개 중 {accepted}개만 읽기를 통과해 짝 계산을 거의 못 봤다");
    }

    // JSON 트리에서 아무 값 하나를 골라 이상한 값으로 바꾼다.
    private static string Mutate(JsonNode root, Random random)
    {
        var slots = new List<(JsonNode Parent, object Key)>();
        Collect(root, slots);
        var (parent, key) = slots[random.Next(slots.Count)];
        var value = OddValues[random.Next(OddValues.Length)]?.DeepClone();

        if (parent is JsonObject obj)
            obj[(string)key] = value;
        else if (parent is JsonArray array)
            array[(int)key] = value;

        return $"{parent.GetPath()}[{key}]={value?.ToJsonString() ?? "null"}";
    }

    private static void Collect(JsonNode node, List<(JsonNode, object)> slots)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj.ToList())
                {
                    slots.Add((obj, name));
                    if (child is not null)
                        Collect(child, slots);
                }
                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    slots.Add((array, i));
                    if (array[i] is { } child)
                        Collect(child, slots);
                }
                break;
        }
    }

    // 프로파일이 아는 키·키워드·기본 이름·UID 를 섞은 키음과 노트.
    private static (List<BmsNote> Notes, Dictionary<string, string> WavTexts) Notes(GameProfile profile, Random random)
    {
        var names = new List<string> { "plain.wav", "000400_a.wav", "010203 x.wav", "a.wav" };
        var keys = new List<string> { "01", "02", "19", "1A" };
        foreach (var rule in profile.HoldRules)
        {
            var role = rule.Role;
            names.AddRange(role.HeadKeywords.Concat(role.TailKeywords).Select(w => $"{role.RequiredKeyword} {w}.wav"));
            names.AddRange(role.BaseNames.Select(b => b + (role.StripSuffixes.FirstOrDefault() ?? "") + ".wav"));
            keys.AddRange(role.HeadKeys.Concat(role.TailKeys).Where(k => !string.IsNullOrWhiteSpace(k)));
        }

        var wavTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys.Distinct(StringComparer.OrdinalIgnoreCase))
            wavTexts[key] = names[random.Next(names.Count)];

        var lanes = profile.Lanes.Select(l => l.Channel).Where(c => !string.IsNullOrEmpty(c)).DefaultIfEmpty("11").ToArray();
        var keyList = wavTexts.Keys.ToList();
        var notes = Enumerable.Range(0, random.Next(5, 60)).Select(_ => new BmsNote
        {
            Measure = random.Next(0, 8),
            Position = random.Next(0, 16) / 16.0,
            LaneId = lanes[random.Next(lanes.Length)],
            WavKey = keyList[random.Next(keyList.Count)],
        }).ToList();

        return (notes, wavTexts);
    }

    // 씨앗 19001: uidTable.typeLength = int.MaxValue 에서 offset + length 가 넘쳐 Substring 이 던졌다.
    [Theory]
    [InlineData(2, int.MaxValue)]
    [InlineData(int.MaxValue, 2)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(-1, 2)]
    public void UID_자리_설정이_터무니없어도_자르기는_null_을_낸다(int offset, int length)
    {
        Assert.Null(UidTypeResolver.Slice("000400", offset, length));
    }
}
