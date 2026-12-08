// Port of Xenia's GPU microcode layouts in src/xenia/gpu/ucode.h.
// Copyright 2022–2026 Ben Vanik. See licenses/ACE-Xbox360-Graphics-BSD.txt.
using System.Buffers.Binary;

namespace Uce;

public enum XenosControlOpcode
{
    Nop, Exec, ExecEnd, CondExec, CondExecEnd, CondExecPred, CondExecPredEnd, LoopStart,
    LoopEnd, CondCall, Return, CondJump, Alloc, CondExecPredClean, CondExecPredCleanEnd, MarkVertexFetchDone
}

public readonly record struct XenosControl(uint Low, ushort High)
{
    public XenosControlOpcode Opcode => (XenosControlOpcode)(High >> 12);
    public bool IsExec => Opcode is XenosControlOpcode.Exec or XenosControlOpcode.ExecEnd
        or XenosControlOpcode.CondExec or XenosControlOpcode.CondExecEnd
        or XenosControlOpcode.CondExecPred or XenosControlOpcode.CondExecPredEnd
        or XenosControlOpcode.CondExecPredClean or XenosControlOpcode.CondExecPredCleanEnd;
    public bool EndsOnExecution => Opcode is XenosControlOpcode.ExecEnd or XenosControlOpcode.CondExecEnd
        or XenosControlOpcode.CondExecPredEnd or XenosControlOpcode.CondExecPredCleanEnd;
    public bool HasLabel => Opcode is XenosControlOpcode.LoopStart or XenosControlOpcode.LoopEnd
        or XenosControlOpcode.CondCall or XenosControlOpcode.CondJump;
    public int Address => (int)(Low & (IsExec ? 0xfffu : 0x1fffu));
    public int Count => Bits.Get(Low, 12, 3);
    public int Sequence => Bits.Get(Low, 16, 12);
    public bool IsYield => Bits.Flag(Low, 15);
    public bool UsesAddressRegister => Bits.Flag(High, 11);
    public bool Condition => Bits.Flag(High, 10);
    public int BooleanConstant => Bits.Get(High, 2, 8);
    public bool PredicateClean => Opcode switch
    {
        XenosControlOpcode.Exec or XenosControlOpcode.ExecEnd or XenosControlOpcode.CondExecPred
            or XenosControlOpcode.CondExecPredEnd => Bits.Flag(High, 9),
        XenosControlOpcode.CondExecPredClean or XenosControlOpcode.CondExecPredCleanEnd => true,
        _ => false
    };
    public int LoopConstant => Bits.Get(Low, 16, 5);
    public bool ReusesLoopAddress => Bits.Flag(Low, 13);
    public bool HasPredicatedBreak => Bits.Flag(Low, 21);
    public bool IsUnconditional => Bits.Flag(Low, 13);
    public bool IsPredicated => Bits.Flag(Low, 14);
    public int AllocationType => Bits.Get(High, 9, 2);
    public int AllocationSize => Bits.Get(Low, 0, 3);
}

public readonly record struct XenosInstruction(uint Word0, uint Word1, uint Word2)
{
    public static (XenosControl First, XenosControl Second) UnpackControl(XenosInstruction pair) =>
        (new(pair.Word0, (ushort)(pair.Word1 & 0xffff)),
            new((pair.Word1 >> 16) | (pair.Word2 << 16), (ushort)(pair.Word2 >> 16)));
    public XenosFetch Fetch => new(this);
    public XenosAlu Alu => new(this);
}

