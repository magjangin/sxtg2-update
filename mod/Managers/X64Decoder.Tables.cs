using System;

namespace SixtarGateMod.Managers;

// 옵코드마다 무엇이 뒤따르고 어느 범용 레지스터를 덮는지 적은 표. 해독 순서는 X64Decoder.cs에 있다.
public static partial class X64Decoder
{
    [Flags]
    private enum Op : ushort
    {
        None = 0,           // 모르는 명령
        Known = 1 << 0,
        ModRm = 1 << 1,
        WritesReg = 1 << 2, // ModRM의 reg 칸이 목적지
        WritesRm = 1 << 3,  // ModRM의 r/m 칸이 목적지(레지스터일 때만)
        ByteSize = 1 << 4,  // 8비트 레지스터(REX가 없으면 4~7은 ah ch dh bh)
        OpcodeReg = 1 << 5, // 옵코드 아래 3비트가 목적지 레지스터
        XchgRax = 1 << 6,   // OpcodeReg와 rax를 맞바꿈
        Group = 1 << 7,     // ApplyGroup에서 reg 칸을 보고 마저 정한다
        Imm8 = 1 << 8,
        Imm16 = 1 << 9,
        Imm32 = 1 << 10,
        ImmZ = 1 << 11,     // 피연산자가 16비트면 2바이트, 아니면 4바이트
        ImmV = 1 << 12,     // 피연산자 크기 그대로(2·4·8바이트)
    }

    private readonly struct OpInfo
    {
        public readonly Op Traits;
        public readonly int Writes;   // 늘 덮는 레지스터
        public readonly Kind Kind;

        public OpInfo(Op traits, int writes = 0, Kind kind = Kind.Other)
        {
            Traits = traits | Op.Known;
            Writes = writes;
            Kind = kind;
        }
    }

    private const int Rax = 1 << 0, Rcx = 1 << 1, Rdx = 1 << 2, Rbx = 1 << 3, Rsp = 1 << 4, Rbp = 1 << 5, Rsi = 1 << 6, Rdi = 1 << 7;
    private const int R8 = 1 << 8, R9 = 1 << 9, R10 = 1 << 10, R11 = 1 << 11;

    private const Op ToReg = Op.ModRm | Op.WritesReg, ToRm = Op.ModRm | Op.WritesRm;

    private static readonly OpInfo[] OneByteOps = BuildOneByteOps();

