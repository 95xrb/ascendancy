// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Globalization;
using Ace.Psp.Port;

const uint start = PspExecutable.UserRamStart;
var memory = new AllegrexRam(start, 4096);
var cases = 0;
foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "allegrex-reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(v => uint.Parse(v, NumberStyles.HexNumber)).ToArray();
    memory.Write(start, 4, fields[0]);
    var cpu = new AllegrexCpu(memory, start)
    {
        [1] = fields[1], [2] = fields[2], [3] = fields[3], [31] = fields[4], Hi = fields[5], Lo = fields[6]
    };
    Require(cpu.Step() is null, "Unexpected trap");
    uint[] actual = [cpu[1], cpu[2], cpu[3], cpu[31], cpu.Hi, cpu.Lo, cpu.Pc, cpu.PendingAddress ?? 0, cpu.InDelaySlot ? 1u : 0];
    Require(fields.AsSpan(7).SequenceEqual(actual) && cpu[0] == 0, "CPU vector " + line);
    cases++;
}
Require(cases > 4500, "Allegrex verified instruction count");
Console.WriteLine($"{cases} Allegrex integer and branch vectors compared with PPSSPP C++");

// These instructions sum 5 + 4 + 3 + 2 + 1, write the sum, and leave it in v0.
uint[] program =
[
    0x24080005, 0x24020000, 0x00481021, 0x2508ffff, 0x1500fffd, 0x24a50001,
    0x3c090880, 0xad220100, 0x8d260100, 0x0000000d
];
var elf = BuildElf(program);
var pbp = new byte[40 + elf.Length];
"\0PBP"u8.CopyTo(pbp);
for (var i = 0; i < 8; i++)
    BinaryPrimitives.WriteUInt32LittleEndian(pbp.AsSpan(8 + 4 * i), i == 7 ? (uint)pbp.Length : 40u);
elf.CopyTo(pbp, 40);
foreach (var input in new[] { elf, pbp })
{
    var image = PspExecutable.Load(input);
    var cpu = image.Start();
    AllegrexTrap? stop = null;
    for (var step = 0; step < 64 && stop is null; step++)
        stop = cpu.Step();
    Require(stop is { Kind: AllegrexTrapKind.Break }, "ELF loop terminates on break");
    Require(cpu[2] == 15 && cpu[5] == 5 && cpu[6] == 15, "ELF branch delay and load/store");
    Require(image.Memory.Read(start + 0x104, 4) == 0, "ELF BSS zeroed");
}

memory.Write(start, 4, 0x10000003); // beq zero, zero -> start+16
memory.Write(start + 4, 4, 0x143f0004); // bne at, ra -> start+24 in the delay slot
var nested = new AllegrexCpu(memory, start) { [1] = 1 };
nested.Step();
nested.Step();
Require(nested.Pc == start + 24 && !nested.InDelaySlot, "Taken delay-slot branch overrides target");

memory.Write(start, 4, 0x51200001); // beql t1, zero ; not taken
memory.Write(start + 4, 4, 0x25080001); // addiu t0, t0, 1 ; annulled
var likely = new AllegrexCpu(memory, start) { [9] = 1 };
likely.Step();
Require(likely.Pc == start + 8 && likely[8] == 0, "Branch-likely not taken annuls instruction");

memory.Write(start, 4, 0x88220004);     // lwl v0, 4(at)
memory.Write(start + 4, 4, 0x98220001); // lwr v0, 1(at)
memory.Write(start + 0x200, 4, 0x44332211);
memory.Write(start + 0x204, 4, 0x88776655);
var unaligned = new AllegrexCpu(memory, start) { [1] = start + 0x200 };
unaligned.Step();
unaligned.Step();
Require(unaligned[2] == 0x55443322, "Little-endian unaligned load pair");
try
{
    _ = PspExecutable.Load(elf.AsSpan(0, elf.Length - 4));
    throw new InvalidOperationException("Truncated load accepted.");
}
catch (InvalidDataException) { }
Console.WriteLine("ELF/PBP boot to BREAK, nested delay branch, branch annulment and unaligned load passed");

if (args is [var output])
    File.WriteAllBytes(output, elf);

static byte[] BuildElf(uint[] program)
{
    const int offset = 0x100;
    var elf = new byte[offset + program.Length * sizeof(uint)];
    "\u007fELF"u8.CopyTo(elf);
    elf[4] = elf[5] = elf[6] = 1;
    Write16(16, 2);
    Write16(18, 8);
    Write32(20, 1);
    Write32(24, start);
    Write32(28, 52);
    Write16(40, 52);
    Write16(42, 32);
    Write16(44, 1);
    Write32(52, 1);
    Write32(56, offset);
    Write32(60, start);
    Write32(64, start);
    Write32(68, (uint)program.Length * sizeof(uint));
    Write32(72, 0x400);
    Write32(76, 7);
    Write32(80, 4);
    for (var i = 0; i < program.Length; i++)
        Write32(offset + i * 4, program[i]);
    return elf;
    void Write16(int index, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(elf.AsSpan(index), value);
    void Write32(int index, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(elf.AsSpan(index), value);
}

static void Require(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
}
