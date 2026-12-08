namespace Uce;

public sealed class PspSession : LibretroSession
{
    private static readonly Dictionary<string, string> Options = new()
    {
        ["ppsspp_backend"] = "none",
        ["ppsspp_rendering_mode"] = "none",
        ["ppsspp_software_rendering"] = "enabled",
        ["ppsspp_internal_resolution"] = "480x272",
        ["ppsspp_cropto16x9"] = "disabled",
        ["ppsspp_frameskip"] = "0",
        ["ppsspp_auto_frameskip"] = "disabled",
        ["ppsspp_cpu_core"] = "JIT"
    };

    public static string DefaultComponentDirectory =>
        Path.GetFullPath(Environment.GetEnvironmentVariable("UCE_COMPONENTS_PATH") ??
            Path.Combine(AppContext.BaseDirectory, "components", "psp"));

    public static bool ComponentReady(string directory) => FindLibrary(directory) is not null;

    private static string? FindLibrary(string directory)
    {
        var system = Path.Combine(directory, "system");
        var branded = Path.Combine(directory, "Ace.Psp.dll");
        if (File.Exists(branded) && (File.Exists(Path.Combine(system, "ACE", "compat.ini")) ||
            File.Exists(Path.Combine(system, "PPSSPP", "compat.ini"))))
            return branded;

        var legacy = Path.Combine(directory, "ppsspp_libretro.dll");
        return File.Exists(legacy) && File.Exists(Path.Combine(system, "PPSSPP", "compat.ini")) ? legacy : null;
    }

    public PspSession(string contentPath, string componentDirectory, string saveDirectory)
        : base(contentPath, LibraryPath(componentDirectory), Path.Combine(componentDirectory, "system"),
            saveDirectory, "PSP", Options)
    {
    }

    private static string LibraryPath(string directory) => FindLibrary(directory)
        ?? throw new FileNotFoundException("Componenta PSP și fișierele ei de sistem lipsesc din distribuția ACE.");
}
