using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Uce;

internal sealed class XboxSeriesSession : IDisposable
{
    private static string ComponentPath => Path.Combine(AppContext.BaseDirectory, "components", "xbox-series", "Ace.XboxSeries.exe");
    internal static string DefaultEnhancedDirectory => Path.Combine(AppContext.BaseDirectory, "components", "xbox-series", "enhanced");
    internal const string EnhancedExecutable = "Ace.XboxSeries.Enhanced.exe";
    private const string LarpCityFolder = "larpcity-1.2.4";
    private static string LarpCityDirectory => Path.Combine(AppContext.BaseDirectory, "components", "xbox-series", LarpCityFolder);
    private static string LarpCityPath => Path.Combine(LarpCityDirectory, "ACE.exe");
    private static string RuntimeDirectory => Environment.GetEnvironmentVariable("UCE_XBOX_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UCE", "XboxSeries");
    internal static string LogDirectory => Path.Combine(RuntimeDirectory, "logs");
    internal const int Restart = 75;
    internal const int RestartWithPreload = 76;
    internal const int UnsupportedBuild = 77;
    private readonly Process process;
    private readonly LarpCityJob? larpCityJob;
    private readonly nint canvas;
    private readonly string relaunchPath;
    private readonly object logLock = new();
    private StreamWriter? log;
    private nint child;
    private Rectangle lastDestination;

    internal static string? FindEnhanced(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return null;
        var executable = Path.Combine(directory, EnhancedExecutable);
        return File.Exists(executable) ? executable : null;
    }

