using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace bms_editer.Tests;

// 의존성 업데이트(Dependabot·수동)로 Avalonia 패키지 중 일부만 올라가면 빌드는 되지만
// 실행 때 MissingMethodException 으로 창이 안 뜬다. 앱·테스트 프로젝트의 Avalonia* 가
// 전부 같은 버전인지 확인한다. (AvaloniaUI.DiagnosticsSupport 는 별도 버전 체계라 뺀다)
public sealed class AvaloniaPackageVersionTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "bms editer.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못했습니다.");
    }

    [Fact]
    public void 앱과_테스트의_Avalonia_패키지는_모두_같은_버전이다()
    {
        var root = RepoRoot();
        var versions = new[] { "bms editer/bms editer.csproj", "bms editer.Tests/bms editer.Tests.csproj" }
            .SelectMany(project => XDocument.Load(Path.Combine(root, project)).Descendants("PackageReference"))
            .Select(reference => (Name: (string?)reference.Attribute("Include") ?? "", Version: (string?)reference.Attribute("Version") ?? ""))
            .Where(package => package.Name.StartsWith("Avalonia", StringComparison.Ordinal)
                && !package.Name.StartsWith("AvaloniaUI.", StringComparison.Ordinal))
            .ToList();

        Assert.True(versions.Count >= 6, $"Avalonia 패키지를 {versions.Count}개만 찾았습니다.");
        var distinct = versions.Select(package => package.Version).Distinct().ToList();
        Assert.True(distinct.Count == 1, "Avalonia 버전이 갈렸습니다: " + string.Join(", ", versions.Select(p => $"{p.Name}={p.Version}")));
    }
}
