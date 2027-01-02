using System;

namespace SixtarGateMod.Managers;

/// <summary>
/// 람다 본문 대조(<see cref="NativeLambdaScan"/>)용 최소 x64 명령 길이 해독기. IL2CPP 의존 없는 순수 함수.
///
/// 2026-11-12까지의 엄격 스캔은 바이트를 하나씩 밀며 <c>mov</c>만 골라 읽어서, 다른 명령의 변위·즉값 바이트를
/// <c>mov</c>로 잘못 읽을 수 있었고 <c>lea</c>/<c>call</c>/<c>xor</c>/<c>pop</c>이 레지스터를 덮는 것도 몰랐다
/// (예: BGA 람다는 <c>lea rcx,[rip+…]</c> → <c>call</c>로 rcx를 덮은 뒤 rbx에 둔 클로저를 씀).
/// 이 해독기로 명령 경계를 따라 걸으며 각 명령이 어느 레지스터에 쓰는지 알려 준다.
///
/// 범위: MSVC가 IL2CPP 람다에 내는 범용 정수·SSE·VEX 명령. 모르는 명령이면 길이 0 → 호출자는 거기서 멈춘다
/// (틀린 길이로 계속 가지 않음). 길이는 tools/lambdascan에서 capstone 결과와 대조해 시험.
/// </summary>
public static partial class X64Decoder
{
    public enum Kind
    {
        Other,
        /// <summary>MOV r64, r/m64 (8B, REX.W) — 레지스터 추적에서 따로 처리.</summary>
        MovLoad64,
        /// <summary>MOV r/m64, r64 (89, REX.W).</summary>
        MovStore64,
        Call,
        Ret,
        Jmp,
    }

    public struct Insn
    {
        public int Length;
        public Kind Kind;
        public bool HasModRm;
        public int Mod, Reg, Rm;        // REX 확장 반영(0~15)
        public int BaseReg;             // 메모리 피연산자의 기준 레지스터(-1: RIP/없음)
        public int Disp;                // 메모리 피연산자의 변위
        /// <summary>이 명령이 덮어쓰는 범용 레지스터 비트(정확하지 않으면 보수적으로 넓게).</summary>
        public int Writes;
    }

    public const int VolatileRegs = Rax | Rcx | Rdx | R8 | R9 | R10 | R11;

    /// <summary>옵코드 앞에 붙는 것들(그룹 1~4 접두사와 REX).</summary>
    private struct Prefixes
    {
        public bool OpSize16, F2, F3;
        public int Rex;
        public readonly bool W => (Rex & 8) != 0;
        public readonly int R => (Rex >> 2) & 1;
        public readonly int X => (Rex >> 1) & 1;
        public readonly int B => Rex & 1;
    }

    /// <summary><paramref name="code"/>의 <paramref name="at"/>에서 명령 하나를 해독. 모르면 false.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> code, int at, out Insn insn)
    {
        insn = default;
        insn.BaseReg = -1;
        if ((uint)at >= (uint)code.Length) return false;
        int i = at;
        if (!ReadPrefixes(code, ref i, out var prefix)) return false;

        byte op = code[i++];
        if (op is 0xC4 or 0xC5)
        {
            if (prefix.Rex != 0 || prefix.OpSize16 || prefix.F2 || prefix.F3) return false;
            if (!DecodeVex(code, ref i, op, ref insn)) return false;
        }
        else if (op == 0x0F)
        {
            if (i >= code.Length) return false;
            byte op2 = code[i++];
            byte extension = 0; // 0F 38 xx, 0F 3A xx
            if (op2 is 0x38 or 0x3A)
            {
                if (i >= code.Length) return false;
                extension = code[i++];
            }
            if (!DecodeBody(code, ref i, op2, DescribeTwoByte(op2, extension, prefix), prefix, ref insn)) return false;
        }
        else if (!DecodeBody(code, ref i, op, OneByteOps[op], prefix, ref insn)) return false;

        if (i > code.Length) return false;
        insn.Length = i - at;
        return true;
    }

    private static bool ReadPrefixes(ReadOnlySpan<byte> code, ref int i, out Prefixes prefix)
    {
        prefix = default;
        for (int n = 0; n < 8; n++)
        {
            if (i >= code.Length) return false;
            byte p = code[i];
            if (p == 0x66) prefix.OpSize16 = true;
            else if (p == 0xF2) prefix.F2 = true;
            else if (p == 0xF3) prefix.F3 = true;
            else if (p is not (0xF0 or 0x67 or 0x2E or 0x3E or 0x26 or 0x36 or 0x64 or 0x65)) break;
            i++;
        }
        // REX는 다른 접두사 뒤, 옵코드 바로 앞
        if (i < code.Length && (code[i] & 0xF0) == 0x40) prefix.Rex = code[i++];
        return i < code.Length;
    }

