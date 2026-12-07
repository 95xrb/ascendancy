using System.Buffers.Binary;
using System.Globalization;
using Uce;

var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures");
var bus = new MemoryBus();
var cpuCases = 0;
var coverage = new int[256];
foreach (var line in File.ReadLines(Path.Combine(fixture, "nes_cpu_bus_reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var field = line.Split('|');
    Array.Clear(bus.Bytes);
    bus.Trace.Clear();
    foreach (var pair in Split(field[2]).Select(AddressValue))
        bus.Bytes[pair.Address] = pair.Value;
    var cpu = new Cpu(bus, ParseRegisters(field[1]));
    cpu.Step();
    Check(cpu.State == ParseRegisters(field[3]), field[0] + " registers");
    foreach (var pair in Split(field[4]).Select(AddressValue))
        Check(bus.Bytes[pair.Address] == pair.Value, field[0] + " final RAM");
    var cycles = Split(field[5]).Select(cycle =>
    {
        var pair = AddressValue(cycle[1..]);
        return new Access(cycle[0] == 'w', pair.Address, pair.Value);
    });
    Check(bus.Trace.SequenceEqual(cycles), field[0] + " ordered bus cycles");
    coverage[Hex(field[0].Split('/')[0])]++;
    cpuCases++;
}
Check(cpuCases == 2416 && coverage.Count(count => count == 16) == 151, "CPU vector coverage");
Console.WriteLine($"{cpuCases} RP2A03 bus vectors / 151 opcodes");

var goCases = 0;
foreach (var line in File.ReadLines(Path.Combine(fixture, "nes_cpu_reference.txt")))
{
    var fields = Split(line);
    var opcode = (byte)Hex(fields[0]);
    var seed = int.Parse(fields[1]);
    for (var address = 0; address < bus.Bytes.Length; address++)
        bus.Bytes[address] = unchecked((byte)(address * 17 + (address >> 8) * 31 + seed * 43));
    bus.Bytes[0x80fd] = opcode;
    bus.Bytes[0x80fe] = (seed & 2) != 0 ? (byte)0x7f : (byte)0xff;
    bus.Bytes[0x80ff] = 0x40;
    byte[] flags = [0, 0xc3, 0, 0xc3, 8, 0xcb, 8, 0xcb];
    var cpu = new Cpu(bus, new(0x80fd, 0xfb, unchecked((byte)(seed * 53)), 1,
        unchecked((byte)(seed * 37)), (byte)(0x24 | flags[seed])));
    bus.Trace.Clear();
    cpu.Step();
    var (pc, sp, a, x, y, p) = cpu.State;
    var writes = new List<string>();
    for (var i = 0; i < bus.Trace.Count; i++)
    {
        var access = bus.Trace[i];
        if (!access.Write)
            continue;
        if (i + 1 < bus.Trace.Count && bus.Trace[i + 1].Write && bus.Trace[i + 1].Address == access.Address)
            continue;
        writes.Add($"{access.Address:x4}:{access.Value:x2}");
    }
    var actual = $"{opcode:x2} {seed} {pc:x4} {sp:x2} {a:x2} {x:x2} {y:x2} {p:x2} {bus.Trace.Count} {string.Join(",", writes)}";
    Check(actual.TrimEnd() == line.TrimEnd(), $"{opcode:x2}/{seed} Go reference");
    goCases++;
}
Check(goCases == 1208, "Go CPU vector coverage");
Console.WriteLine($"{goCases} CPU vectors checked against reference data");

var cart = new Cartridge(new byte[0x4000], new byte[0x2000], true, false);
foreach (var expectedCycles in new[] { 513, 514 })
{
    var system = new NesBus(cart);
    for (var i = 0; i < 256; i++)
        system.Write((ushort)(0x100 + i), (byte)(255 - i));
    system.Write(0x2003, 0x80);
    if (expectedCycles == 514)
        system.Read(0);
    system.Write(0x4014, 1);
    var start = system.Cycles;
    while (system.DmaActive)
        system.RunDmaCycle(0x8000);
    Check(system.Cycles - start == expectedCycles, "DMA alignment");
    for (var i = 0; i < 256; i++)
    {
        system.Write(0x2003, (byte)((0x80 + i) & 0xff));
        Check(system.Read(0x2004) == 255 - i, "OAM write or wrap");
    }
}
Console.WriteLine("OAM DMA passes at 513 and 514 cycles");

var shaderCases = 0;
foreach (var line in File.ReadLines(Path.Combine(fixture, "rdna2-reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var fields = Split(line);
    uint[] words = [uint.Parse(fields[0], NumberStyles.HexNumber), uint.Parse(fields[1], NumberStyles.HexNumber), 0, 0, 0];
    var info = Rdna2.Read(words);
    Check(info.Words == int.Parse(fields[2]) && info.EndsProgram == (fields[3] == "1") &&
        info.Unconditional == (fields[4] == "1") && info.RelativeOffset == (fields[5] == "1" ? short.Parse(fields[6]) : null) &&
        info.SetsPc == (fields[7] == "1"), $"RDNA2 words {words[0]:x8} {words[1]:x8}");
    shaderCases++;
}
Check(shaderCases > 5000, "RDNA2 comparison coverage");
try
{
    Rdna2.Read([0xf0000006]);
    throw new Exception("Truncated MIMG was accepted.");
}
catch (InvalidDataException) { }
Check(!Rdna2.Read([0xbe8000ff, 0xbf810000]).EndsProgram, "RDNA2 literal must not end the program");
Console.WriteLine($"{shaderCases} RDNA2 instruction cases verified");

var textureCases = 0;
foreach (var line in File.ReadLines(Path.Combine(fixture, "ace-texture-layout-reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var param = Split(line).Select(long.Parse).ToArray();
    var actual = param[0] == 2
        ? AceTextureLayout.Offset2D((int)param[1], (int)param[2], (int)param[4], (int)param[6])
        : AceTextureLayout.Offset3D((int)param[1], (int)param[2], (int)param[3], (int)param[4], (int)param[5], (int)param[6]);
    Check(actual == param[7], $"Xbox 360 tiled byte address at {line}");
    textureCases++;
}
Check(textureCases == 8192, "Xbox 360 texture addressing coverage");
byte[] swizzled = new byte[128 * 64 * 4];
for (var y = 0; y < 64; y++)
{
    for (var x = 0; x < 128; x++)
    {
        var offset = (int)AceTextureLayout.Offset2D(x, y, 128, 4);
        BinaryPrimitives.WriteInt32LittleEndian(swizzled.AsSpan(offset, 4), y * 128 + x);
    }
}
var linear = AceTextureLayout.Linearize2D(swizzled, 128, 64, 128, 4);
for (var index = 0; index < 128 * 64; index++)
    Check(BinaryPrimitives.ReadInt32LittleEndian(linear.AsSpan(index * 4, 4)) == index, "Xbox 360 linear texture export");
Console.WriteLine($"{textureCases} Xbox 360 2D/3D texture addresses verified");
AceShadersCheck.Run(fixture);

var temp = Directory.CreateTempSubdirectory("uce verify ");
try
{
    var psp = Path.Combine(temp.FullName, "PSP homebrew.PBP");
    File.WriteAllBytes(psp, "\0PBP"u8.ToArray());
    Check(Launch.Inspect(psp).Engines.SequenceEqual(["psp"]), "PBP routed to PSP");
    var xbox = Path.Combine(temp.FullName, "Xbox 360 default.xex");
    File.WriteAllBytes(xbox, "XEX2"u8.ToArray());
    Check(Launch.Inspect(xbox).Engines.SequenceEqual(["x360"]), "XEX routed to Xbox 360");
    var iso = Path.Combine(temp.FullName, "shared disc.iso");
    File.WriteAllBytes(iso, new byte[64]);
    Check(Launch.Inspect(iso).Engines.Count > 1, "Ambiguous ISO prompts platform choice");
    using (var disk = File.Create(iso))
    {
        var sector = new byte[2048];
        disk.Position = 16 * 2048;
        sector[0] = 1;
        "CD001"u8.CopyTo(sector.AsSpan(1));
        BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(158), 18);
        BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(166), 2048);
        disk.Write(sector);
        disk.Position = 18 * 2048;
        Array.Clear(sector);
        sector[0] = 42;
        sector[32] = 8;
        "PSP_GAME"u8.CopyTo(sector.AsSpan(33));
        disk.Write(sector);
    }
    Check(Launch.Inspect(iso).Engines.SequenceEqual(["psp"]), "PSP ISO directory descriptor");
    foreach (var (bootConfig, expected) in new[]
    {
        ("BOOT2 = cdrom0:\\TEST_001.00;1\r\nVMODE = PAL\r\n", "ps2"),
        ("BOOT = cdrom:\\TEST_002.00;1\r\n", "ps1"),
        ("VER = 1.00\r\n", null)
    })
    {
        using (var disk = File.Create(iso))
        {
            var sector = new byte[2048];
            disk.Position = 16 * 2048;
            sector[0] = 1;
            "CD001"u8.CopyTo(sector.AsSpan(1));
            BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(158), 18);
            BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(166), 2048);
            disk.Write(sector);
            disk.Position = 18 * 2048;
            Array.Clear(sector);
            sector[0] = 46;
            sector[32] = 12;
            "SYSTEM.CNF;1"u8.CopyTo(sector.AsSpan(33));
            BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(2), 19);
            var config = System.Text.Encoding.ASCII.GetBytes(bootConfig);
            BinaryPrimitives.WriteUInt32LittleEndian(sector.AsSpan(10), (uint)config.Length);
            disk.Write(sector);
            disk.Write(config);
        }
        var engines = Launch.Inspect(iso).Engines;
        Check(expected is null ? engines.Count > 1 : engines.SequenceEqual([expected]),
            "PlayStation disc from SYSTEM.CNF boot entry");
    }
    foreach (var xboxSignature in new[] { ("default.xbe", "xbox"), ("default.xex", "x360") })
    {
        using (var disk = File.Create(iso))
        {
            var volume = new byte[2048];
            "MICROSOFT*XBOX*MEDIA"u8.CopyTo(volume);
            BinaryPrimitives.WriteUInt32LittleEndian(volume.AsSpan(20), 33);
            BinaryPrimitives.WriteUInt32LittleEndian(volume.AsSpan(24), 25);
            disk.Position = 32 * 2048;
            disk.Write(volume);
            Array.Clear(volume);
            volume[13] = 11;
            System.Text.Encoding.ASCII.GetBytes(xboxSignature.Item1).CopyTo(volume, 14);
            disk.Write(volume);
        }
        Check(Launch.Inspect(iso).Engines.SequenceEqual([xboxSignature.Item2]), "XDVDFS root boot file");
    }
    var ps4 = Path.Combine(temp.FullName, "My PS4 game");
    Directory.CreateDirectory(Path.Combine(ps4, "sce_sys"));
    byte[] sfo = new byte[64];
    "\0PSF"u8.CopyTo(sfo);
    BinaryPrimitives.WriteUInt32LittleEndian(sfo.AsSpan(8), 36);
    BinaryPrimitives.WriteUInt32LittleEndian(sfo.AsSpan(12), 48);
    BinaryPrimitives.WriteUInt32LittleEndian(sfo.AsSpan(16), 1);
    BinaryPrimitives.WriteUInt32LittleEndian(sfo.AsSpan(24), 10);
    "TITLE_ID\0"u8.CopyTo(sfo.AsSpan(36));
    "CUSA00000\0"u8.CopyTo(sfo.AsSpan(48));
    File.WriteAllBytes(Path.Combine(ps4, "sce_sys", "param.sfo"), sfo);
    var eboot = Path.Combine(ps4, "eboot.bin");
    File.WriteAllBytes(eboot, []);
    Check(Launch.Inspect(eboot).Engines.SequenceEqual(["ps4"]), "PS4 from SFO title ID");
    var exe = Path.Combine(temp.FullName, "mock engine.exe");
    File.WriteAllBytes(exe, []);
    Check(Launch.Plan(Engine("ps4"), exe, ps4).ArgumentList.SequenceEqual([eboot]), "PS4 folder to eboot");
    Check(Launch.Plan(Engine("psp"), exe, psp).ArgumentList.SequenceEqual([psp]), "PSP argument");
    Check(Launch.Plan(Engine("xbox"), exe, iso).ArgumentList.SequenceEqual(["-dvd_path", iso]), "Xbox disc launch argument");
    Check(Launch.Plan(Engine("x360"), exe, xbox).ArgumentList.SequenceEqual([xbox]), "Xbox 360 launch argument");
    Check(!Launch.Plan(Engine("ps4"), exe, ps4).UseShellExecute, "Shell-free launch");
    Check(Launch.NormalizeEngineId("dolphin") == "gamecube-wii", "Legacy GameCube profile resolves");
    Check(Launch.NormalizeEngineId("xbox-series-uce") == XboxSeriesProfiles.X, "Legacy Xbox Series X profile resolves");
    Check(Launch.Plan(Engine("gamecube-wii"), exe, iso).ArgumentList.SequenceEqual(["-e", iso]), "GameCube launch argument");
    Console.WriteLine("Format recognition and PSP, PS4, Xbox and Xbox 360 launch arguments pass");
}
finally { temp.Delete(true); }

static Engine Engine(string id) => Launch.Engines.Single(engine => engine.Id == id);
static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException($"Check failed: {name}");
}
static string[] Split(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
static ushort Hex(string s) => ushort.Parse(s, NumberStyles.HexNumber);
static Registers ParseRegisters(string text)
{
    var parts = Split(text).Select(Hex).ToArray();
    return new(parts[0], (byte)parts[1], (byte)parts[2], (byte)parts[3], (byte)parts[4], (byte)parts[5]);
}
static (ushort Address, byte Value) AddressValue(string text)
{
    var parts = text.Split(':');
    return (Hex(parts[0]), (byte)Hex(parts[1]));
}

internal readonly record struct Access(bool Write, ushort Address, byte Value);

internal sealed class MemoryBus : ICpuBus
{
    public byte[] Bytes { get; } = new byte[65536];
    public List<Access> Trace { get; } = new();
    public byte Read(ushort address)
    {
        var value = Bytes[address];
        Trace.Add(new(false, address, value));
        return value;
    }
    public void Write(ushort address, byte value)
    {
        Bytes[address] = value;
        Trace.Add(new(true, address, value));
    }
}
