using System;
using System.Runtime.InteropServices;
using System.Threading;
using static bms_editer.Services.WinMmNative;

namespace bms_editer.Services;

public sealed unsafe partial class KeySoundPlayer
{
    private void StartAudioWorker()
    {
        _playbackThread = new Thread(AudioLoop)
        {
            IsBackground = true,
            Name = "KeySoundPlayer_Mixer",

            // UI 가 바쁠 때 믹서까지 밀리면 버퍼가 비어 소리가 끊긴다.
            Priority = ThreadPriority.AboveNormal,
        };
        _playbackThread.Start();
    }

    private void AudioLoop()
    {
        var mixBuffer = new int[BufferFrames * Channels];
        var currentBufferIndex = 0;

        // 시작할 때는 낼 소리가 없으니 장치를 열지 않고 기다린다.
        var silentBuffersCount = IdleBuffersBeforeClose;
        long? openFailingSince = null;

        // 앞서 나간 버퍼는 다 합쳐 120ms 다. 1초 동안 하나도 안 끝나면 장치가 멈춘 것이다.
        var bufferStall = new StallDetector(thresholdMilliseconds: 1000);

        while (!_isDisposed)
        {
            bool hasVoices;
            lock (_lock)
            {
                hasVoices = _activeVoices.Count > 0;
            }

            if (!hasVoices && !_holdDeviceOpen && silentBuffersCount >= IdleBuffersBeforeClose)
            {
                CloseWaveOut();
                _wakeEvent.WaitOne(500);
                continue;
            }

            if (!EnsureWaveOutOpen())
            {
                // 장치가 없는 동안 낸 소리를 쌓아 두면, 헤드셋을 다시 꽂는 순간 한꺼번에 터진다.
                // 장치를 바꾸는 짧은 틈은 기다려 주고, 그보다 길면 이미 늦은 소리라 버린다.
                openFailingSince ??= System.Diagnostics.Stopwatch.GetTimestamp();
                if (System.Diagnostics.Stopwatch.GetElapsedTime(openFailingSince.Value) > DeviceOpenGrace)
                {
                    lock (_lock)
                        _activeVoices.Clear();
                }

                Thread.Sleep(30);
                continue;
            }

            openFailingSince = null;

            var hdr = (WaveHeader*)_headerPtrs[currentBufferIndex];

            // 현재 버퍼가 재생 완료될 때까지 대기. 드라이버가 다른 스레드에서 고치는 값이다.
            var flags = Volatile.Read(ref hdr->Flags);
            if ((flags & WHDR_DONE) == 0 && (flags & WHDR_PREPARED) != 0)
            {
                // 장치가 오류 없이 멈추면(절전 복귀·헤드셋 분리·드라이버 재시작) 완료 신호가 영영 오지 않는다.
                // 예전에는 끝없이 기다려서 앱을 다시 켤 때까지 키음이 나지 않았다. 이미 늦은 소리는 버리고 장치를 다시 연다.
                if (bufferStall.Update(_framesWritten, Environment.TickCount64))
                {
                    bufferStall.Reset();
                    lock (_lock)
                        _activeVoices.Clear();

                    CloseWaveOut();
                    continue;
                }

                Thread.Sleep(3);
                continue;
            }

            Array.Clear(mixBuffer);
            var mixedAny = false;

            var bufferStartFrame = _framesWritten;

            lock (_lock)
            {
                for (var v = _activeVoices.Count - 1; v >= 0; v--)
                {
                    var voice = _activeVoices[v];

                    if (IsScheduledOnOldClock(voice.StartFrame, voice.Position, voice.ClockId, _clockId))
                    {
                        _activeVoices.RemoveAt(v);
                        continue;
                    }

                    // 예약된 자리가 이 버퍼보다 뒤면 다음 버퍼에서 다시 본다. 이미 지났으면 맨 앞에 넣는다.
                    var startOffset = Math.Max(0, voice.StartFrame - bufferStartFrame);
                    if (startOffset >= BufferFrames)
                        continue;

                    var writeOffset = (int)startOffset * Channels;
                    var source = voice.Samples;
                    var position = voice.Position;
                    var samplesToCopy = Math.Min(source.Length - position, mixBuffer.Length - writeOffset);

                    if (samplesToCopy > 0)
                        MixVoice(mixBuffer.AsSpan(writeOffset, samplesToCopy), source.AsSpan(position, samplesToCopy), _volume);

                    mixedAny |= samplesToCopy > 0;
                    voice.Position = position + samplesToCopy;

                    if (voice.Position >= source.Length)
                        _activeVoices.RemoveAt(v);
                }

                hasVoices = _activeVoices.Count > 0;
            }

            // 이번 버퍼에 소리를 넣었으면 그 소리가 다 나갈 때까지는 조용한 게 아니다.
            // hasVoices 만 보면 40ms 보다 짧은 소리는 넣자마자 장치가 닫혀 아예 안 들린다.
            silentBuffersCount = hasVoices || mixedAny ? 0 : silentBuffersCount + 1;

            // 네이티브 버퍼에 바로 쓴다. 합산을 다 끝낸 뒤에 한 번만 제한해야 겹치는 순서와 무관한 결과가 나온다.
            var output = new Span<short>((void*)_buffers[currentBufferIndex], mixBuffer.Length);
            if (mixedAny && !AudioOutput.Muted)
            {
                for (var i = 0; i < mixBuffer.Length; i++)
                    output[i] = SoftLimit(mixBuffer[i]);
            }
            else
            {
                output.Clear();
            }

            // waveOutWrite
            if ((hdr->Flags & WHDR_PREPARED) != 0)
            {
                WaveOutUnprepareHeader(_waveOut, _headerPtrs[currentBufferIndex], sizeof(WaveHeader));
            }

            hdr->Data = _buffers[currentBufferIndex];
            hdr->BufferLength = BufferFrames * BlockAlign;
            hdr->BytesRecorded = 0;
            hdr->Flags = 0;

            if (WaveOutPrepareHeader(_waveOut, _headerPtrs[currentBufferIndex], sizeof(WaveHeader)) != 0 ||
                WaveOutWrite(_waveOut, _headerPtrs[currentBufferIndex], sizeof(WaveHeader)) != 0)
            {
                // 오디오 장치 분리/오류 등으로 제출이 실패하면 헤더가 WHDR_DONE 에 영영 도달하지 못하므로
                // 장치를 닫아 다음 루프에서 재오픈 복구할 수 있게 한다.
                CloseWaveOut();
                Thread.Sleep(30);
                continue;
            }

            _framesWritten += BufferFrames;
            currentBufferIndex = (currentBufferIndex + 1) % BufferCount;
        }

        CloseWaveOut();
    }

