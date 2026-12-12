using System;
using System.Collections.Generic;
using System.Globalization;
using bms_editer.Models;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 시간축을 바꾸는 채널을 읽어 차트에 담는다.
    //
    // 이 줄들은 예전에도 원문 그대로 보존돼서 저장하면 되돌아왔다. 문제는 **읽는 쪽**이었다.
    // 아무도 해석하지 않아서 격자·노트 위치·키음 타이밍이 전부 단일 BPM 과 4/4 를 가정했고,
    // 박자나 BPM 이 바뀌는 차트는 그 지점 이후로 화면과 소리가 어긋났다.
    private static void ReadTimingChannel(BmsChart chart, int measure, string channel, string data)
    {
        // 02: 마디 길이 배율. 슬롯이 아니라 실수 하나가 통째로 온다. (#00002:0.75)
        if (string.Equals(channel, "02", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out var length)
                && double.IsFinite(length) && length > 0)
                chart.MeasureLengths[measure] = length;
            return;
        }

        // 03: 16진수 두 자리를 그대로 BPM 으로 쓴다. 정수만 되고 255가 한계다.
        if (string.Equals(channel, "03", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var (position, code) in EnumerateSlots(data))
            {
                if (int.TryParse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bpm) && bpm > 0)
                    chart.BpmChanges.Add(new BpmChange(measure, position, bpm));
            }
            return;
        }

        // 08: base-36 번호로 #BPMxx 표를 가리킨다. 소수점도 되고 255도 넘는다.
        if (string.Equals(channel, "08", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var (position, code) in EnumerateSlots(data))
            {
                if (chart.BpmTable.TryGetValue(code, out var bpm) && bpm > 0)
                    chart.BpmChanges.Add(new BpmChange(measure, position, bpm));
            }
        }
    }

    // 데이터 줄을 두 자리씩 끊어 "마디 안 위치 + 코드"로 내놓는다. 빈 칸("00")은 할당 없이 건너뛴다.
    private static IEnumerable<(double Position, string Code)> EnumerateSlots(string data)
    {
        var count = data.Length / 2;
        if (count == 0)
            yield break;

        for (var i = 0; i < count; i++)
        {
            var offset = i * 2;
            if (IsZeroSlot(data, offset, 2))
                continue;

            yield return ((double)i / count, data.Substring(offset, 2).ToUpperInvariant());
        }
    }

    private static bool IsZeroSlot(ReadOnlySpan<char> slot)
    {
        for (var i = 0; i < slot.Length; i++)
        {
            if (slot[i] != '0')
                return false;
        }
        return true;
    }

    private static bool IsZeroSlot(string data, int offset, int length)
    {
        for (var i = 0; i < length; i++)
        {
            if (data[offset + i] != '0')
                return false;
        }
        return true;
    }

    private static int DetermineChunkSize(string dataStr, bool has3DigitWav, bool has2DigitWav, Dictionary<string, string> wavTable)
    {
        if (!has3DigitWav)
            return 2;

        if (dataStr.Length % 3 == 0 && dataStr.Length % 2 != 0)
            return 3;

        // 키음이 전부 3자리로 적힌 파일(에디터가 저장한 3자리 차트는 늘 그렇다)은 줄도 3자리다.
        // 예전에는 아래처럼 표에 있는 번호를 세어서, 정의되지 않은 번호만 있는 줄은 0 대 0 이 되어 2자리로 잘렸다.
        // 저장하고 다시 열면 그 노트들의 자리와 번호가 바뀌어 있었다.
        if (dataStr.Length % 3 == 0 && !has2DigitWav)
            return 3;

        if (dataStr.Length % 6 == 0)
        {
            var matchCount2 = 0;
            var matchCount3 = 0;

            for (var i = 0; i < dataStr.Length; i += 2)
            {
                if (!IsZeroSlot(dataStr, i, 2) && wavTable.ContainsKey(dataStr.Substring(i, 2).ToUpperInvariant()))
                    matchCount2++;
            }

            for (var i = 0; i < dataStr.Length; i += 3)
            {
                if (!IsZeroSlot(dataStr, i, 3) && wavTable.ContainsKey(dataStr.Substring(i, 3).ToUpperInvariant()))
                    matchCount3++;
            }

            if (matchCount3 > matchCount2)
            {
                return 3;
            }
        }

        return 2;
    }
}