    /// <summary>옵코드 뒤의 ModRM·변위·즉값을 읽고, 표에 적힌 대로 덮어쓰는 레지스터를 채운다.</summary>
    private static bool DecodeBody(ReadOnlySpan<byte> code, ref int i, byte op, OpInfo info, in Prefixes prefix, ref Insn insn)
    {
        var traits = info.Traits;
        if ((traits & Op.Known) == 0) return false;
        insn.Kind = info.Kind;
        insn.Writes = info.Writes;

        if ((traits & Op.ModRm) != 0)
        {
            if (!ReadModRm(code, ref i, prefix.R, prefix.X, prefix.B, ref insn)) return false;
            if ((traits & Op.Group) != 0) ApplyGroup(op, insn.Reg & 7, ref traits, ref insn);
            if ((traits & Op.WritesReg) != 0) insn.Writes |= RegisterBit(insn.Reg, traits, prefix);
            if ((traits & Op.WritesRm) != 0 && insn.Mod == 3) insn.Writes |= RegisterBit(insn.Rm, traits, prefix);
            if (insn.Kind is Kind.MovLoad64 or Kind.MovStore64 && !prefix.W) insn.Kind = Kind.Other;
        }
        else if ((traits & Op.OpcodeReg) != 0)
        {
            // 90(nop)과 41 90(xchg r8, rax)은 같은 옵코드다. r8이 아니면 아무것도 쓰지 않는다.
            bool isNop = (traits & Op.XchgRax) != 0 && op == 0x90 && prefix.B == 0;
            if (!isNop) insn.Writes |= RegisterBit((op & 7) | (prefix.B << 3), traits, prefix) | ((traits & Op.XchgRax) != 0 ? Rax : 0);
        }

        i += ImmediateSize(traits, prefix);
        return true;
    }

    private static int RegisterBit(int reg, Op traits, in Prefixes prefix)
        => 1 << ((traits & Op.ByteSize) != 0 ? MapByteReg(reg, prefix.Rex != 0) : reg);

    private static int ImmediateSize(Op traits, in Prefixes prefix)
    {
        int size = 0;
        if ((traits & Op.Imm8) != 0) size += 1;
        if ((traits & Op.Imm16) != 0) size += 2;
        if ((traits & Op.Imm32) != 0) size += 4;
        if ((traits & Op.ImmZ) != 0) size += prefix.OpSize16 && !prefix.W ? 2 : 4;
        if ((traits & Op.ImmV) != 0) size += prefix.W ? 8 : prefix.OpSize16 ? 2 : 4;
        return size;
    }

    /// <summary>같은 옵코드라도 ModRM의 reg 칸(/0~/7)에 따라 하는 일이 다른 명령.</summary>
    private static void ApplyGroup(byte op, int sub, ref Op traits, ref Insn insn)
    {
        switch (op)
        {
            case 0x80: case 0x81: case 0x83:
                if (sub == 7) traits &= ~Op.WritesRm; // cmp r/m, imm
                break;
            case 0xF6: case 0xF7:
                if (sub <= 1) traits |= op == 0xF6 ? Op.Imm8 : Op.ImmZ; // test r/m, imm
                else if (sub <= 3) traits |= Op.WritesRm;               // not/neg
                else insn.Writes |= Rax | Rdx;                          // mul/div
                break;
            case 0xFF:
                if (sub <= 1) traits |= Op.WritesRm;                    // inc/dec
                else if (sub <= 3) insn.Kind = Kind.Call;
                else if (sub <= 5) insn.Kind = Kind.Jmp;
                break;
        }
    }