    // 닫힌 장치의 시계로 예약했는데 아직 울리지 않은 소리인지.
    //
    // 재생 중 장치가 끊겼다 다시 열리면 장치 시계가 0 부터 다시 센다. 재생 90초 지점에서 예약한 소리는
    // 새 시계로 90초 뒤가 되어, 예전에는 재생을 멈춘 뒤에 엉뚱하게 울리거나 그때까지 목소리 자리를 차지했다.
    // 이미 울리던 소리는 자리와 무관하게 이어서 내므로 남긴다.
    internal static bool IsScheduledOnOldClock(long startFrame, int position, int voiceClockId, int currentClockId) =>
        startFrame >= 0 && position == 0 && voiceClockId != currentClockId;

    // 목소리 하나를 합산 버퍼에 더한다. 믹서 잠금(_lock) 안에서 버퍼마다 최대 MaxVoices 번 돈다.
    //
    // 음량 100%(기본값)일 때는 float 곱셈·변환 없이 정수로만 더한다. (int)(s * 1f) == s 라 결과는 같고,
    // 잠금을 쥐는 시간이 줄어 UI 스레드의 Play/ScheduleIfDecoded 가 덜 기다린다.
    // 음량 0 이면 더할 것이 없다(목소리 위치는 호출부가 그대로 진행시킨다).
    public static void MixVoice(Span<int> mix, ReadOnlySpan<short> source, float volume)
    {
        var count = Math.Min(mix.Length, source.Length);
        if (count <= 0 || !float.IsFinite(volume) || volume <= 0f)
            return;

        if (volume == 1f)
        {
            for (var i = 0; i < count; i++)
                mix[i] += source[i];
            return;
        }

        for (var i = 0; i < count; i++)
            mix[i] += (int)(source[i] * volume);
    }

