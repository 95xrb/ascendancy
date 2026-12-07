using System.Diagnostics;
using System.Globalization;

internal sealed class RendererLog(DateTime gameStartUtc, string destination, StreamWriter report) : IDisposable
{
    private readonly byte[] buffer = new byte[128 * 1024];
    private string? sourcePath;
    private FileStream? source;
    private FileStream? output;
    private bool readWarning;
    private bool writerClosed;

    internal string Status => output is null
        ? "Jurnal renderer: nu am găsit un fișier care să corespundă orei de pornire."
        : $"Jurnal renderer: {output.Position} octeți copiați." +
          (writerClosed ? "" : " Am preluat liniile disponibile înainte de închiderea colectorului.");

    internal void CopyAvailable(long maxBytes = 2 * 1024 * 1024)
    {
        if (source is null)
        {
            try
            {
                var match = FindLog();
                if (match is null)
                    return;
                source = File.Open(match, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                sourcePath = match;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                ReportReadWarning(e);
                return;
            }
            output = File.Open(Path.Combine(destination, "renderer.log"), FileMode.CreateNew,
                FileAccess.Write, FileShare.Read);
            report.WriteLine($"Jurnal sursă: {Path.GetFileName(sourcePath)}");
        }

        while (maxBytes > 0)
        {
            int count;
            try
            {
                count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, maxBytes));
            }
            catch (IOException e)
            {
                ReportReadWarning(e);
                break;
            }
            if (count == 0)
                break;
            output!.Write(buffer.AsSpan(0, count));
            maxBytes -= count;
        }
        output!.Flush();
    }

    internal async Task FinishAsync(CancellationToken signal)
    {
        var wait = Stopwatch.StartNew();
        do
        {
            signal.ThrowIfCancellationRequested();
            if (sourcePath is not null && CanOpenWithoutWriter(sourcePath))
            {
                writerClosed = true;
                break;
            }
            CopyAvailable();
            await Task.Delay(TimeSpan.FromMilliseconds(125), signal);
        }
        while (wait.Elapsed < TimeSpan.FromSeconds(2));
        CopyAvailable(long.MaxValue);
    }

    private string? FindLog()
    {
        var home = Environment.GetEnvironmentVariable("UCE_XBOX_HOME") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AscendancyConsoleEngine", "XboxSeries");
        var directory = Path.Combine(home, "logs");
        if (!Directory.Exists(directory))
            return null;

        const string prefix = "session-";
        const string stampFormat = "yyyyMMdd-HHmmssfff";
        var bestDistance = TimeSpan.MaxValue;
        string? match = null;
        foreach (var path in Directory.EnumerateFiles(directory, "session-*.log"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (name.Length <= prefix.Length + stampFormat.Length ||
                !DateTime.TryParseExact(name.AsSpan(prefix.Length, stampFormat.Length), stampFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var logStart))
                continue;
            // ACE creates the file just before it starts this renderer.
            var offset = logStart - gameStartUtc;
            if (offset >= TimeSpan.FromSeconds(-15) && offset <= TimeSpan.FromSeconds(1) &&
                offset.Duration() < bestDistance)
            {
                match = path;
                bestDistance = offset.Duration();
            }
        }
        return match;
    }

    private void ReportReadWarning(Exception e)
    {
        if (readWarning)
            return;
        report.WriteLine($"Citire jurnal renderer: {e.Message}");
        readWarning = true;
    }

    private static bool CanOpenWithoutWriter(string path)
    {
        try
        {
            using var probe = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        output?.Dispose();
        source?.Dispose();
    }
}