    private static bool ReadModRm(ReadOnlySpan<byte> code, ref int i, int rexR, int rexX, int rexB, ref Insn insn)
    {
        if (i >= code.Length) return false;
        byte m = code[i++];
        insn.HasModRm = true;
        insn.Mod = m >> 6;
        insn.Reg = ((m >> 3) & 7) | (rexR << 3);
        int rmLow = m & 7;
        insn.Rm = rmLow | (rexB << 3);
        if (insn.Mod == 3) return true;

        insn.BaseReg = insn.Rm;
        if (rmLow == 4)
        {
            if (i >= code.Length) return false;
            byte sib = code[i++];
            int indexReg = ((sib >> 3) & 7) | (rexX << 3);
            int baseLow = sib & 7;
            // SIB index != 4(인덱스 없음)이면 [base + index*scale + disp] 형태라 단순 필드 접근이 아님
            insn.BaseReg = indexReg == 4 ? (baseLow | (rexB << 3)) : -1;
            if (insn.Mod == 0 && baseLow == 5)
            {
                insn.BaseReg = -1;
                return ReadDisp(code, ref i, 4, ref insn);
            }
        }
        else if (insn.Mod == 0 && rmLow == 5)
        {
            insn.BaseReg = -1; // RIP 상대
            return ReadDisp(code, ref i, 4, ref insn);
        }
        if (insn.Mod == 1) return ReadDisp(code, ref i, 1, ref insn);
        if (insn.Mod == 2) return ReadDisp(code, ref i, 4, ref insn);
        return true;
    }

    private static bool ReadDisp(ReadOnlySpan<byte> code, ref int i, int size, ref Insn insn)
    {
        if (i + size > code.Length) return false;
        insn.Disp = size == 1 ? (sbyte)code[i] : code[i] | (code[i + 1] << 8) | (code[i + 2] << 16) | (code[i + 3] << 24);
        i += size;
        return true;
    }

    private static int MapByteReg(int reg, bool hasRex)
        => !hasRex && reg >= 4 && reg <= 7 ? (reg & 3) : reg;

    private struct Vex
    {
        public int Map, Pp, R, X, B, Vvvv;
    }

    /// <summary>VEX(C4/C5) — AVX/BMI 명령. <paramref name="i"/>는 C4/C5 바로 뒤.</summary>
    private static bool DecodeVex(ReadOnlySpan<byte> code, ref int i, byte lead, ref Insn insn)
    {
        int last = lead == 0xC5 ? i : i + 1;    // C5는 한 바이트, C4는 두 바이트가 더 온다
        if (last + 1 >= code.Length) return false;
        byte first = code[i], second = code[last];
        i = last + 1;
        var vex = new Vex { Map = 1, R = (~first >> 7) & 1, Vvvv = (~second >> 3) & 0xF, Pp = second & 3 };
        if (lead == 0xC4)
        {
            vex.X = (~first >> 6) & 1;
            vex.B = (~first >> 5) & 1;
            vex.Map = first & 0x1F;
            if (vex.Map is < 1 or > 3) return false;
        }

        byte op = code[i++];
        // vzeroupper (C5 F8 77) / vzeroall (C5 FC 77): ModRM 없음, 범용 레지스터 쓰기 없음
        if (vex.Map == 1 && op == 0x77) return true;
        if (!ReadModRm(code, ref i, vex.R, vex.X, vex.B, ref insn)) return false;
        // 0F 3A 계열 및 0F 계열 AVX imm8(vpshuf*/vpsrl*/vpsra*/vpsll*/vcmp*/vpinsrw/vpextrw/vshufp*)
        if (vex.Map == 3 || (vex.Map == 1 && op is >= 0x70 and <= 0x73 or 0xC2 or 0xC4 or 0xC5 or 0xC6)) i++;
        insn.Writes = VexWrites(vex, op, insn);
        return true;
    }

    /// <summary>범용 레지스터에 쓰는 VEX 명령만 표시한다. XMM/YMM 명령을 레지스터 덮어쓰기로 오인하지 않게 한다.</summary>
    private static int VexWrites(in Vex vex, byte op, in Insn insn)
    {
        int reg = 1 << insn.Reg, rm = insn.Mod == 3 ? 1 << insn.Rm : 0, vvvv = 1 << vex.Vvvv;
        switch (vex.Map)
        {
            case 1:
                if (op is 0x2C or 0x2D or 0x50 or 0xD7 or 0xC5) return reg;
                return op == 0x7E && vex.Pp == 1 ? rm : 0; // vmovd/q r/m, xmm (Pp 1 = 66, Pp 2 = F3는 XMM 로드)
            case 2:
                // BMI1 blsr/blsmsk/blsi (0F38 F3 /1,/2,/3)는 목적지가 VEX.vvvv(ModRM.reg는 서브옵코드).
                // BMI2 mulx (0F38 F6)는 ModRM.reg와 VEX.vvvv 둘 다에 쓴다.
                if (op == 0xF3) return vvvv;
                return op == 0xF6 ? reg | vvvv : op >= 0xF0 ? reg : 0;
            default:
                if (op == 0xF0) return reg;                 // rorx
                return op is >= 0x14 and <= 0x17 ? rm : 0;  // vpextrb/w/d/q
        }
    }
}