    // 이 크기를 넘는 합산 값만 부드럽게 눌러 범위 안에 넣는다. (전체 범위의 약 85%)
    private const int LimiterThreshold = 27852;

    // 키음 합산 값을 16비트로 줄인다.
    //
    // 예전에는 범위를 넘는 표본을 그대로 잘라서(hard clip) 화음이 겹치면 소리가 찢어졌다. (P-11)
    // 임계값 아래는 한 표본도 건드리지 않으므로 평소 소리는 그대로다.
    public static short SoftLimit(int sample)
    {
        var magnitude = Math.Abs(sample);
        if (magnitude <= LimiterThreshold)
            return (short)sample;

        double headroom = short.MaxValue - LimiterThreshold;
        var limited = LimiterThreshold + (headroom * (1.0 - Math.Exp(-(magnitude - LimiterThreshold) / headroom)));
        var result = (short)Math.Min(short.MaxValue, Math.Round(limited));
        return sample < 0 ? (short)-result : result;
    }

    private bool EnsureWaveOutOpen()
    {
        if (_waveOut != IntPtr.Zero)
            return true;

        try
        {
            var format = new WaveFormat
            {
                FormatTag = 1,
                Channels = Channels,
                SamplesPerSec = SampleRate,
                BitsPerSample = BitsPerSample,
                BlockAlign = (short)BlockAlign,
                AvgBytesPerSec = SampleRate * BlockAlign,
                Size = 0,
            };

            lock (_deviceLock)
            {
                var res = WaveOutOpen(out _waveOut, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
                if (res != 0 || _waveOut == IntPtr.Zero)
                    return false;

                _framesWritten = 0;
            }

            for (var i = 0; i < BufferCount; i++)
            {
                var hdr = (WaveHeader*)_headerPtrs[i];
                hdr->Flags = WHDR_DONE;
            }

            return true;
        }
        catch
        {
            _waveOut = IntPtr.Zero;
            return false;
        }
    }

    private void CloseWaveOut()
    {
        lock (_deviceLock)
        {
            if (_waveOut == IntPtr.Zero)
                return;

            try
            {
                WaveOutReset(_waveOut);

                for (var i = 0; i < BufferCount; i++)
                {
                    var hdr = (WaveHeader*)_headerPtrs[i];
                    if ((hdr->Flags & WHDR_PREPARED) != 0)
                    {
                        WaveOutUnprepareHeader(_waveOut, _headerPtrs[i], sizeof(WaveHeader));
                    }
                }

                WaveOutClose(_waveOut);
            }
            catch
            {
                // 무시
            }
            finally
            {
                _waveOut = IntPtr.Zero;
                _clockId++;
            }
        }
    }

    // 믹서 스레드가 끝나기를 기다리는 최대 시간.
    private static readonly TimeSpan MixerShutdownTimeout = TimeSpan.FromSeconds(2);

    // 믹서 스레드가 끝난 **뒤에만** 네이티브 버퍼를 풀어 준다. (알려진 문제 S-7)
    //
    // 예전에는 300ms 만 기다리고 무조건 풀었다. 그 스레드가 드라이버 호출에 붙잡혀 있다가
    // 돌아와 이미 풀린 버퍼에 쓰면 접근 위반으로 종료 순간 앱이 죽었다.
    // 끝내 안 끝나면 풀지 않고 둔다. 종료 중이라 곧 운영체제가 거둬 가고, 새는 편이 죽는 것보다 낫다.
    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        WakeMixer();

        var mixerStopped = _playbackThread is null || _playbackThread.Join(MixerShutdownTimeout);
        if (!mixerStopped)
            return;

        // 믹서는 빠져나오면서 장치를 스스로 닫는다. 여기서는 남은 게 있을 때만 닫는다.
        CloseWaveOut();

        for (var i = 0; i < BufferCount; i++)
        {
            if (_buffers[i] != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_buffers[i]);
                _buffers[i] = IntPtr.Zero;
            }

            if (_headerPtrs[i] != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_headerPtrs[i]);
                _headerPtrs[i] = IntPtr.Zero;
            }
        }

        _wakeEvent.Dispose();
        _cache.Clear();
    }
}
