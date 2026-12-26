using System;
using System.Text.RegularExpressions;

namespace bms_editer.Services;

public static partial class BmsParser
{
    [GeneratedRegex(@"^#WAV([0-9a-zA-Z]{2,3})\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WavRegex();

    [GeneratedRegex(@"^#TITLE\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^#ARTIST\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ArtistRegex();

    [GeneratedRegex(@"^#BPM\s+([0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BpmRegex();

    // #BPMxx 확장 BPM 표. "#BPM " 과 달리 번호가 붙으므로 위 정규식과 겹치지 않는다.
    // 이 줄은 원문 보존 대상으로도 남는다(IsConsumedHeader 에 넣지 않는다).
    // 읽어두는 이유는 저장이 아니라 채널 08 의 BPM 변화를 풀어내기 위해서다.
    [GeneratedRegex(@"^#BPM([0-9a-zA-Z]{2})\s+([0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExtendedBpmRegex();

    [GeneratedRegex(@"^#GENRE\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GenreRegex();

    // #PLAYLEVEL 과 겹치지 않는다. "#PLAYER" 뒤에는 반드시 공백이 와야 한다.
    [GeneratedRegex(@"^#PLAYER\s+([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlayerRegex();

    [GeneratedRegex(@"^#RANK\s+([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RankRegex();

    [GeneratedRegex(@"^#PLAYLEVEL\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlayLevelRegex();

    [GeneratedRegex(@"^#(?:BMSEDITER|RHYTHMBMS)_OFFSET\s+([-+0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AudioOffsetRegex();

    // 저장하는 쪽(BmsWriter)이 갈래 안에 오프셋 줄이 있는지 볼 때 쓴다.
    internal static bool IsAudioOffsetHeader(string line) => AudioOffsetRegex().IsMatch(line.Trim());

    // 이 차트의 홀드를 어느 게임 규칙으로 짝짓는지. 게임 쪽 파서는 모르는 헤더라 무시한다.
    [GeneratedRegex(@"^#(?:BMSEDITER|RHYTHMBMS)_PROFILE\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProfileRegex();

    // 마디는 보통 세 자리지만, 규격을 넘겨 네 자리를 쓰는 차트가 실제로 있다.
    // 세 자리로만 받으면 해석에 실패해서 "에디터가 모르는 줄"이 되고,
    // 저장할 때 데이터 줄이 아니라 파일 맨 위 헤더 블록으로 끌려 올라갔다.
    [GeneratedRegex(@"^#([0-9]{3,})([0-9a-zA-Z]{2}):(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DataRegex();

    // 갈래를 나누는 제어 줄. (#RANDOM/#IF/#SWITCH 등 갈래를 보존해 저장한다)
    // 1번 그룹이 제어어다. 예전에는 맞은 줄마다 제어어를 가리려고 정규식을 다시 여섯 번 돌렸다.
    [GeneratedRegex(
        @"^#(RANDOM|SETRANDOM|ENDRANDOM|RONDAM|IF|ELSEIF|ELSE|ENDIF|SWITCH|SETSWITCH|CASE|SKIP|DEF|ENDSW)(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ControlFlowRegex();

    [GeneratedRegex(@"^\s*#BASE\s+62\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Base62Regex();

    // 번호에 소문자가 든 정의 줄이나 데이터 줄. 마디 길이(02)·BPM(03, 16진) 채널의 값은 번호가 아니라서 뺀다.
    [GeneratedRegex(@"^\s*#(?:(?:[Ww][Aa][Vv]|[Bb][Mm][Pp]|[Bb][Pp][Mm]|[Ss][Tt][Oo][Pp])(?=\w*[a-z])[0-9a-zA-Z]{2,3}\s|[0-9]{3,}(?!0[23])[0-9a-zA-Z]{2}:.*[a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex LowercaseKeyRegex();

    // 인코딩을 가릴 때만 쓰는, #WAV/#BMP 줄의 파일명 추출용.
    [GeneratedRegex(@"^#(?:WAV|BMP)[0-9a-zA-Z]{2,3}\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MediaLineRegex();

    // 1단계에서 이미 읽어간(= 저장할 때 에디터가 새로 써주는) 헤더인지 판별한다.
    // 여기서 false 인 줄만 원문 보관 대상이 된다.
    // 첫 글자 분기로 #WAV 등 대량 헤더에서 불필요한 정규식 10회 검사를 막는다.
    private static bool IsConsumedHeader(string line)
    {
        if (line.Length < 2 || line[0] != '#')
            return false;

        return char.ToUpperInvariant(line[1]) switch
        {
            'W' => WavRegex().IsMatch(line),
            'T' => TitleRegex().IsMatch(line),
            'A' => ArtistRegex().IsMatch(line),
            'B' => BpmRegex().IsMatch(line) || AudioOffsetRegex().IsMatch(line) || ProfileRegex().IsMatch(line),
            'R' => RankRegex().IsMatch(line) || AudioOffsetRegex().IsMatch(line) || ProfileRegex().IsMatch(line),
            'G' => GenreRegex().IsMatch(line),
            'P' => PlayerRegex().IsMatch(line) || PlayLevelRegex().IsMatch(line),
            _ => false,
        };
    }
}
