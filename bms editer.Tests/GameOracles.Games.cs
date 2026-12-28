using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace bms_editer.Tests;

internal static partial class GameOracles
{
    // ── 건볼트 ─────────────────────────────────────────────────────────────
    // GRC2 / Parsers/BmsNoteDataParser.cs ParseNoteData · ParseHexData · GetNoteType
    //        Processors/HoldNoteProcessor.cs MatchHoldNotes
    //        Processors/FairyNoteProcessor.cs RunPrimaryFairyMatch

    private enum GrcNoteType { Touch, Hold, HoldEnd, Flick, Fairy, FairyEnd }

    private static readonly Dictionary<string, (int Lane, bool IsLeft)> ChannelToLaneMap = new()
    {
        { "16", (0, true) }, { "11", (1, true) }, { "12", (2, true) },
        { "14", (0, false) }, { "15", (1, false) }, { "18", (2, false) },
    };

    private sealed class GrcNote
    {
        public GrcNote(string channel, double time, float tick, int lane, bool isLeft, GrcNoteType type)
        {
            Channel = channel;
            Time = time;
            Tick = tick;
            Lane = lane;
            IsLeft = isLeft;
            Type = type;
        }

        public string Channel { get; }
        public double Time { get; }
        public float Tick { get; }
        public int Lane { get; }
        public bool IsLeft { get; }
        public GrcNoteType Type { get; }
    }

    private static GrcNoteType GetNoteType(int value)
    {
        if (value == 0x01) return GrcNoteType.Touch;
        if (value == 0x02) return GrcNoteType.Hold;
        if (value == 0x19) return GrcNoteType.HoldEnd;
        if (value == 0x1A) return GrcNoteType.FairyEnd;
        if (value == 0x1B) return GrcNoteType.FairyEnd;
        if (value >= 0x03 && value <= 0x0A) return GrcNoteType.Flick;
        if (value >= 0x11 && value <= 0x18) return GrcNoteType.Fairy;
        return GrcNoteType.Touch;
    }

    private static Result Gunvolt(RawChart chart)
    {
        var notes = new List<GrcNote>();

        foreach (var raw in chart.Lines)
        {
            if (!ChannelToLaneMap.TryGetValue(raw.Channel, out var laneInfo))
                continue;

            // ParseHexData: 16진수로 안 읽히는 칸은 목록에서 빠진다. 그래서 같은 줄의 다른 노트 위치가 당겨진다.
            var hexValues = new List<int>();
            var trimmed = raw.Data.Trim();
            for (var i = 0; i + chart.Width <= trimmed.Length; i += chart.Width)
            {
                if (int.TryParse(trimmed.Substring(i, chart.Width), NumberStyles.HexNumber, null, out var value))
                    hexValues.Add(value);
            }

            var measureLength = hexValues.Count;
            for (var i = 0; i < hexValues.Count; i++)
            {
                if (hexValues[i] == 0) continue;

                var positionInMeasure = (float)i / measureLength;
                var tick = raw.Measure + positionInMeasure;
                notes.Add(new GrcNote(
                    raw.Channel,
                    raw.Measure + ((double)i / measureLength),
                    tick,
                    laneInfo.Lane,
                    laneInfo.IsLeft,
                    GetNoteType(hexValues[i])));
            }
        }

        var pairs = new List<PairKey>();
        int orphanHeads = 0, orphanTails = 0;

        // MatchHoldNotes: 끝을 소비하지 않는다.
        var holdStarts = notes.Where(n => n.Type == GrcNoteType.Hold).ToList();
        var holdEnds = notes.Where(n => n.Type == GrcNoteType.HoldEnd).ToList();
        var referencedEnds = new HashSet<GrcNote>();

        foreach (var start in holdStarts)
        {
            var end = holdEnds
                .Where(e => e.Lane == start.Lane && e.IsLeft == start.IsLeft && e.Tick > start.Tick)
                .OrderBy(e => e.Tick)
                .FirstOrDefault();

            if (end != null)
            {
                referencedEnds.Add(end);
                pairs.Add(Key(start.Channel, start.Time, end.Channel, end.Time, "Hold"));
            }
            else
            {
                orphanHeads++;
            }
        }

        orphanTails += holdEnds.Count(e => !referencedEnds.Contains(e));

        // RunPrimaryFairyMatch
        var linked = new HashSet<GrcNote>();
        var items = notes
            .Where(n => n != null && (n.Type == GrcNoteType.Fairy || n.Type == GrcNoteType.FairyEnd))
            .OrderBy(n => n.Tick)
            .ThenByDescending(n => n.Type == GrcNoteType.Fairy)
            .ToList();

        foreach (var group in items.GroupBy(n => (n.Lane, n.IsLeft)))
        {
            var openStarts = new Queue<GrcNote>();

            foreach (var note in group)
            {
                if (note.Type == GrcNoteType.Fairy)
                {
                    openStarts.Enqueue(note);
                    continue;
                }

                if (openStarts.Count == 0) continue;

                var start = openStarts.Dequeue();
                if (note.Tick <= start.Tick) continue;

                linked.Add(start);
                linked.Add(note);
                pairs.Add(Key(start.Channel, start.Time, note.Channel, note.Time, "Fairy"));
            }
        }

        orphanHeads += items.Count(n => n.Type == GrcNoteType.Fairy && !linked.Contains(n));
        orphanTails += items.Count(n => n.Type == GrcNoteType.FairyEnd && !linked.Contains(n));

        return new Result(pairs, orphanHeads, orphanTails, 0);
    }