public readonly record struct XenosFetch(XenosInstruction Word)
{
    public int Opcode => Bits.Get(Word.Word0, 0, 5);
    public bool IsVertex => Opcode == 0;
    public int Source => Bits.Get(Word.Word0, 5, 6);
    public bool SourceRelative => Bits.Flag(Word.Word0, 11);
    public int Destination => Bits.Get(Word.Word0, 12, 6);
    public bool DestinationRelative => Bits.Flag(Word.Word0, 18);
    public int DestinationSwizzle => Bits.Get(Word.Word1, 0, 12);
    public bool IsPredicated => Bits.Flag(Word.Word1, 31);
    public bool PredicateCondition => Bits.Flag(Word.Word2, 31);
    public int Constant => IsVertex
        ? Bits.Get(Word.Word0, 20, 5) * 3 + Bits.Get(Word.Word0, 25, 2)
        : Bits.Get(Word.Word0, 20, 5);
    public int SourceSwizzle => IsVertex ? Bits.Get(Word.Word0, 30, 2) : Bits.Get(Word.Word0, 26, 6);

    public int VertexFormat => Bits.Get(Word.Word1, 16, 6);
    public int VertexExponent => Bits.Signed(Word.Word1, 24, 6);
    public bool VertexSigned => Bits.Flag(Word.Word1, 12);
    public bool VertexNormalized => !Bits.Flag(Word.Word1, 13);
    public int VertexFractionMode => Bits.Get(Word.Word1, 14, 1);
    public bool VertexIndexRounded => Bits.Flag(Word.Word1, 15);
    public int VertexPrefetchCountMinusOne => Bits.Get(Word.Word0, 27, 3);
    public bool VertexMiniFetch => Bits.Flag(Word.Word1, 30);
    public int VertexStride => Bits.Get(Word.Word2, 0, 8);
    public int VertexOffset => Bits.Signed(Word.Word2, 8, 23);

    public int Dimension => Bits.Get(Word.Word2, 14, 2);
    public bool FetchValidOnly => Bits.Flag(Word.Word0, 19);
    public bool UnnormalizedCoordinates => Bits.Flag(Word.Word0, 25);
    public int MagnificationFilter => Bits.Get(Word.Word1, 12, 2);
    public int MinificationFilter => Bits.Get(Word.Word1, 14, 2);
    public int MipFilter => Bits.Get(Word.Word1, 16, 2);
    public int AnisotropicFilter => Bits.Get(Word.Word1, 18, 3);
    public int VolumeMagnificationFilter => Bits.Get(Word.Word1, 24, 2);
    public int VolumeMinificationFilter => Bits.Get(Word.Word1, 26, 2);
    public bool ComputedLod => Bits.Flag(Word.Word1, 28);
    public bool RegisterLod => Bits.Flag(Word.Word1, 29);
    public bool RegisterGradients => Bits.Flag(Word.Word2, 0);
    public int SampleLocation => Bits.Get(Word.Word2, 1, 1);
    public float LodBias => Bits.Signed(Word.Word2, 2, 7) / 16f;
    public float OffsetX => Bits.Signed(Word.Word2, 16, 5) / 2f;
    public float OffsetY => Bits.Signed(Word.Word2, 21, 5) / 2f;
    public float OffsetZ => Bits.Signed(Word.Word2, 26, 5) / 2f;
}

public readonly record struct XenosAluOperand(int EncodedRegister, bool IsTemporary, int Swizzle, bool Negated,
    bool ConstantAddressed)
{
    public int Register => IsTemporary ? EncodedRegister & 63 : EncodedRegister;
    public bool TemporaryRelative => IsTemporary && (EncodedRegister & 64) != 0;
    public bool TemporaryAbsolute => IsTemporary && (EncodedRegister & 128) != 0;
}

