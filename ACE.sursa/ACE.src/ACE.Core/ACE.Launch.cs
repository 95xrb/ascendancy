using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;

namespace Uce;

public sealed record Engine(string Id, string Platform, string Name, string Input, string Source)
{
    public override string ToString() => Platform;
}

public sealed record GameInput(string Path, string Evidence, IReadOnlyList<string> Engines)
{
    public string? Serial { get; init; }
    internal string? BootFilename { get; init; }
    internal (uint Sector, uint Length)? DiscRoot { get; init; }
}

public static class Launch
{
    public static IReadOnlyList<Engine> Engines { get; } = Array.AsReadOnly<Engine>(
    [
        new("nes", "NES", "ACE", "Cartuș .nes, iNES NTSC mapper 0", ""),
        new("psp", "PSP", "ACE", ".iso, .cso, .chd sau EBOOT.PBP", "https://www.ppsspp.org/download/"),
        new("xbox", "Xbox", "Componentă externă", "Imagine de disc .iso sau .xiso", "https://xemu.app/docs/"),
        new("x360", "Xbox 360", "Componentă externă", ".iso, .xex sau conținut STFS", "https://github.com/xenia-project/xenia/wiki/Quickstart"),
        new("ps4", "PlayStation 4", "Componentă externă", "Joc extras, eboot.bin sau ELF", "https://github.com/shadps4-emu/shadPS4#usage-examples"),
        new("ps5", "PlayStation 5", "Componentă externă", "Director de joc, ELF sau .zar", "https://github.com/KytyPS5/KytyPS5"),
        new("ps1", "PlayStation", "Componentă externă", ".cue, .iso, .chd sau PS-X EXE", "https://pcsx-redux.consoledev.net/"),
        new("ps2", "PlayStation 2", "ACE", ".iso, .chd sau .elf", "https://pcsx2.net/docs/setup/"),
        new("ps3", "PlayStation 3", "Componentă externă", "Director cu PS3_GAME sau EBOOT.BIN", "https://rpcs3.net/quickstart"),
        new("vita", "PlayStation Vita", "Componentă externă", "Director de joc cu sce_sys/param.sfo", "https://vita3k.org/quickstart.html"),
        new("ds", "Nintendo DS", "Componentă externă", ".nds", "https://melonds.kuribo64.net/downloads.php"),
        new("n64", "Nintendo 64", "Componentă externă", ".n64, .v64 sau .z64 + nucleul libretro", "https://docs.libretro.com/library/parallel_n64/"),
        new("gamecube-wii", "GameCube / Wii", "Componentă externă", ".iso, .gcm, .rvz, .gcz, .wbfs, .wad, .dol", "https://dolphin-emu.org/docs/"),
        new("wiiu", "Wii U", "Componentă externă", ".wua, .wud, .wux, .rpx", "https://cemu.info/"),
        new("3ds", "Nintendo 3DS", "Componentă externă", ".cci, .cxi, .app, .3dsx", "https://azahar-emu.org/"),
        new("switch", "Nintendo Switch", "Componentă externă", ".xci, .nsp, .nro", "https://git.eden-emu.dev/eden-emu/eden"),
        XboxSeriesProfiles.SeriesX,
        XboxSeriesProfiles.SeriesS
    ]);

    private static string[] Optical =>
        ["psp", "xbox", "x360", "ps1", "ps2", "gamecube-wii"];

    public static string? NormalizeEngineId(string? id) => id == "dolphin"
        ? "gamecube-wii"
        : XboxSeriesProfiles.Normalize(id);

