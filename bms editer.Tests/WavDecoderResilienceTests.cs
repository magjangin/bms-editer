using System;
using System.IO;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// WAV 디코더의 고속 경로와 비정상 헤더 내성. (0.2.1~)
public sealed class WavDecoderResilienceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"wavdec_{Guid.NewGuid():N}");

    public WavDecoderResilienceTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // dataSizeField 가 null 이면 실제 크기를 적는다.
    private string WriteWav(int sampleRate, short channels, short[] samples, uint? dataSizeField = null, uint? riffSizeField = null)
    {
        var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.wav");
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        var dataSize = (uint)(samples.Length * sizeof(short));
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(riffSizeField ?? 36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * sizeof(short));
        writer.Write((short)(channels * sizeof(short)));
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSizeField ?? dataSize);
        foreach (var sample in samples)
            writer.Write(sample);

        return path;
    }

    [Fact]
    public void 표준_44100Hz_16비트_스테레오는_표본을_손실_없이_그대로_옮긴다()
    {
        var samples = new short[] { short.MaxValue, short.MinValue, 1, -1, 12345, -12345, 0, 7 };
        var pcm = WavDecoder.Decode(WriteWav(44100, 2, samples));

        Assert.NotNull(pcm);
        Assert.Equal(samples, pcm!.Samples);
    }

    [Fact]
    public void 표준_44100Hz_16비트_모노는_좌우에_같은_표본을_넣는다()
    {
        var samples = new short[] { short.MaxValue, -3, 0, short.MinValue };
        var pcm = WavDecoder.Decode(WriteWav(44100, 1, samples));

        Assert.NotNull(pcm);
        Assert.Equal(new short[] { short.MaxValue, short.MaxValue, -3, -3, 0, 0, short.MinValue, short.MinValue }, pcm!.Samples);
    }

    [Fact]
    public void 홀수_바이트로_잘린_data_청크는_온전한_프레임까지만_쓴다()
    {
        var path = WriteWav(44100, 2, new short[] { 10, 20, 30, 40 });
        using (var stream = new FileStream(path, FileMode.Open))
            stream.SetLength(stream.Length - 3);

        var pcm = WavDecoder.Decode(path);

        Assert.NotNull(pcm);
        Assert.Equal(new short[] { 10, 20 }, pcm!.Samples);
    }

    [Theory]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0x80000000u)]
    [InlineData(0x7FFFFFF0u)]
    public void 스트리밍_자리표시_data_크기도_파일_끝까지_읽는다(uint placeholder)
    {
        var samples = new short[] { 100, -100, 200, -200 };
        var pcm = WavDecoder.Decode(WriteWav(44100, 2, samples, dataSizeField: placeholder, riffSizeField: 0xFFFFFFFFu));

        Assert.NotNull(pcm);
        Assert.Equal(samples, pcm!.Samples);
    }

    [Fact]
    public void 표본이_하나도_없는_WAV는_실패로_알린다()
    {
        Assert.Null(WavDecoder.Decode(WriteWav(44100, 2, Array.Empty<short>())));
        Assert.Null(WavDecoder.Decode(WriteWav(22050, 1, Array.Empty<short>())));
    }
}
