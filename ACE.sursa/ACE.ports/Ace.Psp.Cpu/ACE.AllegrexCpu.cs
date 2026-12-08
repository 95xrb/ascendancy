// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (c) 2012- PPSSPP Project.
// Port of the user-mode integer interpreter in Core/MIPS/Interpreter.cpp.
using System.Buffers.Binary;
using System.Numerics;

namespace Ace.Psp.Port;

public interface IAllegrexMemory
{
    uint Read(uint address, int bytes);
    void Write(uint address, int bytes, uint value);
}

public enum AllegrexTrapKind { Break, Syscall }
public readonly record struct AllegrexTrap(AllegrexTrapKind Kind, uint Address, uint Code);

public sealed class AllegrexCpu(IAllegrexMemory memory, uint entry)
{
    private readonly record struct PendingBranch(uint Address, bool IsJump);

    private readonly uint[] registers = new uint[32];
    private PendingBranch? pending;
    private bool llBit;
    private bool interruptsEnabled = true;
    public uint Pc { get; private set; } = entry;
    public uint Hi { get; set; }
    public uint Lo { get; set; }
    public bool InDelaySlot => pending.HasValue;
    public uint? PendingAddress => pending?.Address;
    public uint this[int register]
    {
        get => registers[register];
        set
        {
            if (register != 0)
                registers[register] = value;
        }
    }

    public AllegrexTrap? Step()
    {
        var pc = Pc;
        var word = memory.Read(pc, 4);
        var previous = pending;
        var next = previous?.Address ?? unchecked(pc + 4);
        PendingBranch? delay = null;
        AllegrexTrap? trap = null;
        int primary = (int)(word >> 26);
        int rs = (int)((word >> 21) & 31), rt = (int)((word >> 16) & 31);
        int rd = (int)((word >> 11) & 31), shift = (int)((word >> 6) & 31);
        int function = (int)(word & 63);
        uint left = this[rs], right = this[rt], immediate = word & 0xffff;
        int signedImmediate = unchecked((short)word);
        uint linkAddress = previous is { IsJump: true } jump ? jump.Address : unchecked(pc + 8);
        uint address = unchecked(left + (uint)signedImmediate);

        void Schedule(uint target, bool isJump)
        {
            if (previous is { } earlier)
            {
                if (!isJump || earlier.IsJump)
                    next = target;
            }
            else
                delay = new(target, isJump);
        }

        void Branch(bool taken, bool likely)
        {
            if (taken)
                Schedule(unchecked(pc + 4 + (uint)(signedImmediate << 2)), false);
            else if (likely && previous is null)
            {
                // A jump in an annulled branch-likely slot changes control flow but drops its link.
                var slot = unchecked(pc + 4);
                var skipped = memory.Read(slot, 4);
                var skippedPrimary = skipped >> 26;
                if (skippedPrimary is 2 or 3 ||
                    (skippedPrimary == 0 && (skipped & 63) is 8 or 9))
                {
                    var target = skippedPrimary == 0
                        ? this[(int)((skipped >> 21) & 31)] & ~3u
                        : JumpTarget(slot, skipped);
                    delay = new(target, true);
                }
                next = unchecked(pc + 8);
            }
        }

        switch (primary)
        {
            case 0 when function is 8 or 9:
                if (function == 9) this[rd] = linkAddress;
                Schedule(left & ~3u, true);
                break;
            case 0 when function is 12 or 13:
                trap = new(function == 12 ? AllegrexTrapKind.Syscall : AllegrexTrapKind.Break, pc, (word >> 6) & 0xfffff);
                break;
            case 0:
                ExecuteSpecial(function, rd, rs, shift, left, right, word);
                break;
            case 1 when rt is 0 or 1 or 2 or 3 or 16 or 17 or 18 or 19:
                if ((rt & 16) != 0) this[31] = linkAddress;
                Branch((Signed(left) < 0) == ((rt & 1) == 0), (rt & 2) != 0);
                break;
            case 2:
            case 3:
                if (primary == 3) this[31] = linkAddress;
                Schedule(JumpTarget(pc, word), true);
                break;
            case 4:
            case 20: Branch(left == right, primary == 20); break;
            case 5:
            case 21: Branch(left != right, primary == 21); break;
            case 6:
            case 22: Branch(Signed(left) <= 0, primary == 22); break;
            case 7:
            case 23: Branch(Signed(left) > 0, primary == 23); break;
            case 8:
            case 9: this[rt] = address; break;
            case 10: this[rt] = Flag(Signed(left) < signedImmediate); break;
            case 11: this[rt] = Flag(left < unchecked((uint)signedImmediate)); break;
            case 12: this[rt] = left & immediate; break;
            case 13: this[rt] = left | immediate; break;
            case 14: this[rt] = left ^ immediate; break;
            case 15: this[rt] = immediate << 16; break;
            case 28 when function == 36: this[rt] = Flag(interruptsEnabled); break;
            case 28 when function == 38: interruptsEnabled = (right & 1) != 0; break;
            case 31:
                ExecuteSpecial3(function, rd, rt, shift, left, right, word);
                break;
            case 32 or 33 or 34 or 35 or 36 or 37 or 38:
                if (rt != 0) this[rt] = Load(primary, address, right);
                break;
            case 40: memory.Write(address, 1, right); break;
            case 41: memory.Write(address, 2, right); break;
            case 43: memory.Write(address, 4, right); break;
            case 42 or 46: StoreUnaligned(primary, address, right); break;
            case 47: break; // The CPU interpreter has no JIT or guest-visible cache state.
            case 48:
                if (rt != 0) this[rt] = memory.Read(address, 4);
                llBit = true;
                break;
            case 56:
                if (llBit) memory.Write(address, 4, right);
                this[rt] = Flag(llBit);
                break;
            default: throw Unsupported(word);
        }
        pending = delay;
        Pc = next;
        return trap;
    }