    public static GameInput Inspect(string path)
    {
        path = Path.GetFullPath(path);
        if (XboxSeriesTitle.FindExecutable(path) is not null)
            return new(path, "Executabil Scarlett declarat în MicrosoftGame.config", [XboxSeriesProfiles.X, XboxSeriesProfiles.S]);
        if (Directory.Exists(path))
        {
            if (File.Exists(Path.Combine(path, "PS3_GAME", "USRDIR", "EBOOT.BIN")))
                return new(path, "PS3_GAME/USRDIR/EBOOT.BIN", ["ps3"]);
            var playStation = MediaMetadata.IdentifyPlayStation(path);
            if (playStation is not null)
                return new(path, playStation.Value.Evidence, [playStation.Value.Engine]);
            if (File.Exists(Path.Combine(path, "sce_sys", "param.sfo")))
                return File.Exists(Path.Combine(path, "eboot.bin"))
                    ? new(path, "PS4 și PS Vita folosesc eboot.bin și param.sfo. Alege platforma.", ["ps4", "vita"])
                    : new(path, "sce_sys/param.sfo fără eboot.bin", ["vita"]);
            if (File.Exists(Path.Combine(path, "MicrosoftGame.config")))
                return new(path, "Director GDK fără executabil Scarlett x64 valid în MicrosoftGame.config.", []);
            if (File.Exists(Path.Combine(path, "EBOOT.PBP")))
                return Inspect(Path.Combine(path, "EBOOT.PBP"));
            if (File.Exists(Path.Combine(path, "default.xex")))
                return Inspect(Path.Combine(path, "default.xex"));
            if (File.Exists(Path.Combine(path, "default.xbe")))
                return Inspect(Path.Combine(path, "default.xbe"));
            if (File.Exists(Path.Combine(path, "eboot.bin")))
                return new(path, "eboot.bin apare pe mai multe console. Alege platforma.", ["ps4", "ps5", "vita"]);
            return new(path, "Director fără fișier de pornire recunoscut.", []);
        }

        using var stream = File.OpenRead(path);
        var header = new byte[(int)Math.Min(512, stream.Length)];
        stream.ReadExactly(header);
        bool Magic(int offset, ReadOnlySpan<byte> signature) =>
            header.Length >= offset + signature.Length && header.AsSpan(offset, signature.Length).SequenceEqual(signature);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (Magic(0, "NES\x1a"u8)) return new(path, "Semnătură iNES", ["nes"]);
        if (Magic(0, "\0PBP"u8)) return new(path, "Container PBP (verifică dacă este un joc PSP)", ["psp"]);
        if (Magic(0, "CISO"u8) && extension == ".cso") return new(path, "Container PSP CSO", ["psp"]);
        if (Magic(0, "XEX2"u8) || Magic(0, "CON "u8) || Magic(0, "LIVE"u8) || Magic(0, "PIRS"u8))
            return new(path, "Container Xbox 360", ["x360"]);
        if (Magic(0, "XBEH"u8)) return new(path, "Executabil Xbox. Pentru pornire este necesară imaginea de disc.", ["xbox"]);
        if (Magic(0, "PS-X EXE"u8)) return new(path, "Semnătură PS-X EXE", ["ps1"]);
        if (Magic(0, [0x80, 0x37, 0x12, 0x40]) || Magic(0, [0x37, 0x80, 0x40, 0x12]) ||
            Magic(0, [0x40, 0x12, 0x37, 0x80]))
            return new(path, "Antet de cartuș Nintendo 64", ["n64"]);
        if (Magic(0x18, [0x5d, 0x1c, 0x9e, 0xa3]) || Magic(0x1c, [0xc2, 0x33, 0x9f, 0x3d]))
            return new(path, "Antet de disc GameCube / Wii", ["gamecube-wii"]);
        if (Magic(0x100, "NCSD"u8) || Magic(0x100, "NCCH"u8) || Magic(0, "3DSX"u8))
            return new(path, "Antet Nintendo 3DS", ["3ds"]);

        if (extension is ".iso" or ".xiso")
        {
            var xboxDisc = MediaMetadata.IdentifyXboxDisc(stream);
            if (xboxDisc is not null)
                return xboxDisc with { Path = path };
            var disc = InspectIso(stream);
            if (disc is not null)
                return disc with { Path = path };
        }
        if (Path.GetFileName(path).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase))
        {
            var directory = Path.GetDirectoryName(path)!;
            var playStation = MediaMetadata.IdentifyPlayStation(directory);
            if (playStation is not null)
                return new(path, playStation.Value.Evidence, [playStation.Value.Engine]);
            if (Path.GetFileName(directory).Equals("USRDIR", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(Path.Combine(directory, "..", "PARAM.SFO")))
                return new(path, "USRDIR/EBOOT.BIN cu PARAM.SFO (PS3)", ["ps3"]);
        }
        return extension switch
        {
            ".iso" or ".img" or ".chd" => new(path, "Format de disc comun. Alege platforma.", Optical),
            ".xiso" => new(path, "Imagine cu extensia .xiso. Verifică platforma Xbox.", ["xbox", "x360"]),
            ".cue" or ".ccd" => new(path, "Imagine optică PlayStation", ["ps1", "ps2"]),
            ".nds" => new(path, "Extensie Nintendo DS", ["ds"]),
            ".rvz" or ".gcm" or ".gcz" or ".wbfs" or ".wad" or ".dol" => new(path, "Extensie de disc sau executabil GameCube / Wii", ["gamecube-wii"]),
            ".wua" or ".wud" or ".wux" or ".rpx" => new(path, "Extensie Wii U", ["wiiu"]),
            ".nsp" or ".xci" or ".nro" => new(path, "Extensie Nintendo Switch", ["switch"]),
            ".cci" or ".cxi" or ".app" => new(path, "Extensie Nintendo 3DS", ["3ds"]),
            ".zar" => new(path, "Arhivă de joc PlayStation 5", ["ps5"]),
            ".elf" => new(path, "ELF este comun mai multor console. Alege platforma.", ["ps2", "ps4", "ps5"]),
            ".pkg" => new(path, "Pachet PlayStation. Instalează-l întâi în emulatorul potrivit.", ["ps3", "ps4", "vita"]),
            ".bin" when Path.GetFileName(path).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase)
                => new(path, "eboot.bin apare pe mai multe console. Alege platforma.", ["ps3", "ps4", "ps5", "vita"]),
            _ => new(path, "Format necunoscut. Poți alege manual un motor configurat.", [])
        };
    }

    private static GameInput? InspectIso(FileStream stream)
    {
        const int sectorSize = 2048;
        Span<byte> sector = stackalloc byte[sectorSize];
        bool ReadSector(long address, Span<byte> destination)
        {
            var offset = address * sectorSize;
            if (offset < 0 || offset + destination.Length > stream.Length)
                return false;
            stream.Position = offset;
            stream.ReadExactly(destination);
            return true;
        }

        for (var address = 16; address < 24; address++)
        {
            if (!ReadSector(address, sector) || !sector.Slice(1, 5).SequenceEqual("CD001"u8) || sector[0] == 255)
                break;
            if (sector[0] != 1)
                continue;
            var root = BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(158, 4));
            var size = Math.Min(64 * 1024U, BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(166, 4)));
            for (uint consumed = 0; consumed < size; consumed += sectorSize)
            {
                if (!ReadSector((long)root + consumed / sectorSize, sector))
                    break;
                int end = (int)Math.Min(sectorSize, size - consumed);
                for (var entry = 0; entry < end && sector[entry] >= 34; entry += sector[entry])
                {
                    var length = sector[entry];
                    if (entry + length > end || sector[entry + 32] > length - 33)
                        break;
                    var name = sector.Slice(entry + 33, sector[entry + 32]);
                    if (name.SequenceEqual("PSP_GAME"u8) || name.SequenceEqual("UMD_DATA.BIN;1"u8))
                        return new("", "Structură optică PSP în ISO 9660", ["psp"]);
                    if (name.SequenceEqual("PS3_GAME"u8))
                        return new("", "Disc PS3. Pentru pornire este necesar directorul de joc extras.", ["ps3"]);
                    if ((sector[entry + 25] & 2) == 0 &&
                        (name.SequenceEqual("SYSTEM.CNF;1"u8) || name.SequenceEqual("SYSTEM.CNF"u8)))
                    {
                        var fileSector = BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(entry + 2, 4));
                        var fileLength = BinaryPrimitives.ReadUInt32LittleEndian(sector.Slice(entry + 10, 4));
                        var playStation = InspectSystemCnf(stream, (long)fileSector * sectorSize, fileLength);
                        if (playStation is not null)
                            return playStation with { DiscRoot = (root, size) };
                    }
                }
            }
            break;
        }
        return null;
    }

    private static GameInput? InspectSystemCnf(FileStream stream, long offset, uint length)
    {
        if (length is 0 or > 8192 || offset > stream.Length - length)
            return null;
        Span<byte> config = stackalloc byte[(int)length];
        stream.Position = offset;
        stream.ReadExactly(config);
        using var lines = new StringReader(System.Text.Encoding.ASCII.GetString(config));
        while (lines.ReadLine() is { } line)
        {
            var assignment = line.IndexOf('=');
            if (assignment < 0)
                continue;
            var key = line.AsSpan(0, assignment).Trim();
            var target = line.AsSpan(assignment + 1).TrimStart();
            if (key.Equals("BOOT2", StringComparison.OrdinalIgnoreCase) &&
                target.StartsWith("cdrom0:", StringComparison.OrdinalIgnoreCase))
            {
                var filename = BootFilename(target);
                return new("", "Disc PlayStation 2 · BOOT2 în SYSTEM.CNF", ["ps2"])
                {
                    BootFilename = filename,
                    Serial = DiscSerial(filename)
                };
            }
            if (key.Equals("BOOT", StringComparison.OrdinalIgnoreCase) &&
                target.StartsWith("cdrom:", StringComparison.OrdinalIgnoreCase))
                return new("", "Disc PlayStation · BOOT în SYSTEM.CNF", ["ps1"])
                {
                    Serial = DiscSerial(BootFilename(target))
                };
        }
        return null;
    }

    private static string BootFilename(ReadOnlySpan<char> target)
    {
        var slash = target.LastIndexOfAny('\\', '/', ':');
        var filename = target[(slash + 1)..].Trim();
        var version = filename.IndexOf(';');
        return (version >= 0 ? filename[..version] : filename).ToString().ToUpperInvariant();
    }

    private static string? DiscSerial(string filename)
    {
        if (filename.Length != 11 || filename[4] is not ('_' or '-') || filename[8] != '.' ||
            !filename.Take(4).All(char.IsAsciiLetterUpper) ||
            !filename.Skip(5).Take(3).All(char.IsAsciiDigit) || !filename.Skip(9).All(char.IsAsciiDigit))
            return null;
        return filename[..4] + "-" + filename[5..8] + filename[9..];
    }

    public static uint? ReadPs2ExecutableCrc(GameInput game)
    {
        if (game is not { Engines: ["ps2"], BootFilename: { } boot, DiscRoot: { } root })
            return null;
        const int sectorSize = 2048;
        try
        {
            using var disc = File.OpenRead(game.Path);
            Span<byte> sector = stackalloc byte[sectorSize];
            for (uint consumed = 0; consumed < root.Length; consumed += sectorSize)
            {
                var position = ((long)root.Sector + consumed / sectorSize) * sectorSize;
                if (position > disc.Length - sectorSize)
                    break;
                disc.Position = position;
                disc.ReadExactly(sector);
                var available = (int)Math.Min(sectorSize, root.Length - consumed);
                for (var offset = 0; offset < available && sector[offset] >= 34; offset += sector[offset])
                {
                    var length = sector[offset];
                    if (offset + length > available || sector[offset + 32] > length - 33)
                        break;
                    if ((sector[offset + 25] & 2) != 0)
                        continue;
                    var filename = System.Text.Encoding.ASCII.GetString(sector.Slice(offset + 33, sector[offset + 32]));
                    var version = filename.IndexOf(';');
                    if (!(version >= 0 ? filename.AsSpan(0, version) : filename.AsSpan())
                        .Equals(boot, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var fileOffset = (long)BinaryPrimitives.ReadUInt32LittleEndian(sector[(offset + 2)..]) * sectorSize;
                    var fileLength = BinaryPrimitives.ReadUInt32LittleEndian(sector[(offset + 10)..]);
                    return ReadElfCrc(disc, fileOffset, fileLength);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return null;
    }

    private static uint? ReadElfCrc(FileStream disc, long offset, uint length)
    {
        if (length is < 4 or > 64 * 1024 * 1024 || offset > disc.Length - length)
            return null;
        // PCSX2 identifies the executable by XORing its little-endian words.
        disc.Position = offset;
        var buffer = new byte[64 * 1024];
        uint crc = 0;
        for (uint consumed = 0; consumed < length; consumed += (uint)buffer.Length)
        {
            var count = (int)Math.Min(buffer.Length, length - consumed);
            disc.ReadExactly(buffer.AsSpan(0, count));
            if (consumed == 0 && !buffer.AsSpan(0, 4).SequenceEqual("\u007fELF"u8))
                return null;
            for (var index = 0; index <= count - 4; index += 4)
                crc ^= BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(index, 4));
        }
        return crc;
    }

    public static ProcessStartInfo Plan(Engine engine, string executable, string path, string? n64Core = null)
    {
        path = Path.GetFullPath(path);
        if (engine.Id == "nes")
            throw new ArgumentException("NES folosește nucleul integrat.");
        if (XboxSeriesProfiles.Contains(engine.Id))
            throw new ArgumentException("Deschide jocul Xbox Series în fereastra UCE.");
        if (Path.GetExtension(executable).ToLowerInvariant() != ".exe" || !File.Exists(executable))
            throw new FileNotFoundException($"Configurează executabilul Windows pentru {engine.Platform}.");
        if (Path.GetExtension(path).Equals(".pkg", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Instalează pachetul în emulator, apoi selectează jocul instalat.");
        var folder = Directory.Exists(path);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        switch (engine.Id)
        {
            case "xbox" when folder || extension is not (".iso" or ".xiso"):
                throw new InvalidDataException("Selectează o imagine de disc Xbox .iso sau .xiso.");
            case "ps3" when extension is ".iso" or ".img":
                throw new InvalidDataException("Selectează directorul PS3 extras sau EBOOT.BIN.");
            case "ps3" when folder:
                var nested = Path.Combine(path, "PS3_GAME", "USRDIR", "EBOOT.BIN");
                var direct = Path.Combine(path, "USRDIR", "EBOOT.BIN");
                path = File.Exists(nested) ? nested : direct;
                break;
            case "ps4" when folder:
                path = Path.Combine(path, "eboot.bin");
                break;
            case "ps5" when !folder && Path.GetFileName(path).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase):
                path = Path.GetDirectoryName(path)!;
                break;
            case "vita":
                if (!folder && !Path.GetFileName(path).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Selectează directorul jocului PlayStation Vita instalat.");
                var title = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder ? path : Path.GetDirectoryName(path)!));
                if (title.Length != 9 || !title.Take(4).All(char.IsAsciiLetterUpper) ||
                    !title.Skip(4).All(char.IsAsciiDigit))
                    throw new InvalidDataException("Directorul unui joc instalat trebuie numit după ID-ul Vita, de exemplu PCSE00000.");
                path = title;
                break;
        }
        if (engine.Id != "vita" && !Directory.Exists(path) && !File.Exists(path))
            throw new FileNotFoundException("Fișierul de pornire lipsește.", path);

        executable = Path.GetFullPath(executable);
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false
        };
        foreach (var argument in engine.Id switch
        {
            "xbox" => new[] { "-dvd_path", path },
            "gamecube-wii" or "dolphin" => ["-e", path],
            "wiiu" => ["-g", path],
            "ps1" => [extension == ".exe" || LooksLikePsxExecutable(path) ? "-exe" : "-iso", path, "-run"],
            "ps2" => ["--", path],
            "ps5" => ["--game", path],
            "vita" => ["-r", path],
            "n64" => ["-L", ResolveN64Core(n64Core), path],
            _ => [path]
        })
            info.ArgumentList.Add(argument);
        return info;
    }

    private static bool LooksLikePsxExecutable(string path)
    {
        if (!File.Exists(path))
            return false;
        using var stream = File.OpenRead(path);
        Span<byte> signature = stackalloc byte[8];
        return stream.ReadAtLeast(signature, signature.Length, false) == signature.Length &&
            signature.SequenceEqual("PS-X EXE"u8);
    }

    private static string ResolveN64Core(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) ||
            !Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Configurează biblioteca libretro pentru Nintendo 64.");
        return Path.GetFullPath(path);
    }
}

public sealed class EngineSettings
{
    public Dictionary<string, string> Executables { get; init; } = new(StringComparer.Ordinal);
    public string? N64Core { get; set; }
    public const string SettingsVariable = "UCE_ENGINE_SETTINGS";

    private static string ConfigPath => Path.GetFullPath(Environment.GetEnvironmentVariable(SettingsVariable) ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UCE", "engines.json"));

    public static EngineSettings Load()
    {
        if (!File.Exists(ConfigPath))
            return new();
        var settings = JsonSerializer.Deserialize<EngineSettings>(File.ReadAllBytes(ConfigPath)) ?? new();
        foreach (var id in settings.Executables.Keys.ToArray())
        {
            var canonical = Launch.NormalizeEngineId(id);
            if (canonical is not null && canonical != id && settings.Executables.Remove(id, out var executable))
                settings.Executables.TryAdd(canonical, executable);
        }
        return settings;
    }

    public void Save()
    {
        var path = ConfigPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
