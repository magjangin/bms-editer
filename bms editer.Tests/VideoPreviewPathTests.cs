using System;
using System.IO;
using bms_editer.Views.Controls;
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
}