    private static OpInfo[] BuildOneByteOps()
    {
        var t = new OpInfo[256];
        void Set(OpInfo info, params byte[] ops) { foreach (byte op in ops) t[op] = info; }
        void Range(OpInfo info, int first, int last) { for (int op = first; op <= last; op++) t[op] = info; }

        // add or adc sbb and sub xor cmp 가 8칸씩, 각각 r/m8,r8 · r/m,r · r8,r/m8 · r,r/m · al,imm8 · eax,imm 순서
        for (int op = 0x00; op <= 0x30; op += 8)
        {
            t[op] = new OpInfo(ToRm | Op.ByteSize);
            t[op + 1] = new OpInfo(ToRm);
            t[op + 2] = new OpInfo(ToReg | Op.ByteSize);
            t[op + 3] = new OpInfo(ToReg);
            t[op + 4] = new OpInfo(Op.Imm8, Rax);
            t[op + 5] = new OpInfo(Op.ImmZ, Rax);
        }
        Range(new OpInfo(Op.ModRm), 0x38, 0x3B);                            // cmp: 쓰기 없음
        Set(new OpInfo(Op.Imm8), 0x3C, 0xA8);                               // cmp/test al, imm8
        Set(new OpInfo(Op.ImmZ), 0x3D, 0xA9);                               // cmp/test eax, imm
        Set(new OpInfo(Op.ModRm), 0x84, 0x85);                              // test

        Set(new OpInfo(ToReg), 0x63, 0x8D);                                 // movsxd, lea
        t[0x69] = new OpInfo(ToReg | Op.ImmZ);                              // imul r, r/m, imm
        t[0x6B] = new OpInfo(ToReg | Op.Imm8);
        t[0x86] = new OpInfo(ToReg | ToRm | Op.ByteSize);                   // xchg
        t[0x87] = new OpInfo(ToReg | ToRm);
        t[0x88] = new OpInfo(ToRm | Op.ByteSize);                           // mov
        t[0x89] = new OpInfo(ToRm, kind: Kind.MovStore64);
        t[0x8A] = new OpInfo(ToReg | Op.ByteSize);
        t[0x8B] = new OpInfo(ToReg, kind: Kind.MovLoad64);
        t[0x8F] = new OpInfo(ToRm);                                         // pop r/m

        t[0x80] = new OpInfo(ToRm | Op.Imm8 | Op.ByteSize | Op.Group);      // ALU r/m, imm
        t[0x81] = new OpInfo(ToRm | Op.ImmZ | Op.Group);
        t[0x83] = new OpInfo(ToRm | Op.Imm8 | Op.Group);
        Set(new OpInfo(ToRm | Op.Imm8 | Op.ByteSize), 0x82, 0xC0, 0xC6);    // 시프트, mov r/m8, imm8
        t[0xC1] = new OpInfo(ToRm | Op.Imm8);
        t[0xC7] = new OpInfo(ToRm | Op.ImmZ);
        Set(new OpInfo(ToRm | Op.ByteSize), 0xD0, 0xD2, 0xFE);
        Set(new OpInfo(ToRm), 0xD1, 0xD3);
        t[0xF6] = new OpInfo(Op.ModRm | Op.ByteSize | Op.Group);            // test/not/neg/mul/div
        t[0xF7] = new OpInfo(Op.ModRm | Op.Group);
        t[0xFF] = new OpInfo(Op.ModRm | Op.Group);                          // inc/dec/call/jmp/push

        Range(new OpInfo(Op.Known), 0x50, 0x57);                            // push r
        Range(new OpInfo(Op.OpcodeReg), 0x58, 0x5F);                        // pop r
        t[0x68] = new OpInfo(Op.Imm32);                                     // push imm
        t[0x6A] = new OpInfo(Op.Imm8);
        Range(new OpInfo(Op.Imm8), 0x70, 0x7F);                             // jcc rel8
        Range(new OpInfo(Op.OpcodeReg | Op.XchgRax), 0x90, 0x97);           // nop, xchg rax, r
        t[0x98] = new OpInfo(Op.Known, Rax);                                // cbw/cwde/cdqe
        t[0x99] = new OpInfo(Op.Known, Rdx);                                // cwd/cdq/cqo
        // 문자열 명령(rep movs/stos/lods/scas/cmps): rdi·rsi·rcx·rax를 덮었다고 본다
        Range(new OpInfo(Op.Known, Rax | Rcx | Rsi | Rdi), 0xA4, 0xA7);
        Range(new OpInfo(Op.Known, Rax | Rcx | Rsi | Rdi), 0xAA, 0xAF);
        Range(new OpInfo(Op.OpcodeReg | Op.ByteSize | Op.Imm8), 0xB0, 0xB7); // mov r, imm
        Range(new OpInfo(Op.OpcodeReg | Op.ImmV), 0xB8, 0xBF);
        t[0xC2] = new OpInfo(Op.Imm16, kind: Kind.Ret);
        t[0xC3] = new OpInfo(Op.Known, kind: Kind.Ret);
        t[0xC9] = new OpInfo(Op.Known, Rsp | Rbp);                          // leave
        Set(new OpInfo(Op.Known), 0xCC, 0xF4);                              // int3, hlt
        t[0xE8] = new OpInfo(Op.Imm32, kind: Kind.Call);
        t[0xE9] = new OpInfo(Op.Imm32, kind: Kind.Jmp);
        t[0xEB] = new OpInfo(Op.Imm8, kind: Kind.Jmp);
        return t;
    }

    private static readonly OpInfo[] TwoByteOps = BuildTwoByteOps();

    private static OpInfo[] BuildTwoByteOps()
    {
        var t = new OpInfo[256];
        void Set(OpInfo info, params byte[] ops) { foreach (byte op in ops) t[op] = info; }
        void Range(OpInfo info, int first, int last) { for (int op = first; op <= last; op++) t[op] = info; }

        // 범용 레지스터를 건드리지 않는 SSE·prefetch·nop
        var plain = new OpInfo(Op.ModRm);
        Range(plain, 0x10, 0x18);
        Set(plain, 0x0D, 0x1E, 0x1F);
        Range(plain, 0x28, 0x2F);
        Range(plain, 0x50, 0x7F);
        Range(plain, 0xD0, 0xFE);
        t[0xA3] = plain;                                                    // bt
        Set(new OpInfo(Op.ModRm | Op.Imm8), 0x70, 0x71, 0x72, 0x73, 0xC2, 0xC4, 0xC6);
        t[0x38] = plain;

        Set(new OpInfo(ToReg), 0x2C, 0x2D, 0x50, 0xD7);                     // cvt*2si, movmsk*, pmovmskb
        Range(new OpInfo(ToReg), 0x40, 0x4F);                               // cmov
        Set(new OpInfo(ToReg), 0xAF, 0xB6, 0xB7, 0xB8, 0xBC, 0xBD, 0xBE, 0xBF); // imul, movzx, popcnt, bsf, bsr, movsx
        t[0xC5] = new OpInfo(ToReg | Op.Imm8);                              // pextrw
        t[0x7E] = new OpInfo(ToRm);                                         // movd/q r/m, xmm (F3은 DescribeTwoByte에서)
        Range(new OpInfo(ToRm | Op.ByteSize), 0x90, 0x9F);                  // setcc
        Set(new OpInfo(ToRm | Op.Imm8), 0xA4, 0xAC, 0xBA);                  // shld/shrd/bt*
        Set(new OpInfo(ToRm), 0xAB, 0xB3, 0xBB);                            // bts/btr/btc
        t[0xB0] = new OpInfo(ToRm | Op.ByteSize, Rax);                      // cmpxchg
        t[0xB1] = new OpInfo(ToRm, Rax);
        t[0xC0] = new OpInfo(ToReg | ToRm | Op.ByteSize);                   // xadd
        t[0xC1] = new OpInfo(ToReg | ToRm);

        t[0x05] = new OpInfo(Op.Known, Rax | Rcx | Rdx | R11);              // syscall (rdx는 보수적으로)
        Set(new OpInfo(Op.Known), 0x0B, 0x77);                              // ud2, emms
        Set(new OpInfo(Op.Known, Rax | Rcx | Rdx | Rbx), 0x31, 0xA2);       // rdtsc, cpuid
        Range(new OpInfo(Op.Imm32), 0x80, 0x8F);                            // jcc rel32
        Range(new OpInfo(Op.OpcodeReg), 0xC8, 0xCF);                        // bswap
        return t;
    }

