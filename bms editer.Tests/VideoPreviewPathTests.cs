using System;
using System.IO;
using bms_editer.Views.Controls;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace bms_editer.Tests;

public sealed class VideoPreviewPathTests
{
    [Fact]
    public void 있는_폴더의_영상이면_그_폴더를_돌려준다()
    {
        var file = Path.Combine(Path.GetTempPath(), "bga.mp4");
        Assert.Equal(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar), VideoPreviewControl.TryGetVideoFolder(file));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\0name.mp4")]
    public void 잘못된_경로는_예외_대신_null(string? path)
    {
        Assert.Null(VideoPreviewControl.TryGetVideoFolder(path));
    }

    [Fact]
    public void 사라진_폴더는_null()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"gone_{Guid.NewGuid():N}", "bga.mp4");
        Assert.Null(VideoPreviewControl.TryGetVideoFolder(missing));
    }

    // GPU 가 죽으면 화면만, 렌더러·브라우저가 죽으면 엔진부터 되살린다. 나머지는 건드리지 않는다. (v0.2.53)
    [Theory]
    [InlineData(CoreWebView2ProcessFailedKind.BrowserProcessExited, nameof(VideoPreviewControl.EngineRecovery.RestartEngine))]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessExited, nameof(VideoPreviewControl.EngineRecovery.RestartEngine))]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive, nameof(VideoPreviewControl.EngineRecovery.None))]
    [InlineData(CoreWebView2ProcessFailedKind.GpuProcessExited, nameof(VideoPreviewControl.EngineRecovery.ReloadVideo))]
    [InlineData(CoreWebView2ProcessFailedKind.UtilityProcessExited, nameof(VideoPreviewControl.EngineRecovery.None))]
    public void 영상_엔진_실패_종류마다_되살릴_범위를_가린다(CoreWebView2ProcessFailedKind kind, string expected)
    {
        Assert.Equal(expected, VideoPreviewControl.GetRecovery(kind).ToString());
    }
}
