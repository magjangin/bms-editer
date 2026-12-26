using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace bms_editer.Services;

// 예상하지 못한 예외를 파일로 남기는 곳. (알려진 문제 S-2)
//
// 예전에는 Program.Main 의 catch 가 exe 폴더에 crash.log 를 썼다. 쓸 수 없는 폴더면
// 그 쓰기가 다시 예외를 던져 원래 예외를 가렸고, 로그도 안 남았다.
// 이제 %LocalAppData%\rhythm bms editer\logs 에 한 건씩 따로 쓰고, 여기서는 절대 던지지 않는다.
public static class ErrorLog
{
    // 오래된 기록은 지운다. 매 프레임 터지는 예외가 있어도 폴더가 끝없이 커지지 않게.
    public const int KeepCount = 30;

    // 기록 한 건에 담을 예외 글자 수 상한. 깊게 중첩된 AggregateException 이나 수 MB 짜리 메시지(파일 내용을
    // 통째로 담은 파서 예외 등)가 오면 기록 한 건이 수십 MB 가 되어, 쓰는 동안 UI 가 멈추고 30건이면 디스크를 먹었다.
    // 앞부분(예외 종류·메시지·가장 안쪽 호출)만으로 원인을 찾을 수 있으므로 넘치는 꼬리는 자른다.
    public const int MaxExceptionChars = 256 * 1024;

    // 같은 예외가 연달아 터지면(타이머·렌더마다) 이 시간 안에서는 한 번만 쓴다.
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(5);

    private static readonly object Gate = new();
    private static string? _lastSignature;
    private static DateTime _lastWrittenAt;

    public static string? Write(Exception exception, string source) =>
        Write(AppDataPaths.Logs, exception, source);

    // 쓴 파일 경로를 돌려준다. 같은 예외를 방금 썼거나 쓰기에 실패하면 null.
    public static string? Write(string directory, Exception exception, string source)
    {
        try
        {
            var now = DateTime.Now;
            var signature = $"{directory}|{source}|{exception.GetType().FullName}|{exception.Message}|{exception.StackTrace}";

            lock (Gate)
            {
                if (signature == _lastSignature && now - _lastWrittenAt < RepeatWindow)
                    return null;

                _lastSignature = signature;
                _lastWrittenAt = now;
            }

            Directory.CreateDirectory(directory);

            // 예외가 줄줄이 터지면 같은 밀리초에 여러 건이 온다. CreateNew 로 다중 스레드 경합 없이 고유 파일을 만든다.
            var stem = $"error-{now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";
            var contentBytes = new UTF8Encoding(false).GetBytes(Format(exception, source, now));
            string? path = null;
            for (var i = 1; i <= 1000; i++)
            {
                var candidate = i == 1
                    ? Path.Combine(directory, stem + ".log")
                    : Path.Combine(directory, $"{stem}-{i}.log");
                try
                {
                    using var stream = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    stream.Write(contentBytes, 0, contentBytes.Length);
                    path = candidate;
                    break;
                }
                catch (IOException) when (File.Exists(candidate))
                {
                    continue;
                }
            }

            if (path is null)
                return null;

            Prune(directory);
            return path;
        }
        catch
        {
            // 기록하다 실패했다고 원래 문제를 덮으면 안 된다.
            return null;
        }
    }

    private static string Format(Exception exception, string source, DateTime now)
    {
        var version = typeof(ErrorLog).Assembly.GetName().Version?.ToString() ?? "?";

        var sb = new StringBuilder();
        sb.AppendLine($"시각: {now:yyyy-MM-dd HH:mm:ss.fff}");
        sb.AppendLine($"어디서: {source}");
        sb.AppendLine($"앱 버전: {version}");
        sb.AppendLine($"OS: {Environment.OSVersion}");
        sb.AppendLine($".NET: {Environment.Version}");
        sb.AppendLine();
        var text = exception.ToString();
        if (text.Length > MaxExceptionChars)
        {
            sb.Append(text, 0, MaxExceptionChars);
            sb.AppendLine();
            sb.AppendLine($"... (기록이 너무 길어 {text.Length - MaxExceptionChars:N0}자를 생략했습니다)");
        }
        else
        {
            sb.AppendLine(text);
        }

        return sb.ToString();
    }

    private static void Prune(string directory)
    {
        // 기록할 때마다 불린다. 보존 개수 이하면 정렬·삭제할 것이 없으니 이름만 세고 끝낸다.
        var files = new DirectoryInfo(directory).GetFiles("error-*.log");
        if (files.Length <= KeepCount)
            return;

        // 파일 이름이 시각 순이라 이름 내림차순 = 최신 순이다.
        Array.Sort(files, static (a, b) => string.CompareOrdinal(b.Name, a.Name));

        for (var i = KeepCount; i < files.Length; i++)
        {
            var file = files[i];
            try
            {
                file.Delete();
            }
            catch
            {
                // 다음 기록 때 다시 지운다.
            }
        }
    }
}
