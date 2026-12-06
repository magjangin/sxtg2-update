using System.Globalization;
using System.Text;
using SixtarGateMod.Loaders;
using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>
/// 테스트 런타임이 MelonLoader .NET 런타임(<c>MelonLoader/net6/MelonLoader.runtimeconfig.json</c>:
/// <c>System.Globalization.Invariant=true</c>, <c>PredefinedCulturesOnly=true</c>)과 같은 조건인지(v2.7.8).
/// 테스트 csproj의 <c>InvariantGlobalization</c>을 지우면 여기서 실패한다. v2.7.7 전에는 테스트가 일반 런타임에서 돌아
/// 문화권으로 OS 언어를 읽는 코드가 실제 게임에서는 늘 영어인 것을 잡지 못했다.
/// </summary>
public class RuntimeParityTests
{
    [Fact]
    public void Tests_RunInInvariantGlobalizationMode_LikeMelonLoader()
    {
        Assert.Equal("", CultureInfo.CurrentCulture.Name);
        Assert.Equal("", CultureInfo.CurrentUICulture.Name);
        // 고정 모드 + PredefinedCulturesOnly: 이름 있는 문화권은 만들 수 없다(게임 안에서도 같음).
        Assert.Throws<CultureNotFoundException>(() => CultureInfo.GetCultureInfo("ko-KR"));
    }

    [Fact]
    public void CultureFallbacks_GiveSafeDefaults_InInvariantMode()
    {
        // OS 값을 못 읽고 문화권만 남으면: 언어는 영어, ANSI 코드 페이지는 CJK 후보 없음(0).
        Assert.Equal("english", OfflineSaveStore.SteamLanguageFor(CultureInfo.CurrentUICulture.Name));
        Assert.Equal(0, TextDecoder.PickAnsiCodePage(0, CultureInfo.CurrentCulture.TextInfo.ANSICodePage));
    }

    [Fact]
    public void LegacyCodePages_StillDecode_InInvariantMode()
    {
        // 세계화 고정 모드도 CodePagesEncodingProvider(CP949·932·936)는 쓸 수 있어야 info.txt를 읽는다.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        byte[] cp949 = { 0xC7, 0xD1, 0xB1, 0xDB }; // "한글"
        Assert.Equal("한글", Encoding.GetEncoding(949).GetString(cp949));
        byte[] sjis = { 0x82, 0xA0 }; // "あ"
        Assert.Equal("あ", Encoding.GetEncoding(932).GetString(sjis));
    }
}
