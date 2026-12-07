using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

const double MiB = 1024d * 1024;
Console.OutputEncoding = System.Text.Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

using var singleInstance = new Mutex(false, @"Local\UCE.DataLog", out var first);
if (!first)
{
    Console.Error.WriteLine("ACE DataLog rulează deja.");
    return 1;
}

using var cancel = new CancellationTokenSource();
var signal = cancel.Token;
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

try
{
    Console.WriteLine("ACE DataLog · Aștept un joc Xbox Series. Ctrl+C oprește colectorul.");
    var (gameProcess, gameStartUtc) = await WaitForGameAsync(signal);
    using var game = gameProcess;
    var gameExit = game.WaitForExitAsync(signal);
    var capturedAt = DateTime.UtcNow;
    var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Data Logs",
        $"{capturedAt.ToLocalTime():yyyyMMdd-HHmmss}-{game.Id}")).FullName;
    using var report = new StreamWriter(Path.Combine(folder, "sesiune.log")) { AutoFlush = true };
    using var hardware = new StreamWriter(Path.Combine(folder, "hardware.csv")) { AutoFlush = true };
    using var renderer = new RendererLog(gameStartUtc, folder, report);
    using var gpu = gameExit.IsCompleted ? null : NvidiaGpu.TryOpen();

    Console.WriteLine($"Colectez pentru PID {game.Id} în {folder}");
    report.WriteLine($"ACE DataLog · Xbox Series · PID {game.Id}");
    report.WriteLine($"Pornire joc (UTC): {gameStartUtc:O}");
    report.WriteLine($"Pornire colectare (UTC): {capturedAt:O}");
    report.WriteLine($"Sistem: {Environment.OSVersion.VersionString}, {Environment.ProcessorCount} procesoare logice");
    report.WriteLine(gpu is null
        ? "Date NVIDIA indisponibile. Jurnalul rendererului poate include timpi GPU și VRAM."
        : $"GPU NVIDIA 0 (total pe placă): {gpu.Name}");
    report.WriteLine("hardware.csv: CPU normalizat la totalul procesoarelor logice. RAM și memorie privată ale rendererului.");
    report.WriteLine("renderer.log: jurnalul de randare din această sesiune, cu FPS și erori.");
    hardware.WriteLine("utc,process_cpu_pct,process_ram_mib,process_private_mib,nvidia_gpu_pct,nvidia_gpu_temp_c,nvidia_vram_used_mib,nvidia_vram_total_mib");

    var clock = Stopwatch.StartNew();
    TimeSpan previousCpu = default, previousSample = default;
    var samples = 0;
    long peakRam = 0;
    try
    {
        while (!gameExit.IsCompleted)
        {
            signal.ThrowIfCancellationRequested();
            try
            {
                game.Refresh();
                var now = clock.Elapsed;
                var cpu = game.TotalProcessorTime;
                var ram = game.WorkingSet64;
                var privateMemory = game.PrivateMemorySize64;
                if (gameExit.IsCompleted)
                    break;
                var cpuPercent = samples == 0 ? "" : Math.Clamp(
                    (cpu - previousCpu).TotalSeconds / (now - previousSample).TotalSeconds
                    * 100 / Environment.ProcessorCount, 0, 100).ToString("F1");
                var gpuSample = gpu?.Read() ?? default;
                hardware.WriteLine($"{DateTime.UtcNow:O},{cpuPercent},{ram / MiB:F1},{privateMemory / MiB:F1}," +
                    $"{gpuSample.Usage},{gpuSample.Temperature},{gpuSample.MemoryUsed / MiB:F1},{gpuSample.MemoryTotal / MiB:F1}");
                (previousCpu, previousSample) = (cpu, now);
                peakRam = Math.Max(peakRam, ram);
                samples++;
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                if (gameExit.IsCompleted || game.HasExited)
                    break;
                report.WriteLine($"{DateTime.UtcNow:O} Eroare la citirea procesului: {e.Message}");
            }

            renderer.CopyAvailable();
            await Task.WhenAny(gameExit, Task.Delay(TimeSpan.FromSeconds(1), signal));
        }

        await gameExit;
        var exit = game.ExitTime.ToUniversalTime();
        var code = game.ExitCode;
        report.WriteLine($"Sfârșit joc (UTC): {exit:O}");
        report.WriteLine($"Cod de ieșire: {code} (0x{unchecked((uint)code):X8})");
        await renderer.FinishAsync(signal);
    }
    catch (OperationCanceledException) when (signal.IsCancellationRequested)
    {
        report.WriteLine($"Colectare oprită manual (UTC): {DateTime.UtcNow:O}");
    }
    finally
    {
        report.WriteLine(renderer.Status);
        report.WriteLine($"Măsurători: {samples}. RAM maxim observat: {peakRam / MiB:F1} MiB.");
    }
    Console.WriteLine($"Jurnal salvat în {folder}");
    return 0;
}
catch (OperationCanceledException) when (signal.IsCancellationRequested)
{
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
{
    Console.Error.WriteLine($"ACE DataLog: {e.Message}");
    return 2;
}

static async Task<(Process Game, DateTime StartUtc)> WaitForGameAsync(CancellationToken signal)
{
    while (true)
    {
        signal.ThrowIfCancellationRequested();
        Process? latest = null;
        var since = DateTime.MinValue;
        foreach (var candidate in Process.GetProcessesByName("Ace.XboxSeries.Enhanced")
            .Concat(Process.GetProcessesByName("Ace.XboxSeries"))
            .Concat(Process.GetProcessesByName("Uce.XboxSeries")))
        {
            try
            {
                var start = candidate.StartTime.ToUniversalTime();
                if (start > since && !candidate.HasExited)
                {
                    // Keep the handle so a fast exit still has an exit code.
                    _ = candidate.SafeHandle;
                    latest?.Dispose();
                    latest = candidate;
                    since = start;
                }
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception)
            {
                // A renderer can exit while Windows enumerates the processes.
            }
            finally
            {
                if (latest != candidate)
                    candidate.Dispose();
            }
        }
        if (latest is not null)
            return (latest, since);
        await Task.Delay(TimeSpan.FromMilliseconds(300), signal);
    }
}