    /// <summary>0F 옵코드. 셋째 옵코드 바이트나 접두사에 따라 달라지는 것만 표 대신 여기서 정한다.</summary>
    private static OpInfo DescribeTwoByte(byte op, byte extension, in Prefixes prefix)
    {
        switch (op)
        {
            case 0x38:
                // 실제 범용 레지스터에 쓰는 명령(movbe r,m / crc32 / adcx / adox)만 표시하고 SSE/SIMD는 제외
                bool writesReg = extension == 0xF0 || (extension == 0xF1 && prefix.F2) || (extension == 0xF6 && (prefix.OpSize16 || prefix.F3));
                return new OpInfo(writesReg ? ToReg : Op.ModRm);
            case 0x3A:
                if (extension == 0x14) return new OpInfo(ToRm | Op.Imm8 | Op.ByteSize);             // pextrb
                if (extension is >= 0x15 and <= 0x17) return new OpInfo(ToRm | Op.Imm8);            // pextrw/d/q
                return new OpInfo(Op.ModRm | Op.Imm8, extension is 0x61 or 0x63 ? Rcx : 0);         // pcmpestri/pcmpistri → ecx
            case 0x7E when prefix.F3:
                return new OpInfo(Op.ModRm);                                                        // movq xmm, xmm/m64
            default:
                return TwoByteOps[op];
        }
    }

    private static readonly (byte[] Code, string Description)[] TrivialStubs =
    {
        (new byte[] { 0xC3 }, "ret (1-byte empty stub)"),
        (new byte[] { 0xF3, 0xC3 }, "rep ret (2-byte empty stub)"),
        (new byte[] { 0xC2, 0x00, 0x00 }, "ret 0 (3-byte empty stub)"),
        (new byte[] { 0x30, 0xC0, 0xC3 }, "xor al,al; ret (3-byte false stub)"),
        (new byte[] { 0x32, 0xC0, 0xC3 }, "xor al,al; ret (3-byte false stub)"),
        (new byte[] { 0x31, 0xC0, 0xC3 }, "xor eax,eax; ret (3-byte zero/null stub)"),
        (new byte[] { 0x33, 0xC0, 0xC3 }, "xor eax,eax; ret (3-byte zero/null stub)"),
        (new byte[] { 0xB0, 0x01, 0xC3 }, "mov al,1; ret (3-byte true stub)"),
        (new byte[] { 0x48, 0x31, 0xC0, 0xC3 }, "xor rax,rax; ret (4-byte zero/null stub)"),
        (new byte[] { 0x48, 0x33, 0xC0, 0xC3 }, "xor rax,rax; ret (4-byte zero/null stub)"),
        (new byte[] { 0x0F, 0x57, 0xC0, 0xC3 }, "xorps xmm0,xmm0; ret (4-byte 0f stub)"),
        (new byte[] { 0x66, 0x0F, 0x57, 0xC0, 0xC3 }, "xorpd xmm0,xmm0; ret (5-byte 0.0 stub)"),
        (new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }, "mov eax,1; ret (6-byte true stub)"),
    };

    /// <summary>
    /// MSVC <c>/OPT:ICF</c>가 서로 무관한 IL2CPP 메서드 수천 개를 접어 놓는 1~6바이트 빈/상수 스텁인지(순수 함수).
    /// <c>PatchResilience.IsTrivialNativeStub</c>가 실행 중 읽은 코드 바이트로 부른다. 런타임 ICF 스캔
    /// (<c>IcfScanner</c>)이 실패했을 때 남는 마지막 보호막이라 패턴을 단위 테스트로 고정한다(v2.6.7).
    /// 실측: 빌드 26218612에서 <c>C2 00 00</c> ICF=5192, <c>32 C0 C3</c> ICF=2817, <c>B0 01 C3</c> ICF=1037.
    /// </summary>
    public static bool IsTrivialStub(ReadOnlySpan<byte> p, out string description)
    {
        foreach (var (code, text) in TrivialStubs)
        {
            if (!p.StartsWith(code)) continue;
            description = text;
            return true;
        }
        description = "";
        return false;
    }
}
