using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    public BmsChart Chart { get; } = new();

    public string? CurrentFilePath
    {
        get => _currentFilePath;
        private set
        {
            if (_currentFilePath == value)
                return;

            _currentFilePath = value;
            OnPropertyChanged(nameof(CurrentFilePath));
            OnPropertyChanged(nameof(WindowTitle));
        }
    }

    private string? _currentFilePath;
    private readonly DispatcherTimer _playbackTimer;
    private readonly DispatcherTimer _gridSyncFlashTimer;
    private readonly DispatcherTimer _playbackRestartDebounceTimer;
    private OggAudioPlayer? _audioPlayer;
    private DateTimeOffset _playbackStartedAt;
    private double _playbackStartSeconds;
    private double _keySoundsScheduledUntil;
    private long _lastPlaybackUpdateTimestamp;
    private BmsNote[] _playbackNotes = Array.Empty<BmsNote>();
    private double[] _playbackNoteSeconds = Array.Empty<double>();
    private readonly KeySoundPlayer _keySoundPlayer = new();

    // OGG 로딩 및 재생 상태
    [ObservableProperty] private string? _oggFileName;
    [ObservableProperty] private IReadOnlyList<float>? _oggPeaks;
    [ObservableProperty] private IReadOnlyList<float>? _oggOnsets;
    [ObservableProperty] private double _oggDurationSeconds;

    public double TotalTimelineDurationSeconds
    {
        get
        {
            if (OggDurationSeconds <= 0)
                return 0.0;

            var chartMeasureDuration = Timeline.SecondsAt(MeasureCount);
            return Math.Max(OggDurationSeconds, chartMeasureDuration);
        }
    }

    partial void OnOggDurationSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(TotalTimelineDurationSeconds));
        OnPropertyChanged(nameof(PlaybackCursorRatio));
    }

    private double _bgmVolume = 1.0;
    public double BgmVolume
    {
        get => _bgmVolume;
        set
        {
            var clamped = double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 1.0;
            if (SetProperty(ref _bgmVolume, clamped))
            {
                _audioPlayer?.SetVolume(clamped);

                // 배경음 음량은 표본에 곱해 두는 값이라(OggAudioPlayer.SetVolume 참고) 재생 중이면
                // 지금 자리에서 다시 틀어야 들린다. 슬라이더를 끄는 동안 매번 다시 틀지 않게 배속처럼 미룬다.
                RestartPlaybackSoon();
            }
        }
    }

    private double _keySoundVolume = 1.0;
    public double KeySoundVolume
    {
        get => _keySoundVolume;
        set
        {
            var clamped = double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 1.0;
            if (SetProperty(ref _keySoundVolume, clamped))
            {
                _keySoundPlayer.Volume = clamped;
            }
        }
    }

    // 음원을 타임라인에서 뒤로 미는 양(ms).
    private double _audioOffsetMs;
    public double AudioOffsetMs
    {
        get => _audioOffsetMs;
        set
        {
            var safe = double.IsFinite(value) ? Math.Clamp(value, -60000.0, 60000.0) : 0.0;
            if (SetProperty(ref _audioOffsetMs, safe))
            {
                OnPropertyChanged(nameof(AudioOffsetSeconds));
                OnPropertyChanged(nameof(AudioOffsetSliderMs));
                OnPropertyChanged(nameof(PlaybackCursorRatio));
                Chart.Header.AudioOffsetMs = safe;
                MarkDirty();
                FlashGridSync();
            }
        }
    }

    public double AudioOffsetSeconds => AudioOffsetMs / 1000.0;

    // 화면의 오프셋 슬라이더 범위(ms). 실제 값(AudioOffsetMs)은 ±60초까지 받는다.
    public const double AudioOffsetSliderLimitMs = 200.0;

    // 오프셋 슬라이더가 묶이는 값. 슬라이더 범위 안으로 잘라서 보여 준다.
    //
    // 예전에는 슬라이더가 AudioOffsetMs 에 바로 묶여 있었다. 슬라이더는 범위 밖 값을 끝으로 잘라 **바인딩으로 되돌려 쓰므로**,
    // 뷰어가 내보낸 `#BMSEDITER_OFFSET 350` 차트나 느린 곡에서 자동 맞춤이 고른 250ms 가 창에 묶이는 순간 200 으로 바뀌고
    // 고친 것으로 표시됐다. 저장하면 원래 오프셋이 사라졌다. 이제 슬라이더가 잘라 되돌려 쓴 값(지금 값을 자른 것과 같다)은
    // 무시하고, 사용자가 슬라이더를 실제로 움직였을 때만 오프셋을 바꾼다.
    public double AudioOffsetSliderMs
    {
        get => Math.Clamp(AudioOffsetMs, -AudioOffsetSliderLimitMs, AudioOffsetSliderLimitMs);
        set
        {
            if (!double.IsFinite(value) || value == AudioOffsetSliderMs)
                return;

            AudioOffsetMs = value;
        }
    }

    public double PlaybackCursorRatio
    {
        get
        {
            var total = TotalTimelineDurationSeconds > 0 ? TotalTimelineDurationSeconds : OggDurationSeconds;
            return total <= 0
                ? 0.0
                : Math.Clamp((PlaybackPositionSeconds + AudioOffsetSeconds) / total, 0, 1);
        }
    }

    [RelayCommand]
    private void DetectAudioOffset()
    {
        if (TryDetectAudioOffsetMs() is { } detected)
            AudioOffsetMs = Math.Round(detected, 1);
    }

    [RelayCommand]
    private void ResetAudioOffset()
    {
        AudioOffsetMs = 0.0;
    }

    public double? TryDetectAudioOffsetMs()
    {
        var onsets = OggOnsets;
        if (onsets is null || onsets.Count == 0 || Bpm <= 0 || OggDurationSeconds <= 0)
            return null;

        var strongSeconds = new List<double>();
        for (var i = 0; i < onsets.Count; i++)
        {
            if (onsets[i] > 0.45f)
            {
                var sec = OggPeakLoader.GetBucketRatio(i, onsets.Count) * OggDurationSeconds;
                strongSeconds.Add(sec);
            }
        }

        if (strongSeconds.Count < 4)
            return null;

        var step = 240.0 / Bpm / 16.0;
        var best = 0.0;
        var bestScore = double.MaxValue;

        for (var candidate = -step / 2; candidate <= step / 2; candidate += 0.0005)
        {
            var score = 0.0;
            foreach (var sec in strongSeconds)
            {
                var position = (sec + candidate) / step;
                score += Math.Abs(position - Math.Round(position));
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best * 1000.0;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaybackCursorRatio))]
    private double _playbackPositionSeconds;
    [ObservableProperty] private bool _isPlaybackCursorVisible;
    [ObservableProperty] private bool _isGridSyncFlashVisible;
    [ObservableProperty] private bool _isPlaying;

    // 오른쪽 패널 비디오 프리뷰
    [ObservableProperty] private string? _videoFilePath;
    [ObservableProperty] private string? _videoFileName;

    // HEADER 패널
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _artist = string.Empty;
    [ObservableProperty] private string _genre = string.Empty;

    private double _bpm = 120.0;
    public double Bpm
    {
        get => _bpm;
        set
        {
            var safe = double.IsFinite(value) ? Math.Clamp(value, 1.0, 9999.0) : 120.0;
            if (SetProperty(ref _bpm, safe))
            {
                Chart.Header.Bpm = safe;
                MarkDirty();
                InvalidateTimeline();
                UpdateMeasureCountFromAudio();
                FlashGridSync();
            }
        }
    }

    // 콤보박스 인덱스(0=Single, 1=Couple, 2=Double, 3=Battle). 파일의 #PLAYER 값보다 하나 작다.
    [ObservableProperty] private int _player;
    [ObservableProperty] private int _rank = 2;
    [ObservableProperty] private string _level = string.Empty;

    // 격자 패널
    [ObservableProperty] private int _measureCount = 32;

    private int _rowHeight = 16;
    public int RowHeight
    {
        get => _rowHeight;
        set => SetProperty(ref _rowHeight, Math.Clamp(value, 1, 256));
    }

    private int _beatSplit = 16;
    public int BeatSplit
    {
        get => _beatSplit;
        set
        {
            if (SetProperty(ref _beatSplit, Math.Clamp(value, 1, 192)))
                OnPropertyChanged(nameof(GridDisplay));
        }
    }

    private int _gridMeasure = 4;
    public int GridMeasure
    {
        get => _gridMeasure;
        set
        {
            if (SetProperty(ref _gridMeasure, Math.Clamp(value, 1, 64)))
                OnPropertyChanged(nameof(GridDisplay));
        }
    }

    [ObservableProperty] private double _verticalZoom = 8.0;
    [ObservableProperty] private double _horizontalZoom = 1.50;
    [ObservableProperty] private double _waveformHorizontalZoom = 1.00;
    [ObservableProperty] private bool _followPlaybackCursor = true;
    [ObservableProperty] private bool _snapToGrid = true;
    [ObservableProperty] private bool _lockVerticalPosition;
    [ObservableProperty] private bool _isHorizontalView;
    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private bool _isCircleNoteShape;

    // 키음 팔레트 창의 보기 모드(0 목록, 1 보통, 2 큰, 3 아주 큰 아이콘)
    [ObservableProperty] private int _wavPaletteViewModeIndex = 2;

    // 재생 배속 (0.1x ~ 1.0x) 및 키음 활성화 여부
    private double _playbackSpeed = 1.0;
    public double PlaybackSpeed
    {
        get => _playbackSpeed;
        set
        {
            var safe = double.IsFinite(value) ? Math.Clamp(value, 0.1, 1.0) : 1.0;
            if (SetProperty(ref _playbackSpeed, safe))
                RestartPlaybackSoon();
        }
    }

    // 재생 중이면 잠시 뒤 지금 자리에서 다시 튼다. 배속·배경음 음량처럼 장치를 다시 열어야 반영되는 값이 쓴다.
    // 슬라이더를 끄는 동안 들어오는 값마다 장치를 닫았다 열면 딸깍거리므로 손을 멈출 때까지 미룬다.
    private void RestartPlaybackSoon()
    {
        if (!IsPlaying)
            return;

        _playbackRestartDebounceTimer.Stop();
        _playbackRestartDebounceTimer.Start();
    }

    [ObservableProperty] private bool _isKeySoundEnabled = true;

    public string KeySoundToggleText => IsKeySoundEnabled ? "🔊 키음 소리 켜짐" : "🔇 키음 소리 끄기";

    partial void OnIsKeySoundEnabledChanged(bool value) => OnPropertyChanged(nameof(KeySoundToggleText));

    public MainWindowViewModel()
    {
        // 기본 우선순위(Background)는 입력·배치가 밀려 있으면 뒤로 밀린다. 스크롤하는 동안
        // 재생 커서가 멈칫하고 키음이 뭉쳤다. 커서만 옮기면 되는 일이라 프레임마다 돌려도 가볍다.
        _playbackTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _playbackTimer.Tick += (_, _) =>
        {
            // RequestAnimationFrame 이 방금 갱신했으면 같은 프레임에 두 번 돌지 않는다.
            if (System.Diagnostics.Stopwatch.GetElapsedTime(_lastPlaybackUpdateTimestamp).TotalMilliseconds < 10)
                return;

            UpdatePlaybackPosition();
        };

        _playbackRestartDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _playbackRestartDebounceTimer.Tick += (_, _) =>
        {
            _playbackRestartDebounceTimer.Stop();
            if (IsPlaying)
                PlayFrom(PlaybackPositionSeconds);
        };

        _gridSyncFlashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _gridSyncFlashTimer.Tick += (_, _) =>
        {
            _gridSyncFlashTimer.Stop();
            IsGridSyncFlashVisible = false;
        };

        // 키음을 넣거나 뺀 것도 저장해야 할 변경이다.
        // 파일명으로 홀드를 가리는 게임이 있어서, 키음 표가 바뀌면 짝도 다시 읽는다.
        WavList.CollectionChanged += (_, _) =>
        {
            InvalidateWavTextsCache();
            MarkDirty();
            RefreshWavRoleBadges();
            RecomputeHolds();
        };
    }

    public string GridDisplay => $"{BeatSplit}/{Math.Max(1, GridMeasure)}";

    // 화면에 묶인 헤더 값이 바뀌면 문서를 고친 것이다.
    partial void OnTitleChanged(string value) => MarkDirty();
    partial void OnArtistChanged(string value) => MarkDirty();
    partial void OnGenreChanged(string value) => MarkDirty();
    partial void OnLevelChanged(string value) => MarkDirty();
    partial void OnPlayerChanged(int value) => MarkDirty();
    partial void OnRankChanged(int value) => MarkDirty();

    private void FlashGridSync()
    {
        if (OggDurationSeconds <= 0)
            return;

        IsGridSyncFlashVisible = true;
        _gridSyncFlashTimer.Stop();
        _gridSyncFlashTimer.Start();
    }

    // 마디 위치 <-> 시각 변환. 격자·노트·재생이 모두 이걸 통해 계산한다.
    //
    // BPM 변화(#xxx03/#xxx08)와 마디 길이(#xxx02)를 여기서만 다룬다.
    // 예전에는 세 곳이 각자 240/BPM 을 써서, 그런 차트는 화면과 소리가 어긋났다.
    private ChartTimeline? _timeline;

    public ChartTimeline Timeline => _timeline ??= ChartTimeline.FromChart(Chart, Bpm);

    public void InvalidateTimeline()
    {
        _timeline = null;
        _sortedNotesCache = null;
        _sortedNoteSecondsCache = null;
        if (IsPlaying)
        {
            _playbackNotes = GetSortedNotes();
            _playbackNoteSeconds = _sortedNoteSecondsCache ?? Array.Empty<double>();
        }
        OnPropertyChanged(nameof(Timeline));

        // 구간 길이(초)는 BPM·변속을 따라 바뀐다. 경계는 마디 위치라 그대로다.
        OnPropertyChanged(nameof(LoopRangeText));
    }

    // 오디오 길이가 요구하는 마디 수. 음원이 없으면 0.
    //
    // 곡 끝이 몇 번째 마디인지는 Timeline 에 묻는다. 예전에는 첫 BPM 과 4/4 만 가정해서
    // (길이 × BPM / 240), BPM 이 빨라지거나 짧은 마디(#xxx02)가 있는 차트는 마디 수가 모자랐다.
    // 격자는 곡 끝까지 그려지는데 그 뒤쪽을 누르면 누른 자리 대신 마지막 마디 끝 칸에 찍혔다.
    private int GetAudioMeasureCount()
    {
        if (OggDurationSeconds <= 0 || Bpm <= 0)
            return 0;

        // 곡 끝이 마디 경계에 딱 걸리면 부동소수 끝자리 때문에 한 마디가 더 붙지 않도록 여유를 둔다.
        var endMeasurePosition = Timeline.MeasurePositionAt(OggDurationSeconds);
        return Math.Max(1, (int)Math.Ceiling(endMeasurePosition - 1e-6));
    }

    private int? _chartMeasureCountCache;

    // 차트 안의 노트와 보존줄이 요구하는 마디 수.
    private int GetChartMeasureCount()
    {
        if (_chartMeasureCountCache is { } cached)
            return cached;

        var maxMeasure = 0;

        foreach (var note in Chart.Notes)
            maxMeasure = Math.Max(maxMeasure, note.Measure);

        foreach (var raw in Chart.PreservedLines)
        {
            if (raw.IsData)
                maxMeasure = Math.Max(maxMeasure, raw.Measure);
        }

        _chartMeasureCountCache = maxMeasure + 1;
        return _chartMeasureCountCache.Value;
    }

    // 이 문서가 가질 수 있는 가장 작은 마디 수. 오디오와 차트 중 큰 쪽을 따른다.
    public int MinimumMeasureCount =>
        Math.Max(MinimumMeasureFloor, Math.Max(GetAudioMeasureCount(), GetChartMeasureCount()));

    private const int MinimumMeasureFloor = 32;

    // 오디오가 요구하는 만큼은 반드시 확보하되, **줄이지는 않는다.**
    //
    // 예전에는 오디오 길이 기준으로 무조건 덮어썼다. 200마디 차트를 열고 그보다 짧은
    // OGG를 얹으면 MeasureCount 가 75로 줄어, 75마디 이후 노트는 화면에는 보이는데
    // 배치·이동·복사가 전부 거부됐다. BPM 을 만질 때마다 다시 계산돼서
    // BPM 조율 중에도 튀어나왔다.
    public void UpdateMeasureCountFromAudio()
    {
        var required = MinimumMeasureCount;
        if (MeasureCount < required)
            MeasureCount = required;
        else
            Chart.MeasureCount = MeasureCount;

        OnPropertyChanged(nameof(MinimumMeasureCount));
    }

    // 사용자가 마디 수를 직접 줄이더라도, 이미 노트가 있는 마디까지 잠기면 안 된다.
    partial void OnMeasureCountChanged(int value)
    {
        var floor = MinimumMeasureCount;
        if (value < floor)
        {
            MeasureCount = floor;
            return;
        }

        Chart.MeasureCount = value;
        OnPropertyChanged(nameof(TotalTimelineDurationSeconds));
    }

    // 새로 만들기처럼 작업 내용을 버리는 동작 전에 사용자 확인을 받는 콜백. (View가 주입)
    public Func<string, Task<bool>>? ConfirmAsync { get; set; }

    // 마지막 저장(또는 열기) 이후에 고친 것이 있는지.
    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (_isDirty == value)
                return;

            _isDirty = value;
            OnPropertyChanged(nameof(IsDirty));
            OnPropertyChanged(nameof(WindowTitle));

            if (!value)
                OnDocumentBecameClean();
        }
    }

    private bool _isDirty;

    // 제목 표시줄. 어떤 파일을 열었고 저장했는지가 여기 말고는 드러나는 곳이 없다.
    // 여러 곡이 같은 파일명(예: hwa2.bms)을 쓰는 경우가 많아 상위 곡 폴더명을 함께 보여 준다. (S-13)
    public string WindowTitle
    {
        get
        {
            string name;
            if (CurrentFilePath is { } path)
            {
                var fileName = System.IO.Path.GetFileName(path);
                var parentDir = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path));
                name = string.IsNullOrEmpty(parentDir) ? fileName : $"{parentDir}/{fileName}";
            }
            else
            {
                name = "제목 없음";
            }

            return $"{(IsDirty ? "*" : "")}{name} - rhythm bms editer";
        }
    }

    private bool _suppressDirtyTracking;

    // 문서를 고쳤다고 표시한다. 노트·헤더·키음이 바뀌는 모든 자리에서 부른다.
    public void MarkDirty()
    {
        if (_suppressDirtyTracking)
            return;

        IsDirty = true;
    }

    public void MarkClean()
    {
        IsDirty = false;
        OnPropertyChanged(nameof(WindowTitle));
    }

    // 작업 내용을 버리는 동작(새로 만들기·열기) 앞에서 확인을 받는다.
    public async Task<bool> ConfirmDiscardIfNeededAsync(string message)
    {
        if (!IsDirty || ConfirmAsync is not { } confirm)
            return true;

        return await confirm(message);
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        StopPlayback(resetCursor: false);
        _playbackTimer.Stop();
        _playbackRestartDebounceTimer.Stop();
        _gridSyncFlashTimer.Stop();
        _audioPlayer?.Dispose();
        _keySoundPlayer.Dispose();
    }
}
