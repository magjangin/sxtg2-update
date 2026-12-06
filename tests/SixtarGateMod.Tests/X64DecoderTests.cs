using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class X64DecoderTests
{
    [Fact]
    public void TryDecode_MovLoad64WithDisp8_ExtractsRegBaseDisp()
    {
        // mov rcx, [rcx+0x18]
        byte[] code = { 0x48, 0x8B, 0x49, 0x18 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(4, ins.Length);
        Assert.Equal(X64Decoder.Kind.MovLoad64, ins.Kind);
        Assert.Equal(1, ins.Reg);
        Assert.Equal(1, ins.BaseReg);
        Assert.Equal(0x18, ins.Disp);
    }

    [Fact]
    public void TryDecode_RexWOverridesOperandSizePrefix66()
    {
        // 66 48 C7 C0 78 56 34 12  => mov rax, imm32 (8 bytes, not 6 bytes)
        byte[] code = { 0x66, 0x48, 0xC7, 0xC0, 0x78, 0x56, 0x34, 0x12 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(8, ins.Length);
        Assert.Equal(1 << 0, ins.Writes);
    }

    [Fact]
    public void TryDecode_Prefix66WithoutRexW_UsesImm16()
    {
        // 66 C7 C0 34 12 => mov ax, 0x1234 (5 bytes)
        byte[] code = { 0x66, 0xC7, 0xC0, 0x34, 0x12 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(5, ins.Length);
    }

    [Fact]
    public void TryDecode_VexMap1WithImm8_ConsumesImmediateByte()
    {
        // C5 F9 70 C1 1B => vpshufd xmm0, xmm1, 0x1B (5 bytes: C5, byte1, op=70, modrm=C1, imm8=1B)
        byte[] code = { 0xC5, 0xF9, 0x70, 0xC1, 0x1B };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(5, ins.Length);
    }

    [Fact]
    public void TryDecode_RipRelativeLoad_SetsBaseRegNegativeOne()
    {
        // 48 8B 05 10 00 00 00 => mov rax, [rip+0x10]
        byte[] code = { 0x48, 0x8B, 0x05, 0x10, 0x00, 0x00, 0x00 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(7, ins.Length);
        Assert.Equal(-1, ins.BaseReg);
    }

    [Fact]
    public void TryDecode_SibWithR12Base_DecodesBaseReg12()
    {
        // 49 8B 44 24 20 => mov rax, [r12+0x20]
        byte[] code = { 0x49, 0x8B, 0x44, 0x24, 0x20 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(5, ins.Length);
        Assert.Equal(X64Decoder.Kind.MovLoad64, ins.Kind);
        Assert.Equal(0, ins.Reg);
        Assert.Equal(12, ins.BaseReg);
        Assert.Equal(0x20, ins.Disp);
    }

    [Fact]
    public void TryDecode_TruncatedInput_ReturnsFalseWithoutThrowing()
    {
        Assert.False(X64Decoder.TryDecode(System.Array.Empty<byte>(), 0, out _));
        Assert.False(X64Decoder.TryDecode(new byte[] { 0x48, 0x8B }, 0, out _));
        Assert.False(X64Decoder.TryDecode(new byte[] { 0xC5, 0xF9, 0x70, 0xC1 }, 0, out _)); // missing imm8
    }

    [Fact]
    public void TryDecode_Vzeroupper_ConsumesThreeBytesWithoutModRm()
    {
        // C5 F8 77 => vzeroupper (3 bytes, no ModRM, no GPR writes)
        byte[] code = { 0xC5, 0xF8, 0x77, 0xC3 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(3, ins.Length);
        Assert.Equal(0, ins.Writes);
    }

    [Fact]
    public void TryDecode_SibWithIndexRegister_SetsBaseRegNegativeOne()
    {
        // 48 8B 44 C1 18 => mov rax, [rcx + rax*8 + 0x18]
        byte[] code = { 0x48, 0x8B, 0x44, 0xC1, 0x18 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(5, ins.Length);
        Assert.Equal(-1, ins.BaseReg);
    }

    [Fact]
    public void TryDecode_CmpAlImm8_DoesNotWriteRax()
    {
        // 3C 01 => cmp al, 1
        byte[] code = { 0x3C, 0x01 };
        Assert.True(X64Decoder.TryDecode(code, 0, out var ins));
        Assert.Equal(2, ins.Length);
        Assert.Equal(0, ins.Writes);
    }

    [Fact]
    public void TryDecode_CdqeCdqLeaveAndRexXchgR8_MarkWrittenRegisters()
    {
        // 48 98 => cdqe (RAX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x48, 0x98 }, 0, out var cdqe));
        Assert.Equal(1 << 0, cdqe.Writes);

        // 99 => cdq (RDX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x99 }, 0, out var cdq));
        Assert.Equal(1 << 2, cdq.Writes);

        // C9 => leave (RSP, RBP)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xC9 }, 0, out var leave));
        Assert.Equal((1 << 4) | (1 << 5), leave.Writes);

        // 41 90 => xchg r8d, eax (RAX, R8)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x41, 0x90 }, 0, out var xchg));
        Assert.Equal((1 << 0) | (1 << 8), xchg.Writes);
    }

    [Fact]
    public void TryDecode_TwoByteCmovAndMovzx_PreserveSourceRmRegister()
    {
        // 48 0F 45 C3 => cmovne rax, rbx (writes RAX only, preserves RBX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x48, 0x0F, 0x45, 0xC3 }, 0, out var cmov));
        Assert.Equal(4, cmov.Length);
        Assert.Equal(1 << 0, cmov.Writes);

        // 0F B6 C3 => movzx eax, bl (writes RAX only, preserves RBX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x0F, 0xB6, 0xC3 }, 0, out var movzx));
        Assert.Equal(3, movzx.Length);
        Assert.Equal(1 << 0, movzx.Writes);

        // 48 0F B1 D9 => cmpxchg rcx, rbx (writes RAX and RCX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x48, 0x0F, 0xB1, 0xD9 }, 0, out var cmpx));
        Assert.Equal((1 << 0) | (1 << 1), cmpx.Writes);
    }

    [Fact]
    public void TryDecode_VexShiftImm8Length_AndXmmOpDoesNotClobberGpr()
    {
        // C5 F9 73 D0 04 => vpsrlq xmm0, xmm0, 4 (5 bytes, no GPR writes)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xC5, 0xF9, 0x73, 0xD0, 0x04 }, 0, out var vpsrl));
        Assert.Equal(5, vpsrl.Length);
        Assert.Equal(0, vpsrl.Writes);

        // C5 FA 10 43 20 => vmovss xmm0, [rbx+0x20] (5 bytes, no GPR writes)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xC5, 0xFA, 0x10, 0x43, 0x20 }, 0, out var vmovss));
        Assert.Equal(5, vmovss.Length);
        Assert.Equal(0, vmovss.Writes);
    }

    [Fact]
    public void TryDecode_Bmi1BlsrAndBmi2Mulx_WriteVvvvAndNotOpcodeExtension()
    {
        // C4 E2 F8 F3 CB => blsr rax, rbx (writes RAX via VEX.vvvv=0, NOT RCX from ModRM.reg=/1)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xC4, 0xE2, 0xF8, 0xF3, 0xCB }, 0, out var blsr));
        Assert.Equal(5, blsr.Length);
        Assert.Equal(1 << 0, blsr.Writes);

        // C4 E2 BB F6 C3 => mulx rax, r8, rbx (writes RAX via Reg=0 and R8 via VEX.vvvv=8)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xC4, 0xE2, 0xBB, 0xF6, 0xC3 }, 0, out var mulx));
        Assert.Equal(5, mulx.Length);
        Assert.Equal((1 << 0) | (1 << 8), mulx.Writes);
    }

    [Fact]
    public void TryDecode_InvalidVexMapPreVexPrefixAndNegativeOffset_ReturnFalse()
    {
        Assert.False(X64Decoder.TryDecode(new byte[] { 0xC4, 0xE0, 0xF8, 0xF3, 0xCB }, 0, out _)); // map 0
        Assert.False(X64Decoder.TryDecode(new byte[] { 0xC4, 0xE4, 0xF8, 0xF3, 0xCB }, 0, out _)); // map 4
        Assert.False(X64Decoder.TryDecode(new byte[] { 0x66, 0xC5, 0xF8, 0x77 }, 0, out _));       // 66 + VEX
        Assert.False(X64Decoder.TryDecode(new byte[] { 0x48, 0xC5, 0xF8, 0x77 }, 0, out _));       // REX + VEX
        Assert.False(X64Decoder.TryDecode(new byte[] { 0xC3 }, -1, out _));
    }

    [Fact]
    public void TryDecode_PrefixSensitiveSseAndThreeByteOpcodes_MarkExactWrites()
    {
        // F3 0F 7E C0 => movq xmm0, xmm0 (no GPR writes)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0xF3, 0x0F, 0x7E, 0xC0 }, 0, out var movq));
        Assert.Equal(4, movq.Length);
        Assert.Equal(0, movq.Writes);

        // 0F 38 F0 C3 => movbe eax, ebx (writes RAX only)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x0F, 0x38, 0xF0, 0xC3 }, 0, out var movbe));
        Assert.Equal(4, movbe.Length);
        Assert.Equal(1 << 0, movbe.Writes);

        // 0F 38 00 C3 => pshufb mm0, mm3 (does NOT write GPR)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x0F, 0x38, 0x00, 0xC3 }, 0, out var pshufb));
        Assert.Equal(4, pshufb.Length);
        Assert.Equal(0, pshufb.Writes);

        // 66 0F 3A 16 C0 00 => pextrd eax, xmm0, 0 (writes Rm = RAX)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x66, 0x0F, 0x3A, 0x16, 0xC0, 0x00 }, 0, out var pextrd));
        Assert.Equal(6, pextrd.Length);
        Assert.Equal(1 << 0, pextrd.Writes);

        // 88 C4 => mov ah, al (writes RAX high-byte -> reg 0, NOT RSP reg 4!)
        Assert.True(X64Decoder.TryDecode(new byte[] { 0x88, 0xC4 }, 0, out var movAh));
        Assert.Equal(2, movAh.Length);
        Assert.Equal(1 << 0, movAh.Writes);
    }

    [Theory]
    [InlineData(new byte[] { 0xC3 }, "ret (1-byte")]
    [InlineData(new byte[] { 0xF3, 0xC3 }, "rep ret")]
    [InlineData(new byte[] { 0xC2, 0x00, 0x00, 0xCC }, "ret 0")]
    [InlineData(new byte[] { 0x32, 0xC0, 0xC3 }, "xor al,al")]
    [InlineData(new byte[] { 0x30, 0xC0, 0xC3 }, "xor al,al")]
    [InlineData(new byte[] { 0x33, 0xC0, 0xC3 }, "xor eax,eax")]
    [InlineData(new byte[] { 0x31, 0xC0, 0xC3 }, "xor eax,eax")]
    [InlineData(new byte[] { 0xB0, 0x01, 0xC3 }, "mov al,1")]
    [InlineData(new byte[] { 0x48, 0x33, 0xC0, 0xC3 }, "xor rax,rax")]
    [InlineData(new byte[] { 0x0F, 0x57, 0xC0, 0xC3 }, "xorps")]
    [InlineData(new byte[] { 0x66, 0x0F, 0x57, 0xC0, 0xC3 }, "xorpd")]
    [InlineData(new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }, "mov eax,1")]
    public void IsTrivialStub_RecognizesIcfFoldedStubs(byte[] code, string expected)
    {
        Assert.True(X64Decoder.IsTrivialStub(code, out string desc));
        Assert.Contains(expected, desc);
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xF3 })]                              // 잘린 rep ret
    [InlineData(new byte[] { 0xC2, 0x08, 0x00 })]                  // ret 8 (스택 정리, 빈 스텁 아님)
    [InlineData(new byte[] { 0x32, 0xC0 })]                        // 잘림
    [InlineData(new byte[] { 0xB0, 0x00, 0xC3 })]                  // 목록에 없는 상수
    [InlineData(new byte[] { 0x48, 0x8B, 0xC1, 0xC3 })]            // mov rax,rcx; ret — 공유 여부는 런타임 ICF 스캔 몫
    [InlineData(new byte[] { 0x48, 0x89, 0x5C, 0x24, 0x08, 0x57 })] // 보통 함수 머리(mov [rsp+8],rbx; push rdi)
    [InlineData(new byte[] { 0xB8, 0x02, 0x00, 0x00, 0x00, 0xC3 })] // mov eax,2; ret
    public void IsTrivialStub_RejectsRealOrTruncatedCode(byte[] code)
        => Assert.False(X64Decoder.IsTrivialStub(code, out _));
}
