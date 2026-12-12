using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace bms_editer.Tests;

// 인수인계 문서(AGENTS.md 라우팅 표, docs/handover, docs/architecture …)는 서로를 상대 경로로 잇는다.
// 파일을 옮기거나 이름을 바꾸면 링크가 조용히 깨지고, 다음 작업자는 "그런 문서가 없다"며 같은 조사를 되풀이한다.
// 저장소 안 모든 .md 의 상대 링크가 실제 파일·폴더를 가리키는지 CI 에서 확인한다.
public sealed class DocumentationLinkTests
{
    private static readonly string[] SkippedDirectories = { ".git", "bin", "obj", "publish", "TestResults", ".vs" };

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "bms editer.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못했습니다.");
    }

    private static IEnumerable<string> MarkdownFiles(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.md"))
            yield return file;

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (SkippedDirectories.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase))
                continue;

            foreach (var file in MarkdownFiles(child))
                yield return file;
        }
    }

    [Fact]
    public void 문서의_상대_링크는_모두_저장소_안의_실제_파일을_가리킨다()
    {
        var root = RepoRoot();
        var broken = new List<string>();
        var checkedLinks = 0;

        foreach (var file in MarkdownFiles(root))
        {
            // 코드 블록 안의 ](...) 는 링크가 아니다.
            var text = Regex.Replace(File.ReadAllText(file), "```.*?```", "", RegexOptions.Singleline);

            foreach (Match match in Regex.Matches(text, @"\]\(([^)\s]+)\)"))
            {
                var link = match.Groups[1].Value;
                if (link.StartsWith('#') || Regex.IsMatch(link, "^[a-zA-Z][a-zA-Z0-9+.-]*:"))
                    continue;

                var path = Uri.UnescapeDataString(link.Split('#')[0]);
                if (path.Length == 0)
                    continue;

                checkedLinks++;
                var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, path));
                if (!File.Exists(target) && !Directory.Exists(target))
                    broken.Add($"{Path.GetRelativePath(root, file)} → {link}");
            }
        }

        Assert.True(checkedLinks > 100, $"링크를 {checkedLinks}개만 찾았습니다. 문서 위치가 바뀌었는지 확인하십시오.");
        Assert.True(broken.Count == 0, "깨진 문서 링크:\n" + string.Join("\n", broken));
    }

    [Fact]
    public void AGENTS_md_라우팅_표의_문서가_모두_있다()
    {
        var root = RepoRoot();
        var agents = File.ReadAllText(Path.Combine(root, "AGENTS.md"));

        foreach (var required in new[]
        {
            "docs/handover/architecture-and-rationale.md",
            "docs/handover/update-resilience.md",
            "docs/handover/dead-ends.md",
            "docs/handover/games-bms-and-release.md",
            "docs/README.md",
        })
        {
            Assert.Contains(required, agents);
            Assert.True(File.Exists(Path.Combine(root, required)), $"{required} 가 없습니다.");
        }

        Assert.Equal("@AGENTS.md", File.ReadAllText(Path.Combine(root, "CLAUDE.md")).Trim());
    }
}
