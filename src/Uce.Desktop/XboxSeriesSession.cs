using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Uce;

internal sealed class XboxSeriesSession : IDisposable
{
    private static string ComponentPath => Path.Combine(AppContext.BaseDirectory, "components", "xbox-series", "Ace.XboxSeries.exe");
    internal static string DefaultEnhancedDirectory => Path.Combine(AppContext.BaseDirectory, "components", "xbox-series", "enhanced");
    internal const string EnhancedExecutable = "Ace.XboxSeries.Enhanced.exe";
    private static string RuntimeDirectory => Environment.GetEnvironmentVariable("UCE_XBOX_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UCE", "XboxSeries");
    internal static string LogDirectory => Path.Combine(RuntimeDirectory, "logs");
    internal const int Restart = 75;
    internal const int RestartWithPreload = 76;
    internal const int UnsupportedBuild = 77;
    private readonly Process process;
    private readonly nint canvas;
    private readonly string relaunchPath;
    private readonly object logLock = new();
    private StreamWriter? log;
    private nint child;
    private Rectangle lastDestination;

    internal static string? FindEnhanced(string? directory)
    {
        var executable = Path.Combine(directory ?? DefaultEnhancedDirectory, EnhancedExecutable);
        return File.Exists(executable) ? executable : null;
    }

    internal static bool StandardReady => File.Exists(ComponentPath);
    internal static bool ComponentReady(string? directory) => StandardReady || FindEnhanced(directory) is not null;
    internal bool Enhanced { get; }
    internal string RendererName => Enhanced ? "Enhanced" : "Standard";
    internal bool HasExited => process.HasExited;
    internal int ReportExit()
    {
        // With the process gone, wait for the redirected output to finish draining.
        process.WaitForExit();
        var code = process.ExitCode;
        lock (logLock)
            log?.WriteLine($"ACE: renderer exit {code} (0x{unchecked((uint)code):X8})");
        return code;
    }
    internal XboxSeriesSession(string path, nint canvas, string profile, bool preload, bool preferEnhanced, string? enhancedDirectory,
        string[]? titleArguments = null)
    {
        var package = XboxSeriesTitle.FindPackage(path) ?? throw new InvalidDataException("Executabilul Scarlett nu a fost găsit.");
        this.canvas = canvas;
        var logs = Directory.CreateDirectory(LogDirectory);
        var logPath = Path.Combine(logs.FullName, $"session-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.log");
        log = new StreamWriter(logPath);
        relaunchPath = Path.ChangeExtension(logPath, ".restart");
        var console = XboxSeriesProfiles.ConsoleName(profile);
        var enhancedPath = FindEnhanced(enhancedDirectory);
        Enhanced = enhancedPath is not null && (preferEnhanced || !StandardReady);
        var executable = Enhanced ? enhancedPath! : ComponentPath;
        log.WriteLine($"ACE {console}, renderer {RendererName} | {DateTime.UtcNow:O} | {executable}");
        log.Flush();
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var sharedBcpackTables = Path.Combine(Path.GetDirectoryName(ComponentPath)!, "bcpack-tables.bin");
        if (Enhanced && !File.Exists(Path.Combine(start.WorkingDirectory, "bcpack-tables.bin")) && File.Exists(sharedBcpackTables))
            start.Environment.TryAdd("VICTORY_BCPACK_TABLES", sharedBcpackTables);

        var parent = ((nuint)canvas).ToString(CultureInfo.InvariantCulture);
        if (Enhanced)
        {
            foreach (var argument in new[] { "run", package.Executable, "--execute", "--console", console })
                start.ArgumentList.Add(argument);
            if (titleArguments is { Length: > 0 })
            {
                start.ArgumentList.Add("--");
                foreach (var argument in titleArguments)
                    start.ArgumentList.Add(argument);
            }
            start.Environment["ACE_XBOX_PARENT"] = parent;
            start.Environment["ACE_XBOX_RELAUNCH"] = relaunchPath;
            start.Environment["LARP_GAME_DIR"] = package.Directory;
            start.Environment["LARP_CACHE_DIR"] = Path.Combine(RuntimeDirectory, "cache-enhanced");
            start.Environment["LARP_DATA_DIR"] = Path.Combine(RuntimeDirectory, "data");
            start.Environment.TryAdd("LARP_SDL_PATH", AppContext.BaseDirectory);
            start.Environment.TryAdd("LARP_PERF_OVERLAY", "off");
            start.Environment.TryAdd("LARP_LOG", "info");
            var nvidia = Path.Combine(RuntimeDirectory, "nvidia-sdk", "Streamline", "bin", "x64");
            if (File.Exists(Path.Combine(nvidia, "nvngx_dlss.dll")))
                start.Environment.TryAdd("LARP_DLSS_PATH", nvidia);
            if (File.Exists(Path.Combine(nvidia, "sl.interposer.dll")))
                start.Environment.TryAdd("LARP_STREAMLINE_DIR", nvidia);
        }
        else
        {
            foreach (var argument in new[] { "play", package.Executable, "--embedded" })
                start.ArgumentList.Add(argument);
            if (console == "series-s")
                start.ArgumentList.Add("--series-s");
            if (preload)
                start.ArgumentList.Add("--preload");
            start.Environment["VICTORY_HOME"] = RuntimeDirectory;
            start.Environment["VICTORY_GAME_DIR"] = package.Directory;
            start.Environment["VICTORY_UCE_PARENT"] = parent;
            start.Environment["VICTORY_CACHE_DIR"] = Path.Combine(RuntimeDirectory, "cache-nvidia-63b");
            start.Environment["VICTORY_DATA_DIR"] = Path.Combine(RuntimeDirectory, "data");
            start.Environment.TryAdd("VICTORY_LOG", "info,victory_gpu::pipeline=warn,victory_gpu::shadow=warn");
        }

        process = new Process { StartInfo = start };
        process.OutputDataReceived += WriteLog;
        process.ErrorDataReceived += WriteLog;
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Componenta Xbox Series nu a pornit.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch
        {
            process.Dispose();
            log.Dispose();
            throw;
        }
    }

