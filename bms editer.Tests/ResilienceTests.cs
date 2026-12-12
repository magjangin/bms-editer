using System;
using System.IO;
using bms_editer.Services;
using bms_editer.Services.Holds;
using Xunit;

namespace bms_editer.Tests;

// 실행 환경이 평소와 달라도(폴더 경로가 비었거나, 쓸 수 없거나, 파일이 망가졌어도)
// 앱이 엉뚱한 곳에 쓰거나 멈추지 않는지 못 박는 테스트. (docs/handover/update-resilience.md)
public sealed class ResilienceTests : IDisposable
{
    private readonly string _directory;

    public ResilienceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "bms-editer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch
        {
            // 임시 폴더라 남아도 해가 없다.
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative\\folder")]
    public void 앱_데이터_기준_폴더가_비었거나_상대_경로면_대체_폴더_아래를_쓴다(string? localAppData)
    {
        var root = AppDataPaths.ResolveRoot(localAppData, _directory);

        Assert.True(Path.IsPathFullyQualified(root));
        Assert.Equal(Path.Combine(_directory, AppDataPaths.FolderName), root);
    }

    [Fact]
    public void 앱_데이터_기준_폴더가_멀쩡하면_그_아래를_쓰고_예전_폴더는_한_번_옮긴다()
    {
        var legacy = Path.Combine(_directory, AppDataPaths.LegacyFolderName);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "keep.txt"), "x");

        var root = AppDataPaths.ResolveRoot(_directory, fallbackBase: null);

        Assert.Equal(Path.Combine(_directory, AppDataPaths.FolderName), root);
        Assert.True(File.Exists(Path.Combine(root, "keep.txt")));
        Assert.False(Directory.Exists(legacy));
    }

    [Fact]
    public void 기준_폴더도_대체_폴더도_없으면_실행_폴더_아래를_쓴다()
    {
        var root = AppDataPaths.ResolveRoot("", "");

        Assert.True(Path.IsPathFullyQualified(root));
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, AppDataPaths.FolderName), root);
    }

    [Fact]
    public void 아주_긴_예외도_오류_기록_한_건은_상한_안에서_쓰고_앞부분을_남긴다()
    {
        var logs = Path.Combine(_directory, "logs");
        var huge = new string('가', ErrorLog.MaxExceptionChars * 3);
        var exception = new InvalidOperationException("머리말 " + huge);

        var path = ErrorLog.Write(logs, exception, "긴 예외");

        Assert.NotNull(path);
        var text = File.ReadAllText(path!);
        Assert.Contains("머리말", text);
        Assert.Contains("생략했습니다", text);
        Assert.True(text.Length < ErrorLog.MaxExceptionChars + 4096, $"기록이 {text.Length}자입니다.");
    }

    [Fact]
    public void 프로파일_덮어쓰기_폴더를_못_읽어도_내장_프로파일로_켜지고_이유를_남긴다()
    {
        // 대상이 사라진 정션: Directory.Exists 는 true 인데 열거는 던진다(끊긴 네트워크 드라이브와 같은 모양).
        var target = Path.Combine(_directory, "target");
        var link = Path.Combine(_directory, "profiles");
        Directory.CreateDirectory(target);
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "cmd.exe",
            ArgumentList = { "/c", "mklink", "/J", link, target },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!)
        {
            mklink.WaitForExit();
            Assert.Equal(0, mklink.ExitCode);
        }

        Directory.Delete(target);
        Assert.True(Directory.Exists(link));

        var catalog = GameProfileCatalog.Load(link);

        Assert.Equal(GameProfileCatalog.Load(null).Profiles.Count, catalog.Profiles.Count);
        Assert.Contains(catalog.LoadErrors, error => error.StartsWith(link, StringComparison.OrdinalIgnoreCase));
    }
}
