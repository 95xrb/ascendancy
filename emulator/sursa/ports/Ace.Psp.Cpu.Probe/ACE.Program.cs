// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Ace.Psp.Port;

int limit = 1_000_000;
if (args.Length is < 1 or > 2 || (args.Length == 2 &&
    !int.TryParse(args[1], CultureInfo.InvariantCulture, out limit)) || limit is < 1 or > 100_000_000)
{
    Console.Error.WriteLine("Utilizare: Ace.Psp.Cpu.Probe <program.elf|EBOOT.PBP> [limită instrucțiuni]");
    return 2;
}

try
{
    using var file = File.OpenRead(args[0]);
    if (file.Length > 64 * 1024 * 1024)
        throw new InvalidDataException("Programul depășește 64 MiB.");
    var image = new byte[(int)file.Length];
    file.ReadExactly(image);
    var cpu = PspExecutable.Load(image).Start();
    for (int i = 1; i <= limit; i++)
    {
        if (cpu.Step() is not { } trap)
            continue;
        Console.WriteLine($"{trap.Kind} code=0x{trap.Code:x} pc=0x{trap.Address:x8} steps={i} v0=0x{cpu[2]:x8}");
        return trap.Kind == AllegrexTrapKind.Break ? 0 : 3;
    }
    Console.Error.WriteLine($"Limita de instrucțiuni a fost atinsă la 0x{cpu.Pc:x8}.");
    return 4;
}
catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