    private void ExecuteSpecial(int op, int destination, int rs, int shift, uint a, uint b, uint instruction)
    {
        switch (op)
        {
            case 0: this[destination] = b << shift; break;
            case 2: this[destination] = (rs & 1) != 0 ? BitOperations.RotateRight(b, shift) : b >> shift; break;
            case 3: this[destination] = unchecked((uint)(Signed(b) >> shift)); break;
            case 4: this[destination] = b << (int)(a & 31); break;
            case 6: this[destination] = (shift & 1) != 0 ? BitOperations.RotateRight(b, (int)(a & 31)) : b >> (int)(a & 31); break;
            case 7: this[destination] = unchecked((uint)(Signed(b) >> (int)(a & 31))); break;
            case 10: if (b == 0) this[destination] = a; break;
            case 11: if (b != 0) this[destination] = a; break;
            case 15: break;
            case 16: this[destination] = Hi; break;
            case 17: Hi = a; break;
            case 18: this[destination] = Lo; break;
            case 19: Lo = a; break;
            case 22: this[destination] = (uint)BitOperations.LeadingZeroCount(a); break;
            case 23: this[destination] = (uint)BitOperations.LeadingZeroCount(~a); break;
            case 24: SetProduct(MultiplySigned(a, b)); break;
            case 25: SetProduct((ulong)a * b); break;
            case 26: DivideSigned(a, b); break;
            case 27:
                Hi = b == 0 ? a : a % b;
                Lo = b != 0 ? a / b : a <= 0xffff ? 0xffffu : uint.MaxValue;
                break;
            case 28: SetProduct(unchecked(Product + MultiplySigned(a, b))); break;
            case 29: SetProduct(unchecked(Product + (ulong)a * b)); break;
            case 32:
            case 33: this[destination] = unchecked(a + b); break;
            case 34:
            case 35: this[destination] = unchecked(a - b); break;
            case 36: this[destination] = a & b; break;
            case 37: this[destination] = a | b; break;
            case 38: this[destination] = a ^ b; break;
            case 39: this[destination] = ~(a | b); break;
            case 42: this[destination] = Flag(Signed(a) < Signed(b)); break;
            case 43: this[destination] = Flag(a < b); break;
            case 44: this[destination] = Signed(a) > Signed(b) ? a : b; break;
            case 45: this[destination] = Signed(a) < Signed(b) ? a : b; break;
            case 46: SetProduct(unchecked(Product - MultiplySigned(a, b))); break;
            case 47: SetProduct(unchecked(Product - (ulong)a * b)); break;
            default: throw Unsupported(instruction);
        }
    }

