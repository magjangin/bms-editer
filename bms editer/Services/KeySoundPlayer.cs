using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using static bms_editer.Services.WinMmNative;

namespace bms_editer.Services;

// 키음(WAV/OGG) 다중 믹싱 재생기.
//
// 1. PCM 사전 디코딩 및 메모리 캐싱으로 디스크 I/O 없이 즉시 발음.
// 2. 여러 키음(화음 또는 빠른 연속타)이 동시에 들어와도 앞 소리가 잘리지 않고
//    합산되어 함께 울리는 폴리포닉(다중 채널) 믹싱 지원.
public sealed unsafe partial class KeySoundPlayer : IDisposable
{
    private sealed class Voice
    {
        public short[] Samples { get; }
        public int Position { get; set; }

        // 장치에 써 넣은 프레임 기준으로 소리가 시작될 자리. 음수면 다음 버퍼에 바로 넣는다.
        public long StartFrame { get; }

        // StartFrame 을 잰 장치 시계. 장치를 다시 열면 시계가 0 부터 시작하므로 다른 시계의 자리는 뜻이 없다.
        public int ClockId { get; }

        public Voice(short[] samples, long startFrame = -1, int clockId = 0)
        {
            Samples = samples;
            Position = 0;
            StartFrame = startFrame;
            ClockId = clockId;
        }
    }

    // Lazy 로 감싸 같은 파일을 두 번 풀지 않게 한다. IsValueCreated 로 "다 풀렸는지"를 기다리지 않고 알 수 있다.
    private readonly ConcurrentDictionary<string, Lazy<PcmAudioData?>> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Voice> _activeVoices = new();
    private readonly object _lock = new();

    private const int BufferFrames = 1764; // 40ms at 44100Hz
    private const int BufferCount = 3;
    private const int SampleRate = 44100;
    private const short Channels = 2;
    private const short BitsPerSample = 16;
    private const int BlockAlign = Channels * (BitsPerSample / 8);

    // 재생 중이 아닐 때는 마지막 소리가 실제로 다 나간 뒤에 장치를 닫는다.
    //
    // 빈 버퍼 3개를 큐에 넣자마자 닫으면 마지막 소리가 아직 재생 중이라 꼬리가 최대 40ms 잘린다.
    // 네 번째 빈 버퍼를 쓸 수 있다는 것은 마지막 소리가 든 버퍼가 끝났다는 뜻이다.
    // 오래 열어 두지 않는 이유는, 무음이 큐에 차 있으면 미리듣기가 그 뒤에 붙어 120ms 늦게 나기 때문이다.
    private const int IdleBuffersBeforeClose = BufferCount + 2;

    private readonly object _deviceLock = new();

    private volatile float _volume = 1.0f;

    public double Volume
    {
        get => _volume;
        set => _volume = (float)(double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 1.0);
    }

    // 장치를 연 뒤 믹서가 써 넣은 프레임 수. 믹서 스레드만 고친다.
    private long _framesWritten;

    // 장치를 닫을 때마다 늘어난다. 예약한 소리가 지금 장치의 시계로 잰 것인지 가린다. _deviceLock 안에서만 고친다.
    private int _clockId;

    // 장치를 이 시간 넘게 열지 못하면 기다리던 소리를 버린다.
    private static readonly TimeSpan DeviceOpenGrace = TimeSpan.FromMilliseconds(500);

    private IntPtr _waveOut = IntPtr.Zero;
    private readonly IntPtr[] _buffers = new IntPtr[BufferCount];
    private readonly IntPtr[] _headerPtrs = new IntPtr[BufferCount];
    private Thread? _playbackThread;
    private readonly AutoResetEvent _wakeEvent = new(false);
    private volatile bool _isDisposed;
    private volatile bool _holdDeviceOpen;

    // 캐시를 비울 때마다 늘어난다. 앞 문서의 미리 읽기를 멈추는 표시다.
    private int _cacheGeneration;

    // StopAll 때마다 늘어난다. 디코딩을 기다리던 소리가 정지 뒤에 울리지 않게 한다.
    private int _stopGeneration;

