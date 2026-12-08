// Port of ComputeRdna2InstWordInfo from OpenScarlett
// (OpenScarlett-main.zip, src/gpu/rdna2_xbox_container.cpp).
// Copyright (c) 2026 OpenScarlett Contributors. See licenses/ACE-XboxSeries-Interop-MIT.txt.
namespace Uce;

public readonly record struct Rdna2Instruction(int Words, bool EndsProgram, bool Unconditional,
    short? RelativeOffset, bool SetsPc);

public static class Rdna2
{
    /// <summary>Determines instruction boundaries and control flow in raw GFX10.3 words.</summary>
    public static Rdna2Instruction Read(ReadOnlySpan<uint> words)
    {
        if (words.IsEmpty)
            throw new InvalidDataException("Lipsește primul cuvânt RDNA2.");
        var first = words[0];
        var info = (first >> 23) switch
        {
            0x17f => ScalarControl(first),
            0x17d => ScalarOne(first),
            0x17e => Length(ScalarLiteral(first)),
            _ => Other(words)
        };
        if (info.Words > words.Length)
            throw new InvalidDataException($"Instrucțiunea RDNA2 necesită {info.Words} cuvinte.");
        return info;
    }

    private static Rdna2Instruction Length(int words) => new(words, false, false, null, false);

    private static Rdna2Instruction ScalarControl(uint word)
    {
        var op = (word >> 16) & 0x7f;
        var offset = unchecked((short)word);
        return op switch
        {
            0x01 or 0x1b or 0x1e => new(1, true, true, null, false),
            0x02 => new(1, false, true, offset, false),
            >= 0x04 and <= 0x0a or >= 0x17 and <= 0x1a or >= 0x23 and <= 0x26 =>
                new(1, false, false, offset, false),
            _ => Length(1)
        };
    }

    private static Rdna2Instruction ScalarOne(uint word)
    {
        var op = (word >> 8) & 0xff;
        var jump = op is 0x1d or 0x20;
        var length = (word & 0xff) == 0xff && op != 0x1f ? 2 : 1;
        return new(length, false, jump, null, jump);
    }

    private static int ScalarLiteral(uint word) =>
        (word & 0xff) == 0xff || ((word >> 8) & 0xff) == 0xff ? 2 : 1;

    private static Rdna2Instruction Other(ReadOnlySpan<uint> words)
    {
        var first = words[0];
        if ((first >> 28) == 0xb)
        {
            var op = (first >> 23) & 0x1f;
            return op switch
            {
                0x14 => Length(2),
                0x15 or 0x16 => new(1, false, false, unchecked((short)first), false),
                _ => Length(1)
            };
        }
        if ((first >> 30) == 2)
            return Length(ScalarLiteral(first));
        var vector = first >> 25;
        var source = first & 0x1ff;
        var extension = source is 0xe9 or 0xea or 0xf9 or 0xfa;
        if (vector is 0x3f or 0x3e)
            return Length(extension || source == 0xff ? 2 : 1);
        if ((first >> 31) == 0)
        {
            var mandatory = vector is 0x20 or 0x21 or 0x22 or 0x2c or 0x2d or 0x37 or 0x38;
            if (extension)
                return Length(mandatory ? 3 : 2);
            return Length(mandatory || source == 0xff ? 2 : 1);
        }
        var format = first >> 26;
        if ((format is 0x33 or 0x35) && (first >> 24) != 0xce)
        {
            if (words.Length < 2)
                throw new InvalidDataException("Lipsește al doilea cuvânt VOP3/VOP3P.");
            var second = words[1];
            return Length((second & 0x1ff) == 0xff || ((second >> 9) & 0x1ff) == 0xff ||
                ((second >> 18) & 0x1ff) == 0xff ? 3 : 2);
        }
        return format switch
        {
            0x3c => Length(2 + (int)((first >> 1) & 3)),
            0x36 or 0x37 or 0x38 or 0x3a or 0x3d or 0x3e => Length(2),
            _ => Length(1)
        };
    }
}