    private void ExecuteSpecial3(int op, int field, int rt, int position, uint a, uint b, uint instruction)
    {
        uint lowMask = uint.MaxValue >> (31 - field);
        switch (op)
        {
            case 0:
                this[rt] = (a >> position) & lowMask;
                break;
            case 4:
                var mask = lowMask >> position;
                this[rt] = (b & ~(mask << position)) | ((a & mask) << position);
                break;
            case 24: break;
            case 32:
                this[field] = AllegrexBitOperation(position, b);
                break;
            default: throw Unsupported(instruction);
        }
    }

    private static uint AllegrexBitOperation(int operation, uint value)
    {
        // The instruction's decoder ignores some unused bits in the shift field.
        if ((operation & 16) == 0)
            return (operation & 1) == 0
                ? ((value & 0xff00ff00) >> 8) | ((value & 0x00ff00ff) << 8)
                : BinaryPrimitives.ReverseEndianness(value);
        if ((operation & 4) == 0)
            return (operation & 8) != 0 ? unchecked((uint)(short)value) : unchecked((uint)(sbyte)value);
        value = ((value & 0x55555555) << 1) | ((value >> 1) & 0x55555555);
        value = ((value & 0x33333333) << 2) | ((value >> 2) & 0x33333333);
        value = ((value & 0x0f0f0f0f) << 4) | ((value >> 4) & 0x0f0f0f0f);
        return BinaryPrimitives.ReverseEndianness(value);
    }

    private uint Load(int op, uint address, uint previous)
    {
        if (op == 34 || op == 38)
        {
            uint aligned = memory.Read(address & ~3u, 4);
            int shift = (int)(address & 3) * 8;
            return op == 34
                ? (previous & (0x00ffffffu >> shift)) | (aligned << (24 - shift))
                : (previous & (0xffffff00u << (24 - shift))) | (aligned >> shift);
        }
        return op switch
        {
            32 => unchecked((uint)(sbyte)memory.Read(address, 1)),
            33 => unchecked((uint)(short)memory.Read(address, 2)),
            35 => memory.Read(address, 4),
            36 => memory.Read(address, 1),
            37 => memory.Read(address, 2),
            _ => throw new InvalidOperationException()
        };
    }

    private void StoreUnaligned(int op, uint address, uint value)
    {
        var aligned = address & ~3u;
        uint original = memory.Read(aligned, 4);
        int shift = (int)(address & 3) * 8;
        var result = op == 42
            ? (value >> (24 - shift)) | (original & (0xffffff00u << shift))
            : (value << shift) | (original & (0x00ffffffu >> (24 - shift)));
        memory.Write(aligned, 4, result);
    }

    private ulong Product => ((ulong)Hi << 32) | Lo;
    private void SetProduct(ulong value)
    {
        Lo = unchecked((uint)value);
        Hi = (uint)(value >> 32);
    }

    private void DivideSigned(uint a, uint b)
    {
        int x = Signed(a), y = Signed(b);
        if (y == 0)
        {
            Hi = a;
            Lo = x < 0 ? 1u : uint.MaxValue;
        }
        else if (x == int.MinValue && y == -1)
        {
            Hi = 0;
            Lo = a;
        }
        else
        {
            Hi = unchecked((uint)(x % y));
            Lo = unchecked((uint)(x / y));
        }
    }

    private static ulong MultiplySigned(uint a, uint b) => unchecked((ulong)((long)Signed(a) * Signed(b)));
    private static int Signed(uint value) => unchecked((int)value);
    private static uint Flag(bool value) => value ? 1u : 0;
    private static uint JumpTarget(uint pc, uint word) => (pc & 0xf0000000) | ((word & 0x03ffffff) << 2);
    private InvalidDataException Unsupported(uint word) =>
        new($"Instrucțiune Allegrex neimplementată 0x{word:x8} la 0x{Pc:x8}.");
}
