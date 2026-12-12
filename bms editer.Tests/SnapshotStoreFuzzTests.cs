using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 복구 저장소의 세션·메타데이터 JSON 은 앱이 죽는 순간이나 디스크가 가득 찬 순간에 쓰다 만 채로 남을 수 있고,
// 사용자가 폴더를 손으로 정리하다 망가뜨릴 수도 있다. 앱은 시작할 때 이것들을 읽으므로(FindAbandonedSessions),
// 여기서 예외가 새면 창이 뜨기 전에 죽는다. 무엇이 들어 있든 읽기·정리·새로 쓰기는 예외 없이 지나가야 한다.
public sealed class SnapshotStoreFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 50;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bms-snapfuzz-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private static readonly string[] OddPaths =
    [
        "", " ", "\\0", "C:", "CON", "..\\..\\x", "a<b>|c", "\\\\?\\C:\\없는\\곳.bms", "\\\\server\\share\\a.bms",
        "C:\\" + new string('a', 5000), "nul.bms", "C:\\Windows\\win.ini",
    ];

    private static readonly string[] OddJson =
    [
        "", "null", "{", "[]", "123", "\"x\"", "{\"SnapshotPath\":123}", "{\"SnapshotPath\":null}", "{\"SnapshotPath\":[]}",
        "{\"Kind\":999,\"CodePage\":-5,\"SavedAtUtc\":\"x\"}", "{\"Kind\":\"Auto\"}", "{\"CodePage\":2147483647,\"HasPreamble\":\"yes\"}",
        "{\"SavedAtUtc\":\"9999-12-31T23:59:59\",\"CodePage\":65001}", "{\"SavedAtUtc\":\"0001-01-01T00:00:00\",\"CodePage\":0}",
        "{\"OriginalPath\":\"" + new string('b', 3000) + "\"}",
    ];

    [Fact]
    public void 깨진_세션과_메타데이터가_있어도_복구_저장소는_예외를_내지_않는다()
    {
        var reads = 0;
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var root = Path.Combine(_root, seed.ToString());
            var song = Path.Combine(root, "song", "hwa2.bms");
            Directory.CreateDirectory(Path.GetDirectoryName(song)!);

            var other = new DocumentSnapshotStore(root, "1-1", isSessionAlive: _ => false);
            for (var i = random.Next(1, 5); i > 0; i--)
            {
                var info = other.WriteSnapshot(random.Next(3) == 0 ? null : song, "#TITLE a\n", Encoding.UTF8);
                other.UpdateSession(info);
            }

            var sessions = Path.Combine(root, "sessions");
            for (var i = random.Next(0, 4); i > 0; i--)
                File.WriteAllText(Path.Combine(sessions, $"{random.Next(2, 99)}-{random.Next()}.json"),
                    "{\"SnapshotPath\":\"" + OddPaths[random.Next(OddPaths.Length)].Replace("\\", "\\\\") + "\"}");

            var files = Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).ToList();
            for (var i = random.Next(1, 4); i > 0 && files.Count > 0; i--)
            {
                var file = files[random.Next(files.Count)];
                if (random.Next(3) == 0)
                {
                    var junk = new byte[random.Next(0, 64)];
                    random.NextBytes(junk);
                    File.WriteAllBytes(file, junk);
                }
                else
                {
                    File.WriteAllText(file, OddJson[random.Next(OddJson.Length)]);
                }
            }

            var store = new DocumentSnapshotStore(root, "0-0", isSessionAlive: _ => false, utcNow: () => DateTime.UtcNow.AddDays(random.Next(0, 60)));
            try
            {
                foreach (var session in store.FindAbandonedSessions())
                {
                    reads++;
                    _ = session.Snapshot.GetEncoding();
                    _ = File.ReadAllBytes(session.Snapshot.SnapshotPath);
                    store.DismissSession(session);
                }

                foreach (var kind in Enum.GetValues<SnapshotKind>())
                {
                    foreach (var info in store.ListSnapshots(song, kind).Concat(store.ListSnapshots(null, kind)))
                        _ = info.GetEncoding();
                }

                store.PruneOldDocuments();
                store.BeginSession();
                store.UpdateSession(store.WriteSnapshot(song, "#TITLE b\n", Encoding.UTF8));
                store.EndSession();
            }
            catch (Exception ex)
            {
                Assert.Fail($"씨앗 {seed}: {ex.GetType().Name} {ex.Message}\n{ex.StackTrace}");
            }
        }

        Assert.True(reads > 0, "되살릴 세션을 한 번도 찾지 못해 읽기 경로를 거의 못 봤다");
    }
}
