using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 무작위로 만든 차트를 열고 → 저장하고 → 다시 열어도 노트·보존줄이 그대로인지 본다.
//
// 사람이 떠올린 경우만 확인하면 여러 조건이 겹친 자리(갈래 안 + 3자리 번호 + 깨진 줄 등)를 놓친다.
// 씨앗이 정해져 있어 늘 같은 차트가 나온다. 실패하면 그 차트 전문이 메시지에 찍힌다.
public sealed class ChartFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 300;

    // 첫 씨앗. 이미 돌려 본 씨앗(1~20000)을 건너뛰고 새 차트를 보고 싶을 때 준다(예: BMS_FUZZ_START=20001).
    // 실패 메시지의 씨앗 번호를 그대로 주고 BMS_FUZZ_ROUNDS=1 로 돌리면 그 차트 하나만 다시 본다.
    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private readonly string _dir = Directory.CreateTempSubdirectory("bms-fuzz-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void 무작위_차트를_저장하고_다시_열어도_내용이_같다() => RoundTrip(extended: false);

    // 위 시험의 씨앗별 차트는 문서에 적힌 재현 번호라 그대로 둔다. 여기서는 그 생성기가 안 만드는 것
    // (#ARTIST 등 나머지 헤더, 소문자 헤더·데이터, 탭·끝 공백, #ELSEIF, 2P·롱노트 채널, 세 자리 마디)을 섞는다.
    [Fact]
    public void 헤더와_표기가_다양한_무작위_차트도_저장하고_다시_열면_같다() => RoundTrip(extended: true);

    // 손으로 쓰거나 다른 에디터가 만든 차트의 흔한 오류: 닫히지 않은 블록, 짝 없는 #ENDIF·#ENDSW,
    // #RANDOM 없는 #IF, 홀수 길이·아주 긴 데이터, ; 와 // 주석, 빈 값 헤더.
    [Fact]
    public void 블록이_깨지거나_줄이_이상한_무작위_차트도_저장하고_다시_열면_같다() => RoundTrip(extended: true, malformed: true);

    private void RoundTrip(bool extended, bool malformed = false)
    {
        var compared = 0;
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var source = BuildChart(new Random(seed), extended, malformed);
            try
            {
                var first = Open(source);

                // 위치까지 똑같은 두 노트는 저장할 때 뒤의 것만 남기는 것이 정해진 동작이다(BmsWriter.FillSlots).
                if (first.Chart.Notes.GroupBy(n => (n.Measure, n.LaneId, n.BranchId, n.Position)).Any(g => g.Count() > 1))
                    continue;

                compared++;
                var saved = Save(first);
                var second = Open(saved);

                Assert.Equal(Describe(first), Describe(second));
                Assert.Equal(saved, Save(second));
            }
            catch (Exception ex)
            {
                Assert.Fail($"씨앗 {seed}: {ex.GetType().Name} {ex.Message}\n--- 차트 ---\n{source}");
            }
        }

        Assert.True(compared > Rounds / 2, $"{Rounds}개 중 {compared}개만 견줬습니다.");
    }

    private BmsParseResult Open(string text)
    {
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return BmsParser.Parse(path);
    }

    private string Save(BmsParseResult r)
    {
        var h = r.Chart.Header;
        return BmsWriter.Write(
            r.Chart, h.Title, h.Artist, h.Genre, r.Bpm, h.Player - 1, h.Rank, h.Level, r.WavItems, Path.Combine(_dir, "chart.bms"));
    }

    // 저장 전후로 같아야 하는 것: 노트, 키음 표, 마디 길이, BPM 변화, 보존줄.
    // 갈래 번호는 열 때마다 새로 매기므로 비교하지 않는다. 대신 "한 갈래에 같이 있던 것들"이
    // 그대로 한 갈래에 있는지를 본다.
    private static string Describe(BmsParseResult r)
    {
        var c = CultureInfo.InvariantCulture;
        var h = r.Chart.Header;
        var lines = new List<string>
        {
            $"BPM {r.Bpm.ToString("R", c)} 제목 {h.Title}",
            string.Format(c, "작곡 {0} 장르 {1} 플레이어 {2} 랭크 {3} 레벨 {4} 오프셋 {5:R}", h.Artist, h.Genre, h.Player, h.Rank, h.Level, h.AudioOffsetMs),
        };
        var width = WavKey.WidthOf(r.Chart);

        var notes = r.Chart.Notes.Select(n => (n.BranchId, Text: string.Format(
            c, "노트 {0}:{1}:{2:0.000000}:{3}", n.Measure, n.LaneId, n.Position, n.WavKey.PadLeft(width, '0'))));
        var raws = r.Chart.PreservedLines.Select(p => (p.BranchId, Text: p.Wav is null
            ? "보존 " + p.Text
            : $"갈래 키음 {p.Wav.Key.PadLeft(width, '0')} {p.Wav.SourceText}"));
        lines.AddRange(notes.Concat(raws)
            .GroupBy(x => x.BranchId)
            .Select(g => (g.Key == 0 ? "[블록 밖]\n" : "[갈래]\n") + string.Join("\n", g.Select(x => x.Text).Order(StringComparer.Ordinal)))
            .Order(StringComparer.Ordinal));
        lines.AddRange(r.WavItems
            .GroupBy(w => w.Key.PadLeft(width, '0')).Select(g => $"키음 {g.Key} {g.Last().SourceText}").Order(StringComparer.Ordinal));
        lines.AddRange(r.Chart.MeasureLengths
            .Select(m => string.Format(c, "길이 {0}={1:R}", m.Key, m.Value)).Order(StringComparer.Ordinal));
        lines.AddRange(r.Chart.BpmChanges
            .Select(b => string.Format(c, "변속 {0}:{1:0.000000}={2:R}", b.Measure, b.Position, b.Bpm)).Order(StringComparer.Ordinal));

        return string.Join("\n", lines);
    }

    private static string BuildChart(Random random, bool extended = false, bool malformed = false)
    {
        var threeDigits = random.Next(4) == 0;
        var text = new List<string> { "#TITLE fuzz", $"#BPM {random.Next(60, 300)}" };

        string Key() => WavKey.Format(random.Next(1, 40), threeDigits ? 3 : 2);
        string Data(int slots)
        {
            var empty = new string('0', threeDigits ? 3 : 2);
            return string.Concat(Enumerable.Range(0, slots).Select(_ => random.Next(3) == 0 ? Key() : empty));
        }

        string Line()
        {
            var measure = random.Next(0, 12).ToString("000", CultureInfo.InvariantCulture);
            if (malformed && random.Next(4) == 0)
                return MalformedLine();

            if (extended && random.Next(3) == 0)
                return ExtendedLine();

            return random.Next(22) switch
            {
                0 => $"#WAV{Key()} 폴더/키음{random.Next(9)}.wav",
                1 => $"#WAV{Key()} a b.wav",
                2 => $"#BMP{random.Next(1, 9):00} bg.png",
                3 => $"#BPM{random.Next(1, 9):00} {random.Next(50, 400)}.5",
                4 => $"#STOP{random.Next(1, 9):00} 48",
                5 => $"#{measure}02:{(random.Next(1, 8) / 4.0).ToString(CultureInfo.InvariantCulture)}",
                6 => $"#{measure}03:{random.Next(40, 255):X2}00",
                7 => $"#{measure}08:{random.Next(1, 9):00}00",
                8 => $"#{measure}01:{Data(random.Next(1, 9))}",
                9 => $"#{measure}51:{Data(4)}",
                10 => "* 설명 줄 " + random.Next(100),
                11 => random.Next(5) switch { 0 => "#", 1 => "#WAV", 2 => $"#{measure}13:", 3 => $"#{measure}13:0", _ => "#" + measure + "1" },
                12 => "#TOTAL 300",
                13 => "#UNKNOWN 값 " + random.Next(9),
                _ => $"#{measure}{new[] { "13", "14", "15", "16", "18", "11" }[random.Next(6)]}:{Data(new[] { 1, 2, 3, 4, 6, 8, 12, 16, 7 }[random.Next(9)])}",
            };
        }

        string ExtendedLine()
        {
            var measure = (random.Next(4) == 0 ? random.Next(100, 999) : random.Next(0, 12)).ToString("000", CultureInfo.InvariantCulture);
            var ws = random.Next(3) switch { 0 => "\t", 1 => "  ", _ => " " };
            return random.Next(14) switch
            {
                0 => $"#ARTIST{ws}작곡 {random.Next(9)}",
                1 => $"#GENRE{ws}장르{random.Next(9)}",
                2 => $"#PLAYER{ws}{random.Next(1, 4)}",
                3 => $"#RANK{ws}{random.Next(0, 4)}",
                4 => $"#PLAYLEVEL{ws}{random.Next(1, 13)}",
                5 => $"#BMSEDITER_OFFSET{ws}{(random.Next(-500, 500) / 10.0).ToString(CultureInfo.InvariantCulture)}",
                6 => $"#title{ws}소문자 제목",
                7 => $"#wav{Key().ToLowerInvariant()}{ws}low.wav",
                8 => $"#{measure}{new[] { "21", "22", "25", "51", "52", "61" }[random.Next(6)]}:{Data(random.Next(1, 9)).ToLowerInvariant()}",
                9 => $"#{measure}11:{Data(random.Next(1, 9))}{(random.Next(2) == 0 ? "  " : "\t")}",
                10 => $"#LNOBJ {Key()}",
                11 => $"#{measure}11:{Data(random.Next(1, 9)).ToLowerInvariant()}",
                12 => $"#{measure}03:{random.Next(1, 255):x2}",
                _ => "#" + measure + "14:" + Data(random.Next(1, 17)),
            };
        }

        string MalformedLine()
        {
            var measure = random.Next(0, 12).ToString("000", CultureInfo.InvariantCulture);
            return random.Next(12) switch
            {
                0 => "#ENDIF",
                1 => "#ENDSW",
                2 => "#ENDRANDOM",
                3 => "#IF " + random.Next(1, 3),
                4 => "; 세미콜론 주석 " + random.Next(9),
                5 => "// 슬래시 주석",
                6 => $"#{measure}11:{Data(random.Next(1, 5))}0",
                7 => $"#{measure}12:{Data(192)}",
                8 => "#TITLE",
                9 => "#ELSE",
                10 => "#CASE " + random.Next(1, 3),
                _ => $"#{measure}13:{Data(random.Next(1, 9))} 뒤에 붙은 글",
            };
        }

        void Block(int depth)
        {
            if (random.Next(4) == 0)
            {
                text.Add("#SWITCH 3");
                for (var i = 1; i <= random.Next(1, 4); i++)
                {
                    text.Add("#CASE " + i);
                    Body(depth + 1);
                    if (random.Next(3) > 0)
                        text.Add("#SKIP");
                }
                if (random.Next(2) == 0)
                {
                    text.Add("#DEF");
                    Body(depth + 1);
                }
                text.Add("#ENDSW");
                return;
            }

            text.Add("#RANDOM 2");
            for (var i = 1; i <= 2; i++)
            {
                text.Add("#IF " + i);
                Body(depth + 1);
                if (extended && random.Next(4) == 0)
                {
                    text.Add("#ELSEIF " + (i + 1));
                    Body(depth + 1);
                }
                if (random.Next(5) == 0)
                {
                    text.Add("#ELSE");
                    Body(depth + 1);
                }
                text.Add("#ENDIF");
            }
            if (random.Next(3) > 0)
                text.Add("#ENDRANDOM");
        }

        void Body(int depth)
        {
            for (var i = random.Next(0, 5); i > 0; i--)
            {
                if (depth < 3 && random.Next(8) == 0)
                    Block(depth);
                else
                    text.Add(Line());
            }
        }

        for (var i = random.Next(3, 30); i > 0; i--)
        {
            if (random.Next(10) == 0)
                Block(0);
            else
                text.Add(Line());
        }

        return string.Join("\r\n", text);
    }
}
