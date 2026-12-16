using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel
{
    [ObservableProperty] private int _activePlaybackBranchId;

    public double EffectivePlaybackDuration
    {
        get
        {
            if (OggDurationSeconds <= 0)
                return 0.0;

            // 노트는 차트 시각이고 재생 위치는 음원 시각이다. 음원을 민 만큼(AudioOffsetSeconds) 빼야 같은 자리다.
            var lastNoteSec = GetLastNoteSeconds() - AudioOffsetSeconds;
            return lastNoteSec >= OggDurationSeconds ? lastNoteSec + LastNoteTailSeconds : OggDurationSeconds;
        }
    }

    // 음원이 끝난 뒤의 마지막 노트까지 예약하고 멈추기 위한 여유(초).
    // 예약 구간은 끝을 포함하지 않아서, 끝을 마지막 노트 시각에 딱 맞추면 그 노트만 안 울린다.
    private const double LastNoteTailSeconds = 0.05;

    // 음원을 끝까지 낸 것을 처음 본 때(Stopwatch 눈금). 아직이면 null.
    private long? _audioEndedTimestamp;

    private double GetLastNoteSeconds()
    {
        if (_playbackNoteSeconds is { Length: > 0 })
            return _playbackNoteSeconds[^1];

        if (Notes is { Count: > 0 })
        {
            var maxPos = 0.0;
            for (var i = 0; i < Notes.Count; i++)
            {
                var pos = Notes[i].Measure + Notes[i].Position;
                if (pos > maxPos)
                    maxPos = pos;
            }
            return Timeline.SecondsAt(maxPos);
        }

        return 0.0;
    }

    [RelayCommand]
    private void Play()
    {
        // 구간 반복이 켜져 있으면 커서가 구간 밖일 때 시작(A)에서 튼다. 구간 뒤에서 틀면 영영 되돌아오지 않는다.
        if (TryGetLoopSeconds(out var loopStart, out var loopEnd))
        {
            PlayFrom(LoopPlayStart(IsPlaybackCursorVisible ? PlaybackPositionSeconds : loopStart, loopStart, loopEnd));
            return;
        }

        // 커서가 재생할 수 있는 끝에 남아 있으면 첫 틱에 바로 멈추므로 처음부터 다시 튼다. (P-8)
        // 음원이 끝난 뒤에도 노트가 남은 차트는 그 뒷부분에서 멈췄다 이어 틀 수 있어야 하므로 음원 끝은 보지 않는다.
        var totalSec = EffectivePlaybackDuration;
        var atEnd = totalSec > 0 && PlaybackPositionSeconds >= totalSec - 0.05;
        PlayFrom(IsPlaybackCursorVisible && !atEnd ? PlaybackPositionSeconds : 0);
    }

    [RelayCommand]
    private void Stop()
    {
        StopPlayback(resetCursor: false);
    }

    // 스페이스바 한 키로 재생/정지를 오간다. 편집하면서 가장 자주 하는 동작이다.
    [RelayCommand]
    private void TogglePlayback()
    {
        if (IsPlaying)
            StopPlayback(resetCursor: false);
        else
            Play();
    }

    // 드래그하는 동안에는 커서만 옮긴다.
    //
    // 예전에는 마우스가 움직일 때마다 PlayFrom 을 불렀다. 초당 100번 넘게 들어오는
    // 이벤트마다 오디오 장치를 닫았다 다시 열고(딸깍거림) 노트 전체를 다시 정렬했다.
    //
    // ratio 는 **화면 타임라인 전체**(TotalTimelineDurationSeconds)에서의 비율이다. PositionToAudioRatio 가 그 길이로
    // 나눠서 준다. v0.2.0 에서 타임라인이 차트의 마디 끝까지 늘어난 뒤에도 여기서는 음원·마지막 노트 길이를 곱해서,
    // 마디 수가 올림되는 거의 모든 차트에서 커서가 누른 자리보다 앞에 찍혔다(뒤로 갈수록 최대 한 마디 가까이).
    public void ScrubPreview(double ratio)
    {
        if (EffectivePlaybackDuration <= 0)
            return;

        StopPlayback(resetCursor: false);
        PlaybackPositionSeconds = TimelineRatioToSeconds(ratio);
        IsPlaybackCursorVisible = true;
    }

    // 재생할 것이 없는 뒤쪽 빈 마디를 누르면 재생할 수 있는 끝에 붙인다.
    private double TimelineRatioToSeconds(double ratio) =>
        Math.Min(Math.Clamp(ratio, 0, 1) * TotalTimelineDurationSeconds, EffectivePlaybackDuration);

    // 버튼을 뗄 때 한 번만 실제로 재생을 옮긴다.
    public void ScrubCommit(double ratio)
    {
        if (_audioPlayer is null || EffectivePlaybackDuration <= 0)
            return;

        PlayFrom(TimelineRatioToSeconds(ratio));
    }

    public void StopPlaybackAtCurrentPosition() => StopPlayback(resetCursor: false);

    public KeySoundPlayer KeySoundPlayer => _keySoundPlayer;
    public OggAudioPlayer? AudioPlayer => _audioPlayer;

    // 재생을 시작하지 못했을 때. 창이 사유를 띄운다. (P-7)
    public event Action<string>? PlaybackFailed;

    // 재생을 시작한다. 오디오 장치를 열 수 없으면(장치 없음·다른 앱이 독점) false.
    //
    // 예전에는 OggAudioPlayer 가 던진 예외를 아무도 받지 않아서, 재생 버튼 한 번에
    // 앱이 그대로 죽고 편집 중이던 내용이 전부 사라졌다.
    private bool PlayFrom(double seconds)
    {
        if (_audioPlayer is null)
        {
            DocumentNotice = "재생할 배경 음원(OGG)이 열려 있지 않습니다.";
            return false;
        }

        var totalSec = EffectivePlaybackDuration;
        var startSeconds = Math.Clamp(seconds, 0, totalSec);
        _playbackNotes = GetSortedNotes();
        _playbackNoteSeconds = _sortedNoteSecondsCache ?? Array.Empty<double>();

        // 위치나 배속이 바뀌었으면 앞서 예약해 둔 키음은 이제 틀린 자리다.
        _keySoundPlayer.CancelScheduled();

        // 첫 노트를 예약할 때 재생 위치를 물어볼 수 있도록 배경음보다 먼저 장치를 깨운다.
        _keySoundPlayer.HoldDeviceOpen = true;

        // 곡 시각 기준의 무음 길이. 재생 속도가 느리면 무음도 그만큼 늘어나므로 배속을 곱한다.
        var leadIn = HasNoteRightAfter(startSeconds) ? KeySoundLeadInSeconds * PlaybackSpeed : 0;

        try
        {
            var audioStart = Math.Min(startSeconds, OggDurationSeconds);
            _audioPlayer.Play(audioStart, PlaybackSpeed, leadIn);
        }
        catch (Exception ex)
        {
            StopPlayback(resetCursor: false);
            LastErrorMessage = $"재생을 시작하지 못했습니다.\n\n{ex.Message}";
            System.Diagnostics.Debug.WriteLine($"재생 실패: {ex.Message}");
            PlaybackFailed?.Invoke(LastErrorMessage);
            return false;
        }

        _audioEndedTimestamp = null;
        _playbackStall.Reset();
        _playbackStartSeconds = startSeconds;
        _playbackStartedAt = DateTimeOffset.UtcNow;
        PlaybackPositionSeconds = startSeconds;
        _keySoundsScheduledUntil = startSeconds;
        IsPlaybackCursorVisible = true;
        IsPlaying = true;
        _playbackTimer.Start();
        LastErrorMessage = null;
        return true;
    }

    // 화면 프레임마다 창이 부른다. 타이머는 창이 가려져 프레임이 안 올 때도 키음이 이어지게 남겨 둔다.
    public void RefreshPlaybackPosition()
    {
        if (IsPlaying)
            UpdatePlaybackPosition();
    }

    // 장치를 여는 데 걸리는 시간(블루투스는 1초 안팎)보다 넉넉하게 잡는다.
    private readonly StallDetector _playbackStall = new(thresholdMilliseconds: 3000);

    private void UpdatePlaybackPosition()
    {
        if (_audioPlayer is null)
            return;

        _lastPlaybackUpdateTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();

        // 장치가 실제로 재생한 위치를 기준으로 삼는다. 벽시계를 쓰면 출력 지연만큼
        // 커서가 처음부터 앞서 나가고, 장치 클럭과도 시간이 갈수록 벌어져서
        // 화면은 맞아 보이는데 소리와는 안 맞는 상태가 된다.
        // 장치가 위치 조회를 지원하지 않을 때만 예전처럼 벽시계로 되돌아간다.
        var playedSeconds = _audioPlayer.GetPlayedSeconds();

        // 곡 앞의 무음을 재생하는 동안에는 시작 지점보다 앞선 값이 나온다. 키음 예약은 이 값을 그대로 쓴다.
        var clockSeconds = playedSeconds is { } played
            ? _playbackStartSeconds + played
            : _playbackStartSeconds + (DateTimeOffset.UtcNow - _playbackStartedAt).TotalSeconds * PlaybackSpeed;

        var totalSec = EffectivePlaybackDuration;
        var reachedEnd = _audioPlayer.HasReachedEnd;

        // 장치 시계는 넘겨준 PCM 을 다 내면 그 자리에서 멈춘다. 음원이 끝난 뒤에도 노트가 남은 차트는
        // 거기서부터 벽시계로 이어 간다. 예전에는 멈춘 장치 시계를 그대로 믿어서 뒷부분 키음이 하나도 안 울리고
        // 커서가 음원 끝에 선 채 재생 중 상태가 끝나지 않았다.
        if (reachedEnd)
        {
            _audioEndedTimestamp ??= _lastPlaybackUpdateTimestamp;
            var sinceEnd = System.Diagnostics.Stopwatch.GetElapsedTime(_audioEndedTimestamp.Value, _lastPlaybackUpdateTimestamp);
            clockSeconds = Math.Max(clockSeconds, OggDurationSeconds) + (sinceEnd.TotalSeconds * PlaybackSpeed);
        }

        var currentSec = Math.Max(clockSeconds, _playbackStartSeconds);
        if (reachedEnd && totalSec <= OggDurationSeconds)
            currentSec = Math.Max(currentSec, totalSec);

        // 장치가 멈추면 위치가 얼어붙는다. 예전에는 커서가 그 자리에 선 채 재생 중 상태가 풀리지 않았다.
        if (!reachedEnd && playedSeconds is { } position && _playbackStall.Update(position, Environment.TickCount64))
        {
            StopPlayback(resetCursor: false);
            LastErrorMessage = "오디오 장치가 응답하지 않아 재생을 멈췄습니다.\n\n헤드셋·스피커 연결을 확인한 뒤 다시 재생하십시오. 커서는 멈춘 자리에 그대로 있습니다.";
            PlaybackFailed?.Invoke(LastErrorMessage);
            return;
        }

        // 구간 반복: 끝(B)에 닿으면 시작(A)에서 다시 튼다. 커서가 B 너머에 한 프레임 그려지지 않게 위치를 쓰기 전에 본다.
        // 다시 틀 때 PlayFrom 이 앞서 예약한 키음을 거두고, A 바로 뒤에 노트가 있으면 짧은 무음(lead-in)을 넣는다.
        if (TryGetLoopSeconds(out var loopStart, out var loopEnd)
            && ShouldWrapLoop(_playbackStartSeconds, currentSec, loopStart, loopEnd))
        {
            PlayFrom(loopStart);
            return;
        }

        PlaybackPositionSeconds = currentSec;

        ScheduleDueKeySounds(clockSeconds, playedSeconds);

        // 차트와 곡이 모두 끝나서 멈출 때는 마지막 키음의 여운을 자르지 않는다.
        if (PlaybackPositionSeconds >= totalSec || (reachedEnd && PlaybackPositionSeconds >= totalSec))
            StopPlayback(resetCursor: false, stopKeySounds: false);
    }

    private void ScheduleDueKeySounds(double clockSeconds, double? playedSeconds)
    {
        // 두 장치의 시계가 다 돌기 전에는 "지금"을 믿을 수 없다. 재생 시작 직후의 위치는 아직 0 에 머물러 있어서,
        // 그 값으로 예약하면 첫 음이 어긋난다. 그동안은 앞서 예약하지 않고, 시계가 없는 환경은 제때 바로 낸다.
        var leadIn = _audioPlayer?.LeadInSeconds ?? 0;
        var clocksRunning = playedSeconds is { } played && played > 1e-6 - leadIn && _keySoundPlayer.IsClockRunning;
        var lookahead = clocksRunning ? KeySoundLookaheadSeconds * PlaybackSpeed : 0;

        // 곡 끝을 넘겨 예약하면 끝난 뒤의 노트까지 울린다. 재생은 곡 끝에서 멈춘다.
        var totalSec = EffectivePlaybackDuration;

        // 구간 반복 중에는 B 뒤의 노트를 미리 예약하지 않는다. 0.25초 앞서 예약하므로, 그냥 두면
        // 되돌아가기 직전에 B 바로 뒤의 키음이 믹서에 들어가 A 로 돌아간 뒤에 울린다.
        if (TryGetLoopSeconds(out _, out var loopEnd) && _playbackStartSeconds < loopEnd)
            totalSec = Math.Min(totalSec, loopEnd);
        var scheduleUntil = Math.Min(totalSec, Math.Max(_keySoundsScheduledUntil, clockSeconds + lookahead));
        var windowStart = GetKeySoundWindowStart(_keySoundsScheduledUntil, clockSeconds);
        if (scheduleUntil <= windowStart)
            return;

        ScheduleNotesInTimeRange(windowStart + AudioOffsetSeconds, scheduleUntil + AudioOffsetSeconds, clockSeconds + AudioOffsetSeconds);
        _keySoundsScheduledUntil = scheduleUntil;
    }

    // 시작 지점 바로 뒤에 울릴 노트가 있는지. 없으면 무음을 넣지 않고 바로 재생한다.
    private bool HasNoteRightAfter(double startSeconds)
    {
        if (!IsKeySoundEnabled || Bpm <= 0 || _playbackNotes.Length == 0)
            return false;

        var from = startSeconds + AudioOffsetSeconds;
        var index = FindFirstNoteAtOrAfter(from);
        if (index >= _playbackNotes.Length)
            return false;

        return _playbackNoteSeconds[index] < from + (KeySoundLookaheadSeconds * PlaybackSpeed);
    }

    // 믹서는 40ms 버퍼 3개를 앞서 채운다. 그 대기열에 틱 간격과 잠깐의 UI 지연을 더한 여유다.
    public const double KeySoundLookaheadSeconds = 0.25;

    // 시작 지점 바로 뒤에 노트가 있을 때 곡 앞에 넣는 무음(실제 시간, 초).
    // 키음 장치를 열고 대기열(120ms)보다 앞서 첫 음을 예약할 수 있는 최소한의 길이다.
    public const double KeySoundLeadInSeconds = 0.2;

    // 화면이 잠깐 멈춰 틱이 밀렸을 때 뒤늦게 울려도 되는 구간의 길이(곡 시각, 초).
    public const double MaxKeySoundCatchUpSeconds = 0.25;

    // 이번 틱에 키음을 낼 구간의 시작.
    //
    // 틱이 오래 밀리면 그 사이 노트를 한꺼번에 내게 되는데, 뭉쳐 나는 소리는
    // 차트가 틀린 것처럼 들린다. 최근 구간만 내고 더 지난 것은 버린다. (P-10)
    public static double GetKeySoundWindowStart(double lastSeconds, double currentSeconds) =>
        Math.Max(lastSeconds, currentSeconds - MaxKeySoundCatchUpSeconds);

    // 해당 시각 이상인 첫 노트를 이진 탐색으로 찾는다. 없으면 노트 개수.
    private int FindFirstNoteAtOrAfter(double seconds)
    {
        var noteSeconds = _playbackNoteSeconds;
        var low = 0;
        var high = noteSeconds.Length - 1;
        var found = noteSeconds.Length;

        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            if (noteSeconds[mid] >= seconds)
            {
                found = mid;
                high = mid - 1;
            }
            else
            {
                low = mid + 1;
            }
        }

        return found;
    }

    private void ScheduleNotesInTimeRange(double start, double end, double now)
    {
        if (!IsKeySoundEnabled || Bpm <= 0 || _playbackNotes.Length == 0) return;

        var invSpeed = 1.0 / Math.Max(0.05, PlaybackSpeed);
        var wavTable = Chart.WavTable;

        // P-12: 조건 블록(#RANDOM) 차트에서 모든 갈래가 동시에 울려 소리가 뭉치는 것을 방지한다.
        // 특정 갈래(ActivePlaybackBranchId)가 지정되지 않았다면 첫 번째 발견된 갈래를 기본으로 삼는다.
        var targetBranch = ActivePlaybackBranchId > 0
            ? ActivePlaybackBranchId
            : GetFirstAvailableBranchId();

        for (var i = FindFirstNoteAtOrAfter(start); i < _playbackNotes.Length; i++)
        {
            var note = _playbackNotes[i];
            var noteSeconds = _playbackNoteSeconds[i];
            if (noteSeconds >= end)
                break;

            if (note.BranchId != 0 && note.BranchId != targetBranch)
                continue;

            if (wavTable.TryGetValue(note.WavKey, out var path))
                _keySoundPlayer.ScheduleIfDecoded(path, (noteSeconds - now) * invSpeed);
        }
    }

    private int GetFirstAvailableBranchId()
    {
        for (var i = 0; i < _playbackNotes.Length; i++)
        {
            if (_playbackNotes[i].BranchId > 0)
                return _playbackNotes[i].BranchId;
        }
        return 0;
    }

    private void StopPlayback(bool resetCursor, bool stopKeySounds = true)
    {
        _playbackRestartDebounceTimer.Stop();
        _playbackTimer.Stop();
        _audioPlayer?.Stop();

        if (stopKeySounds)
            _keySoundPlayer.StopAll();

        _keySoundPlayer.HoldDeviceOpen = false;
        var playableEnd = EffectivePlaybackDuration;
        _playbackNotes = Array.Empty<BmsNote>();
        _playbackNoteSeconds = Array.Empty<double>();
        IsPlaying = false;

        if (resetCursor)
        {
            PlaybackPositionSeconds = 0;
            IsPlaybackCursorVisible = false;
        }
        else
        {
            PlaybackPositionSeconds = Math.Clamp(PlaybackPositionSeconds, 0, playableEnd);
        }
    }

    public void PlayWavSound(string key)
    {
        if (Chart.WavTable.TryGetValue(key, out var path))
            _keySoundPlayer.Play(path);
    }

    [RelayCommand]
    private void TestPlayWav()
    {
        if (SelectedWavItem is not null)
        {
            PlayWavSound(SelectedWavItem.Key);
        }
    }

    [RelayCommand]
    private void ToggleKeySound()
    {
        IsKeySoundEnabled = !IsKeySoundEnabled;
    }
}
