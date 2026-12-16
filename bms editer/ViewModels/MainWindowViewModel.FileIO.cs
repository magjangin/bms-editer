using System.Linq;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

// 음원 로딩의 결과.
public enum OggLoadResult
{
    Loaded,

    // 읽지 못했다. 이유는 LastErrorMessage 에 있다.
    Failed,

    // 읽는 동안 다른 문서를 열었거나 다른 음원을 골라서 결과를 버렸다. 알릴 것이 없다.
    Superseded,
}

public sealed partial class MainWindowViewModel
{
    // 마지막 열기/저장이 실패한 이유. 성공하면 null.
    public string? LastErrorMessage { get; private set; }

    // 저장은 됐지만 사용자가 알아야 할 것. 성공하면서도 채워질 수 있다.
    public string? LastWarningMessage { get; private set; }

    // 지금 문서를 열면서 알게 된 것(없는 키음, 여러 차트 중 하나를 골라 연 것 등). 상태 표시줄에 뜬다.
    // 문서를 비우거나 새로 열면 지워진다.
    [ObservableProperty] private string? _documentNotice;

    public void AddDocumentNotice(string notice) =>
        DocumentNotice = string.IsNullOrEmpty(DocumentNotice) ? notice : $"{DocumentNotice} · {notice}";

    // 이 문서를 어떤 인코딩으로 읽었는지. 저장할 때 같은 인코딩으로 되돌려 쓴다.
    // 무조건 UTF-8 로 쓰면 CP949·CP932 차트가 다른 플레이어·에디터에서 깨진다.
    // 새로 만든 문서는 UTF-8(BOM 없음)로 시작한다.
    public Encoding DocumentEncoding { get; private set; } = new UTF8Encoding(false);

    // 지금 음원을 읽는 중인지. 상태 표시줄에 로딩 표시를 띄운다.
    [ObservableProperty] private bool _isLoadingOgg;

    // 지금 문서가 몇 번째로 연 문서인지. 열기·새로 만들기·복구마다 늘어난다.
    // 오래 걸리는 음원 로딩이 끝났을 때, 그 사이 다른 문서로 바뀌었는지 가리는 데 쓴다.
    public int DocumentGeneration { get; private set; }

    // 마지막으로 시작한 음원 로딩의 번호. 나중에 시작한 로딩이 먼저 시작한 것을 이긴다.
    private int _oggLoadRequest;

    // OGG 를 푸는 곳. 테스트가 디코딩이 끝나는 순서를 붙잡으려고 바꿔 끼운다.
    public Func<string, OggAudioData> DecodeOgg { get; set; } = OggDecoder.Decode;

    // 실패해도 이미 물려 있던 음원은 그대로 둔다.
    //
    // 예전에는 catch 가 _audioPlayer(= 기존 플레이어)를 Dispose 하고 파형·길이를 0/null 로
    // 밀어버렸다. 새로 고른 파일이 깨졌을 뿐인데 멀쩡하던 파형과 재생이 같이 사라졌다.
    //
    // 읽는 동안 다른 문서를 열거나 다른 음원을 고르면 이 결과는 버린다(Superseded).
    // 예전에는 끝난 순서대로 붙어서, 폴더를 연달아 열면 앞 곡의 음원이 뒤 차트에 붙을 수 있었다.
    public async Task<OggLoadResult> LoadOggAsync(string filePath)
    {
        var request = ++_oggLoadRequest;
        var document = DocumentGeneration;

        // 읽기 **전에** 재 둔다. 읽는 사이 파일이 바뀌면 다음 비교에서 다르게 나와 다시 읽게 된다.
        var stamp = TryStampFile(filePath);

        OggWaveform waveform;
        OggAudioPlayer audioPlayer;

        IsLoadingOgg = true;
        try
        {
            // 디코딩은 5분짜리 곡이면 수 초가 걸린다. UI 스레드에서 하면 그동안 창이 얼어붙는다.
            // 파형 계산도 곡 전체 표본을 도는 일이라 같이 백그라운드에서 끝낸다.
            // 새 음원을 끝까지 다 읽고 나서야 기존 것을 건드린다.
            var decode = DecodeOgg;
            var (decoded, peaks) = await Task.Run(() =>
            {
                var data = decode(filePath);
                return (data, OggPeakLoader.Load(data));
            });

            if (IsOggLoadSuperseded(request, document))
                return OggLoadResult.Superseded;

            waveform = peaks;
            audioPlayer = new OggAudioPlayer(decoded);
            audioPlayer.SetVolume(BgmVolume);
        }
        catch (Exception ex)
        {
            // 이미 버려진 로딩의 실패는 알릴 필요가 없다. 사용자는 그 사이 다른 것을 골랐다.
            if (IsOggLoadSuperseded(request, document))
                return OggLoadResult.Superseded;

            LastErrorMessage = ex.Message;
            System.Diagnostics.Debug.WriteLine($"OGG 로드 실패: {ex.Message}");
            return OggLoadResult.Failed;
        }
        finally
        {
            // 뒤에 시작한 로딩이 아직 돌고 있으면 표시는 그쪽이 내린다.
            if (request == _oggLoadRequest)
                IsLoadingOgg = false;
        }

        StopPlayback(resetCursor: true);
        _audioPlayer?.Dispose();
        _audioPlayer = audioPlayer;
        OggDurationSeconds = waveform.DurationSeconds;
        OggPeaks = waveform.Peaks;
        OggOnsets = waveform.Onsets;
        OggFileName = Path.GetFileName(filePath);
        _loadedOggStamp = stamp;
        UpdateMeasureCountFromAudio();
        LastErrorMessage = null;
        return OggLoadResult.Loaded;
    }

