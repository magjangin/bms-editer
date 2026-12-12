using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 헤더가 깨진 WAV 하나가 키음 디코딩(백그라운드) 중에 수백 MB 를 잡으면 큰 곡에서 메모리가 바닥난다.
// v0.2.60 의 OGG(그래뉼 위치)와 같은 종류의 문제를 WAV 의 샘플레이트에서 막는다.
public sealed class CorruptWavTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-wav-" + Guid.NewGuid().ToString("N"));

    public CorruptWavTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private string Write(int sampleRate, short channels, short bits, int dataBytes)
    {
        var path = Path.Combine(_dir, $"{sampleRate}_{channels}_{bits}_{dataBytes}.wav");
        using var stream = File.Create(path);
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8);
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write(channels);
        w.Write(sampleRate);
        w.Write(sampleRate * channels * bits / 8);
        w.Write((short)(channels * bits / 8));
        w.Write(bits);
        w.Write("data"u8);
        w.Write(dataBytes);
        var random = new Random(1);
        var data = new byte[dataBytes];
        random.NextBytes(data);
        w.Write(data);
        return path;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(100)]
    public void 샘플레이트가_터무니없이_작은_WAV_는_큰_메모리를_잡지_않는다(int sampleRate)
    {
        var path = Write(sampleRate, 1, 16, 8192);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var decoded = WavDecoder.Decode(path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 16L * 1024 * 1024, $"8KB WAV 하나에 {allocated / 1024.0 / 1024:0.0}MB 를 할당했다");
        Assert.Null(decoded);
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(11025)]
    [InlineData(22050)]
    [InlineData(96000)]
    public void 흔한_샘플레이트는_그대로_푼다(int sampleRate)
    {
        var decoded = WavDecoder.Decode(Write(sampleRate, 1, 16, sampleRate / 5 * 2));

        Assert.NotNull(decoded);
        Assert.InRange(decoded.Samples.Length / 2, 44100 / 5 - 2, 44100 / 5 + 2);
    }
}
