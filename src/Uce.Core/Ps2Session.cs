namespace Uce;

public sealed class Ps2Session : LibretroSession
{
    private static readonly Dictionary<string, string> Options = new()
    {
        ["pcsx2_renderer"] = "Software (SW)",
        ["pcsx2_fastboot"] = "enabled",
        ["pcsx2_sw_renderer_threads"] = "3"
    };

    public static string ComponentLibrary
    {
        get
        {
            var directory = Path.Combine(AppContext.BaseDirectory, "components", "ps2");
            var branded = Path.Combine(directory, "Ace.Ps2.dll");
            var legacy = Path.Combine(directory, "pcsx2_libretro.dll");
            return File.Exists(branded) || !File.Exists(legacy) ? branded : legacy;
        }
    }

    public static string SystemDirectory =>
        Path.GetFullPath(Environment.GetEnvironmentVariable("UCE_PS2_SYSTEM_PATH") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AscendancyConsoleEngine", "PS2", "system"));

    public static string BiosDirectory => Path.Combine(SystemDirectory, "pcsx2", "bios");

    public static bool ComponentReady => File.Exists(ComponentLibrary);

    public static bool BiosPresent => Directory.Exists(BiosDirectory) &&
        new DirectoryInfo(BiosDirectory).EnumerateFiles().Any(file => file.Length == 4 * 1024 * 1024);

    public Ps2Session(string contentPath, string saveDirectory, bool widescreen = false)
        : base(contentPath, LibraryPath(), SystemDirectory, saveDirectory, "PS2",
            widescreen ? new Dictionary<string, string>(Options) { ["pcsx2_widescreen_hint"] = "enabled (16:9)" } : Options)
    {
    }

    private static string LibraryPath()
    {
        if (!ComponentReady)
            throw new FileNotFoundException("Componenta PS2 lipsește din distribuția ACE.");
        if (!BiosPresent)
            throw new FileNotFoundException($"Pune BIOS-ul PS2 în {BiosDirectory}");
        return ComponentLibrary;
    }
}