    private static readonly ParallelOptions PreloadOptions = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2),
    };

    public KeySoundPlayer()
    {
        for (var i = 0; i < BufferCount; i++)
        {
            _buffers[i] = Marshal.AllocHGlobal(BufferFrames * BlockAlign);
            _headerPtrs[i] = Marshal.AllocHGlobal(sizeof(WaveHeader));
            var hdr = (WaveHeader*)_headerPtrs[i];
            hdr->Data = _buffers[i];
            hdr->BufferLength = BufferFrames * BlockAlign;
            hdr->BytesRecorded = 0;
            hdr->User = IntPtr.Zero;
            hdr->Flags = WHDR_DONE;
            hdr->Loops = 0;
            hdr->Next = IntPtr.Zero;
            hdr->Reserved = IntPtr.Zero;
        }

        StartAudioWorker();
    }

    // 재생하는 동안 장치를 계속 열어 둔다. 키음 지연이 구간마다 달라지지 않게 한다. (P-9)
    public bool HoldDeviceOpen
    {
        get => _holdDeviceOpen;
        set
        {
            _holdDeviceOpen = value;
            if (value)
                WakeMixer();
        }
    }

    public void ClearCache()
    {
        Interlocked.Increment(ref _cacheGeneration);
        _cache.Clear();
    }

    private Lazy<PcmAudioData?> GetCacheEntry(string filePath) =>
        _cache.GetOrAdd(
            filePath,
            static path => new Lazy<PcmAudioData?>(() => WavDecoder.Decode(path), LazyThreadSafetyMode.ExecutionAndPublication));

    // 지금 백그라운드에서 풀고 있는 파일. 같은 파일을 두 번 맡기지 않는다.
    //
    // 예전에는 안 풀린 노트를 만날 때마다 Task.Run 을 새로 냈다. 곡을 열자마자 재생하면
    // 같은 키음을 가리키는 노트가 틱마다 작업을 하나씩 더 냈고, 그 작업들은 Lazy 의 잠금에서
    // 첫 디코딩이 끝나기만 기다리며 스레드 풀을 붙잡았다. 풀이 마르면 미리 읽기까지 밀렸다.
    private readonly ConcurrentDictionary<string, byte> _decodesInFlight = new(StringComparer.OrdinalIgnoreCase);

    private void DecodeInBackground(string filePath, Lazy<PcmAudioData?> entry)
    {
        if (!_decodesInFlight.TryAdd(filePath, 0))
            return;

        Task.Run(() =>
        {
            try
            {
                _ = entry.Value;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"키음 디코딩 실패: {filePath} ({ex.Message})");
            }
            finally
            {
                _decodesInFlight.TryRemove(filePath, out _);
            }
        });
    }

    // 호출한 스레드에서 끝까지 푼다. UI 스레드에서는 PreloadAsync 를 쓴다.
    public void Preload(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        _ = GetCacheEntry(filePath).Value;
    }

    public void PreloadAsync(IEnumerable<string> filePaths)
    {
        var generation = Volatile.Read(ref _cacheGeneration);
        var paths = filePaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // 키음 수백 개를 하나씩 풀면 곡을 열고 한참 동안 디코딩이 끝나지 않는다.
        Task.Run(() => Parallel.ForEach(paths, PreloadOptions, (path, state) =>
        {
            if (_isDisposed || generation != Volatile.Read(ref _cacheGeneration))
            {
                state.Stop();
                return;
            }

            Preload(path);
        }));
    }

    // 사용자가 직접 듣는 소리(미리듣기·노트 찍기). 아직 안 풀렸으면 백그라운드에서 풀고 끝나는 대로 낸다.
    //
    // 예전에는 여기서 UI 스레드가 디코딩까지 했다. 재생 타이머가 그만큼 밀려
    // 다음 틱에 지난 노트가 한꺼번에 울렸고, 화면도 같이 멈췄다. (P-10)
    public void Play(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || _isDisposed)
            return;

        var entry = GetCacheEntry(filePath);
        if (entry.IsValueCreated)
        {
            StartVoice(filePath, entry.Value);
            return;
        }

        // 사용자가 직접 낸 소리는 드물고 하나하나가 들려야 하므로 겹쳐 맡겨도 된다.
        // (재생 중 노트처럼 틱마다 쏟아지지 않는다. 중복 제거는 ScheduleIfDecoded 쪽만 한다)
        var generation = Volatile.Read(ref _stopGeneration);
        Task.Run(() =>
        {
            var pcm = entry.Value;
            if (!_isDisposed)
                StartVoice(filePath, pcm, generation);
        });
    }

    // 재생 중인 노트의 소리를 지금부터 delaySeconds 뒤에 정확히 울리도록 예약한다.
    //
    // 믹서는 버퍼 3개(120ms)를 앞서 채워 두므로, 그냥 넣으면 대기열 뒤에 붙어 배경음보다 늦게 난다.
    // 실측으로 100~120ms 였다. 장치의 재생 위치를 기준으로 미리 자리를 잡아 대기열 지연을 없앤다.
    //
    // 아직 안 풀렸으면 이번 소리는 건너뛰고 다음을 위해 풀어 둔다.
    // 늦게 풀린 소리를 뒤늦게 내면 박자가 어긋나 차트가 틀린 것처럼 들린다.
    public void ScheduleIfDecoded(string? filePath, double delaySeconds)
    {
        if (string.IsNullOrWhiteSpace(filePath) || _isDisposed)
            return;

        var entry = GetCacheEntry(filePath);
        if (!entry.IsValueCreated)
        {
            DecodeInBackground(filePath, entry);
            return;
        }

        var pcm = entry.Value;
        if (pcm is null || pcm.Samples.Length == 0)
            return;

        var safeDelay = double.IsFinite(delaySeconds) ? Math.Clamp(delaySeconds, 0.0, 3600.0) : 0.0;
        var startFrame = GetPlayedFrames(out var clockId) is { } played
            ? played + (long)Math.Round(safeDelay * SampleRate)
            : -1;

        lock (_lock)
        {
            AddVoiceLocked(new Voice(pcm.Samples, startFrame, clockId));
        }

        WakeMixer();
    }

    // 예약만 되고 아직 울리기 시작하지 않은 소리를 지운다. 재생 위치를 옮길 때 쓴다.
    public void CancelScheduled()
    {
        lock (_lock)
        {
            _activeVoices.RemoveAll(voice => voice.StartFrame >= 0 && voice.Position == 0);
        }
    }

    // 장치가 열려 있고 재생 위치가 나아가기 시작했는지. 이때부터 앞서 예약할 수 있다.
    public bool IsClockRunning => GetPlayedFrames(out _) is > 0;

    // 장치가 지금까지 실제로 재생한 프레임. 장치가 닫혀 있거나 조회가 안 되면 null.
    private long? GetPlayedFrames(out int clockId)
    {
        lock (_deviceLock)
        {
            clockId = _clockId;
            if (_waveOut == IntPtr.Zero)
                return null;

            var time = new MmTime { Type = TIME_SAMPLES };
            if (WaveOutGetPosition(_waveOut, ref time, sizeof(MmTime)) != 0)
                return null;

            return time.Type switch
            {
                TIME_SAMPLES => time.Value,
                TIME_BYTES => time.Value / BlockAlign,
                _ => null,
            };
        }
    }

    // requiredGeneration 이 있으면 그 사이 StopAll 이 불리지 않았을 때만 낸다.
    // 확인과 추가를 같은 잠금 안에서 해야 정지 직후에 소리가 끼어들지 않는다.
    private void StartVoice(string filePath, PcmAudioData? pcm, int? requiredGeneration = null)
    {
        if (pcm is null || pcm.Samples.Length == 0)
        {
            if (requiredGeneration is null || requiredGeneration == Volatile.Read(ref _stopGeneration))
            {
                // 디코딩 실패 시 OS 기본 PlaySound 로 시도
                PlaySoundFallback(filePath);
            }

            return;
        }

        lock (_lock)
        {
            if (requiredGeneration is { } generation && generation != _stopGeneration)
                return;

            AddVoiceLocked(new Voice(pcm.Samples));
        }

        WakeMixer();
    }

    // 동시에 울릴 수 있는 소리의 상한.
    //
    // 꼬리가 긴 키음(심벌·패드)을 16분음표로 촘촘히 찍은 구간이나 빠른 스크럽에서는 소리가 끝나기 전에
    // 새 소리가 계속 쌓인다. 상한이 없으면 믹서가 40ms 버퍼 하나에 수백 개를 합산하느라 제때
    // 버퍼를 못 채워 소리가 끊기고(언더런), 그 구간 전체의 박자가 흔들렸다.
    // 가장 먼저 시작한 소리(대개 거의 다 사그라든 꼬리)부터 뺀다.
    public const int MaxVoices = 96;

    private void AddVoiceLocked(Voice voice)
    {
        if (_activeVoices.Count >= MaxVoices)
            _activeVoices.RemoveRange(0, _activeVoices.Count - MaxVoices + 1);

        _activeVoices.Add(voice);
    }

    private void WakeMixer()
    {
        try
        {
            _wakeEvent.Set();
        }
        catch (ObjectDisposedException)
        {
            // 디코딩이 끝나기 전에 앱이 닫혔다.
        }
    }

    // 파일 확인과 PlaySound 의 파일 읽기는 디스크를 건드리므로 UI 스레드에서 하지 않는다.
    private static void PlaySoundFallback(string filePath)
    {
        if (AudioOutput.Muted)
            return;

        ThreadPool.QueueUserWorkItem(static path =>
        {
            try
            {
                if (File.Exists(path))
                    PlaySound(path, IntPtr.Zero, SND_ASYNC | SND_NODEFAULT | SND_FILENAME);
            }
            catch
            {
                // 대체 재생까지 실패하면 소리 없이 넘어간다.
            }
        }, filePath, preferLocal: false);
    }

    public int ActiveVoiceCount
    {
        get
        {
            lock (_lock)
                return _activeVoices.Count;
        }
    }

    public void StopAll()
    {
        lock (_lock)
        {
            Volatile.Write(ref _stopGeneration, _stopGeneration + 1);
            _activeVoices.Clear();
        }
    }
}
