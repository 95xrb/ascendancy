using System.Text.Json;

namespace Uce;

internal sealed class LibraryPreferences
{
    public List<string> Folders { get; init; } = [];
    public List<string> Games { get; init; } = [];
    public List<string> Favorites { get; init; } = [];
    public List<string> HiddenGames { get; init; } = [];
    public bool FavoritesOnly { get; set; }
    public bool ShowCoverTitles { get; set; } = true;
    public bool Grid { get; set; } = true;
    public int CoverWidth { get; set; } = 156;
    public bool Sound { get; set; } = true;
    public PictureMode Picture { get; set; } = PictureMode.Wide;
    public PictureMode XboxPicture { get; set; } = PictureMode.Fill;
    public bool XboxEnhancedRenderer { get; set; } = true;
    public string? XboxEnhancedDirectory { get; set; }
    public string? Controller { get; set; }
    public Dictionary<string, GameDetails> Details { get; init; } = new();
}

internal sealed record GameDetails(string? Title, string? Region, string? Engine);

internal sealed record LibraryGame(GameInput Input, GameDetails? Details = null)
{
    internal string Path => Input.Path;
    internal string Title { get; } = Details?.Title ?? ReadTitle(Input.Path);
    internal string? Engine => Launch.NormalizeEngineId(Details?.Engine) ??
        (Input.Engines.Contains(XboxSeriesProfiles.X) ? XboxSeriesProfiles.X :
            Input.Engines.Count == 1 ? Input.Engines[0] : null);
    internal string Platform => Launch.Engines.FirstOrDefault(engine => engine.Id == Engine)?.Platform ??
        "Platformă de confirmat";
    internal string Region { get; } = Details?.Region ?? ReadRegion(Input.Path);

    internal string FileTitle => Directory.Exists(Path) ? System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path))
        : System.IO.Path.GetFileNameWithoutExtension(Path);

    internal IEnumerable<string> SidecarCovers()
    {
        var stem = Directory.Exists(Path) ? System.IO.Path.Combine(Path, "cover") :
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, System.IO.Path.GetFileNameWithoutExtension(Path));
        return new[] { ".jpg", ".png", ".jpeg", ".webp" }.Select(extension => stem + extension)
            .Where(File.Exists);
    }

    private static string ReadTitle(string path)
    {
        var name = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path));
        if (!Directory.Exists(path))
            name = name.Equals("EBOOT.PBP", StringComparison.OrdinalIgnoreCase)
                ? System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path))!
                : System.IO.Path.GetFileNameWithoutExtension(name);
        var metadata = name.IndexOf(" (", StringComparison.Ordinal);
        if (metadata > 0)
            name = name[..metadata];
        var article = name.IndexOf(", The", StringComparison.OrdinalIgnoreCase);
        if (article > 0 && (article + 5 == name.Length || name.AsSpan(article + 5).StartsWith(" - ")))
            name = "The " + name[..article] + name[(article + 5)..];
        return name;
    }

    private static string ReadRegion(string path)
    {
        var name = System.IO.Path.GetFileName(path);
        if (name.Contains("(Europe", StringComparison.OrdinalIgnoreCase) || name.Contains("(PAL", StringComparison.OrdinalIgnoreCase))
            return "Europa";
        if (name.Contains("(USA", StringComparison.OrdinalIgnoreCase) || name.Contains("(North America", StringComparison.OrdinalIgnoreCase))
            return "America de Nord";
        if (name.Contains("(Japan", StringComparison.OrdinalIgnoreCase))
            return "Japonia";
        if (name.Contains("(World", StringComparison.OrdinalIgnoreCase))
            return "Globală";
        return "Necunoscută";
    }
}

internal sealed class GameLibrary
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".nes", ".iso", ".xiso", ".cso", ".chd", ".cue", ".ccd", ".pbp", ".xex", ".xbe",
        ".nds", ".gcm", ".gcz", ".rvz", ".wbfs", ".z64", ".n64", ".v64",
        ".wua", ".wud", ".wux", ".xci", ".nsp", ".cci", ".cxi", ".3dsx"
    };
    private readonly string path;
    internal LibraryPreferences Preferences { get; }
    internal CoverLibrary Covers { get; }

    internal GameLibrary()
    {
        path = Environment.GetEnvironmentVariable("UCE_LIBRARY_PATH") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AscendancyConsoleEngine", "library.json");
        Covers = new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "covers"));
        if (File.Exists(path))
        {
            try
            {
                Preferences = JsonSerializer.Deserialize<LibraryPreferences>(File.ReadAllText(path)) ?? new();
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                Preferences = new();
                return;
            }
        }
        Preferences = new();
    }

    private static string Key(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();

    internal LibraryGame Describe(GameInput input) => new(input, Preferences.Details.GetValueOrDefault(Key(input.Path)));

    internal void SetDetails(GameInput input, GameDetails details)
    {
        var key = Key(input.Path);
        var old = Preferences.Details.GetValueOrDefault(key);
        if (details is { Title: null, Region: null, Engine: null })
            Preferences.Details.Remove(key);
        else
            Preferences.Details[key] = details;
        try { Save(); }
        catch
        {
            if (old is null)
                Preferences.Details.Remove(key);
            else
                Preferences.Details[key] = old;
            throw;
        }
    }

    internal void Save()
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(Preferences, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    internal async Task<List<LibraryGame>> ScanAsync(CancellationToken token)
    {
        var folders = Preferences.Folders.ToArray();
        var files = Preferences.Games.ToArray();
        var games = await Task.Run(() => Scan(folders, files, token), token);
        return games.Select(game => Describe(game.Input)).ToList();
    }

    private static List<LibraryGame> Scan(string[] folders, string[] files, CancellationToken token)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var games = new List<LibraryGame>();
        foreach (var file in files)
            Probe(file);
        var pending = new Stack<string>(folders.Where(Directory.Exists).Select(Path.GetFullPath));
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };
        while (pending.TryPop(out var folder))
        {
            token.ThrowIfCancellationRequested();
            if (!visited.Add(Path.TrimEndingDirectorySeparator(folder)))
                continue;
            if (File.Exists(Path.Combine(folder, "MicrosoftGame.config")) ||
                Directory.Exists(Path.Combine(folder, "PS3_GAME")) ||
                Directory.Exists(Path.Combine(folder, "sce_sys")))
            {
                Probe(folder);
                continue;
            }
            try
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*", options))
                    if (Extensions.Contains(Path.GetExtension(file)))
                        Probe(file);
                foreach (var child in Directory.EnumerateDirectories(folder, "*", options))
                    pending.Push(child);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A removable drive may disappear during a scan.
            }
        }
        return games;

        void Probe(string path)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var info = Launch.Inspect(path);
                if (info.Engines.Count > 0 && seen.Add(info.Path))
                    games.Add(new(info));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Skip unreadable and unavailable entries.
            }
        }
    }
}
