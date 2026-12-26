using System;
using System.Runtime.InteropServices;
using NVorbis;

namespace bms_editer.Services;

// 디코딩한 OGG 한 곡. 재생과 파형이 이걸 나눠 쓴다.
public sealed record OggAudioData(byte[] Pcm16, int SampleRate, int Channels, double DurationSeconds)
{
    public int BlockAlign => Math.Max(1, Channels * sizeof(short));

    public long FrameCount => BlockAlign > 0 ? Pcm16.Length / BlockAlign : 0;
}

// OGG Vorbis 를 PCM16 으로 푸는 곳.
//
// 예전에는 OggPeakLoader 와 OggAudioPlayer 가 **각각** VorbisReader 를 열어
// 곡 전체를 따로 디코딩했다. 5분짜리면 같은 일을 두 번 하느라 두 배의 시간이 걸렸고,
// 둘 다 UI 스레드에서 동기로 돌아 그동안 창이 얼어붙었다.
// 이제 한 번만 풀고 그 결과를 나눠 쓴다.
public static class OggDecoder
{
    // 미리 잡는 PCM 버퍼의 상한(압축 파일 크기의 배수). 위 Decode 의 설명 참고.
    internal const long MaxExpansionRatio = 128;

    public static OggAudioData Decode(string filePath)
    {
        // 백그라운드에서 읽는 동안 다른 프로그램이 같은 파일을 다시 쓸 수 있게 잠그지 않는다.
        var stream = new System.IO.FileStream(
            filePath,
            System.IO.FileMode.Open,
            System.IO.FileAccess.Read,
            System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);

        // VorbisReader 가 만들어지기 전에 던지면(OGG 가 아닌 파일 등) 아무도 스트림을 닫지 않아
        // 파일이 잠긴 채 남았다. 만들어진 뒤에는 reader 가 닫는다.
        VorbisReader reader;
        try
        {
            reader = new VorbisReader(stream, closeOnDispose: true);
        }
        catch
        {
            stream.Dispose();
            throw;
        }

        using var _ = reader;

        var channels = Math.Max(1, reader.Channels);
        var sampleRate = reader.SampleRate;
        var durationSeconds = reader.TotalTime.TotalSeconds;

        // TotalSamples 는 granule 값에서 오는 "예상치"다. 맞으면 재할당이 없고,
        // 어긋나면 아래에서 늘리거나 줄인다.
        //
        // 예상치는 마지막 페이지 하나에 적힌 값이라 깨진 파일에서는 터무니없이 클 수 있다. 4KB 짜리 키음의
        // granule 이 5억이면 예전에는 디코딩 전에 954MB 를 잡았다(키음은 여러 개가 동시에 풀린다).
        // Vorbis 는 PCM16 의 1/10~1/40 쯤으로 줄이므로, 미리 잡는 크기는 압축 파일의 128배를 넘기지 않는다.
        // 실제 표본이 더 나오면 아래에서 두 배씩 늘린다.
        var totalSamples = Math.Max(0L, reader.TotalSamples);
        var maxPreallocBytes = Math.Min((long)Array.MaxLength, Math.Max(4096L, stream.Length * MaxExpansionRatio));
        var capacity = totalSamples > 0 && totalSamples <= maxPreallocBytes / sizeof(short) / channels
            ? (int)(totalSamples * channels * sizeof(short))
            : (totalSamples > 0 ? (int)maxPreallocBytes : 0);

        var bytes = new byte[Math.Max(capacity, 4096)];
        var byteOffset = 0;
        var floatBuffer = new float[4096 * channels];

        int samplesRead;
        while ((samplesRead = reader.ReadSamples(floatBuffer, 0, floatBuffer.Length)) > 0)
        {
            var chunkBytes = (long)samplesRead * sizeof(short);
            var neededLong = (long)byteOffset + chunkBytes;
            if (neededLong > Array.MaxLength)
                throw new InvalidOperationException("OGG PCM 크기가 허용 범위를 넘었습니다.");

            var needed = (int)neededLong;

            // granule 값이 어긋난 파일에서 디코더가 예상보다 더 내보내는 일이 실제로 있다.
            // 예전에는 고정 크기 배열에 bytes[byteOffset++] 로 그냥 써서
            // IndexOutOfRangeException 이 났고, LoadOgg 가 삼켜 "로드 실패"로만 보였다.
            if (needed > bytes.Length)
            {
                var doubled = (long)bytes.Length * 2;
                var newLength = (int)Math.Min(Array.MaxLength, Math.Max(neededLong, doubled));
                Array.Resize(ref bytes, newLength);
            }

            // 바이트를 하나씩 끊어 쓰지 않고 short 로 바로 쓴다. waveOut 이 받는 PCM16 은
            // 리틀 엔디언이고 Windows 도 리틀 엔디언이라 결과 바이트는 예전과 같다.
            var destination = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(byteOffset, samplesRead * sizeof(short)));
            for (var i = 0; i < samplesRead; i++)
            {
                var sample = floatBuffer[i];
                var safe = float.IsFinite(sample) ? Math.Clamp(sample, -1f, 1f) : 0f;
                destination[i] = (short)(safe * short.MaxValue);
            }

            byteOffset = needed;
        }

        // 예상보다 적게 나왔으면 남는 꼬리를 잘라낸다. 안 자르면 곡 끝에 무음이 붙는다.
        if (byteOffset != bytes.Length)
            Array.Resize(ref bytes, byteOffset);

        // 길이도 실제로 받아낸 표본으로 다시 잡는다. 파형·격자·재생이 모두 이 값을 기준으로 삼는다.
        var blockAlign = channels * sizeof(short);
        if (sampleRate > 0 && blockAlign > 0)
        {
            var actualSeconds = (double)bytes.Length / blockAlign / sampleRate;
            if (actualSeconds > 0)
                durationSeconds = actualSeconds;
        }

        return new OggAudioData(bytes, sampleRate, channels, durationSeconds);
    }
}
