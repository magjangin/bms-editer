using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 깨진 OGG 키음. 마지막 페이지의 granule(예상 표본 수)만 터무니없이 큰 파일을 열어도
// 디코딩 전에 거대한 버퍼를 잡지 않아야 한다(v0.2.60 전에는 4KB 파일에 954MB).
public sealed class CorruptOggTests : IDisposable
{
    // ffmpeg 로 만든 0.3초 440Hz 모노 Vorbis(q0, 4,114바이트). 저작물이 아닌 합성음이다.
    private const string TinyOggBase64 =
        "T2dnUwACAAAAAAAAAADvwT9AAAAAAA0hJYsBHgF2b3JiaXMAAAAAAUSsAAAAAAAAgLsAAAAAAAC4AU9nZ1MAAAAAAAAAAAAA78E/QAEAAAAeueZDDz//////" +
        "////////////MgN2b3JiaXMMAAAATGF2ZjYyLjUuMTAxAQAAAB8AAABlbmNvZGVyPUxhdmM2Mi4xNS4xMDAgbGlidm9yYmlzAQV2b3JiaXMfQkNWAQAAAQAY" +
        "Y1QpRplS0kqJGXOUMUaZYpJKiaWEFkJInXMUU6k515xrrLm1IIQQGlNQKQWZUo5SaRljkCkFmVIQS0kldBI6J51jEFtJwdaYa4tBthyEDZpSTCnElFKKQggZ" +
        "U4wpxZRSSkIHJXQOOuYcU45KKEG4nHOrtZaWY4updJJK5yRkTEJIKYWSSgelU05CSDWW1lIpHXNSUmpB6CCEEEK2IIQNgtCQVQAAAQDAQBAasgoAUAAAEIqh" +
        "GIoChIasAgAyAAAEoCiO4iiOIzmSY0kWEBqyCgAAAgAQAADAcBRJkRTJsSRL0ixL00RRVX3VNlVV9nVd13Vd13UgNGQVAAABAEBIp5mlGiDCDGQYCA1ZBQAg" +
        "AAAARijCEANCQ1YBAAABAABiKDmIJrTmfHOOg2Y5aCrF5nRwItXmSW4q5uacc845J5tzxjjnnHOKcmYxaCa05pxzEoNmKWgmtOacc57E5kFrqrTmnHPGOaeD" +
        "cUYY55xzmrTmQWo21uaccxa0pjlqLsXmnHMi5eZJbS7V5pxzzjnnnHPOOeecc6oXp3NwTjjnnHOi9uZabkIX55xzPhmne3NCOOecc84555xzzjnnnHOC0JBV" +
        "AAAQAABBGDaGcacgSJ+jgRhFiGnIpAfdo8MkaAxyCqlHo6ORUuoglFTGSSmdIDRkFQAACAAAIYQUUkghhRRSSCGFFFKIIYYYYsgpp5yCCiqppKKKMsoss8wy" +
        "yyyzzDLrsLPOOuwwxBBDDK20EktNtdVYY62555xrDtJaaa211koppZRSSikIDVkFAIAAABAIGWSQQUYhhRRSiCGmnHLKKaigAkJDVgEAgAAAAgAAADzJc0RH" +
        "dERHdERHdERHdETHczxHlERJlERJtEzL1ExPFVXVlV1b1mXd9m1hF3bd93Xf93Xj14VhWZZlWZZlWZZlWZZlWZZlWYLQkFUAAAgAAIAQQgghhRRSSCGlGGPM" +
        "Meegk1BCIDRkFQAACAAgAAAAwFEcxXEkR3IkyZIsSZM0S7M8zdM8TfREURRN01RFV3RF3bRF2ZRN13RN2XRVWbVdWbZt2dZtX5Zt3/d93/d93/d93/d93/d1" +
        "HQgNWQUASAAA6EiOpEiKpEiO4ziSJAGhIasAABkAAAEAKIqjOI7jSJIkSZakSZ7lWaJmaqZneqqoAqEhqwAAQAAAAQAAAAAAKJriKabiKaLiOaIjSqJlWqKm" +
        "aq4om7Lruq7ruq7ruq7ruq7ruq7ruq7ruq7ruq7ruq7ruq7ruq7rui4QGrIKAJAAANCRHMmRHEmRFEmRHMkBQkNWAQAyAAACAHAMx5AUybEsS9M8zdM8TfRE" +
        "T/RMTxVd0QVCQ1YBAIAAAAIAAAAAADAkw1IsR3M0SZRUS7VUTbVUSxVVT1VVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVTVN0zRNIDRkJQAABADA" +
        "Yo3B5SAhJSXl3hDCEJOeMSYhtV4hBJGS3jEGFYOeMqIMct5C4xCDHggNWREARAEAAMYgxxBzyDlHqZMSOeeodJQa5xyljlJnKcWYYs0oldhSrI1zjlJHraOU" +
        "YiwtdpRSjanGAgAAAhwAAAIshEJDVgQAUQAAhDFIKaQUYow5p5xDjCnnmHOGMeYcc44556B0UirnnHROSsQYc445p5xzUjonlXNOSiehAACAAAcAgAALodCQ" +
        "FQFAnACAQZI8T/I0UZQ0TxRFU3RdUTRd1/I81fRMU1U90VRVU1Vt2VRVWZY8zzQ901RVzzRV1VRVWTZVVZZFVdVt03V123RV3ZZt2/ddWxZ2UVVt3VRd2zdV" +
        "1/Zd2fZ9WdZ1Y/I8VfVM03U903Rl1XVtW3VdXfdMU5ZN15Vl03Vt25VlXXdl2fc103Rd01Vl2XRd2XZlV7ddWfZ903WF35VlX1dlWRh2XfeFW9eV5XRd3Vdl" +
        "VzdWWfZ9W9eF4dZ1YZk8T1U903RdzzRdV3VdX1dd19Y105Rl03Vt2VRdWXZl2fddV9Z1zzRl2XRd2zZdV5ZdWfZ9V5Z13XRdX1dlWfhVV/Z1WdeV4dZt4Tdd" +
        "1/dVWfaFV5Z14dZ1Ybl1XRg+VfV9U3aF4XRl39eF31luXTiW0XV9YZVt4VhlWTl+4ViW3feVZXRdX1ht2RhWWRaGX/id5fZ943h1XRlu3efMuu8Mx++k+8rT" +
        "1W1jmX3dWWZfd47hGDq/8OOpqq+brisMpywLv+3rxrP7vrKMruv7qiwLvyrbwrHrvvP8vrAso+z6wmrLwrDatjHcvm4sv3Acy2vryjHrvlG2dXxfeArD83R1" +
        "XXlmXcf2dXTjRzh+ygAAgAEHAIAAE8pAoSErAoA4AQCPJImiZFmiKFmWKIqm6LqiaLqupGmmqWmeaVqaZ5qmaaqyKZquLGmaaVqeZpqap5mmaJqua5qmrIqm" +
        "KcumasqyaZqy7LqybbuubNuiacqyaZqybJqmLLuyq9uu7Oq6pFmmqXmeaWqeZ5qmasqyaZquq3meanqeaKqeKKqqaqqqraqqLFueZ5qa6KmmJ4qqaqqmrZqq" +
        "Ksumqtqyaaq2bKqqbbuq7Pqybeu6aaqybaqmLZuqatuu7OqyLNu6L2maaWqeZ5qa55mmaZqybJqqK1uep5qeKKqq5ommaqqqLJumqsqW55mqJ4qq6omea5qq" +
        "KsumatqqaZq2bKqqLZumKsuubfu+68qybqqqbJuqauumasqybMu+78qq7oqmKcumqtqyaaqyLduy78uyrPuiacqyaaqybaqqLsuybRuzbPu6aJqybaqmLZuq" +
        "KtuyLfu6LNu678qub6uqrOuyLfu67vqucOu6MLyybPuqrPq6K9u6b+sy2/Z9RNOUZVM1bdtUVVl2Zdn2Zdv2fdE0bVtVVVs2TdW2ZVn2fVm2bWE0Tdk2VVXW" +
        "TdW0bVmWbWG2ZeF2Zdm3ZVv2ddeVdV/XfePXZd3murLty7Kt+6qr+rbu+8Jw667wCgAAGHAAAAgwoQwUGrISAIgCAACMYYwxCI1SzjkHoVHKOecgZM5BCCGV" +
        "zDkIIZSSOQehlJQy5yCUklIIoZSUWgshlJRSawUAABQ4AAAE2KApsThAoSErAYBUAACD41iW55miatqyY0meJ4qqqaq27UiW54miaaqqbVueJ4qmqaqu6+ua" +
        "54miaaqq6+q6aJqmqaqu67q6Lpqiqaqq67qyrpumqqquK7uy7Oumqqqq68quLPvCqrquK8uybevCsKqu68qybNu2b9y6ruu+7/vCka3rui78wjEMRwEA4AkO" +
        "AEAFNqyOcFI0FlhoyEoAIAMAgDAGIYMQQgYhhJBSSiGllBIAADDgAAAQYEIZKDRkRQAQJwAAGEMppJRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkgppZRS" +
        "SimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkqppJRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRS" +
        "SimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRS" +
        "SimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoplVJK" +
        "KaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSCgCQinAA" +
        "kHowoQwUGrISAEgFAACMUUopxpyDEDHmGGPQSSgpYsw5xhyUklLlHIQQUmktt8o5CCGk1FJtmXNSWosx5hgz56SkFFvNOYdSUoux5ppr7qS0VmuuNedaWqs1" +
        "15xzzbm0FmuuOdecc8sx15xzzjnnGHPOOeecc84FAOA0OACAHtiwOsJJ0VhgoSErAYBUAAACGaUYc8456BBSjDnnHIQQIoUYc845CCFUjDnnHHQQQqgYc8w5" +
        "CCGEkDnnHIQQQgghcw466CCEEEIHHYQQQgihlM5BCCGEEEooIYQQQgghhBA6CCGEEEIIIYQQQgghhFJKCCGEEEIJoZRQAABggQMAQIANqyOcFI0FFhqyEgAA" +
        "AgCAHJagUs6EQY5Bjw1BylEzDUJMOdGZYk5qMxVTkDkQnXQSGWpB2V4yCwAAgCAAIMAEEBggKPhCCIgxAABBiMwQCYVVsMCgDBoc5gHAA0SERACQmKBIu7iA" +
        "LgNc0MVdB0IIQhCCWBxAAQk4OOGGJ97whBucoFNU6iAAAAAAAAwA4AEA4KAAIiKaq7C4wMjQ2ODo8AgAAAAAABYA+AAAOD6AiIjmKiwuMDI0Njg6PAIAAAAA" +
        "AAAAAICAgAAAAAAAQAAAAICAT2dnUwAErjMAAAAAAADvwT9AAgAAAIL6A24PGCweHx8fHiAgICAfHzFUdOHlt/71v5xA8Horr9hefDE+Go0Gui4B2nleg7vk" +
        "dcQC56QKICEKAAAAAAAAAAjcEwDJ8b//1yx7WE411Qdse329GAAeej6Vu5T2sAlObhWwGsDvXwoAAAAAAAAAAKhvMwAeej7Vu5R5sw1OblVwUgAAAAAAAAAA" +
        "6A0AAMDjnyYAHno+lbuU9rAbnNwoOCkAAAAAAAAAAJw3AACoxrcAAB56PtW7lPmwDU5uFXBSAAAAAAAAAADQBAAAzB5qCgAeej6Vu5T2sANObitYDeDfvwkA" +
        "AAAAAAAAALivUQAeej6Vu5R2swlO7hdwUgAAAAAAAAAAWFMAAEA0bDQBAB56PpW7lPawCU5uFXBSAAAAAAAAAADoOwAA4N4NNQAAHno+lbuU9rAJTm4VcFIA" +
        "AAAAAAAAADi3AACA+7neCAAeej6Vu5T2sA1OblVwUgAAAAAAAAAAWNMAACA2PTYFAB56PpW7lHazDU5uC1gN4P/9SQAAAAAAAAAAwN2sAAAeej7Vu5R5swlO" +
        "7gc4KQAAAAAAAAAAaAAAAMxMTAAA/mk+7LtAm8p+ITgJCFhN1+DnPwCACgAAAMBz29vVJfyKC0gqyFFD9ZZ3ohIKgA4aAF7I/RycJN23WDfcwIkYgxMPTyQk" +
        "LAAAAECT8dgnd0n78w3eXW+zYrahhidlTd96/dVb370txa/e+u5tKX711ndvS/GrrO9SFvtV1k/K5i0ar0AHAA==";

