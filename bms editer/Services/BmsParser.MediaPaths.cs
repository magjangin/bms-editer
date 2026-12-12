using System;
using System.Collections.Generic;
using System.IO;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 하위 폴더 색인의 한계. 곡 폴더의 키음은 많아야 두세 단계 아래 있고 수천 개를 넘지 않는다.
    //
    // 한계가 없을 때는 바탕 화면·다운로드·드라이브 루트에 둔 차트를 열면(그리고 키음 하나라도
    // 적힌 자리에 없으면) 그 아래 디스크 전체를 훑었다. 열기는 UI 스레드에서 돌아서 그동안 창이 멈췄다.
    internal const int MediaIndexMaxDepth = 4;
    internal const int MediaIndexMaxFiles = 20000;

    private static Dictionary<string, string> BuildFileNameIndex(string directory)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(directory))
            return index;

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = MediaIndexMaxDepth,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        try
        {
            var visited = 0;
            foreach (var path in Directory.EnumerateFiles(directory, "*", options))
            {
                if (++visited > MediaIndexMaxFiles)
                    break;

                try
                {
                    var fileName = Path.GetFileName(path);
                    if (!string.IsNullOrEmpty(fileName) && !index.ContainsKey(fileName))
                        index[fileName] = path;
                }
                catch
                {
                    // 개별 파일명 해석 실패 시 다음 파일로 계속 진행
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"색인 생성 중 오류: {ex.Message}");
        }

        return index;
    }

    // 차트 폴더의 파일 존재 확인을 한 곳에서 한다.
    //
    // 예전에는 #WAV 한 줄마다 File.Exists 를 불렀고, 인코딩을 가릴 때(CP932·CP949 각각)도 같은 확인을
    // 되풀이해서 키음 1,700개짜리 차트 하나를 여는 데 파일 시스템 호출이 5천 번을 넘었다. 열기는 UI 스레드에서
    // 돌아서 네트워크 드라이브·HDD 에서는 그동안 창이 멈췄다. 이제 차트 폴더 바로 아래 파일 이름을 한 번만
    // 나열해 두고, 폴더 구분자가 없는 이름은 그 목록에서 찾는다.
    //
    // 목록은 실제 파일 이름이라 "목록에 있다 = File.Exists 가 참" 이다. 목록에 없을 때는 대부분 정말 없지만,
    // Windows 는 8.3 짧은 이름(KEYSOU~1.WAV)과 끝의 점을 File.Exists 에서 받아 주므로 그 모양일 때만
    // 예전처럼 직접 확인한다. 하위 폴더가 적힌 경로나 목록을 못 만든 경우도 예전처럼 File.Exists 로 간다.
    private sealed class MediaLookup
    {
        private readonly Lazy<HashSet<string>?> _topLevelNames;

        public MediaLookup(string directory)
        {
            Directory = directory;
            Index = new Lazy<Dictionary<string, string>>(() => BuildFileNameIndex(directory));
            _topLevelNames = new Lazy<HashSet<string>?>(() => ListTopLevelNames(directory));
        }

        public string Directory { get; }

        // 하위 폴더까지 훑은 파일 이름 색인. 적힌 자리에 없을 때만 만든다.
        public Lazy<Dictionary<string, string>> Index { get; }

        // relativePath 가 차트 폴더 기준으로 있는 파일인지.
        public bool Exists(string relativePath)
        {
            if (IsPlainName(relativePath) && _topLevelNames.Value is { } names)
            {
                if (names.Contains(relativePath))
                    return true;

                if (!NeedsDirectCheck(relativePath))
                    return false;
            }

            // 폴더가 빈 문자열이면 Path.Combine 이 이름만 돌려줘 예전처럼 현재 폴더 기준으로 확인한다.
            return File.Exists(Path.Combine(Directory, relativePath));
        }

        private static bool IsPlainName(string path) =>
            path.Length > 0
            && path.IndexOfAny(PathSeparators) < 0
            && path is not ("." or "..");

        private static bool NeedsDirectCheck(string name) =>
            name.Contains('~') || name.EndsWith('.') || name.EndsWith(' ');

        private static HashSet<string>? ListTopLevelNames(string directory)
        {
            if (directory.Length == 0 || !System.IO.Directory.Exists(directory))
                return null;

            try
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // AttributesToSkip 의 기본값은 숨김·시스템 파일을 건너뛴다. File.Exists 는 그것도 있다고 하므로 맞춘다.
                var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
                foreach (var path in System.IO.Directory.EnumerateFiles(directory, "*", options))
                    names.Add(Path.GetFileName(path));

                return names;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // 목록을 못 만들면 예전처럼 하나씩 확인한다.
                return null;
            }
        }
    }

    private static readonly char[] PathSeparators = ['/', '\\', ':'];

    // guessed: 적힌 자리에 파일이 없어서 같은 이름을 하위 폴더에서 찾아 붙였는지.
    // 부르는 쪽이 이 결과를 저장 파일에 박지 않도록 구분해서 알려준다.
    // exists: 고른 경로에 파일이 있는지 이미 확인했으면 그 결과, 확인하지 않았으면 null.
    // 키음 목록 항목(BmsWavItem)이 같은 확인을 키음마다 File.Exists 로 또 하지 않게 넘겨준다.
    private static string ResolveMediaPath(
        string baseDirectory, string mediaPath, MediaLookup media, out bool guessed, out bool? exists)
    {
        guessed = false;
        exists = null;
        var fileNameIndex = media.Index;

        try
        {
            if (Path.IsPathRooted(mediaPath))
                return mediaPath;

            // 절대 경로(GetFullPath)는 고른 자리에만 만든다. 키음 대부분이 다른 확장자·하위 폴더에서 찾아지는
            // 차트에서 후보마다 만들던 경로 문자열이 열기 시간의 상당 부분이었다.
            if (media.Exists(mediaPath))
            {
                exists = true;
                return Path.GetFullPath(Path.Combine(baseDirectory, mediaPath));
            }

            // BMS 플레이어(LR2·beatoraja 등)는 #WAV 에 .wav 라고 적혀 있어도 같은 이름의 .ogg 를 쓴다.
            // 배포용으로 키음을 OGG 로 바꾸면서 차트는 그대로 두는 일이 흔해서, 이걸 안 하면 키음이 전부 빠진다.
            foreach (var alternate in AlternateAudioNames(mediaPath))
            {
                if (media.Exists(alternate))
                {
                    guessed = true;
                    exists = true;
                    return Path.GetFullPath(Path.Combine(baseDirectory, alternate));
                }
            }

            var fileName = Path.GetFileName(mediaPath);
            if (!string.IsNullOrEmpty(fileName))
            {
                // 색인은 실제로 나열한 파일만 담는다.
                if (fileNameIndex.Value.TryGetValue(fileName, out var indexedPath))
                {
                    guessed = true;
                    exists = true;
                    return indexedPath;
                }

                foreach (var alternate in AlternateAudioNames(fileName))
                {
                    if (fileNameIndex.Value.TryGetValue(alternate, out var alternateIndexed))
                    {
                        guessed = true;
                        exists = true;
                        return alternateIndexed;
                    }
                }
            }

            // 적힌 자리·다른 확장자·하위 폴더 어디에도 없었다. 적힌 자리는 위 media.Exists 가 이미 확인했다.
            exists = false;
            return Path.GetFullPath(Path.Combine(baseDirectory, mediaPath));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return mediaPath;
        }
    }

    // 키음 디코더가 읽을 수 있는 다른 확장자로 바꾼 이름. 오디오 확장자가 아니면 아무것도 내지 않는다.
    private static readonly string[] InterchangeableAudioExtensions = [".wav", ".ogg"];

    internal static IEnumerable<string> AlternateAudioNames(string mediaPath)
    {
        var extension = Path.GetExtension(mediaPath);
        if (Array.FindIndex(InterchangeableAudioExtensions, e => e.Equals(extension, StringComparison.OrdinalIgnoreCase)) < 0)
            yield break;

        foreach (var alternate in InterchangeableAudioExtensions)
        {
            if (!alternate.Equals(extension, StringComparison.OrdinalIgnoreCase))
                yield return Path.ChangeExtension(mediaPath, alternate);
        }
    }
}
