using System.Diagnostics;
using System.Reflection;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 버전은 csproj <Version> 한 줄에서만 정한다. 어셈블리·파일·표시 버전이 따로 놀면
// 오류 기록(ErrorLog)의 "앱 버전"과 탐색기 속성의 버전이 어긋나 신고된 문제를 재현할 수 없다.
public sealed class VersionConsistencyTests
{
    [Fact]
    public void 어셈블리_파일_표시_버전이_한_값에서_나온다()
    {
        var assembly = typeof(ErrorLog).Assembly;
        var version = assembly.GetName().Version!;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        var file = FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion;

        Assert.Equal(0, version.Revision);
        Assert.Equal(version.ToString(3), informational);
        Assert.Equal(version.ToString(4), file);
    }
}
