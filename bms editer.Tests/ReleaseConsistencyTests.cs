using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace bms_editer.Tests;

// 릴리즈(release.yml)는 태그를 민 뒤에야 csproj <Version>·CHANGELOG·SDK 고정이 어긋난 것을 알아챈다.
// 그때는 이미 태그가 올라가 있어 지우고 다시 밀어야 한다. 같은 검사를 main 의 CI 테스트에서 먼저 돌려
// 머지 단계에서 막는다. (docs/handover/update-resilience.md)
public sealed class ReleaseConsistencyTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "bms editer.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못했습니다.");
    }

    private static string ProjectVersion(string root)
    {
        var version = XDocument.Load(Path.Combine(root, "bms editer", "bms editer.csproj"))
            .Descendants("Version")
            .Select(element => element.Value.Trim())
            .FirstOrDefault();

        Assert.False(string.IsNullOrEmpty(version), "csproj 에 <Version> 이 없습니다.");
        return version!;
    }

    // CHANGELOG 의 "## [x.y.z]" 머리 항목들을 위에서부터.
    private static string[] ChangelogVersions(string root) =>
        Regex.Matches(File.ReadAllText(Path.Combine(root, "CHANGELOG.md")), @"(?m)^## \[(\d+\.\d+\.\d+)\]")
            .Select(match => match.Groups[1].Value)
            .ToArray();

    [Fact]
    public void csproj_버전은_CHANGELOG_맨_위_항목과_같다()
    {
        var root = RepoRoot();
        var versions = ChangelogVersions(root);

        Assert.NotEmpty(versions);
        Assert.Equal(ProjectVersion(root), versions[0]);
    }

    [Fact]
    public void CHANGELOG_항목은_새_버전이_위에_오고_같은_버전이_두_번_나오지_않는다()
    {
        var versions = ChangelogVersions(RepoRoot()).Select(Version.Parse).ToArray();

        Assert.Equal(versions.Length, versions.Distinct().Count());
        for (var i = 1; i < versions.Length; i++)
            Assert.True(versions[i - 1] > versions[i], $"CHANGELOG 순서가 어긋났습니다: {versions[i - 1]} 다음에 {versions[i]}");
    }

    [Fact]
    public void CHANGELOG_맨_위_항목은_bump_version_빈_틀을_남기지_않는다()
    {
        // bump-version.ps1 이 넣는 빈 틀("- " 만 있는 줄)을 채우지 않고 태그를 밀면
        // 릴리즈 노트에 빈 줄머리표가 그대로 나간다.
        var root = RepoRoot();
        var text = File.ReadAllText(Path.Combine(root, "CHANGELOG.md")).Replace("\r\n", "\n");
        var start = Regex.Match(text, @"(?m)^## \[");
        Assert.True(start.Success);

        var rest = text[(start.Index + 3)..];
        var next = Regex.Match(rest, @"(?m)^## \[");
        var entry = next.Success ? rest[..next.Index] : rest;

        Assert.DoesNotMatch(new Regex(@"(?m)^-\s*$"), entry);
        Assert.Matches(new Regex(@"(?m)^- \S"), entry);
    }

    [Fact]
    public void SDK_고정은_프리뷰를_막고_워크플로의_dotnet_버전과_같은_메이저다()
    {
        var root = RepoRoot();
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "global.json")));
        var sdk = json.RootElement.GetProperty("sdk");

        Assert.False(sdk.GetProperty("allowPrerelease").GetBoolean());
        var major = Version.Parse(sdk.GetProperty("version").GetString()!).Major;

        foreach (var workflow in new[] { "ci.yml", "release.yml" })
        {
            var text = File.ReadAllText(Path.Combine(root, ".github", "workflows", workflow));
            var match = Regex.Match(text, @"dotnet-version:\s*(\d+)\.");
            Assert.True(match.Success, $"{workflow} 에 dotnet-version 이 없습니다.");
            Assert.Equal(major, int.Parse(match.Groups[1].Value));
        }

        var targetFramework = XDocument.Load(Path.Combine(root, "bms editer", "bms editer.csproj"))
            .Descendants("TargetFramework").Single().Value;
        Assert.Equal($"net{major}.0", targetFramework);
    }

    [Fact]
    public void main_의_CI_는_커밋마다_따로_묶여_연속_머지에도_취소되지_않는다()
    {
        // 그룹이 브랜치 이름뿐이면 main 에 연달아 민 커밋의 대기 실행이 취소된다. (ci.yml 주석)
        var text = File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "ci.yml"));
        var group = Regex.Match(text, @"(?m)^\s*group:\s*(.+)$");

        Assert.True(group.Success, "ci.yml 에 concurrency group 이 없습니다.");
        Assert.Contains("github.sha", group.Groups[1].Value);
    }
}
