using SixtarGateMod.Loaders;
using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests
{
    public class TextNormalizerTests
    {
        [Fact]
        public void RunsInTheSameModeAsTheGame() =>
            Assert.Equal("\u1100\u1161", "\u1100\u1161".Normalize(System.Text.NormalizationForm.FormC));

        [Theory]
        [InlineData("\u1112\u1169\u11AF\u1103\u1173 \u1109\u1175\u110C\u1161\u11A8", "홀드 시작")]
        [InlineData("\u110C\u1166\u1106\u1169\u11A8", "제목")]
        [InlineData("か\u3099ハ\u309A", "がパ")]
        [InlineData("Cafe\u0301", "Café")]
        [InlineData("이미 합쳐진 글 abc", "이미 합쳐진 글 abc")]
        [InlineData("", "")]
        public void Compose_JoinsMacStyleText(string text, string expected) =>
            Assert.Equal(expected, TextNormalizer.Compose(text));

        [Theory]
        [InlineData("１．５", "1.5")]
        [InlineData("1,5", "1.5")]
        [InlineData("１，５", "1.5")]
        [InlineData("－３", "-3")]
        [InlineData("\u22123", "-3")]
        [InlineData("1,000.5", "1,000.5")]
        [InlineData("1,2,3", "1,2,3")]
        [InlineData("　30　", "30")]
        public void ToNumberText_ReadsFullWidthAndCommaDecimal(string text, string expected) =>
            Assert.Equal(expected, TextNormalizer.ToNumberText(text));

        [Fact]
        public void Config_ReadsFullWidthAndCommaDecimalLikeTheOtherMods()
        {
            var m = new Dictionary<string, string> { ["on"] = "１", ["off"] = "ＯＦＦ", ["n"] = "３２", ["f"] = "０，６", ["d"] = "1,5" };
            Assert.True(ModConfigParser.TryParseBool(m, "on", false, out bool on, out _) && on);
            Assert.True(ModConfigParser.TryParseBool(m, "off", true, out bool off, out _) && !off);
            Assert.Equal(32, ModConfigParser.ParseInt(m, "n", 0));
            Assert.Equal(0.6f, ModConfigParser.ParseFloat(m, "f", 0f));
            Assert.Equal(1.5, ModConfigParser.ParseDouble(m, "d", 0));
        }

        // 맥에서 압축한 곡 폴더: 폴더 이름과 info.txt 이름표가 자모로 풀려 있다.
        [Fact]
        public void Album_FromMac_ShowsJoinedHangul()
        {
            string root = Path.Combine(Path.GetTempPath(), "st-nfd-" + Guid.NewGuid().ToString("N"));
            string dir = Path.Combine(root, "\u1107\u1169\u11B7\u1102\u1161\u11AF");
            Directory.CreateDirectory(dir);
            try
            {
                string bms = Path.Combine(dir, "chart.bms");
                File.WriteAllText(bms, "#BPM 120\n#00111:01\n");
                Assert.Equal("봄날", HwaScan.BuildAlbumInfo(dir, bms, Directory.GetFiles(dir)).Title);
                File.WriteAllText(Path.Combine(dir, "info.txt"), "\u110C\u1166\u1106\u1169\u11A8 : \u1107\u1161\u1105\u1161\u11B7\n");
                Assert.Equal("바람", HwaScan.BuildAlbumInfo(dir, bms, Directory.GetFiles(dir)).Title);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