    private readonly string _dir = Directory.CreateTempSubdirectory("bms-ogg-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void granule_이_터무니없이_큰_작은_OGG_도_메모리를_크게_잡지_않고_푼다()
    {
        var bytes = Convert.FromBase64String(TinyOggBase64);
        var normal = Decode(bytes, "normal.ogg", out var normalAllocated);

        SetLastGranule(bytes, 500_000_000);
        var broken = Decode(bytes, "broken.ogg", out var brokenAllocated);

        // 표본은 그대로 나온다. 다만 미리 잡는 버퍼는 파일 크기 × 128 안이다.
        Assert.True(broken.Pcm16.Length >= normal.Pcm16.Length * 9 / 10, $"{broken.Pcm16.Length} vs {normal.Pcm16.Length}");
        Assert.True(brokenAllocated < 16L * 1024 * 1024, $"{brokenAllocated / 1048576.0:F1}MB 를 잡았다 (정상 파일 {normalAllocated / 1048576.0:F1}MB)");
    }

    private OggAudioData Decode(byte[] bytes, string name, out long allocated)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, bytes);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var data = OggDecoder.Decode(path);
        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        return data;
    }

    // 마지막 Ogg 페이지의 granule 을 바꾸고 페이지 CRC 를 다시 계산한다.
    private static void SetLastGranule(byte[] bytes, long granule)
    {
        var last = -1;
        for (var i = 0; i + 4 <= bytes.Length; i++)
        {
            if (bytes[i] == (byte)'O' && bytes[i + 1] == (byte)'g' && bytes[i + 2] == (byte)'g' && bytes[i + 3] == (byte)'S')
                last = i;
        }

        Assert.True(last >= 0);
        var segments = bytes[last + 26];
        var size = 27 + segments;
        for (var i = 0; i < segments; i++)
            size += bytes[last + 27 + i];

        BitConverter.TryWriteBytes(bytes.AsSpan(last + 6, 8), granule);
        BitConverter.TryWriteBytes(bytes.AsSpan(last + 22, 4), 0u);
        BitConverter.TryWriteBytes(bytes.AsSpan(last + 22, 4), OggCrc(bytes.AsSpan(last, size)));
    }

    private static uint OggCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (var b in data)
        {
            crc ^= (uint)b << 24;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
        }

        return crc;
    }
}