    private static string? BundledEnhanced => Directory.Exists(Path.Combine(DefaultEnhancedDirectory, "shader-replace"))
        ? FindEnhanced(DefaultEnhancedDirectory) : null;
    private static bool LarpCityReady => File.Exists(LarpCityPath) &&
        Directory.Exists(Path.Combine(LarpCityDirectory, "shader-replace", "heap-2097152"));
    internal static bool StandardReady => File.Exists(ComponentPath);
    internal static bool EnhancedReady(string? directory) => LarpCityReady || GetEnhanced(directory) is not null;
    private static string? GetEnhanced(string? directory) => FindEnhanced(directory) ?? BundledEnhanced;
    internal static bool UsesLarpCity(string executable, bool preferEnhanced, string? directory) =>
        (preferEnhanced || !StandardReady) && LarpCityReady && FindEnhanced(directory) is null &&
        Path.GetFileName(executable).Equals("game_scarlett_master.exe", StringComparison.OrdinalIgnoreCase);
    internal static bool ComponentReady(string? directory) => EnhancedReady(directory) || StandardReady;
    internal bool Enhanced { get; }
    internal bool Standalone { get; }
    internal string RendererName => Standalone ? "ACE Player v1.2.4" : Enhanced ? "Enhanced" : "Standard";
    internal bool HasExited => process.HasExited && larpCityJob?.HasActiveProcesses != true;
    internal int ReportExit()
    {
        // With the process gone, wait for the redirected output to finish draining.
        process.WaitForExit();
        var code = process.ExitCode;
        lock (logLock)
            log?.WriteLine($"ACE: renderer exit {code} (0x{unchecked((uint)code):X8})");
        return code;
    }
    internal XboxSeriesSession((string Directory, string Executable) package, nint canvas, string profile,
        bool preload, bool preferEnhanced, string? enhancedDirectory,
        string[]? titleArguments = null)
    {
        this.canvas = canvas;
        var logs = Directory.CreateDirectory(LogDirectory);
        var logPath = Path.Combine(logs.FullName, $"session-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.log");
        log = new StreamWriter(logPath);
        relaunchPath = Path.ChangeExtension(logPath, ".restart");
        var console = XboxSeriesProfiles.ConsoleName(profile);
        Standalone = UsesLarpCity(package.Executable, preferEnhanced, enhancedDirectory);
        var enhancedPath = GetEnhanced(enhancedDirectory);
        Enhanced = Standalone || (preferEnhanced || !StandardReady) && enhancedPath is not null;
        var executable = Standalone ? LarpCityPath : Enhanced ? enhancedPath! : ComponentPath;
        log.WriteLine($"ACE {console}, renderer {RendererName} | {DateTime.UtcNow:O} | {executable}");
        log.Flush();
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var sharedBcpackTables = Path.Combine(Path.GetDirectoryName(ComponentPath)!, "bcpack-tables.bin");
        if (Enhanced && !Standalone && !File.Exists(Path.Combine(start.WorkingDirectory, "bcpack-tables.bin")) &&
            File.Exists(sharedBcpackTables))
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
            if (Standalone)
            {
                // Use the release's renderer and SDK settings instead of inheriting old tweaks.
                foreach (var key in start.Environment.Keys.Where(key =>
                    key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("VKD3D_", StringComparison.OrdinalIgnoreCase)).ToArray())
                    start.Environment.Remove(key);
                start.Environment["LARP_DLSS_PATH"] = Path.Combine(LarpCityDirectory, "dlss");
                start.Environment["LARP_FSR_PATH"] = Path.Combine(LarpCityDirectory, "fsr");
                start.Environment["LARP_FRAME_RATE"] = "60";
                start.Environment["LARP_DS_TRIGGERS"] = "1";
                start.Environment["LARP_PROMPTS"] = "auto";
            }
            else
            {
                start.Environment["ACE_XBOX_PARENT"] = parent;
                start.Environment["ACE_XBOX_RELAUNCH"] = relaunchPath;
                start.Environment.TryAdd("LARP_PERF_OVERLAY", "mini");
                var nvidia = Path.Combine(RuntimeDirectory, "nvidia-sdk", "Streamline", "bin", "x64");
                if (File.Exists(Path.Combine(nvidia, "nvngx_dlss.dll")))
                    start.Environment.TryAdd("LARP_DLSS_PATH", nvidia);
                if (File.Exists(Path.Combine(nvidia, "sl.interposer.dll")))
                    start.Environment.TryAdd("LARP_STREAMLINE_DIR", nvidia);
            }
            start.Environment["LARP_GAME_DIR"] = package.Directory;
            start.Environment["LARP_CACHE_DIR"] = Path.Combine(RuntimeDirectory,
                Standalone ? "cache-" + LarpCityFolder : "cache-enhanced");
            start.Environment["LARP_DATA_DIR"] = Path.Combine(RuntimeDirectory, "data");
            start.Environment.TryAdd("LARP_SDL_PATH", AppContext.BaseDirectory);
            start.Environment.TryAdd("LARP_LOG", "info");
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
        var started = false;
        try
        {
            if (Standalone)
                larpCityJob = new LarpCityJob();
            started = process.Start();
            if (!started)
                throw new InvalidOperationException("Componenta Xbox Series nu a pornit.");
            larpCityJob?.Assign(process);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch
        {
            try
            {
                if (started && !process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
            finally
            {
                larpCityJob?.Dispose();
                process.Dispose();
                lock (logLock)
                {
                    log?.Dispose();
                    log = null;
                }
            }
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
        if (Standalone)
            return FindLarpCityWindow() != 0;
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

    internal void ActivateWindow()
    {
        var window = FindLarpCityWindow();
        if (window == 0)
            return;
        if (IsIconic(window))
            ShowWindowAsync(window, 9); // SW_RESTORE
        SetForegroundWindow(window);
    }

    private nint FindLarpCityWindow()
    {
        if (child != 0 && IsWindowVisible(child))
            return child;
        nint found = 0;
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindow(window, 4) != 0) // GW_OWNER
                return true;
            GetWindowThreadProcessId(window, out var pid);
            if (larpCityJob?.Contains(pid) != true)
                return true;
            found = window;
            return false;
        }, 0);
        return child = found;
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
            if (Standalone && larpCityJob is { } job)
            {
                var window = FindLarpCityWindow();
                if (window != 0)
                    PostMessage(window, 0x0010, 0, 0); // WM_CLOSE
                if (job.HasActiveProcesses && !SpinWait.SpinUntil(() => !job.HasActiveProcesses, 1800))
                    job.Terminate();
            }
            else if (!process.HasExited)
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
            larpCityJob?.Dispose();
            process.Dispose();
            lock (logLock)
            {
                log?.Dispose();
                log = null;
            }
        }
    }

    private delegate bool WindowCallback(nint window, nint argument);

    // LarpCity can restart itself while the game is open. Its replacement
    // inherits the job, so ACE continues to monitor and close that session.
    private sealed class LarpCityJob : IDisposable
    {
        private readonly SafeFileHandle handle = CreateJobObject(0, 0);

        internal LarpCityJob()
        {
            if (handle.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            var limits = new JobExtendedLimits { Basic = new JobBasicLimits { Flags = 0x2000 } }; // KILL_ON_JOB_CLOSE
            if (!SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf<JobExtendedLimits>()))
            {
                var error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error);
            }
        }

        internal void Assign(Process process)
        {
            if (!AssignProcessToJobObject(handle, process.SafeHandle))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        internal bool HasActiveProcesses
        {
            get
            {
                if (!QueryInformationJobObject(handle, 1, out var accounting,
                    (uint)Marshal.SizeOf<JobAccounting>(), 0))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return accounting.ActiveProcesses != 0;
            }
        }

        internal bool Contains(uint pid)
        {
            using var process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            return !process.IsInvalid && IsProcessInJob(process, handle, out var found) && found;
        }

        internal void Terminate() => TerminateJobObject(handle, 1);
        public void Dispose() => handle.Dispose();

        [StructLayout(LayoutKind.Sequential)]
        private struct JobAccounting
        {
            internal long TotalUserTime, TotalKernelTime, ThisPeriodUserTime, ThisPeriodKernelTime;
            internal uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobBasicLimits
        {
            internal long ProcessTimeLimit, JobTimeLimit;
            internal uint Flags;
            internal nuint MinimumWorkingSet, MaximumWorkingSet;
            internal uint ActiveProcessLimit;
            internal nuint Affinity;
            internal uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobExtendedLimits
        {
            internal JobBasicLimits Basic;
            internal ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
            internal nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeFileHandle job, int informationClass,
            ref JobExtendedLimits information, uint length);

        [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
        private static extern SafeFileHandle CreateJobObject(nint attributes, nint name);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(SafeFileHandle job, int informationClass,
            out JobAccounting information, uint length, nint returnedLength);
        [DllImport("kernel32.dll")]
        private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")]
        private static extern bool IsProcessInJob(SafeProcessHandle process, SafeFileHandle job, out bool result);
        [DllImport("kernel32.dll")]
        private static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, nint argument);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);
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
