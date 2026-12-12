using System;
using System.IO;

namespace bms_editer.Services;

// 앱이 스스로 만드는 파일(오류 기록·자동 저장·WebView2 캐시)을 두는 곳.
//
// exe 옆에 두면 Program Files 처럼 쓸 수 없는 곳에 설치됐을 때 쓰기부터 실패한다.
// 사용자마다 늘 쓸 수 있는 %LocalAppData% 아래로 모은다.
public static class AppDataPaths
{
    internal const string FolderName = "rhythm bms editer";
    internal const string LegacyFolderName = "bms editer";

    private static readonly Lazy<string> ResolvedRoot = new(() =>
        ResolveRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.GetTempPath()));

    public static string Root => ResolvedRoot.Value;

    // 앱 데이터 폴더를 정한다. 기준 폴더를 인자로 받아 테스트에서 실제 %LocalAppData% 를 건드리지 않는다.
    //
    // 서비스 계정·일부 샌드박스·프로필이 망가진 계정에서는 GetFolderPath 가 빈 문자열을 돌려준다.
    // 예전에는 그대로 Path.Combine 해서 "rhythm bms editer" 라는 상대 경로가 되었고,
    // 자동 저장·오류 기록이 현재 폴더(exe 폴더나 바탕화면 등 그때그때 다른 곳)에 흩어졌다.
    // 절대 경로가 아니면 임시 폴더 아래로 보낸다. 그곳마저 비어 있으면 exe 폴더를 마지막으로 쓴다.
    internal static string ResolveRoot(string? localAppData, string? fallbackBase)
    {
        var baseDirectory = IsUsableBase(localAppData) ? localAppData!
            : IsUsableBase(fallbackBase) ? fallbackBase!
            : AppContext.BaseDirectory;

        var newRoot = Path.Combine(baseDirectory, FolderName);
        var legacyRoot = Path.Combine(baseDirectory, LegacyFolderName);

        // 기존 bms editer 폴더가 있고 새 rhythm bms editer 폴더가 없으면 최초 1회 마이그레이션
        if (!Directory.Exists(newRoot) && Directory.Exists(legacyRoot))
        {
            try
            {
                Directory.Move(legacyRoot, newRoot);
            }
            catch
            {
                return Directory.Exists(newRoot) ? newRoot : legacyRoot;
            }
        }
        return newRoot;
    }

    private static bool IsUsableBase(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path);

    public static string Logs => Path.Combine(Root, "logs");

    public static string Recovery => Path.Combine(Root, "recovery");
}
