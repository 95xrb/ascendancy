using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using Uce;

const string usage = """
    ace-cli list
    ace-cli inspect <joc>
    ace-cli run <joc.nes> <cadre> [cadru.ppm]
    ace-cli shader-scan <microcod-RDNA2-brut.bin>
    ace-cli xenos-scan <microcod-Xbox360.bin> [big|little]
    """;

try
{
    switch (args)
    {
        case ["list"]:
            foreach (var engine in Launch.Engines)
                Console.WriteLine($"{engine.Id,-8} {engine,-40} {engine.Input}");
            break;
        case ["inspect", var path]:
            var input = Launch.Inspect(path);
            Console.WriteLine($"{input.Path}\n{input.Evidence}\n{string.Join(", ", input.Engines)}");
            if (input.Engines is ["nes"])
            {
                _ = Nes.Open(path);
                Console.WriteLine("Imagine validată pentru nes-nrom.");
            }
            break;
        case ["run", var rom, var frames, ..] when args.Length is 3 or 4
            && int.TryParse(frames, CultureInfo.InvariantCulture, out int count) && count is >= 1 and <= 100_000:
            var nes = Nes.Open(rom);
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < count; i++)
                nes.RunFrame();
            Console.WriteLine(FormattableString.Invariant(
                $"nes-nrom frames={nes.Frames} cpu_cycles={nes.Cycles} mean_frame_ms={clock.Elapsed.TotalMilliseconds / count:F3}"));
            if (args.Length == 4)
            {
                using var image = File.Create(args[3]);
                image.Write("P6\n256 240\n255\n"u8);
                image.Write(nes.Rgb);
            }
            break;
        case ["shader-scan", var shader]:
            ScanShader(shader);
            break;
        case ["xenos-scan" or "ace-shader-scan", var shader]:
            ScanXenos(shader, true);
            break;
        case ["xenos-scan" or "ace-shader-scan", var shader, var endian] when endian is "big" or "little":
            ScanXenos(shader, endian == "big");
            break;
        case ["--help"] or ["-h"] or []:
            Console.WriteLine(usage);
            break;
        default:
            throw new ArgumentException(usage);
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
    ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
{
    Console.Error.WriteLine($"ACE: {error.Message}");
    return 1;
}

static void ScanXenos(string path, bool bigEndian)
{
    using var file = File.OpenRead(path);
    if (file.Length is < 12 or > 49152 || file.Length % 12 != 0)
        throw new InvalidDataException("Microcodul Xenos trebuie să conțină 1–4096 blocuri a câte 12 bytes.");
    var bytes = new byte[(int)file.Length];
    file.ReadExactly(bytes);
    var program = new XenosShader(bytes, bigEndian);
    for (int index = 0; index < program.Controls.Count; index++)
    {
        var control = program.Controls[index];
        var details = control.IsExec ? $" addr={control.Address} count={control.Count} sequence=0x{control.Sequence:x3}" :
            control.HasLabel ? $" target={control.Address}" :
            control.Opcode == XenosControlOpcode.Alloc ? $" type={control.AllocationType} size={control.AllocationSize}" : "";
        Console.WriteLine($"{index / 2}.{index % 2} {control.Opcode}{details}");
        foreach (var slot in program.Clause(control))
        {
            var instruction = slot.Instruction;
            Console.Write($"     {slot.Address:D4} {(slot.Serialize ? "serialize " : "")}");
            if (slot.Fetch)
            {
                var fetch = instruction.Fetch;
                Console.WriteLine($"fetch opcode={fetch.Opcode} r{fetch.Source}->r{fetch.Destination} const={fetch.Constant}");
            }
            else
            {
                var alu = instruction.Alu;
                Console.WriteLine($"alu vector={alu.VectorOpcode} mask={alu.VectorResultMask:x1} scalar={alu.ScalarOpcode} mask={alu.ScalarResultMask:x1}");
            }
        }
    }
}

static void ScanShader(string path)
{
    using var file = File.OpenRead(path);
    if (file.Length == 0 || file.Length % 4 != 0 || file.Length > 16 * 1024 * 1024)
        throw new InvalidDataException("Microcodul brut trebuie să conțină 1–4194304 cuvinte little-endian.");
    var bytes = new byte[(int)file.Length];
    file.ReadExactly(bytes);
    var words = new uint[bytes.Length / 4];
    for (var i = 0; i < words.Length; i++)
        words[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4, 4));
    for (var offset = 0; offset < words.Length;)
    {
        var info = Rdna2.Read(words.AsSpan(offset));
        var role = info switch
        {
            { EndsProgram: true } => "  endpgm",
            { SetsPc: true } => "  setpc",
            { RelativeOffset: { } delta } => $"  rel={delta}  target=0x{(offset + 1 + delta) * 4:x}",
            _ => ""
        };
        Console.WriteLine($"{offset * 4:x6}  {words[offset]:x8}  dwords={info.Words}{role}");
        offset += info.Words;
    }
}
