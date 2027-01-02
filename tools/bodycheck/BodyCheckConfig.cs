using Microsoft.CodeAnalysis.CSharp;

/// <summary>이 레포의 모드 csproj와 맞춰야 하는 값. 나머지 세 파일은 두 레포가 똑같이 쓴다.</summary>
internal static class BodyCheckConfig
{
    public const string ModFolder = "mod";
    public const LanguageVersion LanguageVersion = Microsoft.CodeAnalysis.CSharp.LanguageVersion.CSharp12;
    public const bool AllowUnsafe = true;

    // 모드 csproj가 ImplicitUsings=enable 이라 SDK가 넣는 것과 같은 using.
    public static readonly string[] ImplicitUsings =
    {
        "System", "System.Collections.Generic", "System.IO", "System.Linq",
        "System.Net.Http", "System.Threading", "System.Threading.Tasks",
    };

    /// <summary>자체 검사용: 게임 타입을 쓰는 정상 코드. 인터롭이 없어도 오류로 보고되면 안 된다.</summary>
    public const string SelfTestGameSource = "using Il2CppSixtarGate.Play; namespace BodyCheckSelfTest { static class C { static object M(JudgeProcessor p) => p.Something(); } }";
}
