// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;

namespace Ace.Psp.Port;

public sealed class AllegrexRam(uint start, int size) : IAllegrexMemory
{
    private readonly byte[] bytes = new byte[size];

    public uint Read(uint address, int width)
    {
        var block = Access(address, width);
        return width switch
        {
            1 => block[0],
            2 => BinaryPrimitives.ReadUInt16LittleEndian(block),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(block),
            _ => throw new ArgumentOutOfRangeException(nameof(width))
        };
    }

    public void Write(uint address, int width, uint value)
    {
        var block = Access(address, width);
        switch (width)
        {
            case 1: block[0] = unchecked((byte)value); break;
            case 2: BinaryPrimitives.WriteUInt16LittleEndian(block, unchecked((ushort)value)); break;
            case 4: BinaryPrimitives.WriteUInt32LittleEndian(block, value); break;
            default: throw new ArgumentOutOfRangeException(nameof(width));
        }
    }

    internal void Load(uint address, int length, ReadOnlySpan<byte> initial)
    {
        var region = Range(address, length);
        region.Clear();
        initial.CopyTo(region);
    }

    private Span<byte> Access(uint address, int width)
    {
        if (width is not (1 or 2 or 4))
            throw new ArgumentOutOfRangeException(nameof(width));
        if ((address & (uint)(width - 1)) != 0)
            throw new InvalidDataException($"Acces Allegrex nealiniat de {width} bytes la 0x{address:x8}.");
        return Range(address, width);
    }

    private Span<byte> Range(uint address, int length)
    {
        long offset = (long)address - start;
        if (offset < 0 || length < 0 || offset + length > bytes.Length)
            throw new InvalidDataException($"Adresa Allegrex 0x{address:x8} depășește RAM mapată.");
        return bytes.AsSpan((int)offset, length);
    }
}

public sealed record PspExecutable(AllegrexRam Memory, uint Entry)
{
    public const uint UserRamStart = 0x08800000;
    public const uint UserRamEnd = 0x0a000000;

    public AllegrexCpu Start() => new(Memory, Entry) { [29] = UserRamEnd - 256 };

    public static PspExecutable Load(ReadOnlySpan<byte> input)
    {
        var elf = ProgramData(input);
        if (elf.Length < 52 || !elf[..4].SequenceEqual("\u007fELF"u8) ||
            elf[4] != 1 || elf[5] != 1 || elf[6] != 1 ||
            U16(elf[16..]) != 2 || U16(elf[18..]) != 8 || U32(elf[20..]) != 1 || U16(elf[40..]) < 52)
            throw new InvalidDataException("Este necesar un ELF executabil MIPS32 little-endian, fără relinkare PRX.");
        var entry = U32(elf[24..]);
        var headerOffset = U32(elf[28..]);
        int headerSize = U16(elf[42..]), headerCount = U16(elf[44..]);
        if (headerSize < 32 || headerCount == 0 || headerOffset + (long)headerSize * headerCount > elf.Length)
            throw new InvalidDataException("Tabelul de segmente ELF este incomplet.");
        var ram = new AllegrexRam(UserRamStart, (int)(UserRamEnd - UserRamStart));
        var executableEntry = false;
        for (var i = 0; i < headerCount; i++)
        {
            var header = elf[(int)(headerOffset + i * (long)headerSize)..];
            if (U32(header) != 1)
                continue;
            var fileOffset = U32(header[4..]);
            var address = U32(header[8..]);
            var fileSize = U32(header[16..]);
            var memorySize = U32(header[20..]);
            var flags = U32(header[24..]);
            if (fileSize > memorySize || fileOffset + (long)fileSize > elf.Length ||
                address < UserRamStart || address + (long)memorySize > UserRamEnd)
                throw new InvalidDataException("Un segment ELF depășește fișierul sau spațiul PSP mapat.");
            ram.Load(address, (int)memorySize, elf.Slice((int)fileOffset, (int)fileSize));
            executableEntry |= (flags & 1) != 0 && entry >= address && entry + 4L <= address + (long)fileSize;
        }
        if (!executableEntry || (entry & 3) != 0)
            throw new InvalidDataException("Punctul de intrare ELF nu indică o instrucțiune executabilă aliniată.");
        return new(ram, entry);
    }

    private static ReadOnlySpan<byte> ProgramData(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.StartsWith("\0PBP"u8))
            return bytes;
        if (bytes.Length < 40)
            throw new InvalidDataException("Antetul PBP este incomplet.");
        uint previous = 40, start = 0;
        for (var i = 0; i < 8; i++)
        {
            var offset = U32(bytes[(8 + 4 * i)..]);
            if (offset < previous || offset > bytes.Length)
                throw new InvalidDataException("Secțiunile PBP ies din fișier sau nu sunt în ordine.");
            previous = offset;
            if (i == 6) start = offset;
        }
        return bytes[(int)start..(int)previous];
    }

    private static uint U32(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    private static ushort U16(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);
}