    internal (GameInput Game, string[] Arguments) RestartGame(GameInput current)
    {
        if (!Enhanced || !File.Exists(relaunchPath))
            return (current, []);
        try
        {
            if (new FileInfo(relaunchPath).Length > 128 * 1024)
                return (current, []);
            var args = File.ReadAllText(relaunchPath).Split('\0');
            if (args is not ["run", var executable, ..] || !Path.IsPathFullyQualified(executable))
                return (current, []);
            var existing = XboxSeriesTitle.FindPackage(current.Path);
            var next = XboxSeriesTitle.FindPackage(executable);
            if (next is null || existing is null || !StringComparer.OrdinalIgnoreCase.Equals(existing.Value.Directory, next.Value.Directory))
                return (current, []);
            var separator = Array.IndexOf(args, "--", 2);
            return (next.Value.Executable.Equals(existing.Value.Executable, StringComparison.OrdinalIgnoreCase)
                ? current : Launch.Inspect(next.Value.Executable), separator < 0 ? [] : args[(separator + 1)..]);
        }
        finally
        {
            File.Delete(relaunchPath);
        }
    }

    private void WriteLog(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is not null)
            lock (logLock)
                log?.WriteLine(e.Data);
    }

    internal bool Fit(Size size, PictureMode mode)
    {
        if (child == 0 || !IsWindow(child))
        {
            child = FindChild();
            lastDestination = Rectangle.Empty;
        }
        if (child == 0)
            return false;
        var destination = PictureLayout.Fit(size, 16d / 9, mode);
        if (!destination.IsEmpty && destination != lastDestination &&
            SetWindowPos(child, 0, destination.X, destination.Y, destination.Width, destination.Height,
                0x4000 | 0x0010 | 0x0004))
            lastDestination = destination;
        return true;
    }

    private nint FindChild()
    {
        var owner = (uint)process.Id;
        nint found = 0;
        EnumChildWindows(canvas, (window, _) =>
        {
            GetWindowThreadProcessId(window, out var pid);
            if (pid != owner)
                return true;
            found = window;
            return false;
        }, 0);
        return found;
    }

    public void Dispose()
    {
        try
        {
            if (!process.HasExited)
            {
                var window = FindChild();
                if (window != 0)
                    PostMessage(window, 0x0112, 0xF060, 0); // WM_SYSCOMMAND / SC_CLOSE
                if (!process.WaitForExit(1800))
                    process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException) { }
        finally
        {
            process.Dispose();
            lock (logLock)
            {
                log?.Dispose();
                log = null;
            }
        }
    }

    private delegate bool WindowCallback(nint window, nint argument);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, WindowCallback callback, nint argument);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);
}