    // ── 뮤즈 대시 ──────────────────────────────────────────────────────────
    // muse dash test / Bms/BmsParser.cs ChannelToLaneMap · 정렬
    //                  Bms/BmsWavParser.cs ParseWavInfo · ApplyFallbackNoteType (NoteType 부분)
    //                  Bms/BmsNoteMatcher.cs MatchSpecialNotes

    private static readonly HashSet<string> MuseDashChannels = new() { "13", "14", "15", "18" };
    private static readonly Regex UidRegex = new(@"^([0-9]{6})", RegexOptions.Compiled);

    private static readonly Dictionary<string, int> UidPrefixNoteType = new(StringComparer.OrdinalIgnoreCase)
    {
        { "0002", 6 }, { "0003", 7 }, { "0004", 9 },
    };

    private static readonly Dictionary<string, int> XxNoteType = new(StringComparer.OrdinalIgnoreCase)
    {
        { "02", 3 }, { "03", 2 }, { "04", 8 }, { "09", 2 }, { "17", 4 },
    };

    private static readonly HashSet<string> XxyyTransitionKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "0101", "0102", "0107", "0108", "0109", "0110", "0113", "0114",
    };

    internal static int MuseDashNoteType(string wavName)
    {
        // 게임은 Windows 에서 돌아서 폴더 구분자 '\' 를 떼어낸다. 테스트도 같은 결과가 나오게 맞춘다.
        var nameWithoutExt = Path.GetFileNameWithoutExtension(wavName.Replace('\\', '/'));
        var noteType = 1;
        string? uid = null;

        var uidMatch = UidRegex.Match(nameWithoutExt);
        if (uidMatch.Success)
            uid = uidMatch.Groups[1].Value;

        var lowerName = nameWithoutExt.ToLowerInvariant();
        var typeResolvedFromUid = false;

        if (uid != null && uid.Length == 6)
        {
            var xx = uid.Substring(2, 2);
            var xxyy = uid.Substring(2, 4);
            var prefix4 = uid.Substring(0, 4);

            if (UidPrefixNoteType.TryGetValue(prefix4, out var prefixType))
            {
                noteType = prefixType;
                typeResolvedFromUid = true;
            }
            else if (XxNoteType.TryGetValue(xx, out var xxType))
            {
                noteType = xxType;
                typeResolvedFromUid = true;
            }

            if (XxyyTransitionKeys.Contains(xxyy))
                typeResolvedFromUid = true;

            if (xx == "06" || xx == "07" || xx == "08" || xx == "09")
                typeResolvedFromUid = true;
        }

        // ApplyFallbackNoteType
        if (uid != null && uid.StartsWith("0004", StringComparison.Ordinal))
            return 9;

        if (lowerName.Contains("boss_swap") || lowerName.Contains("boss_out") || lowerName.Contains("boss_in"))
            return 0;

        if (typeResolvedFromUid)
            return noteType;

        if (lowerName.Contains("heart") || lowerName.Contains("hp") || (uid != null && uid.StartsWith("0002", StringComparison.Ordinal)))
            return 6;
        if (lowerName.Contains("score") || lowerName.Contains("note") || (uid != null && uid.StartsWith("0003", StringComparison.Ordinal)))
            return 7;
        if (lowerName.Contains("sandbag") || (uid != null && uid.Substring(2, 2) == "04"))
            return 8;
        if (lowerName.Contains("hold") || lowerName.Contains("long") || (uid != null && uid.Substring(2, 2) == "02"))
            return 3;
        if (uid != null && uid.Substring(2, 2) == "17")
            return 4;

        return noteType;
    }

    private static Result MuseDash(RawChart chart)
    {
        var notes = new List<RawSlot>();
        foreach (var raw in chart.Lines)
        {
            if (!MuseDashChannels.Contains(raw.Channel)) continue;
            notes.AddRange(RawChart.Slots(raw, chart.Width));
        }

        // notes.Sort: Tick 다음 Channel
        notes = notes
            .OrderBy(n => n.Time)
            .ThenBy(n => int.Parse(n.Channel, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToList();

        var pairs = new List<PairKey>();
        var orphanHeads = 0;

        foreach (var sortedNotesInLane in notes.GroupBy(n => n.Channel))
        {
            RawSlot? activeHoldStart = null;
            RawSlot? activeSandbagStart = null;

            foreach (var currentNote in sortedNotesInLane)
            {
                if (!chart.Wavs.TryGetValue(currentNote.Value, out var wavName) || string.IsNullOrWhiteSpace(wavName))
                    continue;

                var noteType = MuseDashNoteType(wavName);
                var isHold = noteType == 3;
                var isSandbag = noteType == 8;

                if (isHold)
                {
                    if (activeHoldStart == null)
                    {
                        activeHoldStart = currentNote;
                    }
                    else
                    {
                        var start = activeHoldStart.Value;
                        pairs.Add(Key(start.Channel, start.Time, currentNote.Channel, currentNote.Time, "Hold"));
                        activeHoldStart = null;
                    }
                }

                if (isSandbag)
                {
                    if (activeSandbagStart == null)
                    {
                        activeSandbagStart = currentNote;
                    }
                    else
                    {
                        var start = activeSandbagStart.Value;
                        pairs.Add(Key(start.Channel, start.Time, currentNote.Channel, currentNote.Time, "Sandbag"));
                        activeSandbagStart = null;
                    }
                }
            }

            if (activeHoldStart != null) orphanHeads++;
            if (activeSandbagStart != null) orphanHeads++;
        }

        return new Result(pairs, orphanHeads, 0, 0);
    }

    // ── UNBEATABLE ─────────────────────────────────────────────────────────
    // UNBEATABLE custom mode / HwaSongLoader.cs ChannelMap · TypeEncoding · BuildNotes

    private static readonly Dictionary<string, (int Side, int Height)> ChannelMap = new()
    {
        { "16", (0, 0) }, { "11", (0, 2) }, { "12", (0, 1) },
        { "13", (1, 0) }, { "14", (1, 2) }, { "15", (1, 1) },
    };

    private static readonly Dictionary<string, bool> TypeEncodingIsHold = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Default", false }, { "Dodge", false }, { "Setpiece", false },
        { "Hold", true }, { "Double", true }, { "Spam", true },
        { "Freestyle", false }, { "Nothing", false }, { "Brawl", false },
    };

    private static Result Unbeatable(RawChart chart)
    {
        var raw = new List<(RawSlot Slot, int Side, int Height, string BaseType)>();

        foreach (var line in chart.Lines)
        {
            if (!ChannelMap.TryGetValue(line.Channel, out var entry)) continue;

            foreach (var slot in RawChart.Slots(line, chart.Width))
            {
                if (!chart.Wavs.TryGetValue(slot.Value, out var filename)) continue;

                var name = Path.GetFileNameWithoutExtension(filename).Trim();
                if (name.EndsWith(" end", StringComparison.OrdinalIgnoreCase))
                    name = name.Substring(0, name.Length - " end".Length).Trim();

                raw.Add((slot, entry.Side, entry.Height, name));
            }
        }

        raw = raw.OrderBy(r => r.Slot.Time).ToList();

        var pendingStart = new Dictionary<(int Side, int Height, string BaseType), RawSlot>();
        var pairs = new List<PairKey>();

        foreach (var hit in raw)
        {
            if (!TypeEncodingIsHold.TryGetValue(hit.BaseType, out var isHold)) continue;
            if (!isHold) continue;

            var key = (hit.Side, hit.Height, hit.BaseType);
            if (pendingStart.TryGetValue(key, out var start))
            {
                var canonical = TypeEncodingIsHold.Keys.First(k => string.Equals(k, hit.BaseType, StringComparison.OrdinalIgnoreCase));
                pairs.Add(Key(start.Channel, start.Time, hit.Slot.Channel, hit.Slot.Time, canonical));
                pendingStart.Remove(key);
            }
            else
            {
                pendingStart[key] = hit.Slot;
            }
        }

        return new Result(pairs, pendingStart.Count, 0, 0);
    }

    // ── PUMP IT UP RISE ────────────────────────────────────────────────────
    // PUMP IT UP RISE-unity-il2cpp / mod/PIURiseCustom/CustomChartParsers.cs ParseBms · MapBmsChannelToPiuLane

    private static readonly HashSet<string> PiuRiseChannels = new() { "16", "11", "12", "13", "14" };

    private static Result PumpItUpRise(RawChart chart)
    {
        var holdStartWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var holdEndWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var wavKeyLen = 2;

        foreach (var (key, wavName) in chart.Wavs)
        {
            if (key.Length == 3)
                wavKeyLen = 3;

            var norm = wavName.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
            if (norm.Contains("홀드시작") || norm.Contains("hold시작") || norm.Contains("holdstart") || norm.Contains("longstart") || norm.Contains("lnstart"))
                holdStartWavIds.Add(key);
            else if (norm.Contains("홀드끝") || norm.Contains("hold끝") || norm.Contains("holdend") || norm.Contains("longend") || norm.Contains("lnend"))
                holdEndWavIds.Add(key);
        }

        var notes = new List<RawSlot>();

        foreach (var raw in chart.Lines)
        {
            if (!PiuRiseChannels.Contains(raw.Channel))
                continue;

            var tokLen = (wavKeyLen == 3 && raw.Data.Length % 3 == 0) ? 3 : 2;
            foreach (var slot in RawChart.Slots(raw, tokLen))
                notes.Add(slot);
        }

        var pairs = new List<PairKey>();
        int orphanHeads = 0, orphanTails = 0;

        foreach (var group in notes.GroupBy(n => n.Channel))
        {
            RawSlot? open = null;
            foreach (var note in group.OrderBy(n => n.Time))
            {
                if (holdStartWavIds.Contains(note.Value))
                {
                    if (open is not null)
                        orphanHeads++;
                    open = note;
                }
                else if (holdEndWavIds.Contains(note.Value))
                {
                    if (open is { } start)
                    {
                        pairs.Add(Key(start.Channel, start.Time, note.Channel, note.Time, "Hold"));
                        open = null;
                    }
                    else
                    {
                        orphanTails++;
                    }
                }
            }

            if (open is not null)
                orphanHeads++;
        }

        return new Result(pairs, orphanHeads, orphanTails, 0);
    }
}
