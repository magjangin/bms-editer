using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services.Holds;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 게임 프로파일을 읽고 고르는 쪽의 테스트.
//
// 프로파일이 조용히 빠지면 "홀드가 하나도 안 잡힌다"로만 드러난다. 원인이 화면에 없어서
// 사용자는 차트를 의심한다. 그래서 읽기·검증·경로 추정을 따로 못 박는다.
public sealed class GameProfileCatalogTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "bms-editer-tests", Guid.NewGuid().ToString("N"));

    public GameProfileCatalogTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // 정리 실패는 테스트 결과와 무관하다.
        }
    }

    [Fact]
    public void 내장_프로파일이_전부_문제없이_읽힌다()
    {
        var catalog = GameProfileCatalog.Load(overrideDirectory: null);

        Assert.Empty(catalog.LoadErrors);
        Assert.Equal(
            new[] { "deflate", "gunvolt", "muse_dash", "pump_it_up_rise", "stargazer", "startrail", "unbeatable" },
            catalog.Profiles.Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void 경로_힌트는_대소문자만_다른_중복이_없다()
    {
        // 비교가 대소문자를 가리지 않아 "Muse Dash" 와 "muse dash" 는 같은 힌트다. 하나만 적는다.
        var catalog = GameProfileCatalog.Load(overrideDirectory: null);

        Assert.All(catalog.Profiles, profile =>
            Assert.Equal(
                profile.PathHints.Count,
                profile.PathHints.Distinct(StringComparer.OrdinalIgnoreCase).Count()));
    }

    [Fact]
    public void 규칙을_어디서_옮겼는지와_믿을_수_있는_정도가_적혀_있다()
    {
        var catalog = GameProfileCatalog.Load(overrideDirectory: null);

        Assert.All(catalog.Profiles, p => Assert.False(string.IsNullOrWhiteSpace(p.Source), p.Id));

        // 실제로 채보를 만들어 본 게임은 뮤즈 대시 하나다.
        Assert.Equal(ProfileVerification.Playtested, catalog.Find("muse_dash")!.Verification);

        // 스타게이저는 모드가 짝을 맺지 않고 게임에 넘긴다. 짝 규칙은 가정이다.
        Assert.Equal(ProfileVerification.Assumed, catalog.Find("stargazer")!.Verification);

        foreach (var id in new[] { "deflate", "startrail", "gunvolt", "unbeatable", "pump_it_up_rise" })
            Assert.Equal(ProfileVerification.Source, catalog.Find(id)!.Verification);
    }

    [Theory]
    [InlineData(@"H:\steam\steamapps\common\DEFLATE\hwa\どりーむもーど\hwa2.bms", "deflate")]
    [InlineData(@"H:\steam\steamapps\common\Sixtar Gate STARGAZER\hwa\Discotic Night\hwa2.bms", "stargazer")]
    [InlineData(@"H:\Sixtar Gate STARTRAIL custom mode\hwa\blue\hwa2.bms", "startrail")]
    [InlineData(@"H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\hwa\shut up\hwa2.bms", "gunvolt")]
    [InlineData(@"H:\muse dash hwa\hwa\MARENOIA\hwa2.bms", "muse_dash")]
    [InlineData(@"H:\steam\steamapps\common\UNBEATABLE\hwa\fogat\hwa2.bms", "unbeatable")]
    [InlineData(@"H:\steam\steamapps\common\PUMP IT UP RISE\hwa\summertime (Arrange ver.)\hwa2.bms", "pump_it_up_rise")]
    [InlineData("/home/user/games/DEFLATE/hwa/song/hwa2.bms", "deflate")]
    [InlineData(@"H:\steam\steamapps\common\A Dance of Fire and Ice\hwa\hwa2.bms", "")]
    [InlineData(@"C:\charts\my song\chart.bms", "")]
    // 곡 제목이 다른 게임 이름과 같아도 그 위의 게임 폴더를 따른다. (2026-09-28 점검)
    [InlineData(@"H:\steam\steamapps\common\DEFLATE\hwa\Stargazer\hwa2.bms", "deflate")]
    [InlineData(@"H:\steam\steamapps\common\Sixtar Gate STARTRAIL\hwa\UNBEATABLE [Remix]\hwa2.bms", "startrail")]
    // 위쪽에 단서가 없을 때만 차트가 든 폴더 이름을 본다.
    [InlineData(@"C:\charts\STARGAZER\chart.bms", "stargazer")]
    public void 경로로_게임을_추정한다(string path, string expectedId)
    {
        var detected = GameProfileCatalog.Default.DetectFromPath(path);

        Assert.Equal(expectedId, detected?.Id ?? "");
    }

    [Fact]
    public void 옆_폴더의_프로파일이_같은_id를_덮어쓴다()
    {
        File.WriteAllText(
            Path.Combine(_directory, "deflate.json"),
            """
            {
              "id": "deflate",
              "displayName": "덮어쓴 DEFLATE",
              "holdRules": [ { "kind": "Hold", "role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] } } ]
            }
            """,
            new UTF8Encoding(false));

        var catalog = GameProfileCatalog.Load(_directory);

        Assert.Empty(catalog.LoadErrors);
        Assert.Equal("덮어쓴 DEFLATE", catalog.Find("deflate")!.DisplayName);
        Assert.Equal(7, catalog.Profiles.Count);
    }

    [Fact]
    public void 망가진_프로파일은_목록에서_빠지고_이유가_남는다()
    {
        File.WriteAllText(Path.Combine(_directory, "broken.json"), "{ \"id\": ", new UTF8Encoding(false));

        var catalog = GameProfileCatalog.Load(_directory);

        Assert.Contains(catalog.LoadErrors, e => e.Contains("broken.json", StringComparison.Ordinal));
        Assert.Equal(7, catalog.Profiles.Count);
    }

    [Theory]
    [InlineData("""{ "id": "x", "holdRules": [] }""")]
    [InlineData("""{ "id": "x", "holdRules": [ { "role": { "type": "KeyValue", "headKeys": [ "02" ] } } ] }""")]
    [InlineData("""{ "id": "x", "holdRules": [ { "role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] }, "policy": "Alternate" } ] }""")]
    [InlineData("""{ "id": "x", "holdRules": [ { "role": { "type": "FileNameUid" }, "policy": "Alternate" } ] }""")]
    [InlineData("""{ "holdRules": [ { "role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] } } ] }""")]
    // 손으로 null 을 적은 경우. 예전에는 NullReferenceException 이 새어 나가 앱이 켜지지 않았다.
    [InlineData("""{ "id": "x", "holdRules": null }""")]
    [InlineData("""{ "id": "x", "holdRules": [ null ] }""")]
    [InlineData("""{ "id": "x", "holdRules": [ { "kind": null, "role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] } } ] }""")]
    [InlineData("""{ "id": "x", "holdRules": [ { "role": null } ] }""")]
    // 숫자로 적은, 열거형에 없는 정책. 짝 엔진이 조용히 건너뛰던 값이다.
    [InlineData("""{ "id": "x", "holdRules": [ { "role": { "type": "KeyValue", "headKeys": [ "02" ], "tailKeys": [ "03" ] }, "policy": 99 } ] }""")]
    // 편집할 때마다 터지던 잘못된 정규식.
    [InlineData("""{ "id": "x", "uidTable": { "pattern": "([" }, "holdRules": [ { "role": { "type": "FileNameUid" }, "policy": "Alternate" } ] }""")]
    public void 규칙이_빠지거나_짝_방식과_맞지_않으면_읽을_때_거부한다(string json)
    {
        Assert.Throws<FormatException>(() => GameProfileCatalog.Parse(json));
    }

    [Fact]
    public void null_로_적은_목록은_빈_목록으로_읽는다()
    {
        var profile = GameProfileCatalog.Parse(
            """
            {
              "id": "x",
              "pathHints": null,
              "holdRules": [ { "kind": "Hold", "channels": null, "role": { "type": "KeyValue", "headKeys": [ "02", null ], "tailKeys": [ "03" ] } } ]
            }
            """);

        Assert.Empty(profile.PathHints);
        var rule = Assert.Single(profile.HoldRules);
        Assert.Empty(rule.Channels);
        Assert.Equal(new[] { "02" }, rule.Role.HeadKeys);
        Assert.Equal("", rule.OrphanHeadOutcome);
    }

    [Fact]
    public void 옆_폴더의_프로파일이_망가져도_앱은_켜진다()
    {
        File.WriteAllText(Path.Combine(_directory, "nulls.json"), """{ "id": "nulls", "holdRules": null }""", new UTF8Encoding(false));

        var catalog = GameProfileCatalog.Load(_directory);

        Assert.Contains(catalog.LoadErrors, e => e.Contains("nulls.json", StringComparison.Ordinal));
        Assert.Equal(7, catalog.Profiles.Count);
    }

    [Fact]
    public void 읽지_못한_프로파일은_개수와_이유를_화면에_알린다()
    {
        Assert.Equal("", MainWindowViewModel.DescribeProfileLoadErrors(Array.Empty<string>()));

        var text = MainWindowViewModel.DescribeProfileLoadErrors(new[] { "a.json: 쉼표", "b.json: id 가 없습니다." });
        Assert.Contains("2개", text);
        Assert.Contains("a.json: 쉼표", text);
        Assert.Contains("b.json: id 가 없습니다.", text);
    }
}
