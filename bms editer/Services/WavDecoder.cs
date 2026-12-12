using System;
using System.IO;
using System.Runtime.InteropServices;

namespace bms_editer.Services;

public sealed record PcmAudioData(short[] Samples, int SampleRate, int Channels)
{
    public int FrameCount => Samples.Length / 2;
}

public static class WavDecoder
{
    public const int TargetSampleRate = 44100;
    public const int TargetChannels = 2;

    public static PcmAudioData? Decode(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        var ext = Path.GetExtension(filePath);
        if (string.Equals(ext, ".ogg", StringComparison.OrdinalIgnoreCase))
            return DecodeOgg(filePath);

        try
        {
            // 디코딩은 백그라운드에서 돈다. 그동안 DAW 가 같은 파일을 다시 쓰거나 지울 수 있게 잠그지 않는다.
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(stream);

            if (stream.Length < 12)
                return null;

            var riff = reader.ReadBytes(4);
            if (riff[0] != 'R' || riff[1] != 'I' || riff[2] != 'F' || riff[3] != 'F')
                return null;

            reader.ReadInt32(); // fileSize

            var wave = reader.ReadBytes(4);
            if (wave[0] != 'W' || wave[1] != 'A' || wave[2] != 'V' || wave[3] != 'E')
                return null;

            short audioFormat = 0;
            short channels = 0;
            int sampleRate = 0;
            short bitsPerSample = 0;
            byte[]? dataBytes = null;

            while (stream.Position + 8 <= stream.Length)
            {
                var chunkIdBytes = reader.ReadBytes(4);
                var chunkId = System.Text.Encoding.ASCII.GetString(chunkIdBytes);
                var chunkSize = reader.ReadUInt32();
                var remainingBytes = stream.Length - stream.Position;

                // 녹음 중에 끊긴 파일이나 스트리밍 방식으로 쓰는 도구(일부 DAW·레코더)는 data 크기를
                // 0xFFFFFFFF 같은 자리표시 값으로 남긴다. 예전에는 int 로 읽어 음수가 되면 그대로 멈춰
                // 멀쩡한 표본이 있는데도 키음이 통째로 빠졌다. data 는 파일 끝까지를 크기로 삼는다.
                if (chunkSize > remainingBytes && chunkId != "data")
                    break;

                var safeChunkSize = (int)Math.Min(Math.Min((long)chunkSize, remainingBytes), int.MaxValue);

                if (chunkId == "fmt ")
                {
                    if (safeChunkSize < 16)
                        return null;

                    audioFormat = reader.ReadInt16();
                    channels = reader.ReadInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32(); // byteRate
                    reader.ReadInt16(); // blockAlign
                    bitsPerSample = reader.ReadInt16();

                    var readBytes = 16;

                    // WAVE_FORMAT_EXTENSIBLE (0xFFFE) 처리
                    if (audioFormat == unchecked((short)0xFFFE) && safeChunkSize >= 18)
                    {
                        var extraSize = reader.ReadInt16();
                        readBytes += 2;
                        if (extraSize >= 22 && safeChunkSize >= readBytes + 22)
                        {
                            reader.ReadInt16(); // validBitsPerSample
                            reader.ReadInt32(); // channelMask
                            var subFormatTag = reader.ReadInt16(); // 첫 2바이트가 GUID 포맷 (1 = PCM, 3 = Float)
                            stream.Seek(14, SeekOrigin.Current); // 나머지 14바이트 GUID
                            readBytes += 22;
                            audioFormat = subFormatTag;
                        }
                    }

                    var remaining = safeChunkSize - readBytes;
                    if (remaining > 0)
                        stream.Seek(remaining, SeekOrigin.Current);

                    if (dataBytes is not null)
                        break;
                }
                else if (chunkId == "data")
                {
                    dataBytes = reader.ReadBytes(safeChunkSize);
                    if (sampleRate > 0 && channels > 0)
                        break;
                }
                else
                {
                    stream.Seek(safeChunkSize, SeekOrigin.Current);
                }

                // RIFF 청크 2바이트 워드 패딩 처리
                if ((chunkSize & 1) != 0 && stream.Position < stream.Length)
                {
                    stream.Position++;
                }
            }

            if (dataBytes is null || channels <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
                return null;

            // PCM(1) 또는 IEEE Float(3) 지원
            if (audioFormat != 1 && audioFormat != 3)
                return null;

            // 키음 대부분은 이미 44.1kHz 16비트다. 이때는 float 로 풀었다가 다시 short 로 줄이지 않고
            // 그대로 옮긴다. 중간 float 배열(원본의 두 배 크기)과 표본마다의 나눗셈·곱셈이 사라지고,
            // 왕복 변환에서 생기던 1 LSB 손실(32767 → 32766)도 없어진다.
            if (audioFormat == 1 && bitsPerSample == 16 && sampleRate == TargetSampleRate && channels is 1 or 2)
            {
                var direct = CopyPcm16(dataBytes, channels);
                return direct.Length == 0 ? null : new PcmAudioData(direct, TargetSampleRate, TargetChannels);
            }

            var sourceFrames = ExtractFrames(dataBytes, audioFormat, channels, bitsPerSample);
            if (sourceFrames is null || sourceFrames.Length == 0)
                return null;

            var resampled = ResampleToStereo44100(sourceFrames, channels, sampleRate);

            // 너무 길거나(60분 초과) 변환 결과가 비면 "풀었지만 소리 없음" 대신 실패로 알린다.
            // 그래야 부르는 쪽이 PlaySound 대체 재생으로 넘어가거나 누락으로 표시할 수 있다.
            return resampled.Length == 0 ? null : new PcmAudioData(resampled, TargetSampleRate, TargetChannels);
        }
        catch
        {
            return null;
        }
    }

    // 44.1kHz 16비트 PCM 을 스테레오 short 배열로 바로 옮긴다. 모노는 좌우에 같은 값을 넣는다.
    internal static short[] CopyPcm16(byte[] data, int channels)
    {
        var frames = data.Length / (sizeof(short) * channels);
        if (frames <= 0)
            return Array.Empty<short>();

        var source = MemoryMarshal.Cast<byte, short>(data.AsSpan(0, frames * channels * sizeof(short)));
        var output = new short[frames * TargetChannels];

        if (channels == 2)
        {
            source.CopyTo(output);
            return output;
        }

        for (var i = 0; i < frames; i++)
        {
            var sample = source[i];
            output[i * 2] = sample;
            output[i * 2 + 1] = sample;
        }

        return output;
    }

    private static PcmAudioData? DecodeOgg(string filePath)
    {
        try
        {
            return FromOggPcm(OggDecoder.Decode(filePath));
        }
        catch
        {
            return null;
        }
    }

    // OGG 를 푼 16비트 PCM 을 믹서 형식(44.1kHz 스테레오 short)으로 맞춘다.
    //
    // OGG 키음도 대부분 이미 44.1kHz 다. WAV 와 같은 빠른 길(CopyPcm16)로 그대로 옮긴다.
    // 예전에는 늘 short → float(원본 두 배 크기 배열) → 재표본화 → short 를 돌아서, 수천 개 키음을 미리 읽는
    // 큰 차트에서 디코딩 뒤 변환이 눈에 띄게 걸렸고 왕복 변환 때문에 표본마다 최대 1 LSB 씩 작아졌다.
    internal static PcmAudioData? FromOggPcm(OggAudioData data)
    {
        if (data.Pcm16.Length == 0 || data.SampleRate <= 0 || data.Channels <= 0)
            return null;

        if (data.SampleRate == TargetSampleRate && data.Channels is 1 or 2)
        {
            var direct = CopyPcm16(data.Pcm16, data.Channels);
            return direct.Length == 0 ? null : new PcmAudioData(direct, TargetSampleRate, TargetChannels);
        }

        var sampleCount = data.Pcm16.Length / sizeof(short);
        var shorts = MemoryMarshal.Cast<byte, short>(data.Pcm16.AsSpan(0, sampleCount * sizeof(short)));

        var frameCount = sampleCount / data.Channels;
        var sourceFrames = new float[frameCount * data.Channels];
        for (var i = 0; i < sourceFrames.Length; i++)
        {
            sourceFrames[i] = shorts[i] / 32768f;
        }

        var resampled = ResampleToStereo44100(sourceFrames, data.Channels, data.SampleRate);
        return resampled.Length == 0 ? null : new PcmAudioData(resampled, TargetSampleRate, TargetChannels);
    }

    private static float[]? ExtractFrames(byte[] data, short format, short channels, short bitsPerSample)
    {
        var bytesPerSample = bitsPerSample / 8;
        if (bytesPerSample <= 0) return null;

        var totalSamples = data.Length / bytesPerSample;
        var frames = totalSamples / channels;
        var result = new float[frames * channels];

        if (format == 1) // PCM
        {
            if (bitsPerSample == 8)
            {
                for (var i = 0; i < result.Length; i++)
                    result[i] = (data[i] - 128) / 128f;
            }
            else if (bitsPerSample == 16)
            {
                var shorts = MemoryMarshal.Cast<byte, short>(data.AsSpan(0, result.Length * sizeof(short)));
                for (var i = 0; i < result.Length; i++)
                    result[i] = shorts[i] / 32768f;
            }
            else if (bitsPerSample == 24)
            {
                for (var i = 0; i < result.Length; i++)
                {
                    var offset = i * 3;
                    var sample24 = (data[offset] << 8) | (data[offset + 1] << 16) | (data[offset + 2] << 24);
                    result[i] = sample24 / 2147483648f;
                }
            }
            else if (bitsPerSample == 32)
            {
                for (var i = 0; i < result.Length; i++)
                {
                    var offset = i * 4;
                    var s = BitConverter.ToInt32(data, offset);
                    result[i] = s / 2147483648f;
                }
            }
            else
            {
                return null;
            }
        }
        else if (format == 3) // IEEE Float
        {
            if (bitsPerSample == 32)
            {
                for (var i = 0; i < result.Length; i++)
                    result[i] = BitConverter.ToSingle(data, i * 4);
            }
            else
            {
                return null;
            }
        }

        return result;
    }

    internal const int MinSourceSampleRate = 1000;

    private static short[] ResampleToStereo44100(float[] source, int sourceChannels, int sourceSampleRate)
    {
        var sourceFrames = source.Length / sourceChannels;
        if (sourceFrames == 0) return Array.Empty<short>();

        // 샘플레이트가 터무니없이 작은 깨진 헤더(7Hz 등)는 44.1kHz 로 늘리며 원본의 수천 배를 할당했다
        // (8KB 파일 하나에 98MB, 60분 상한까지 가면 600MB 남짓). 실제 키음은 8kHz 아래로 내려가지 않으므로
        // 1kHz 미만은 깨진 파일로 보고 풀지 않는다. 그래도 늘어나는 비율은 최대 44.1배다.
        if (sourceSampleRate < MinSourceSampleRate) return Array.Empty<short>();

        long targetFramesLong;
        if (sourceSampleRate == TargetSampleRate)
        {
            targetFramesLong = sourceFrames;
        }
        else
        {
            targetFramesLong = (long)Math.Round((double)sourceFrames * TargetSampleRate / sourceSampleRate);
        }

        // 비정상 헤더로 인한 거대/오버플로우 할당 방지 (약 60분 스테레오 44.1kHz 상한)
        const int maxTargetFrames = TargetSampleRate * 60 * 60;
        if (targetFramesLong <= 0 || targetFramesLong > maxTargetFrames)
            return Array.Empty<short>();

        var targetFrames = (int)targetFramesLong;

        var output = new short[targetFrames * TargetChannels];

        for (var i = 0; i < targetFrames; i++)
        {
            float l;
            float r;

            if (sourceSampleRate == TargetSampleRate)
            {
                if (sourceChannels == 1)
                {
                    l = r = source[i];
                }
                else
                {
                    l = source[i * sourceChannels];
                    r = source[i * sourceChannels + 1];
                }
            }
            else
            {
                var srcPos = (double)i * sourceSampleRate / TargetSampleRate;
                var idx0 = (int)Math.Floor(srcPos);
                var idx1 = Math.Min(idx0 + 1, sourceFrames - 1);
                var frac = (float)(srcPos - idx0);

                if (sourceChannels == 1)
                {
                    var s0 = source[idx0];
                    var s1 = source[idx1];
                    l = r = s0 + (s1 - s0) * frac;
                }
                else
                {
                    var l0 = source[idx0 * sourceChannels];
                    var l1 = source[idx1 * sourceChannels];
                    var r0 = source[idx0 * sourceChannels + 1];
                    var r1 = source[idx1 * sourceChannels + 1];

                    l = l0 + (l1 - l0) * frac;
                    r = r0 + (r1 - r0) * frac;
                }
            }

            var safeL = float.IsFinite(l) ? Math.Clamp(l, -1f, 1f) : 0f;
            var safeR = float.IsFinite(r) ? Math.Clamp(r, -1f, 1f) : 0f;
            output[i * 2] = (short)(safeL * short.MaxValue);
            output[i * 2 + 1] = (short)(safeR * short.MaxValue);
        }

        return output;
    }
}