public readonly record struct XenosAlu(XenosInstruction Word)
{
    public bool IsExport => Bits.Flag(Word.Word0, 15);
    public bool IsPredicated => Bits.Flag(Word.Word1, 28);
    public bool PredicateCondition => Bits.Flag(Word.Word1, 27);
    public bool AbsoluteConstants => Bits.Flag(Word.Word0, 7);
    public bool ConstantUsesLoopAddress => Bits.Flag(Word.Word1, 29);
    public int VectorOpcode => Bits.Get(Word.Word2, 24, 5);
    public int ScalarOpcode => Bits.Get(Word.Word0, 26, 6);
    public int VectorDestination => Bits.Get(Word.Word0, 0, 6);
    public int ScalarDestination => Bits.Get(Word.Word0, 8, 6);
    public bool VectorDestinationRelative => Bits.Flag(Word.Word0, 6);
    public bool ScalarDestinationRelative => Bits.Flag(Word.Word0, 14);
    public bool VectorClamp => Bits.Flag(Word.Word0, 24);
    public bool ScalarClamp => Bits.Flag(Word.Word0, 25);
    public int VectorMask => Bits.Get(Word.Word0, 16, 4);
    public int ScalarMask => Bits.Get(Word.Word0, 20, 4);
    public int VectorResultMask => IsExport ? VectorMask & ~ScalarMask : VectorMask;
    public int ScalarResultMask => IsExport ? ScalarMask & ~VectorMask : ScalarMask;
    public int ConstantZeroMask => IsExport && ScalarDestinationRelative ? 15 & ~(VectorMask | ScalarMask) : 0;
    public int ConstantOneMask => IsExport ? VectorMask & ScalarMask : 0;
    public int ScalarConstantOperationRegister =>
        (ScalarOpcode & 1) | (Bits.Get(Word.Word2, 29, 1) << 1) | (Bits.Get(Word.Word1, 0, 8) & 60);

    public XenosAluOperand Operand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 3);
        var registerShift = (3 - index) * 8;
        var previousTemporary = (index < 2 || Bits.Flag(Word.Word2, 31)) &&
            (index < 3 || Bits.Flag(Word.Word2, 30));
        return new(Bits.Get(Word.Word2, registerShift, 8), Bits.Flag(Word.Word2, 32 - index),
            Bits.Get(Word.Word1, registerShift, 8), Bits.Flag(Word.Word1, 27 - index),
            Bits.Flag(Word.Word1, previousTemporary ? 31 : 30));
    }
}

public readonly record struct XenosClauseSlot(int Address, bool Fetch, bool Serialize, XenosInstruction Instruction);

public sealed class XenosShader
{
    private readonly XenosInstruction[] code;
    public IReadOnlyList<XenosControl> Controls { get; }

    public XenosShader(ReadOnlySpan<byte> bytes, bool bigEndian = true)
    {
        if (bytes.IsEmpty || bytes.Length % 12 != 0 || bytes.Length > 4096 * 12)
            throw new InvalidDataException("Microcodul Xenos trebuie să conțină 1–4096 blocuri a câte 12 bytes.");
        code = new XenosInstruction[bytes.Length / 12];
        for (var i = 0; i < code.Length; i++)
        {
            var data = bytes[(i * 12)..];
            code[i] = new(ReadWord(data, bigEndian), ReadWord(data[4..], bigEndian), ReadWord(data[8..], bigEndian));
        }
        int boundary = code.Length;
        for (int i = 0; i < boundary; i++)
        {
            var (first, second) = XenosInstruction.UnpackControl(code[i]);
            if (first.IsExec) boundary = Math.Min(boundary, first.Address);
            if (second.IsExec) boundary = Math.Min(boundary, second.Address);
        }
        if (boundary == 0)
            throw new InvalidDataException("O clauză Xenos indică zona de control de la adresa zero.");
        var controls = new XenosControl[boundary * 2];
        for (var i = 0; i < boundary; i++)
            (controls[2 * i], controls[2 * i + 1]) = XenosInstruction.UnpackControl(code[i]);
        Controls = Array.AsReadOnly(controls);
    }

    public IEnumerable<XenosClauseSlot> Clause(XenosControl control)
    {
        if (!control.IsExec)
            yield break;
        if (control.Count != 0 && (control.Address < Controls.Count / 2 ||
            control.Address + control.Count > code.Length))
            throw new InvalidDataException($"Clauza Xenos de la {control.Address} depășește microcodul.");
        for (int i = 0; i < control.Count; i++)
        {
            int address = control.Address + i;
            var flags = (control.Sequence >> (i * 2)) & 3;
            yield return new(address, (flags & 1) != 0, (flags & 2) != 0, code[address]);
        }
    }

    private static uint ReadWord(ReadOnlySpan<byte> data, bool bigEndian) => bigEndian
        ? BinaryPrimitives.ReadUInt32BigEndian(data) : BinaryPrimitives.ReadUInt32LittleEndian(data);
}

internal static class Bits
{
    internal static int Get(uint word, int shift, int width) => (int)((word >> shift) & ((1u << width) - 1));
    internal static bool Flag(uint word, int shift) => ((word >> shift) & 1) != 0;
    internal static int Signed(uint word, int shift, int width)
    {
        var sign = 1 << (width - 1);
        return (Get(word, shift, width) ^ sign) - sign;
    }
}