    private bool IsOggLoadSuperseded(int request, int document) =>
        _disposed || request != _oggLoadRequest || document != DocumentGeneration;

    // 지금 물려 있는 음원 파일과, 읽을 때의 크기·수정 시각.
    private OggFileStamp? _loadedOggStamp;

    private readonly record struct OggFileStamp(string FullPath, long Length, DateTime LastWriteUtc);

    // 이 파일이 지금 물려 있는 음원과 같은지. 경로만이 아니라 크기·수정 시각까지 같아야 같다고 본다.
    //
    // 같은 곡 폴더의 차트를 이어서 열 때 음원을 다시 풀지 않으려고 쓴다. 경로만 보면
    // DAW 에서 음원을 다시 뽑은 뒤 차트를 다시 열어도 옛 음원이 남는다.
    public bool IsSameOggLoaded(string filePath) =>
        _audioPlayer is not null
        && _loadedOggStamp is { } loaded
        && TryStampFile(filePath) is { } current
        && string.Equals(loaded.FullPath, current.FullPath, StringComparison.OrdinalIgnoreCase)
        && loaded.Length == current.Length
        && loaded.LastWriteUtc == current.LastWriteUtc;

    private static OggFileStamp? TryStampFile(string filePath)
    {
        try
        {
            var info = new FileInfo(filePath);
            return info.Exists ? new OggFileStamp(info.FullName, info.Length, info.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public void LoadVideo(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        VideoFilePath = filePath;
        VideoFileName = Path.GetFileName(filePath);
    }

    public void ClearVideo()
    {
        VideoFilePath = null;
        VideoFileName = null;
    }

    [RelayCommand]
    private async Task NewFileAsync()
    {
        if (!await ConfirmDiscardIfNeededAsync("현재 작업 중인 내용이 모두 사라집니다.\n새로 만들까요?"))
            return;

        // 재생 중이던 배경 음원 및 비디오를 먼저 정리한다.
        ClearOgg();
        ClearVideo();

        // 곡 길이가 0이 된 뒤에 초기화해야 UpdateMeasureCountFromAudio가 덮어쓰지 않는다.
        ResetDocumentState();

        // 새 차트는 명세서 기준값인 16분할 그리드로 시작한다.
        BeatSplit = 16;
        GridMeasure = 4;
    }

    public void ClearOgg()
    {
        _oggLoadRequest++;
        IsLoadingOgg = false;
        StopPlayback(resetCursor: true);
        _audioPlayer?.Dispose();
        _audioPlayer = null;
        _loadedOggStamp = null;
        OggFileName = null;
        OggPeaks = null;
        OggOnsets = null;
        OggDurationSeconds = 0;
        UpdateMeasureCountFromAudio();
    }

    // 차트/키음/헤더 등 문서 상태를 초기 상태로 되돌린다. (배경 음원·비디오는 대상 아님)
    private void ResetDocumentState()
    {
        StopPlayback(resetCursor: true);
        _keySoundPlayer.ClearCache();

        // 앞 문서를 위해 읽고 있던 음원은 이제 이 문서의 것이 아니다. (LoadOggAsync 참고)
        DocumentGeneration++;

        Chart.Clear();
        WavList.Clear();
        InvalidateWavTextsCache();
        ClearUndoHistory();
        SelectedWavItem = null;
        SelectedHoldDiagnostic = null;
        _selectedNotes.Clear();
        NotifySelectionChanged();
        ResetLoopRange();

        PullHeaderFromChart();
        InvalidateTimeline();
        MeasureCount = Chart.MeasureCount;
        CurrentFilePath = null;
        DocumentEncoding = new UTF8Encoding(false);
        DocumentNotice = null;
        ForgetLastAutoSnapshot();

        // 비운 문서는 게임 프로파일도 비운다. 앞 문서의 규칙으로 다음 문서의 노트를 짝짓지 않게.
        ApplyProfileForDocument(null);

        NotifyNotesChanged();
        OnPropertyChanged(nameof(SelectedNotes));

        // 방금 비운 직후는 "고친 것 없음"이다. 위 알림들이 세운 표시를 여기서 내린다.
        MarkClean();
    }

    // Chart.Header 의 값을 화면에 묶인 프로퍼티로 옮긴다.
    //
    // #PLAYER 는 파일에서 1/2/3 인데 콤보박스는 0부터 시작하는 인덱스라 한 칸 어긋난다.
    // 그 변환을 여기 한 곳에서만 하고, 되돌리는 쪽은 PlayerHeaderValue 가 맡는다.
    private void PullHeaderFromChart()
    {
        Title = Chart.Header.Title;
        Artist = Chart.Header.Artist;
        Genre = Chart.Header.Genre;
        Level = Chart.Header.Level;
        Bpm = Chart.Header.Bpm;

        // 콤보박스는 규격의 값을 모두 담는다(#PLAYER 1~4, #RANK 0~4). 예전에는 3 까지만 있어서
        // #PLAYER 4(Battle)·#RANK 4(VeryEasy) 차트를 열었다 저장만 해도 3 으로 바뀌었다.
        // 규격 밖의 값만 가까운 끝으로 붙인다.
        Player = Math.Clamp(Chart.Header.Player - 1, 0, 3);
        Rank = Math.Clamp(Chart.Header.Rank, 0, 4);
        AudioOffsetMs = Chart.Header.AudioOffsetMs;
    }

    // 실패하면 false. 예전에는 조용히 무시해서 사용자가 성공한 줄 알았다.
    public bool LoadBms(string filePath)
    {
        if (!LoadDocument(filePath, filePath))
            return false;

        // 방금 읽어온 그대로다. 아직 고친 것이 없다.
        MarkClean();
        return true;
    }

    // 내용은 contentPath 에서 읽고, 문서는 documentPath 에 있는 것으로 다룬다.
    // 보통은 둘이 같고, 자동 저장본을 되살릴 때만 다르다. (RecoverFromSnapshot 참고)
    private bool LoadDocument(string contentPath, string documentPath)
    {
        if (!File.Exists(contentPath))
        {
            LastErrorMessage = "파일을 찾을 수 없습니다.";
            return false;
        }

        BmsParseResult parsed;

        try
        {
            // 먼저 다 읽고 나서 지운다. 파싱이 중간에 실패했을 때
            // 작업 중이던 내용까지 같이 날아가지 않도록 순서를 지킨다.
            parsed = BmsParser.Parse(contentPath, documentPath);
        }
        catch (Exception ex)
        {
            LastErrorMessage = ex.Message;
            System.Diagnostics.Debug.WriteLine($"BMS 로드 실패: {ex.Message}");
            return false;
        }

        // 비우고 채우는 동안 홀드 짝을 몇 번이고 다시 읽지 않게 끝에 한 번만 읽는다. (DeferHoldRecompute 참고)
        using var holdDeferral = DeferHoldRecompute();

        var previousSuppress = _suppressDirtyTracking;
        _suppressDirtyTracking = true;
        try
        {
            ResetDocumentState();

            // 노트·보존줄·마디길이·BPM 변화·키음표 등 차트 안의 모든 컬렉션이 여기서 한꺼번에 옮겨진다.
            Chart.ReplaceContentWith(parsed.Chart);
            _chartMeasureCountCache = null;
            PullHeaderFromChart();
            InvalidateTimeline();
            MeasureCount = Chart.MeasureCount;

            // 읽어낸 인코딩을 기억해 두었다가 저장할 때 그대로 되돌려 쓴다.
            DocumentEncoding = parsed.Encoding;

            // 한 번에 갈아끼운다. 하나씩 Add 하면 항목마다 알림이 나가고,
            // 통계·팔레트 창이 그때마다 전체 재집계를 돈다. (BulkObservableCollection 주석 참고)
            WavList.ReplaceAll(parsed.WavItems);
            _keySoundPlayer.PreloadAsync(Chart.WavTable.Values.ToArray());

            // 예전에는 이 안내를 LastWarningMessage 에 넣었는데, 열기 경로에서는 아무도 그 값을 띄우지 않았다.
            // 다음 저장이 값을 덮어써서 사용자는 한 번도 보지 못했다. 상태 표시줄에 남겨 둔다.
            var missingWavs = parsed.WavItems.Count(w => w.IsMissing);
            if (missingWavs > 0)
                AddDocumentNotice($"⚠️ 경로에 없는 키음 {missingWavs}개 (목록의 ⚠️ 표시 참조)");

            if (WavList.Count > 0)
            {
                SelectedWavItem = WavList[0];
            }

            CurrentFilePath = documentPath;
            LastErrorMessage = null;

            // 파일의 #BMSEDITER_PROFILE 을 따르고, 없으면 경로로 게임을 추정한다.
            // 추정한 것은 저장할 때 파일에 적지 않는다. (ApplyProfileForDocument 참고)
            ApplyProfileForDocument(documentPath);

            // UI 렌더링 강제 업데이트 유도
            NotifyNotesChanged();
        }
        finally
        {
            _suppressDirtyTracking = previousSuppress;
        }
        return true;
    }

    // 지금 문서를 파일에 쓸 글로 만든다. #WAV 상대 경로는 outputFilePath 의 폴더 기준이다.
    private string BuildDocumentText(string outputFilePath) =>
        BmsWriter.Write(Chart, Title, Artist, Genre, Bpm, Player, Rank, Level, WavList, outputFilePath);

    // 어떤 인코딩으로 쓸지 정한다.
    //
    // 기본은 읽어온 인코딩 그대로다(9번). 그런데 CP932 차트에 한글 제목을 넣는 식으로
    // 원본 인코딩이 담지 못하는 글자가 생기면, 그대로 쓸 경우 '?' 로 뭉개져 조용히 사라진다.
    // 인코딩을 지키려다 글자를 잃는 건 본말전도라, 그때만 UTF-8 로 물러나고 사실을 알린다.
    private Encoding ChooseSaveEncoding(string content)
    {
        var encoding = ResolveEncodingFor(content, out var fellBack);

        LastWarningMessage = fellBack
            ? $"원본 인코딩({DocumentEncoding.WebName})으로 담을 수 없는 글자가 있어 UTF-8로 저장했습니다.\n" +
              "그대로 뒀다면 그 글자들이 '?' 로 바뀌어 사라졌을 것입니다."
            : null;

        return encoding;
    }

    // ChooseSaveEncoding 과 같은 규칙이지만 경고를 세우지 않는다. 자동 저장이 쓴다.
    private Encoding ResolveEncodingFor(string content, out bool fellBack)
    {
        fellBack = !CanEncodeWithoutLoss(DocumentEncoding, content);
        return fellBack ? new UTF8Encoding(false) : DocumentEncoding;
    }

    private static bool CanEncodeWithoutLoss(Encoding encoding, string content)
    {
        // 원본 인코딩은 못 담는 글자를 조용히 '?' 로 바꾼다. 예외를 던지게 복제해서 확인한다.
        var strict = (Encoding)encoding.Clone();
        strict.EncoderFallback = EncoderFallback.ExceptionFallback;

        try
        {
            strict.GetBytes(content);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    // 실패하면 false. 호출한 쪽에서 LastErrorMessage 를 사용자에게 보여준다.
    public bool SaveBms(string filePath)
    {
        try
        {
            var content = BuildDocumentText(filePath);
            var encoding = ChooseSaveEncoding(content);

            // 덮어쓰기 전에 지금 파일을 저장 이력으로 옮겨 둔다. 곡 폴더의 .bak 은 한 벌뿐이다.
            KeepCopyBeforeOverwrite(filePath);

            // 원본을 바로 덮어쓰지 않는다. 쓰다 말면 되돌릴 방법이 없다. (SafeFileWriter 주석 참고)
            SafeFileWriter.WriteAllText(filePath, content, encoding);
            DocumentEncoding = encoding;
            CurrentFilePath = filePath;
            LastErrorMessage = null;
            MarkClean();
            return true;
        }
        catch (Exception ex)
        {
            LastErrorMessage = ex.Message;
            System.Diagnostics.Debug.WriteLine($"BMS 저장 실패: {ex.Message}");
            return false;
        }
    }
}
