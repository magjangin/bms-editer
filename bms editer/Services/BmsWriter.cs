using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;

namespace bms_editer.Services;

public static class BmsWriter
{
    private const int MaxResolutionDenominator = 1920;

    public static string Write(
        BmsChart chart,
        string title,
        string artist,
        string genre,
        double bpm,
        int player,
        int rank,
        string level,
        IReadOnlyList<BmsWavItem> wavItems,
        string outputFilePath)
    {
        var sb = new StringBuilder();

        AppendHeader(sb, chart, title, artist, genre, bpm, player, rank, level);
        sb.AppendLine();

        var keyWidth = ComputeKeyWidth(chart, wavItems);
        var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputFilePath)) ?? "";

        AppendWavDefinitions(sb, wavItems, keyWidth, outputDirectory);
        sb.AppendLine();

        var data = new DataSection();
        CollectPreservedLines(chart, keyWidth, outputDirectory, data);
        CollectNoteLines(GroupNotes(chart, data), keyWidth, data);
        AppendDataLines(sb, data);

        return sb.ToString();
    }

    private static void AppendHeader(
        StringBuilder sb, BmsChart chart, string title, string artist, string genre,
        double bpm, int player, int rank, string level)
    {
        // 값이 빈 헤더는 아예 쓰지 않는다.
        // 예전에는 무조건 다 써서, 세 줄짜리 차트를 열었다 저장하면 원본에 없던
        // `#TITLE `·`#GENRE `·`#PLAYLEVEL ` 같은 빈 줄이 붙어 열한 줄이 됐다.
        AppendIfPresent(sb, "#TITLE", title);
        AppendIfPresent(sb, "#ARTIST", artist);
        AppendIfPresent(sb, "#GENRE", genre);

        // BPM·PLAYER·RANK 는 재생에 반드시 필요한 값이라 비어 있을 수 없다. 늘 쓴다.
        sb.Append("#BPM ").AppendLine(bpm.ToString("0.######", CultureInfo.InvariantCulture));
        sb.Append("#PLAYER ").AppendLine((player + 1).ToString(CultureInfo.InvariantCulture));
        sb.Append("#RANK ").AppendLine(rank.ToString(CultureInfo.InvariantCulture));

        AppendIfPresent(sb, "#PLAYLEVEL", level);

        // 사용자가 고른 게임 프로파일만 적는다. 경로로 추정한 프로파일은 Header 에 들어오지 않는다.
        if (!string.IsNullOrWhiteSpace(chart.Header.ProfileId))
            sb.Append("#BMSEDITER_PROFILE ").AppendLine(chart.Header.ProfileId);

        // 오프셋은 프로파일 바로 아래에 쓴다. 함께 쓰는 뷰어 앱이 내보내는 순서와 같아서,
        // 뷰어가 내보낸 차트를 열었다 저장해도 두 줄이 자리를 바꾸지 않는다.
        //
        // 0 은 보통 쓰지 않는다. 다만 갈래 안에 오프셋 줄이 있으면 0 이라도 블록 밖에 적는다.
        // 블록 밖 값이 없으면 열 때 첫 갈래의 값이 대표값이 되어서, 0 을 생략하면 저장하고 다시 열 때
        // 갈래 안의 값(예: 46.7)으로 바뀌었다. 화면에서 0 으로 고친 값도 같은 이유로 되돌아갔다.
        var offset = chart.Header.AudioOffsetMs;
        var hasOffset = double.IsFinite(offset) && Math.Abs(offset) > 1e-4;
        if (hasOffset || HasConditionalHeader(chart, BmsParser.IsAudioOffsetHeader))
            sb.Append("#BMSEDITER_OFFSET ").AppendLine((hasOffset ? offset : 0).ToString("0.####", CultureInfo.InvariantCulture));

        // 에디터가 다루지 않는 헤더(#TOTAL, #STAGEFILE, #BPMxx, #STOPxx, #BMPxx 등)를
        // 읽어들인 원문 그대로 되돌려 놓는다. 없으면 저장할 때마다 사라진다.
        // 조건 블록 안의 줄(갈래 안 주석 등)은 블록 밖으로 끌려 나오지 않게 아래 조건 구역에서 쓴다.
        foreach (var raw in chart.PreservedLines)
        {
            if (!raw.IsData && !IsConditional(raw))
                sb.AppendLine(raw.Text);
        }
    }

    private static void AppendWavDefinitions(
        StringBuilder sb, IReadOnlyList<BmsWavItem> wavItems, int keyWidth, string outputDirectory)
    {
        // 같은 번호가 두 번 정의돼 있으면 마지막 것만 쓴다.
        //
        // WavTable(재생에 쓰는 표)은 원래부터 마지막 것만 남기는데 WavItems 에는 둘 다
        // 들어 있어서, 저장하면 #WAV01 이 두 줄로 늘어났다. 저장할 때마다 늘어나고,
        // 재생과 파일이 서로 다른 파일을 가리키게 된다.
        var uniqueWavMap = new Dictionary<string, BmsWavItem>(wavItems.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var wav in wavItems)
        {
            // 갈래 안에서만 정의된 키음은 아래 조건 구역에서 원래 자리에 쓴다.
            if (!wav.IsConditional)
                uniqueWavMap[PadKey(wav.Key, keyWidth)] = wav;
        }

        var sortedWavItems = new List<KeyValuePair<string, BmsWavItem>>(uniqueWavMap);
        sortedWavItems.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key));

        foreach (var entry in sortedWavItems)
        {
            sb.Append("#WAV").Append(entry.Key).Append(' ').AppendLine(ResolveOutputPath(entry.Value, outputDirectory));
        }
    }

    // 편집한 건반 줄과 보존한 원문 줄을 내보낸다.
    //
    // 조건 블록(#RANDOM/#IF/#SWITCH) 밖의 줄은 마디 순서로, 블록 안의 줄과 제어 줄은
    // **원문 줄 순서 그대로** 따로 쓴다. 예전에는 둘을 한 번에 마디 순으로 섞어서,
    // 여러 마디에 걸친 #IF 블록 사이로 블록 밖의 줄(BGM 등)이 끼어들어 조건부가 되어 버렸다.
    // BMS 는 블록 밖 데이터 줄의 위치에 의미가 없으므로 앞에 몰아 써도 결과가 같다.
    private sealed class DataSection
    {
        public List<(int Measure, int Order, string Text)> Plain { get; } = new();
        public List<(double Order, int Tie, string Text)> Conditional { get; } = new();

        // 갈래마다 원문에서 마지막으로 나온 줄 순서. 원문 줄이 없는 새 노트 줄을 그 갈래 끝에 붙인다.
        public Dictionary<int, int> LastOrderByBranch { get; } = new();
    }

    private readonly record struct NoteGroup(int Measure, int BranchId, string LaneId, int LaneSortOrder, List<BmsNote> Notes);

    private static void CollectPreservedLines(BmsChart chart, int keyWidth, string outputDirectory, DataSection data)
    {
        // 갈래 안에 마디 길이(02)가 있는 마디와 그 첫 줄 순서.
        var conditionalLengths = new Dictionary<int, int>();
        foreach (var raw in chart.PreservedLines)
        {
            if (raw.BranchId > 0 && IsMeasureLengthLine(raw))
                conditionalLengths[raw.Measure] = Math.Min(raw.Order, conditionalLengths.GetValueOrDefault(raw.Measure, int.MaxValue));
        }

        foreach (var raw in chart.PreservedLines)
        {
            if (IsConditional(raw))
            {
                var order = Math.Max(0, raw.Order);
                data.Conditional.Add((order, 0, raw.Wav is { } wav
                    ? $"#WAV{PadKey(wav.Key, keyWidth)} {ResolveOutputPath(wav, outputDirectory)}"
                    : raw.Text));

                if (raw.BranchId > 0)
                    RaiseLastOrder(data.LastOrderByBranch, raw.BranchId, order);
            }
            else if (raw.IsData)
            {
                // 마디 길이(02)만은 위치에 의미가 있다. 같은 마디에 두 줄이면 나중 줄이 이긴다.
                // 갈래 안의 것보다 뒤에 있던 줄을 앞에 몰아 쓰면 저장하면서 다른 값이 이기게 된다.
                if (conditionalLengths.TryGetValue(raw.Measure, out var first) && raw.Order > first && IsMeasureLengthLine(raw))
                    data.Conditional.Add((raw.Order, 0, raw.Text));
                else
                    data.Plain.Add((raw.Measure, 0, raw.Text));
            }
        }
    }

    // 노트를 (마디, 갈래, 레인)으로 묶어 내보낼 순서로 세운다. 갈래의 마지막 줄 순서도 노트 줄까지 넣어 갱신한다.
    private static List<NoteGroup> GroupNotes(BmsChart chart, DataSection data)
    {
        var laneOrder = BuildLaneOrder(chart.Lanes);
        var groupedNotes = new Dictionary<(int Measure, int BranchId, string LaneId), List<BmsNote>>();
        foreach (var note in chart.Notes)
        {
            // 노트 줄도 세어야 새 노트 줄이 갈래의 첫 줄이 아니라 끝에 붙는다.
            if (note.BranchId > 0 && note.SourceLineOrder > 0)
                RaiseLastOrder(data.LastOrderByBranch, note.BranchId, note.SourceLineOrder);

            var key = (note.Measure, note.BranchId, note.LaneId);
            if (!groupedNotes.TryGetValue(key, out var list))
            {
                list = new List<BmsNote>();
                groupedNotes.Add(key, list);
            }
            list.Add(note);
        }

        var orderedGroups = new List<NoteGroup>(groupedNotes.Count);
        foreach (var kv in groupedNotes)
        {
            var lOrder = laneOrder.TryGetValue(kv.Key.LaneId, out var order) ? order : int.MaxValue;
            orderedGroups.Add(new NoteGroup(kv.Key.Measure, kv.Key.BranchId, kv.Key.LaneId, lOrder, kv.Value));
        }

        orderedGroups.Sort((a, b) =>
        {
            var c = a.Measure.CompareTo(b.Measure);
            if (c != 0) return c;
            c = a.BranchId.CompareTo(b.BranchId);
            if (c != 0) return c;
            return a.LaneSortOrder.CompareTo(b.LaneSortOrder);
        });

        return orderedGroups;
    }

    private static void CollectNoteLines(List<NoteGroup> orderedGroups, int keyWidth, DataSection data)
    {
        var emptySlot = new string('0', keyWidth);
        foreach (var group in orderedGroups)
        {
            // 같은 자리에 겹친 노트는 뒤에 적힌 것이 남아야 한다(FillSlots). List.Sort 는 16개가 넘으면 같은 값끼리의
            // 순서를 지키지 않아, 같은 건반 줄이 두 번 적힌 빽빽한 마디에서 어느 쪽이 남을지 뒤섞였다.
            var notes = StableSort.By(group.Notes, static note => note.Position);

            var slots = FillSlots(notes, ComputeResolution(notes), keyWidth, emptySlot);

            var measureTag = group.Measure.ToString("000", CultureInfo.InvariantCulture);
            var lIndex = group.LaneSortOrder < int.MaxValue ? group.LaneSortOrder + 1 : 100;
            var text = $"#{measureTag}{group.LaneId}:{string.Concat(slots)}";

            if (group.BranchId > 0)
            {
                var order = BranchLineOrder(notes, group.BranchId, data.LastOrderByBranch);
                data.Conditional.Add((order, (group.Measure * 1000) + lIndex, text));
            }
            else
            {
                data.Plain.Add((group.Measure, lIndex, text));
            }
        }
    }

    // 원문 줄에서 온 노트면 그 줄 자리에, 아니면(옮긴 노트) 같은 갈래의 마지막 줄 바로 뒤에 둔다.
    private static double BranchLineOrder(IReadOnlyList<BmsNote> notes, int branchId, Dictionary<int, int> lastOrderByBranch)
    {
        var sourceOrder = 0;
        for (var i = 0; i < notes.Count; i++)
        {
            var lineOrder = notes[i].SourceLineOrder;
            if (lineOrder > 0 && (sourceOrder == 0 || lineOrder < sourceOrder))
                sourceOrder = lineOrder;
        }

        if (sourceOrder > 0)
            return sourceOrder;

        return lastOrderByBranch.TryGetValue(branchId, out var last) ? last + 0.5 : double.MaxValue;
    }

    private static void AppendDataLines(StringBuilder sb, DataSection data)
    {
        // OrderBy 는 안정 정렬이라 순서 값이 같은 원문 줄끼리는 담은 순서가 유지된다.
        foreach (var line in data.Plain.OrderBy(d => d.Measure).ThenBy(d => d.Order))
            sb.AppendLine(line.Text);

        foreach (var line in data.Conditional.OrderBy(d => d.Order).ThenBy(d => d.Tie))
            sb.AppendLine(line.Text);
    }

    private static bool IsMeasureLengthLine(BmsRawLine raw)
    {
        var colon = raw.Text.IndexOf(':');
        return colon >= 5 && char.IsAsciiDigit(raw.Text[1]) && raw.Text.AsSpan(colon - 2, 2).SequenceEqual("02");
    }

    // 노트를 한 줄의 칸에 나눠 넣는다.
    //
    // 칸 수는 위치를 정확히 나타낼 수 있는 최소 분할이지만 1920 에서 멈춘다. 격자에 붙이지 않고 찍은 노트는
    // 1/1920 보다 가까이 붙어 있을 수 있고, 그러면 둘이 같은 칸으로 반올림됐다. 예전에는 뒤의 것이
    // 앞의 것을 덮어써서 **저장할 때 노트 하나가 아무 경고 없이 사라졌다.**
    // 이제 위치가 실제로 다른 두 노트가 부딪히면 가장 가는 칸(1920)으로 다시 나누고,
    // 그래도 부딪히면 가장 가까운 빈 칸으로 비켜 놓는다(어긋남은 1/1920 마디, 120BPM 에서 약 1ms).
    // 위치까지 똑같은 두 노트는 BMS 로 나타낼 수 없으므로 예전처럼 뒤의 것이 남는다.
    private static string[] FillSlots(IReadOnlyList<BmsNote> notes, int resolution, int keyWidth, string emptySlot)
    {
        while (true)
        {
            var slots = new string[resolution];
            var slotPositions = new double[resolution];
            Array.Fill(slots, emptySlot);
            Array.Fill(slotPositions, double.NaN);
            var collided = false;

            foreach (var note in notes)
            {
                var index = Math.Clamp((int)Math.Round(note.Position * resolution), 0, resolution - 1);
                var occupant = slotPositions[index];

                if (!double.IsNaN(occupant) && Math.Abs(occupant - note.Position) > SamePositionTolerance)
                {
                    if (resolution < MaxResolutionDenominator)
                    {
                        collided = true;
                        break;
                    }

                    index = FindNearestFreeSlot(slotPositions, index);
                    if (index < 0)
                        continue;
                }

                slots[index] = FormatKey(note.WavKey, keyWidth);
                slotPositions[index] = note.Position;
            }

            if (!collided)
                return slots;

            resolution = MaxResolutionDenominator;
        }
    }

    // 같은 자리로 볼 위치 차이. ToDenominator 의 허용오차와 같다.
    private const double SamePositionTolerance = 1e-6;

    private static int FindNearestFreeSlot(double[] slotPositions, int index)
    {
        for (var distance = 1; distance < slotPositions.Length; distance++)
        {
            if (index + distance < slotPositions.Length && double.IsNaN(slotPositions[index + distance]))
                return index + distance;
            if (index - distance >= 0 && double.IsNaN(slotPositions[index - distance]))
                return index - distance;
        }

        return -1;
    }

    private static string FormatKey(string code, int keyWidth) =>
        code.Length >= keyWidth ? code.Substring(0, keyWidth) : code.PadLeft(keyWidth, '0');

    private static void RaiseLastOrder(Dictionary<int, int> lastOrderByBranch, int branchId, int order)
    {
        if (!lastOrderByBranch.TryGetValue(branchId, out var last) || order > last)
            lastOrderByBranch[branchId] = order;
    }

    private static string PadKey(string key, int keyWidth) =>
        key.Length >= keyWidth ? key : key.PadLeft(keyWidth, '0');

    // 조건 블록의 제어 줄이거나 갈래 안에 있던 줄인지.
    private static bool IsConditional(BmsRawLine raw) => raw.IsControlFlow || raw.BranchId > 0;

    private static bool HasConditionalHeader(BmsChart chart, Func<string, bool> isHeader)
    {
        foreach (var raw in chart.PreservedLines)
        {
            if (!raw.IsData && IsConditional(raw) && isHeader(raw.Text))
                return true;
        }

        return false;
    }

    private static void AppendIfPresent(StringBuilder sb, string tag, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        sb.Append(tag).Append(' ').AppendLine(value);
    }

    // 키 자릿수는 #WAV 테이블과 노트 키 **양쪽**의 최대 길이로 잡는다.
    //
    // 테이블만 보면, 테이블에 정의되지 않은 3자리 키를 가리키는 노트가 있을 때 keyWidth 가 2 로
    // 잡히고, 아래 슬롯 채우기의 Substring(0, keyWidth) 이 "0ZZ" 를 "0Z" 로 잘라 버린다.
    // 노트가 전혀 다른 소리를 가리키게 되는데 아무 경고도 없다.
    private static int ComputeKeyWidth(BmsChart chart, IReadOnlyList<BmsWavItem> wavItems)
    {
        var width = 2;

        foreach (var wav in wavItems)
            width = Math.Max(width, wav.Key.Length);

        foreach (var note in chart.Notes)
            width = Math.Max(width, note.WavKey.Length);

        // BMS 규격상 키는 2자리 아니면 3자리다.
        return Math.Clamp(width, 2, 3);
    }

    // 적힌 자리에 파일이 없어 하위 폴더에서 같은 이름을 찾아 붙인 경우에는
    // 그 **추측 결과를 파일에 박지 않는다.** 재생에는 쓰되 저장은 원문을 지킨다.
    // 오래된 백업 폴더가 남아 있으면 차트가 조용히 그쪽을 가리키게 되기 때문이다.
    //
    // 적힌 상대 경로가 저장할 자리에서도 같은 파일을 가리키면 그때도 원문을 지킨다. 예전에는 늘 새로 만들어서
    // `sounds/kick.wav` 가 열었다 저장만 해도 `sounds\kick.wav` 로 바뀌었다(리눅스·안드로이드 플레이어는 못 찾는다).
    // 절대 경로로 적힌 것은 예전처럼 상대 경로로 바꾼다. 그래야 곡 폴더를 옮겨도 열린다.
    // 다른 폴더에 저장해 원문이 엉뚱한 자리를 가리키게 될 때도 새 상대 경로를 만든다.
    private static string ResolveOutputPath(BmsWavItem wav, string outputDirectory)
    {
        if (!string.IsNullOrEmpty(wav.SourceText)
            && (wav.IsPathGuessed || PointsToSameFile(outputDirectory, wav.SourceText, wav.FilePath)))
        {
            return wav.SourceText;
        }

        return MakeRelativePath(outputDirectory, wav.FilePath);
    }

    private static bool PointsToSameFile(string baseDirectory, string writtenPath, string filePath)
    {
        try
        {
            return !Path.IsPathRooted(writtenPath)
                && string.Equals(
                    Path.GetFullPath(Path.Combine(baseDirectory, writtenPath)), filePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static Dictionary<string, int> BuildLaneOrder(IReadOnlyList<LaneDefinition> lanes)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < lanes.Count; i++)
            map[lanes[i].Id] = i;
        return map;
    }

    // 마디 내 노트 위치(0.0~1.0)를 정확히 표현할 수 있는 최소 분할 수를 구함 (분모의 최소공배수)
    private static int ComputeResolution(IReadOnlyList<BmsNote> notes)
    {
        long resolution = 1;
        foreach (var note in notes)
        {
            var denominator = ToDenominator(note.Position, MaxResolutionDenominator);
            resolution = Lcm(resolution, denominator);
            if (resolution >= MaxResolutionDenominator)
            {
                resolution = MaxResolutionDenominator;
                break;
            }
        }
        return (int)resolution;
    }

    private static int ToDenominator(double value, int maxDenominator)
    {
        value -= Math.Floor(value);
        if (value <= 1e-9)
            return 1;

        for (var denominator = 1; denominator <= maxDenominator; denominator++)
        {
            var numerator = value * denominator;
            if (Math.Abs(numerator - Math.Round(numerator)) < 1e-6)
                return denominator;
        }

        return maxDenominator;
    }

    private static long Lcm(long a, long b) => a / Gcd(a, b) * b;

    private static long Gcd(long a, long b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }
        return a == 0 ? 1 : a;
    }

    private static string MakeRelativePath(string baseDirectory, string targetPath)
    {
        if (string.IsNullOrEmpty(targetPath))
            return targetPath;

        try
        {
            return Path.GetRelativePath(baseDirectory, targetPath);
        }
        catch
        {
            return targetPath;
        }
    }
}
