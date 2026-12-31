using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using bms_editer.ViewModels;
using bms_editer.Views;

namespace bms_editer;

public partial class MainWindow
{
    private string? _lastOpenedFolder;

    internal void RememberFolder(string? filePathOrFolder)
    {
        if (string.IsNullOrEmpty(filePathOrFolder))
            return;
        _lastOpenedFolder = Directory.Exists(filePathOrFolder)
            ? filePathOrFolder
            : Path.GetDirectoryName(filePathOrFolder);
    }

    internal async Task<IStorageFolder?> GetSuggestedFolderAsync(MainWindowViewModel? vm)
    {
        var path = vm?.CurrentFilePath;
        var folder = !string.IsNullOrEmpty(path) ? Path.GetDirectoryName(path) : _lastOpenedFolder;
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            try
            {
                return await StorageProvider.TryGetFolderFromPathAsync(folder);
            }
            catch
            {
                // 무시
            }
        }
        return null;
    }

    // 탐색기 "연결 프로그램"으로 열 때 App 이 넘겨준 파일 경로.
    public string? StartupFilePath { get; init; }

    private static readonly string[] BmsExtensions = { ".bms", ".bme", ".bml" };
    private static readonly string[] OggExtensions = { ".ogg" };
    private static readonly string[] VideoExtensions = { ".mp4", ".webm", ".mov", ".avi", ".mkv", ".ogv" };

    // 확장자 비교는 이 한 곳에서 한다. 예전에는 ToLowerInvariant 비교와
    // OrdinalIgnoreCase 비교가 섞여 있었다.
    private static bool HasExtension(string path, IEnumerable<string> extensions) =>
        extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    // 대화상자의 확장자 필터를 폴더 열기가 쓰는 확장자 목록에서 만든다.
    // 두 군데에 따로 적었더니 .ogv 가 폴더 열기에서만 잡혔다.
    private static string[] PickerPatterns(IEnumerable<string> extensions) =>
        extensions.Select(extension => "*" + extension).ToArray();

    private bool _isFileDialogOpen;

    private async void OnLoadOggClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "OGG 파일 선택",
                SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("OGG 오디오") { Patterns = PickerPatterns(OggExtensions) },
                },
            });

            var path = files.FirstOrDefault()?.TryGetLocalPath();
            if (path is null || _isWindowClosed)
                return;

            RememberFolder(path);
            // 실패해도 이미 물려 있던 음원은 그대로 남는다. 사유만 알려준다.
            if (await vm.LoadOggAsync(path) == OggLoadResult.Failed && !_isWindowClosed)
                await ConfirmWindow.ShowMessageAsync(this, $"OGG를 불러오지 못했습니다.\n\n{vm.LastErrorMessage}", "OGG 로드 실패");
        }
        catch (Exception ex)
        {
            Log(ex, "OGG 열기");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    private async void OnLoadVideoClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "비디오 파일 선택",
                SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("비디오 파일") { Patterns = PickerPatterns(VideoExtensions) },
                },
            });

            var path = files.FirstOrDefault()?.TryGetLocalPath();
            if (path is null || _isWindowClosed)
                return;

            RememberFolder(path);
            vm.LoadVideo(path);
        }
        catch (Exception ex)
        {
            Log(ex, "비디오 열기");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "BMS 폴더 선택",
                SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
                AllowMultiple = false,
            });

            var folderPath = folders.FirstOrDefault()?.TryGetLocalPath();
            if (folderPath is null || _isWindowClosed || !Directory.Exists(folderPath))
                return;

            await LoadFolderMediaAsync(vm, folderPath);
        }
        catch (Exception ex)
        {
            Log(ex, "폴더 열기");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    // 프로그램을 파일로 열었을 때(시작 인자) 그 BMS 를 연다. 창이 뜬 뒤, 복구 제안 다음에 부른다.
    // 지원하지 않는 확장자나 없는 파일은 조용히 무시하고 빈 창으로 둔다.
    private async Task OpenStartupFileAsync(MainWindowViewModel vm)
    {
        var path = StartupFilePath;
        if (path is null || !File.Exists(path) || !HasExtension(path, BmsExtensions))
            return;

        // 시작 직후라 보통 물을 게 없지만, 복구한 작업이 있으면 그걸 확인한다.
        if (!await vm.ConfirmDiscardIfNeededAsync("현재 작업 중인 내용이 모두 사라집니다.\n파일을 열까요?"))
            return;

        if (!vm.LoadBms(path))
        {
            await ConfirmWindow.ShowMessageAsync(this, $"파일을 열지 못했습니다.\n\n{vm.LastErrorMessage}", "열기 실패");
            return;
        }

        // 탐색기로 연 차트는 보통 곡 폴더 안에 있어서, 같은 폴더의 음원·영상도 함께 붙인다.
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
            await LoadCompanionMediaAsync(vm, folder);
    }

    private void OnClearOggClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.ClearOgg();
    }

    private void OnClearVideoClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.ClearVideo();
    }

    private async void OnOpenFileClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "BMS 파일 선택",
                SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("BMS 차트 파일") { Patterns = PickerPatterns(BmsExtensions) },
                },
            });

            var path = files.FirstOrDefault()?.TryGetLocalPath();
            if (path is null || _isWindowClosed)
                return;

            // 확인은 열 파일을 고른 뒤에 받는다. (폴더 열기와 같은 이유)
            if (!await vm.ConfirmDiscardIfNeededAsync("현재 작업 중인 내용이 모두 사라집니다.\n파일을 열까요?") || _isWindowClosed)
                return;

            if (!vm.LoadBms(path))
            {
                await ConfirmWindow.ShowMessageAsync(this, $"파일을 열지 못했습니다.\n\n{vm.LastErrorMessage}", "열기 실패");
                return;
            }

            RememberFolder(path);

            // 끌어다 놓기·탐색기 열기와 똑같이 같은 폴더의 음원·영상을 붙인다.
            // 예전에는 이 경로만 빠져서, 다른 곡을 대화상자로 열면 앞 곡의 음원과 파형이 그대로 남아
            // 새 차트를 남의 음원에 맞춰 편집하게 됐다. 같은 음원이 이미 물려 있으면 다시 풀지 않는다.
            if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
                await LoadCompanionMediaAsync(vm, folder);
        }
        catch (Exception ex)
        {
            Log(ex, "BMS 파일 열기");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    private async void OnSaveFileClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var path = vm.CurrentFilePath ?? await PickSavePathAsync(vm);
            if (path is null || _isWindowClosed)
                return;

            await SaveAndReportAsync(vm, path);
        }
        catch (Exception ex)
        {
            Log(ex, "BMS 저장");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    private async void OnSaveFileAsClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var path = await PickSavePathAsync(vm);
            if (path is null || _isWindowClosed)
                return;

            await SaveAndReportAsync(vm, path);
        }
        catch (Exception ex)
        {
            Log(ex, "BMS 다른 이름으로 저장");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    // 저장은 조용히 실패하면 안 된다. 실패하면 사유까지 보여준다.
    // 저장은 됐지만 알려야 할 것(인코딩을 UTF-8로 물린 경우)도 여기서 보여준다.
    private async Task SaveAndReportAsync(MainWindowViewModel vm, string path)
    {
        if (!vm.SaveBms(path))
        {
            await ConfirmWindow.ShowMessageAsync(this, $"저장하지 못했습니다.\n\n{vm.LastErrorMessage}", "저장 실패");
            return;
        }

        RememberFolder(path);
        if (vm.LastWarningMessage is { } warning)
            await ConfirmWindow.ShowMessageAsync(this, warning, "저장 완료");
    }

    private async Task<string?> PickSavePathAsync(MainWindowViewModel vm)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "BMS 파일로 저장",
            SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
            DefaultExtension = "bms",
            SuggestedFileName = ToSafeFileName(vm.Title),
            FileTypeChoices = new[]
            {
                new FilePickerFileType("BMS 차트 파일") { Patterns = PickerPatterns(BmsExtensions) },
            },
        });

        return file?.TryGetLocalPath();
    }

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    // 곡 제목을 파일명으로 쓸 수 있게 다듬는다.
    //
    // 예전에는 제목을 그대로 넘겨서, `:` `?` `/` 같은 글자가 든 제목이면
    // 저장 대화상자가 걸렸다. 곡 제목에는 흔한 글자들이다.
    internal static string ToSafeFileName(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return "chart";

        // GetInvalidFileNameChars 는 부를 때마다 배열을 새로 만든다. 글자마다 부르지 않는다.
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(title.Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c).ToArray()).Trim(' ', '.');

        // 전부 걸러졌거나 점·공백만 남은 경우.
        if (safe.Length == 0)
            return "chart";

        // Windows 예약 장치명(확장자 앞 부분 기준, 예: CON, NUL, CON.mix, COM1 .bms)은 저장 대화상자/파일 생성이 실패한다.
        var dot = safe.IndexOf('.');
        var stem = (dot >= 0 ? safe[..dot] : safe).TrimEnd(' ');
        if (ReservedDeviceNames.Contains(stem))
            return "_" + safe;

        return safe;
    }

    internal async Task LoadFolderMediaAsync(MainWindowViewModel vm, string folderPath)
    {
        RememberFolder(folderPath);
        var folderName = new DirectoryInfo(folderPath).Name;
        string[] candidates;
        try
        {
            candidates = FindFilesInFolder(folderPath, BmsExtensions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (_isWindowClosed)
                return;
            // 권한이 없거나 고른 사이 지워진 폴더. 예전에는 이 예외가 버튼·끌어다 놓기 처리기의 catch 까지 올라가
            // 오류 기록에만 남고 화면에는 아무것도 뜨지 않아, 폴더를 열었는데 왜 아무 일도 없는지 알 수 없었다.
            Log(ex, "폴더 열기");
            await ConfirmWindow.ShowMessageAsync(
                this,
                $"폴더를 읽지 못했습니다.\n\n{folderPath}\n\n{ex.Message}\n\n" +
                "지금 작업 중인 차트를 그대로 두었습니다. 음원·영상도 바꾸지 않았습니다.",
                "폴더 열기");
            return;
        }

        if (_isWindowClosed)
            return;

        if (candidates.Length == 0)
        {
            await ConfirmWindow.ShowMessageAsync(
                this,
                $"이 폴더에 BMS 차트가 없습니다.\n\n{folderPath}\n\n" +
                "지금 작업 중인 차트를 그대로 두었습니다. 음원·영상도 바꾸지 않았습니다.",
                "폴더 열기");
            return;
        }

        // 확인은 **열 차트가 있다는 걸 안 뒤에** 받는다. 먼저 물으면, 차트가 없는 폴더에서도
        // "버리시겠습니까"에 답하게 되고 그다음에 "차트가 없어 그대로 뒀다"를 보게 된다.
        //
        // 폴더 열기 버튼과 폴더 끌어다 놓기가 모두 이 길을 지난다. 예전에는 버튼 쪽에서만 물어서,
        // 폴더를 창에 끌어다 놓으면 저장 안 한 작업이 확인 없이 통째로 사라졌다.
        if (!await vm.ConfirmDiscardIfNeededAsync("현재 작업 중인 내용이 모두 사라집니다.\n폴더를 열까요?"))
            return;

        var bmsPath = PickByFolderName(candidates, folderName);

        if (!vm.LoadBms(bmsPath))
        {
            await ConfirmWindow.ShowMessageAsync(this, $"차트를 열지 못했습니다.\n\n{vm.LastErrorMessage}", "열기 실패");
            return;
        }

        // 여는 동안 문서 안내가 비워지므로 연 뒤에 덧붙인다. 예전에는 연 **앞에** 경고를 넣어서
        // 아무 데도 뜨지 않고 다음 저장이 지웠다.
        if (candidates.Length > 1 && !IsNamedAfterFolder(bmsPath, folderName))
            vm.AddDocumentNotice($"폴더에 차트가 {candidates.Length}개라 '{Path.GetFileName(bmsPath)}'를 열었습니다");

        await LoadCompanionMediaAsync(vm, folderPath);
    }

    // 차트와 같은 폴더의 음원·영상을 붙인다. 파일·폴더 열기, 끌어다 놓기, 탐색기 열기, 자동 저장본 복구가 같이 쓴다.
    private async Task LoadCompanionMediaAsync(MainWindowViewModel vm, string folderPath)
    {
        var document = vm.DocumentGeneration;

        var oggPath = await Task.Run(() => FindBestFile(folderPath, OggExtensions));
        if (_isWindowClosed || vm.DocumentGeneration != document)
            return;

        if (oggPath is null)
        {
            vm.ClearOgg();
        }
        // 같은 곡 폴더의 다른 난이도 차트를 열 때는 음원이 그대로다. 5분짜리 곡이면 다시 푸는 데 수 초가 걸린다.
        // 파일이 그 사이 바뀌었으면(DAW 에서 다시 뽑았으면) IsSameOggLoaded 가 false 라 새로 읽는다.
        else if (!vm.IsSameOggLoaded(oggPath) && await vm.LoadOggAsync(oggPath) == OggLoadResult.Failed && !_isWindowClosed)
        {
            await ConfirmWindow.ShowMessageAsync(this, $"OGG를 불러오지 못했습니다.\n\n{vm.LastErrorMessage}", "OGG 로드 실패");
        }

        // 음원을 읽는 사이 다른 문서를 열었으면 이 폴더의 영상도 붙이지 않는다.
        // 안 그러면 뒤에 연 폴더의 영상을 앞 폴더의 것이 덮어쓴다.
        if (_isWindowClosed || vm.DocumentGeneration != document)
            return;

        var videoPath = await Task.Run(() => FindBestFile(folderPath, VideoExtensions));
        if (_isWindowClosed || vm.DocumentGeneration != document)
            return;

        if (videoPath is not null)
            vm.LoadVideo(videoPath);
        else
            vm.ClearVideo();
    }

    // 폴더 안에서 이 확장자들을 가진 파일을 이름 순으로. 폴더 열기와 동반 미디어 찾기가 같이 쓴다.
    // 맥이 USB·네트워크 폴더에 남기는 부속 파일(._song.ogg)은 뺀다. 확장자가 진짜와 같고 이름 순 맨 앞이라 진짜 대신 골라진다.
    internal static string[] FindFilesInFolder(string folderPath, IEnumerable<string> extensions) =>
        Directory.EnumerateFiles(folderPath)
            .Where(path => HasExtension(path, extensions) && !Path.GetFileName(path).StartsWith("._", StringComparison.Ordinal))
            .OrderBy(path => Path.GetFileName(path), StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

    // 곡 폴더 이름과 같은 이름의 파일이 있으면 그것을, 없으면 이름 순으로 첫 파일을 고른다.
    private static string PickByFolderName(string[] candidates, string folderName) =>
        candidates.FirstOrDefault(path => IsNamedAfterFolder(path, folderName)) ?? candidates[0];

    private static bool IsNamedAfterFolder(string path, string folderName) =>
        string.Equals(Path.GetFileNameWithoutExtension(path), folderName, StringComparison.OrdinalIgnoreCase);

    private static string? FindBestFile(string folderPath, IEnumerable<string> extensions)
    {
        var candidates = FindFilesInFolder(folderPath, extensions);
        return candidates.Length == 0 ? null : PickByFolderName(candidates, new DirectoryInfo(folderPath).Name);
    }

    private async void OnAddWavClick(object? sender, RoutedEventArgs e)
    {
        if (_isWindowClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "WAV 파일 선택",
                SuggestedStartLocation = await GetSuggestedFolderAsync(vm),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("WAV 오디오") { Patterns = new[] { "*.wav" } },
                },
            });

            var path = files.FirstOrDefault()?.TryGetLocalPath();
            if (path is null || _isWindowClosed)
                return;

            // 예전에는 실패해도 아무 표시가 없어서, 키음이 한도를 넘으면 조용히 아무 일도 안 났다.
            RememberFolder(path);
            if (!vm.AddWav(path) && !_isWindowClosed)
                await ConfirmWindow.ShowMessageAsync(this, $"키음을 추가하지 못했습니다.\n\n{vm.LastErrorMessage}", "키음 추가 실패");
        }
        catch (Exception ex)
        {
            Log(ex, "키음 추가");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }
}
