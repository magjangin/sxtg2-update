using System.Linq;
using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class BmsParserTests
{
    [Fact]
    public void Parse_BasicChart_ComputesBaseBpmAndMaxTime()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#TITLE Test Song",
            "#ARTIST Composer",
            "#00116:0100",
        });

        Assert.Equal(120f, result.BaseBpm);
        Assert.Equal("Test Song", result.Title);
        Assert.Equal("Composer", result.Artist);
        // 120 BPM => 240 / 120 = 2.0s per measure
        Assert.Equal(2.0f, result.MaxTime, 3);
    }

    [Theory]
    [InlineData('\u3000')]
    [InlineData('\u00A0')]
    public void Parse_FullWidthBlankAfterHeaderName_IsReadAndRewrittenForTheGame(char blank)
    {
        string[] lines = { $"#BPM{blank}160", $"#BPM01{blank}240", $"#TITLE{blank}제목", "#00108:01", "#00216:01" };
        var result = BmsParser.Parse(lines);
        Assert.Equal(160f, result.BaseBpm);
        Assert.Equal("제목", result.Title);
        Assert.Equal(2.5f, result.MaxTime, 3);

        // 게임은 "#BPM 값"처럼 빈칸 하나만 읽으므로 고친 글을 넘겨야 한다
        string forGame = GameBmsNormalizer.Normalize(string.Join("\n", lines), out var fixes);
        Assert.NotNull(fixes);
        Assert.Contains("#BPM 160", forGame);
        Assert.Contains("#BPM01 240", forGame);
    }

    [Fact]
    public void Parse_IgnoresColonInsideTitleHeader()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 150",
            "#TITLE Mix 11:30",
        });

        Assert.Equal("Mix 11:30", result.Title);
        Assert.Equal(0f, result.MaxTime);
    }

    [Fact]
    public void Parse_AppliesMeasureLengthAndBpmChanges()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",       // 2.0s per standard measure
            "#BPM01 240",     // 1.0s per standard measure
            "#00002:0.5",     // measure 0 is 0.5x => 1.0s
            "#00108:0100",    // at measure 1.0, BPM becomes 240
            "#00216:0100",    // measure 2 start = 1.0s (m0) + 1.0s (m1 @ 240) = 2.0s
        });

        Assert.Equal(120f, result.BaseBpm);
        Assert.Equal(2.0f, result.MaxTime, 3);
    }

    // v2.11.52: 실제 시각을 바꾸지 않는 변속(기준 BPM과 같은 값)·배율 1.0 마디만 있으면 고정 공식 빠른 경로로 가도
    // 구간 표 경로와 같은 시각이어야 한다(3a02fda에서 추가된 경로의 회귀 시험).
    [Theory]
    [InlineData("#00103:F0")]            // 16진 변속(채널 03) 240 = 기준 BPM
    [InlineData("#00108:01")]            // 확장 변속(채널 08) → #BPM01 240 = 기준 BPM
    [InlineData("#00102:1.0")]           // 배율 1.0 마디
    [InlineData("#00102:1")]
    public void Parse_NoEffectiveTempoChange_MatchesConstantFormula(string neutralLine)
    {
        var plain = BmsParser.Parse(new[] { "#BPM 240", "#00216:0100", "#00416:0200", "#00516:0300" });
        var withNeutral = BmsParser.Parse(new[] { "#BPM 240", "#BPM01 240", neutralLine, "#00216:0100", "#00416:0200", "#00516:0300" });
        Assert.Equal(240f, withNeutral.BaseBpm);
        Assert.Equal(plain.MaxTime, withNeutral.MaxTime, 4);
        Assert.Equal(5.0f, withNeutral.MaxTime, 3); // 마디 5 시작 = 5 × 240/240
    }

    [Fact]
    public void Parse_RealTempoChangeAfterNeutralOnes_StillUsesSegments()
    {
        // 같은 값 변속 뒤에 진짜 변속이 있으면 빠른 경로로 가면 안 된다: 마디 0~1은 1초씩, 마디 2부터 BPM 120(2초씩)
        var result = BmsParser.Parse(new[] { "#BPM 240", "#00103:F0", "#00203:78", "#00416:0100" });
        Assert.Equal(6.0f, result.MaxTime, 3); // 1 + 1 + 2 + 2
    }

    [Fact]
    public void Parse_HandlesLongNotesAndIgnoresUnmatchedEnd()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 240", // 1.0s per measure
            "#00116:0300", // unmatched end at 1.0s -> ignored
            "#00216:0200", // start at 2.0s
            "#00416:0300", // end at 4.0s
        });

        Assert.Equal(4.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_DuplicateBpmAtSamePositionUsesLastEffectiveBpm()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#BPM01 240",
            "#00103:78",   // 120 BPM at measure 1.0
            "#00108:01",   // overwritten to 240 BPM at exact same measure 1.0
            "#00216:0100", // measure 0 @ 120 (2.0s) + measure 1 @ 240 (1.0s) = 3.0s
        });

        Assert.Equal(3.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_TitleAndArtistRequireWhitespaceSeparator()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#TITLE2 Wrong",
            "#TITLE Real Title",
            "#ARTIST_EN Wrong",
            "#ARTIST Real Artist",
        });

        Assert.Equal("Real Title", result.Title);
        Assert.Equal("Real Artist", result.Artist);
    }

    [Fact]
    public void Parse_RejectsInfinityBpmAndMeasureScale()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM Infinity",
            "#00002:Infinity",
            "#00116:0100",
        });

        Assert.Equal(150f, result.BaseBpm);
        Assert.Equal(240f / 150f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_NativeBmsChannels_ComputeMaxTime()
    {
        // 게임 네이티브 채널(19, 51, 비-01..05 WAV 키)도 MaxTime에 반영돼야 함
        var result = BmsParser.Parse(new[]
        {
            "#BPM 240", // 1.0s per measure
            "#00119:0100",
            "#00251:0001", // 2.5s
            "#00311:1A00", // 3.0s
            "#00411:0A04", // 게임이 무시하는 값(CreateMarkers 0x7ED030): 길이에 넣지 않음
            "#00516:01",   // 게임 형식에 없는 채널
        });

        Assert.Equal(3.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_ThreeCharChartAndMidMeasureBpm()
    {
        var result = BmsParser.Parse(new[]
        {
            "#WAV001 hit.wav",
            "#BPM 120",        // 2.0s per measure
            "#00003:00F0",     // measure 0.5에서 0xF0 = 240 BPM (1.0s per measure). 03은 3자리 차트에서도 16진 두 글자다
            "#00116:001000",   // m0 전반 1.0s + m0 후반 0.5s = 1.5s
        });

        Assert.Equal(1.5f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_ZeroOrNearZeroBpm_DoesNotProduceInfiniteOrCrash()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 0",
            "#BPM01 0.0001",
            "#00008:0100",
            "#00116:0100",
        });

        Assert.True(float.IsFinite(result.MaxTime));
        // BaseBpm=150, measure 0 @ 0.1 BPM = 2400.0s
        Assert.Equal(2400f, result.MaxTime, 1);
    }

    [Fact]
    public void Parse_InvalidOrSparseMeasureIndex_DoesNotThrowIndexOutOfRange()
    {
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#00002:1.0",
            "#00516:0100",
        });

        Assert.True(float.IsFinite(result.MaxTime));
        Assert.Equal(10.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_UnicodeDigitsInDataLine_AreIgnoredSafely()
    {
        // 전각 유니코드 숫자 '０'(U+FF10)는 데이터 줄로 취급하지 않아 거대 마디 배열 할당이 일어나지 않음
        var result = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#００１16:0100",
            "#00116:0100",
        });

        Assert.Equal(2.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_WavCmdHeader_DoesNotTriggerThreeCharMode()
    {
        var result = BmsParser.Parse(new[]
        {
            "#WAVCMD 01 128",
            "#BPM 120",
            "#00116:0100", // 2자리 차트: 3자리 모드로 오인되면 noteCount=1 -> 마디 시작 2.0s가 아니라 0.5/1에서 틀어짐
            "#00111:0001", // 2.0 + 1.0 = 3.0s
        });

        Assert.Equal(3.0f, result.MaxTime, 3);
    }

    [Fact]
    public void Parse_DropsReplacementCharHeaders_AndHandlesEmptyInput()
    {
        var empty = BmsParser.Parse(System.Array.Empty<string>());
        Assert.Equal(150f, empty.BaseBpm);
        Assert.Equal(0f, empty.MaxTime);

        var bad = BmsParser.Parse(new[]
        {
            "#TITLE Bad\uFFFDTitle",
            "#ARTIST Bad\uFFFDArtist",
        });
        Assert.Equal("", bad.Title);
        Assert.Equal("", bad.Artist);
    }

    [Fact]
    public void Parse_SpanOverload_MatchesLineArrayOverload()
    {
        string text = "#BPM 120\r\n#TITLE Span Test\r\n#00116:0100\r\n#00211:0001\r\n";
        var fromSpan = BmsParser.Parse(text.AsSpan());
        var fromLines = BmsParser.Parse(text.Split('\n'));
        Assert.Equal(fromLines, fromSpan);
    }

    [Fact]
    public void Parse_ThreeCharChartWithTwoCharBpm_BgaChannel04Ignored_AndExtremeScaleCapped()
    {
        // 3자리 차트의 2자리 BPM 줄(#00003:F0) 적용, 표준 BGA 채널 04 무시, 극대 배율(1e40) 차단, 0.0 시작 BPM 반영
        var result = BmsParser.Parse(new[]
        {
            "#WAV001 hit.wav",
            "#BPM 120",
            "#00003:F0",     // measure 0.0 -> 240 BPM (1.0s per measure)
            "#00002:1e40",   // 상한 초과로 무시됨
            "#00116:001000", // 1.0s
            "#01004:0100",   // 표준 BMS BGA 채널 04 -> 노트로 치지 않음
        });
        Assert.Equal(1.0f, result.MaxTime, 3);

        // sxtg2 OPEN(값 04 시작 / 05 끝, 단독 05 무시)
        var openRes = BmsParser.Parse(new[]
        {
            "#BPM 240",
            "#00111:0500",
            "#00211:0400",
            "#00312:0500",
        });
        Assert.Equal(3.0f, openRes.MaxTime, 3);
    }

    [Fact]
    public void ParseBmsFile_ReadsDiskFile_AndLogsMissingFileError()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"sxtg_bms_{Guid.NewGuid():N}.bms");
        try
        {
            File.WriteAllText(temp, "#BPM 120\n#TITLE Disk Song\n#00116:0100\n");
            var ok = BmsParser.ParseBmsFile(temp);
            Assert.NotNull(ok);
            Assert.Equal("Disk Song", ok!.Title);
            Assert.Equal(2.0f, ok.MaxTime, 3);
        }
        finally { File.Delete(temp); }

        string missing = Path.Combine(Path.GetTempPath(), $"sxtg_missing_{Guid.NewGuid():N}.bms");
        Assert.Null(BmsParser.ParseBmsFile(missing));
        Assert.Contains(SixtarGateMod.Managers.ModLog.RecordedErrors, m => m.Contains(missing));
    }

    [Fact]
    public void Parse_NativeChartWithWav03_AndBpm3CharHeader_ComputeExactMaxTime()
    {
        var native = BmsParser.Parse(new[]
        {
            "#BPM 240",
            "#00119:0100", // 네이티브 채널 19 -> sxtg2 아님
            "#00211:0300", // 네이티브에서는 03도 일반 WAV 키이므로 무시되지 않고 MaxTime=2.0에 반영
        });
        Assert.Equal(2.0f, native.MaxTime, 3);

        var bpm3 = BmsParser.Parse(new[]
        {
            "#WAV001 hit.wav",
            "#BPM 120",
            "#BPM00A 240",
            "#00008:00000A",
            "#00116:001000", // 전반 1.0s + 후반 0.5s = 1.5s
        });
        Assert.Equal(1.5f, bpm3.MaxTime, 3);
    }

    [Fact]
    public void Parse_ThreeCharChartWithTwoCharBpmKeys_ReadsBpmLinesTwoWide()
    {
        // 0~2/3마디 120 BPM(4/3초), 2/3~1마디 240 BPM(1/3초), 1마디 240 BPM(1초) → 2마디 첫 노트는 8/3초.
        // 예전에는 08 줄을 세 글자씩 읽어 1/2마디에서 바뀐 것으로 계산했다(v2.13.3). 표시용 #BPMMAX는 3자리 이름으로 세지 않는다.
        foreach (string change in new[] { "#00008:000001", "#00003:0000F0" })
        {
            var result = BmsParser.Parse(new[] { "#WAV001 hit.wav", "#BPM 120", "#BPMMAX 240", "#BPM01 240", change, "#00216:001000" });
            Assert.Equal(8f / 3f, result.MaxTime, 3);
        }
    }

    [Fact]
    public void Parse_AddsStopsBeforeTheLastNote()
    {
        // 정지 192 = 4/4 한 마디. 정지와 같은 자리의 노트는 멈추기 전에 치므로 밀리지 않는다.
        string[] head = { "#BPM 120", "#STOP01 192", "#STOP02 48", "#BPM01 240" };
        float Max(params string[] lines) => BmsParser.Parse(head.Concat(lines).ToArray()).MaxTime;

        Assert.Equal(2.0f, Max("#00109:01", "#00116:0100"), 3);          // 같은 자리
        Assert.Equal(5.0f, Max("#00109:01", "#00116:0001"), 3);          // 2 + 정지 2 + 반 마디 1
        Assert.Equal(3.5f, Max("#00108:01", "#00109:01", "#00116:0001"), 3); // 같은 자리 변속 뒤의 BPM(240)으로 잰다
        Assert.Equal(3.5f, Max("#00109:01", "#00109:02", "#00116:0001"), 3); // 겹쳐 적으면 뒤엣것
        Assert.Equal(3.0f, Max("#00109:03", "#00116:0001"), 3);          // 정의가 없으면 무시
    }

    [Fact]
    public void Parse_ReadsStopWidthOfThreeCharCharts()
    {
        // iBMSC 계열은 #WAV001 차트에서도 채널 09를 두 글자로 저장한다. 세 글자 정의가 있으면 세 글자로 읽는다.
        Assert.Equal(5.0f, BmsParser.Parse(new[] { "#BPM 120", "#WAV001 a.wav", "#STOP01 192", "#00109:010000", "#00116:000001" }).MaxTime, 3);
        Assert.Equal(5.0f, BmsParser.Parse(new[] { "#BPM 120", "#WAV001 a.wav", "#STOP001 192", "#00109:001000", "#00116:000001" }).MaxTime, 3);
    }

    [Fact]
    public void Parse_ReadsOnlyTheBranchHandedToTheGame()
    {
        // 게임은 #RANDOM/#IF를 해석하지 않으므로 LoadChartText가 한 갈래만 남겨 넘긴다. 곡 길이도 같은 갈래만 본다(v2.18.7).
        var lines = new[]
        {
            "#BPM 120",
            "#RANDOM 2",
            "#IF 1",
            "#00116:01",
            "#ENDIF",
            "#IF 2",
            "#00516:01",
            "#ENDIF",
            "#ENDRANDOM",
            "#SWITCH 2",
            "#CASE 2",
            "#00516:01",
            "#SKIP",
            "#CASE 1",
            "#00216:01",
            "#SKIP",
            "#DEF",
            "#00516:01",
            "#ENDSW",
        };
        Assert.Equal(4.0f, BmsParser.Parse(lines).MaxTime, 3);
        Assert.Equal(4.0f, BmsParser.Parse(BmsControlFlow.Apply(string.Join("\r\n", lines), out var report).AsSpan()).MaxTime, 3);
        Assert.True(report.HasControlFlow);
        Assert.Equal(3, report.SkippedLines);
    }

    [Fact]
    public void Parse_NullOrEmptyInputs_ReturnDefaultSafely()
    {
        var rNull = BmsParser.Parse((string[])null!);
        Assert.Equal(150f, rNull.BaseBpm);
        Assert.Equal(0f, rNull.MaxTime);

        var rEmpty = BmsParser.Parse(Array.Empty<string>());
        Assert.Equal(150f, rEmpty.BaseBpm);
        Assert.Equal(0f, rEmpty.MaxTime);

        Assert.Null(BmsParser.ParseBmsFile(""));
        Assert.Null(BmsParser.ParseBmsFile(null!));

        var rSingle = BmsParser.Parse(new[] { "#BPM 120\n#00116:01" });
        Assert.Equal(120f, rSingle.BaseBpm);
        Assert.Equal(2.0f, rSingle.MaxTime, 3);
    }

    [Fact]
    public void Parse_OrphanEndMarkerAndUnsupportedNative50_57_DoNotCountAsNotes()
    {
        var orphanEnd = BmsParser.Parse(new[] { "#BPM 120", "#00116:0305" });
        Assert.False(orphanEnd.HasNotes);
        Assert.Equal(0f, orphanEnd.MaxTime);

        var unsupported = BmsParser.Parse(new[] { "#BPM 120", "#00150:01", "#00257:01" });
        Assert.False(unsupported.HasNotes);
        Assert.Equal(0f, unsupported.MaxTime);

        var validNative = BmsParser.Parse(new[] { "#BPM 120", "#00151:01", "#00258:01" });
        Assert.True(validNative.HasNotes);
        Assert.Equal(4.0f, validNative.MaxTime, 3);
    }

    [Fact]
    public void Parse_IgnoresStop00DefinitionAndBpmRangeCommands()
    {
        var r = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#BPMMAX 240",
            "#BPMMIN 60",
            "#STOP00 192",
            "#STOP000 192",
            "#00009:00",
            "#00116:01",
        });
        Assert.Equal(120f, r.BaseBpm);
        Assert.Equal(2.0f, r.MaxTime, 3); // #STOP00이 무시되어 1마디 2.0초 그대로
    }

    [Fact]
    public void Parse_Stop000DoesNotForceThreeCharStopWidth()
    {
        // #WAV001 차트에서 유효한 2자리 #STOP01과 무시되는 #STOP000이 함께 있어도 채널 09는 2자리로 읽어야 한다.
        var r = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#WAV001 a.wav",
            "#STOP01 192",
            "#STOP000 192",
            "#00109:010000",
            "#00116:000001",
        });
        Assert.Equal(5.0f, r.MaxTime, 3);
    }

    [Fact]
    public void Parse_TitleAndArtistSupportFullWidthSpaceSeparator()
    {
        var r = BmsParser.Parse(new[]
        {
            "#BPM 120",
            "#TITLE\u3000전각 제목",
            "#ARTIST\u3000전각 작곡가",
        });
        Assert.Equal("전각 제목", r.Title);
        Assert.Equal("전각 작곡가", r.Artist);
    }

    [Theory]
    [InlineData("04", "05", "18")] // OPEN 게이트는 여러 채널이 한 줄로 모인다
    [InlineData("02", "03", "11")] // 롱노트는 같은 레인끼리
    public void Parse_BackToBackLongs_SongLengthIgnoresLineOrder(string start, string end, string nextChannel)
    {
        string first = nextChannel == "18" ? "16" : nextChannel;
        string[] lines = { $"#000{first}:{start}00", $"#001{first}:{end}00", $"#001{nextChannel}:{start}00", $"#003{nextChannel}:{end}00" };
        var forward = BmsParser.Parse(new[] { "#BPM 120", lines[0], lines[1], lines[2], lines[3] });
        var backward = BmsParser.Parse(new[] { "#BPM 120", lines[3], lines[2], lines[1], lines[0] });
        Assert.Equal(6.0f, forward.MaxTime, 3);
        Assert.Equal(6.0f, backward.MaxTime, 3);
    }
}
