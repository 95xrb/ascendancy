using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var installation = AppContext.BaseDirectory;
        var executable = Path.GetFileName(Environment.ProcessPath);
        var console = executable != null && !executable.Equals("ACE.exe", StringComparison.OrdinalIgnoreCase);
        try
        {
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(installation.ToUpperInvariant())))[..16];
            var view = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACE",
                id, "emulator");
            var wantsSource = args is ["--ace-source"] or ["--ace-source-path"];
            var prepareOnly = args is ["--ace-prepare"];
            var layout = JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(Path.Combine(installation, "ACE.Layout.json")))
                ?? throw new InvalidDataException("Lipsește inventarul de fișiere ACE.");

            using (var guard = new Mutex(false, $"Local\\AceFileLayout-{id}"))
            {
                try { guard.WaitOne(); }
                catch (AbandonedMutexException) { }
                try
                {
                    foreach (var (original, renamed) in layout)
                    {
                        if (!wantsSource && original.StartsWith("sursa/", StringComparison.OrdinalIgnoreCase))
                            continue;
                        var source = Within(installation, renamed);
                        if (renamed.StartsWith("ACE.Documentatie/", StringComparison.OrdinalIgnoreCase) && !File.Exists(source))
                            continue;
                        PublishFile(source, Within(view, original));
                    }
                }
                finally { guard.ReleaseMutex(); }
            }

            if (prepareOnly)
                return 0;
            if (wantsSource)
            {
                var source = Path.Combine(view, "sursa");
                if (args[0] == "--ace-source-path")
                    Console.WriteLine(source);
                else
                    Process.Start(new ProcessStartInfo(source) { UseShellExecute = true })?.Dispose();
                return 0;
            }

            var target = executable!.ToLowerInvariant() switch
            {
                "ace-cli.exe" => "ace-cli.exe",
                "ace.datalog.exe" => "Ace.DataLog.exe",
                _ => "ace.exe",
            };
            var start = new ProcessStartInfo(Path.Combine(view, target))
            {
                WorkingDirectory = Environment.CurrentDirectory,
                UseShellExecute = false,
            };
            foreach (var arg in args)
                start.ArgumentList.Add(arg);
            using var child = Process.Start(start) ?? throw new InvalidOperationException("ACE nu a pornit.");
            if (!console)
                return 0;
            child.WaitForExit();
            return child.ExitCode;
        }
        catch (Exception error)
        {
            if (console)
                Console.Error.WriteLine(error.Message);
            else
                MessageBox.Show(error.Message, "ACE", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static string Within(string root, string relative)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(prefix, relative));
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Cale invalidă în inventarul ACE: {relative}");
        return path;
    }

    private static void PublishFile(string source, string destination)
    {
        var from = new FileInfo(source);
        if (!from.Exists)
            throw new FileNotFoundException("Lipsește un fișier din distribuția ACE.", source);
        var to = new FileInfo(destination);
        if (to.Exists && to.Length == from.Length && to.LastWriteTimeUtc == from.LastWriteTimeUtc)
            return;
        Directory.CreateDirectory(to.DirectoryName!);
        var temporary = Path.Combine(to.DirectoryName!, $"{Guid.NewGuid():N}.ace-tmp");
        try
        {
            if (!CreateHardLinkW(temporary, source, IntPtr.Zero))
            {
                File.Copy(source, temporary);
                File.SetLastWriteTimeUtc(temporary, from.LastWriteTimeUtc);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string newName, string existingName, IntPtr security);
}
