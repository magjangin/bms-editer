using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

public sealed class KeySoundPlayerTests
{
    private static string CreateSyntheticWavFile(int sampleRate, short channels, short bitsPerSample, short format, int frameCount)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_sound_{Guid.NewGuid():N}.wav");
        using var stream = File.Create(tempFile);
        using var writer = new BinaryWriter(stream);

        var bytesPerSample = bitsPerSample / 8;
        var blockAlign = (short)(channels * bytesPerSample);
        var byteRate = sampleRate * blockAlign;
        var dataSize = frameCount * blockAlign;

        // RIFF header
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));

        // fmt chunk
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16); // chunk size
        writer.Write(format);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write(bitsPerSample);

        // data chunk
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);

        for (var i = 0; i < frameCount; i++)
        {
            var value = (float)Math.Sin(2 * Math.PI * 440.0 * i / sampleRate);
            for (var c = 0; c < channels; c++)
            {
                if (bitsPerSample == 16)
                {
                    writer.Write((short)(value * 32767));
                }
                else if (bitsPerSample == 8)
                {
                    writer.Write((byte)((value * 127) + 128));
                }
                else if (bitsPerSample == 24)
                {
                    var s24 = (int)(value * 8388607);
                    writer.Write((byte)(s24 & 0xFF));
                    writer.Write((byte)((s24 >> 8) & 0xFF));
                    writer.Write((byte)((s24 >> 16) & 0xFF));
                }
                else if (bitsPerSample == 32 && format == 3)
                {
                    writer.Write(value);
                }
            }
        }

        return tempFile;
    }

    [Fact]
    public void WavDecoder_16비트_스테레오_WAV_디코딩이_정상_동작한다()
    {
        var path = CreateSyntheticWavFile(44100, 2, 16, 1, 4410);
        try
        {
            var pcm = WavDecoder.Decode(path);
            Assert.NotNull(pcm);
            Assert.Equal(44100, pcm.SampleRate);
            Assert.Equal(2, pcm.Channels);
            Assert.Equal(4410, pcm.FrameCount);
            Assert.Equal(8820, pcm.Samples.Length);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void WavDecoder_모노_음원을_44100Hz_스테레오로_확장_변환한다()
    {
        var path = CreateSyntheticWavFile(22050, 1, 16, 1, 2205); // 0.1초
        try
        {
            var pcm = WavDecoder.Decode(path);
            Assert.NotNull(pcm);
            Assert.Equal(44100, pcm.SampleRate);
            Assert.Equal(2, pcm.Channels);
            // 22050Hz 0.1초 -> 44100Hz 약 4410 프레임
            Assert.InRange(pcm.FrameCount, 4400, 4420);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void WavDecoder_24비트_및_Float_WAV도_정상_디코딩한다()
    {
        var path24 = CreateSyntheticWavFile(44100, 2, 24, 1, 1000);
        var pathFloat = CreateSyntheticWavFile(48000, 2, 32, 3, 4800);
        try
        {
            var pcm24 = WavDecoder.Decode(path24);
            Assert.NotNull(pcm24);
            Assert.Equal(1000, pcm24.FrameCount);

            var pcmFloat = WavDecoder.Decode(pathFloat);
            Assert.NotNull(pcmFloat);
            Assert.Equal(44100, pcmFloat.SampleRate);
            Assert.InRange(pcmFloat.FrameCount, 4400, 4420);
        }
        finally
        {
            if (File.Exists(path24)) File.Delete(path24);
            if (File.Exists(pathFloat)) File.Delete(pathFloat);
        }
    }

    [Fact]
    public void KeySoundPlayer_사전_로드_및_다중_재생이_예외_없이_동작한다()
    {
        using var player = new KeySoundPlayer();
        var path1 = CreateSyntheticWavFile(44100, 2, 16, 1, 1000);
        var path2 = CreateSyntheticWavFile(44100, 2, 16, 1, 1000);

        try
        {
            player.Preload(path1);
            player.Preload(path2);

            // 화음 동시 발음 시뮬레이션
            player.Play(path1);
            player.Play(path2);

            player.StopAll();
        }
        finally
        {
            if (File.Exists(path1)) File.Delete(path1);
            if (File.Exists(path2)) File.Delete(path2);
        }
    }

    [Fact]
    public void KeySoundPlayer_동시_발음이_상한을_넘지_않는다()
    {
        using var player = new KeySoundPlayer();
        // 10초짜리 긴 소리: 믹서가 도는 동안 끝나지 않는다.
        var path = CreateSyntheticWavFile(44100, 2, 16, 1, 441000);

        try
        {
            player.Preload(path);
            for (var i = 0; i < KeySoundPlayer.MaxVoices * 3; i++)
                player.ScheduleIfDecoded(path, 5.0);

            Assert.InRange(player.ActiveVoiceCount, 1, KeySoundPlayer.MaxVoices);
            player.StopAll();
            Assert.Equal(0, player.ActiveVoiceCount);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void KeySoundPlayer_ClearCache_비우기가_정상_동작한다()
    {
        using var player = new KeySoundPlayer();
        var path = CreateSyntheticWavFile(44100, 2, 16, 1, 500);

        try
        {
            player.Preload(path);
            player.ClearCache();
            // 캐시를 비운 뒤 다시 재생해도 예외 없이 정상 동작
            player.Play(path);
            player.StopAll();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static byte[] Pcm16Bytes(params short[] samples)
    {
        var bytes = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    [Fact]
    public void OGG_44100_키음은_표본을_손실_없이_그대로_옮기고_모노는_좌우에_복사한다()
    {
        var stereo = WavDecoder.FromOggPcm(new OggAudioData(Pcm16Bytes(32767, -32768, 1, -1), 44100, 2, 0));
        Assert.NotNull(stereo);
        Assert.Equal(new short[] { 32767, -32768, 1, -1 }, stereo!.Samples);

        var mono = WavDecoder.FromOggPcm(new OggAudioData(Pcm16Bytes(1000, -2000), 44100, 1, 0));
        Assert.NotNull(mono);
        Assert.Equal(new short[] { 1000, 1000, -2000, -2000 }, mono!.Samples);
    }

    [Fact]
    public void OGG_다른_표본율은_예전처럼_44100_스테레오로_바꾸고_빈_자료는_실패로_알린다()
    {
        var half = WavDecoder.FromOggPcm(new OggAudioData(Pcm16Bytes(0, 0, 16384, 16384), 22050, 2, 0));
        Assert.NotNull(half);
        Assert.Equal(44100, half!.SampleRate);
        Assert.Equal(4, half.FrameCount);

        Assert.Null(WavDecoder.FromOggPcm(new OggAudioData(Array.Empty<byte>(), 44100, 2, 0)));
        Assert.Null(WavDecoder.FromOggPcm(new OggAudioData(Pcm16Bytes(1, 2), 0, 2, 0)));
    }

    // 재생 중 장치가 끊겼다 다시 열리면 장치 시계가 0 부터 다시 센다. (v0.2.51)
    [Theory]
    [InlineData(4_000_000, 0, 1, 2, true)]   // 옛 시계로 예약하고 아직 안 울린 소리는 버린다
    [InlineData(4_000_000, 0, 2, 2, false)]  // 지금 시계로 예약한 소리
    [InlineData(4_000_000, 500, 1, 2, false)] // 이미 울리던 소리는 이어서 낸다
    [InlineData(-1, 0, 1, 2, false)]         // 자리를 정하지 않은 소리(미리듣기)는 시계와 무관하다
    public void 닫힌_장치의_시계로_예약한_소리만_버린다(long startFrame, int position, int voiceClock, int currentClock, bool expected)
    {
        Assert.Equal(expected, KeySoundPlayer.IsScheduledOnOldClock(startFrame, position, voiceClock, currentClock));
    }
}
