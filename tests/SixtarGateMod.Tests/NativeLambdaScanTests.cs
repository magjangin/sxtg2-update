using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class NativeLambdaScanTests
{
    [Fact]
    public void Scan_ClosureToOwnerToTarget_ReturnsHit()
    {
        // mov rcx, [rcx+0x18] ; mov rcx, [rcx+0x30] ; ret
        byte[] code = { 0x48, 0x8B, 0x49, 0x18, 0x48, 0x8B, 0x49, 0x30, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(code, 0x18, 0x30));
    }

    [Fact]
    public void Scan_OuterInstanceLambda_ReadsFieldDirectlyFromRcx()
    {
        // ownerPtrOffset == 0 -> rcx is owner directly
        // mov rcx, [rcx+0x40] ; ret
        byte[] code = { 0x48, 0x8B, 0x49, 0x40, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(code, 0, 0x40));
    }

    [Fact]
    public void Scan_ClosureCopiedToCalleeSavedRbx_SurvivesCall()
    {
        // mov rbx, rcx (48 89 CB)
        // call +0 (E8 00 00 00 00) -> clobbers rcx, keeps rbx
        // mov rax, [rbx+0x18] (48 8B 43 18)
        // mov rcx, [rax+0x28] (48 8B 48 28)
        byte[] code =
        {
            0x48, 0x89, 0xCB,
            0xE8, 0x00, 0x00, 0x00, 0x00,
            0x48, 0x8B, 0x43, 0x18,
            0x48, 0x8B, 0x48, 0x28,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(code, 0x18, 0x28));
    }

    [Fact]
    public void Scan_VolatileRcxClobberedByCall_RejectsFalseHit()
    {
        // mov rcx, [rcx+0x18] ; call +0 ; mov rcx, [rcx+0x30]
        byte[] code =
        {
            0x48, 0x8B, 0x49, 0x18,
            0xE8, 0x00, 0x00, 0x00, 0x00,
            0x48, 0x8B, 0x49, 0x30,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
    }

    [Fact]
    public void Scan_XorAndLeaClobberOwner_RejectsFalseHit()
    {
        // mov rcx, [rcx+0x18] ; xor ecx, ecx ; mov rcx, [rcx+0x30]
        byte[] xorCode = { 0x48, 0x8B, 0x49, 0x18, 0x31, 0xC9, 0x48, 0x8B, 0x49, 0x30, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(xorCode, 0x18, 0x30));

        // mov rcx, [rcx+0x18] ; lea rcx, [rcx+0x10] ; mov rcx, [rcx+0x30]
        byte[] leaCode = { 0x48, 0x8B, 0x49, 0x18, 0x48, 0x8D, 0x49, 0x10, 0x48, 0x8B, 0x49, 0x30, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(leaCode, 0x18, 0x30));
    }

    [Fact]
    public void Scan_FakeMovInsideImmediate_IgnoredInStrictMode()
    {
        // mov rax, 0x30498B4818498B48 (contains bytes of mov rcx,[rcx+0x18] and mov rcx,[rcx+0x30] inside imm64)
        byte[] code = { 0x48, 0xB8, 0x48, 0x8B, 0x49, 0x18, 0x48, 0x8B, 0x49, 0x30, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.Inconclusive, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
    }

    [Fact]
    public void Scan_StopsAtDoubleInt3Padding()
    {
        // mov rcx, [rcx+0x18] ; int3 ; int3 ; mov rcx, [rcx+0x30] (next function)
        byte[] code = { 0x48, 0x8B, 0x49, 0x18, 0xCC, 0xCC, 0x48, 0x8B, 0x49, 0x30 };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(code, 0x18, 0x30));
    }

    [Fact]
    public void Scan_NonPositiveTargetOffset_ReturnsInconclusive()
    {
        byte[] code = { 0x48, 0x8B, 0x49, 0x18, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.Inconclusive, NativeLambdaScan.Scan(code, 0x18, 0));
        Assert.Equal(NativeLambdaScan.Result.Inconclusive, NativeLambdaScan.Scan(code, 0x18, -8));
    }

    [Fact]
    public void Scan_StopsAtSingleInt3Padding()
    {
        // mov rcx, [rcx+0x18] ; int3 ; mov rcx, [rcx+0x30] (next function)
        byte[] code = { 0x48, 0x8B, 0x49, 0x18, 0xCC, 0x48, 0x8B, 0x49, 0x30 };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: false));
    }

    [Fact]
    public void Scan_Disp32AndLooseMode_DetectLargeFieldOffsets()
    {
        // mov rax, [rcx+0x120] ; mov rcx, [rax+0x240] ; ret
        byte[] strictCode =
        {
            0x48, 0x8B, 0x81, 0x20, 0x01, 0x00, 0x00,
            0x48, 0x8B, 0x88, 0x40, 0x02, 0x00, 0x00,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(strictCode, 0x120, 0x240, trackRegisters: true));
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(strictCode, 0x120, 0x240, trackRegisters: false));
    }

    [Fact]
    public void Scan_ForwardBranchContinuesPastEarlyRet_ToFindTarget()
    {
        // jz +5 (74 05) -> mov [rcx+0x18] (after ret):
        // 0: 74 05 (jz +5 -> offset 7)
        // 2: 48 8B 49 18 (mov rcx, [rcx+0x18])
        // 6: C3 (ret) -- inside forward branch span [0..7], so ScanStrict continues!
        // 7: 48 8B 49 30 (mov rcx, [rcx+0x30])
        // 11: C3
        byte[] code = { 0x74, 0x05, 0x48, 0x8B, 0x49, 0x18, 0xC3, 0x48, 0x8B, 0x49, 0x30, 0xC3 };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
    }

    [Fact]
    public void Scan_ForwardUnconditionalJmpOverRet_AndMovLoadRegCopy_ReturnsHit()
    {
        // 0: 48 8B D9       mov rbx, rcx (MovLoad64 mod=3: copies closure from rcx to rbx)
        // 3: E9 01 00 00 00 jmp +1 (jumps past ret at offset 8 to offset 9)
        // 8: C3             ret
        // 9: 48 8B 43 18    mov rax, [rbx+0x18]
        // 13: 48 8B 48 30   mov rcx, [rax+0x30]
        // 17: C3            ret
        byte[] code =
        {
            0x48, 0x8B, 0xD9,
            0xE9, 0x01, 0x00, 0x00, 0x00,
            0xC3,
            0x48, 0x8B, 0x43, 0x18,
            0x48, 0x8B, 0x48, 0x30,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.Hit, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
    }

    [Fact]
    public void ScanStrict_OutOfRangeTailCallJmp_DoesNotSkipRetIntoNextFunction()
    {
        // mov rax, [rcx+0x18]; jmp +0x1000 (버퍼 밖 tail-call); mov rcx, [rax+0x30] (다음 함수)
        // 버퍼 밖 분기는 maxBranchTarget에 넣지 않으므로 jmp에서 멈춰야 한다(OwnerOnly, Hit 아님).
        byte[] code =
        {
            0x48, 0x8B, 0x41, 0x18,
            0xE9, 0x00, 0x10, 0x00, 0x00,
            0x48, 0x8B, 0x48, 0x30,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(code, 0x18, 0x30, trackRegisters: true));
    }

    [Fact]
    public void ScanLoose_StopsAtRetOrTailJmp_DoesNotCrossIntoNextFunction()
    {
        // NOP 패딩 뒤에 다음 함수가 이어져도 Ret 경계에서 멈춰야 한다(OwnerOnly, Hit 아님).
        byte[] afterRet =
        {
            0x48, 0x8B, 0x41, 0x18, // mov rax, [rcx+0x18]
            0xC3,                   // ret
            0x90, 0x90,             // nop padding (0xCC 아님)
            0x48, 0x8B, 0x48, 0x30, // 다음 함수: mov rcx, [rax+0x30]
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(afterRet, 0x18, 0x30, trackRegisters: false));

        // 버퍼 밖 tail-call jmp도 경계로 정지
        byte[] afterTailJmp =
        {
            0x48, 0x8B, 0x41, 0x18,
            0xE9, 0x00, 0x10, 0x00, 0x00,
            0x48, 0x8B, 0x48, 0x30,
            0xC3,
        };
        Assert.Equal(NativeLambdaScan.Result.OwnerOnly, NativeLambdaScan.Scan(afterTailJmp, 0x18, 0x30, trackRegisters: false));
    }
}
