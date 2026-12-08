// RP2A03 semantics adapted from the original UCE Rust core and fogleman/nes.
// See licenses/fogleman-nes-MIT.txt.
namespace Uce;

internal interface ICpuBus
{
    byte Read(ushort address);
    void Write(ushort address, byte value);
}

internal enum Mode { Abs, AbsX, AbsY, Acc, Imm, Imp, IndX, Ind, IndY, Rel, Zp, ZpX, ZpY }
internal enum Op
{
    Illegal, Adc, And, Asl, Bcc, Bcs, Beq, Bit, Bmi, Bne, Bpl, Brk, Bvc, Bvs,
    Clc, Cld, Cli, Clv, Cmp, Cpx, Cpy, Dec, Dex, Dey, Eor, Inc, Inx, Iny, Jmp,
    Jsr, Lda, Ldx, Ldy, Lsr, Nop, Ora, Pha, Php, Pla, Plp, Rol, Ror, Rti, Rts,
    Sbc, Sec, Sed, Sei, Sta, Stx, Sty, Tax, Tay, Tsx, Txa, Txs, Tya
}

internal readonly record struct Registers(ushort Pc, byte Sp, byte A, byte X, byte Y, byte P);

internal sealed class Cpu(ICpuBus bus, Registers initial)
{
    private const byte C = 0x01, Z = 0x02, I = 0x04, D = 0x08, B = 0x10, U = 0x20, V = 0x40, N = 0x80;
    private ushort pc = initial.Pc;
    private byte sp = initial.Sp, a = initial.A, x = initial.X, y = initial.Y, p = initial.P;
    internal Registers State => new(pc, sp, a, x, y, p);
    internal ushort Pc => pc;
    private ushort Stack => (ushort)(0x100 | sp);

    internal static Cpu Reset(ICpuBus bus)
    {
        bus.Read(0);
        bus.Read(0);
        bus.Read(0x0100);
        bus.Read(0x01ff);
        bus.Read(0x01fe);
        var target = Word(bus.Read(0xfffc), bus.Read(0xfffd));
        return new Cpu(bus, new(target, 0xfd, 0, 0, 0, U | I));
    }

    private static ushort Word(byte low, byte high) => (ushort)(low | (high << 8));
    private byte Fetch()
    {
        var value = bus.Read(pc);
        pc = unchecked((ushort)(pc + 1));
        return value;
    }

    private ushort FetchWord() => Word(Fetch(), Fetch());
    private ushort ReadWordOnPage(ushort address)
    {
        var high = (ushort)((address & 0xff00) | ((address + 1) & 0xff));
        return Word(bus.Read(address), bus.Read(high));
    }

    private ushort Indexed(ushort basis, byte index, bool dummy)
    {
        var address = unchecked((ushort)(basis + index));
        var uncorrected = (ushort)((basis & 0xff00) | (address & 0xff));
        if (dummy || address != uncorrected)
            bus.Read(uncorrected);
        return address;
    }

    private ushort Address(Mode mode, bool dummy)
    {
        switch (mode)
        {
            case Mode.Abs: return FetchWord();
            case Mode.AbsX: return Indexed(FetchWord(), x, dummy);
            case Mode.AbsY: return Indexed(FetchWord(), y, dummy);
            case Mode.Ind: return ReadWordOnPage(FetchWord());
            case Mode.IndX:
                var basis = Fetch();
                bus.Read(basis);
                return ReadWordOnPage(unchecked((byte)(basis + x)));
            case Mode.IndY: return Indexed(ReadWordOnPage(Fetch()), y, dummy);
            case Mode.Imm:
                var operand = pc;
                pc = unchecked((ushort)(pc + 1));
                return operand;
            case Mode.Rel:
                var displacement = unchecked((sbyte)Fetch());
                return unchecked((ushort)(pc + displacement));
            case Mode.Zp: return Fetch();
            case Mode.ZpX:
            case Mode.ZpY:
                var zp = Fetch();
                bus.Read(zp);
                return unchecked((byte)(zp + (mode == Mode.ZpX ? x : y)));
            case Mode.Acc:
            case Mode.Imp:
                bus.Read(pc);
                return 0;
            default: throw new InvalidOperationException("Invalid CPU address mode.");
        }
    }

    private void Push(byte value)
    {
        bus.Write(Stack, value);
        sp = unchecked((byte)(sp - 1));
    }

    private byte Pop()
    {
        sp = unchecked((byte)(sp + 1));
        return bus.Read(Stack);
    }

    private void PushWord(ushort value)
    {
        Push((byte)(value >> 8));
        Push(unchecked((byte)value));
    }

    private void Interrupt(ushort vector, bool software)
    {
        PushWord(pc);
        Push((byte)(p | (software ? B : 0)));
        p |= I;
        pc = Word(bus.Read(vector), bus.Read((ushort)(vector + 1)));
    }

    internal void Nmi()
    {
        bus.Read(pc);
        bus.Read(pc);
        Interrupt(0xfffa, false);
    }

    private void Set(byte flag, bool value) => p = (byte)((p & ~flag) | (value ? flag : 0));

    private byte Nz(byte value)
    {
        Set(Z, value == 0);
        Set(N, (value & N) != 0);
        return value;
    }

    private void Add(byte value)
    {
        // Decimal mode is not implemented in RP2A03 hardware.
        var sum = a + value + (p & C);
        var result = unchecked((byte)sum);
        Set(C, sum > 0xff);
        Set(V, (~(a ^ value) & (a ^ result) & N) != 0);
        a = Nz(result);
    }

    private void Compare(byte left, byte right)
    {
        Set(C, left >= right);
        Nz(unchecked((byte)(left - right)));
    }

    private void Branch(byte flag, bool expected, ushort target)
    {
        if (((p & flag) != 0) != expected)
            return;
        bus.Read(pc);
        var uncorrected = (ushort)((pc & 0xff00) | (target & 0xff));
        if (uncorrected != target)
            bus.Read(uncorrected);
        pc = target;
    }

    private void Modify(Op op, Mode mode, ushort address)
    {
        var value = mode == Mode.Acc ? a : bus.Read(address);
        var carry = p & C;
        int result;
        switch (op)
        {
            case Op.Asl:
            case Op.Rol:
                Set(C, (value & N) != 0);
                result = (value << 1) | (op == Op.Rol ? carry : 0);
                break;
            case Op.Lsr:
            case Op.Ror:
                Set(C, (value & 1) != 0);
                result = (value >> 1) | (op == Op.Ror ? carry << 7 : 0);
                break;
            case Op.Inc: result = value + 1; break;
            case Op.Dec: result = value - 1; break;
            default: throw new InvalidOperationException("Invalid read-modify-write instruction.");
        }
        var changed = Nz(unchecked((byte)result));
        if (mode == Mode.Acc)
            a = changed;
        else
        {
            bus.Write(address, value);
            bus.Write(address, changed);
        }
    }

    internal void Step()
    {
        var start = pc;
        var opcode = Fetch();
        var (op, mode) = Opcodes.Decode(opcode);
        if (op == Op.Illegal)
        {
            pc = start;
            throw new InvalidDataException($"Opcode RP2A03 neimplementat ${opcode:X2} la ${start:X4}.");
        }
        if (op == Op.Jsr)
        {
            // The high operand byte is read after the stack writes.
            var low = Fetch();
            bus.Read(Stack);
            PushWord(pc);
            pc = Word(low, Fetch());
            return;
        }

        var modify = op is Op.Asl or Op.Lsr or Op.Rol or Op.Ror or Op.Inc or Op.Dec;
        var address = Address(mode, modify || op is Op.Sta or Op.Stx or Op.Sty);
        if (modify)
        {
            Modify(op, mode, address);
            return;
        }
        switch (op)
        {
            case Op.Adc: Add(bus.Read(address)); break;
            case Op.Sbc: Add(unchecked((byte)~bus.Read(address))); break;
            case Op.And: a = Nz((byte)(a & bus.Read(address))); break;
            case Op.Ora: a = Nz((byte)(a | bus.Read(address))); break;
            case Op.Eor: a = Nz((byte)(a ^ bus.Read(address))); break;
            case Op.Bcc: Branch(C, false, address); break;
            case Op.Bcs: Branch(C, true, address); break;
            case Op.Beq: Branch(Z, true, address); break;
            case Op.Bne: Branch(Z, false, address); break;
            case Op.Bmi: Branch(N, true, address); break;
            case Op.Bpl: Branch(N, false, address); break;
            case Op.Bvc: Branch(V, false, address); break;
            case Op.Bvs: Branch(V, true, address); break;
            case Op.Bit:
                var value = bus.Read(address);
                Set(Z, (a & value) == 0);
                p = (byte)((p & ~(N | V)) | (value & (N | V)));
                break;
            case Op.Brk:
                pc = unchecked((ushort)(pc + 1));
                Interrupt(0xfffe, true);
                break;
            case Op.Clc: Set(C, false); break;
            case Op.Cld: Set(D, false); break;
            case Op.Cli: Set(I, false); break;
            case Op.Clv: Set(V, false); break;
            case Op.Sec: Set(C, true); break;
            case Op.Sed: Set(D, true); break;
            case Op.Sei: Set(I, true); break;
            case Op.Cmp: Compare(a, bus.Read(address)); break;
            case Op.Cpx: Compare(x, bus.Read(address)); break;
            case Op.Cpy: Compare(y, bus.Read(address)); break;
            case Op.Dex: x = Nz(unchecked((byte)(x - 1))); break;
            case Op.Dey: y = Nz(unchecked((byte)(y - 1))); break;
            case Op.Inx: x = Nz(unchecked((byte)(x + 1))); break;
            case Op.Iny: y = Nz(unchecked((byte)(y + 1))); break;
            case Op.Jmp: pc = address; break;
            case Op.Lda: a = Nz(bus.Read(address)); break;
            case Op.Ldx: x = Nz(bus.Read(address)); break;
            case Op.Ldy: y = Nz(bus.Read(address)); break;
            case Op.Nop: break;
            case Op.Pha: Push(a); break;
            case Op.Php: Push((byte)(p | B)); break;
            case Op.Pla:
                bus.Read(Stack);
                a = Nz(Pop());
                break;
            case Op.Plp:
            case Op.Rti:
                bus.Read(Stack);
                p = (byte)((Pop() & ~B) | U);
                if (op == Op.Rti)
                    pc = Word(Pop(), Pop());
                break;
            case Op.Rts:
                bus.Read(Stack);
                var returnAddress = Word(Pop(), Pop());
                bus.Read(returnAddress);
                pc = unchecked((ushort)(returnAddress + 1));
                break;
            case Op.Sta: bus.Write(address, a); break;
            case Op.Stx: bus.Write(address, x); break;
            case Op.Sty: bus.Write(address, y); break;
            case Op.Tax: x = Nz(a); break;
            case Op.Tay: y = Nz(a); break;
            case Op.Tsx: x = Nz(sp); break;
            case Op.Txa: a = Nz(x); break;
            case Op.Txs: sp = x; break;
            case Op.Tya: a = Nz(y); break;
            default: throw new InvalidOperationException("Invalid CPU opcode table entry.");
        }
    }
}
