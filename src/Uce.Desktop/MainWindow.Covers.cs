using System.Diagnostics;

namespace Uce;

internal sealed partial class MainWindow
{
    private readonly Button setCover = MakeButton("Setează coperta…");
    private readonly ToolStripMenuItem setCoverMenu = new("Setează coperta…");
    private readonly ToolStripMenuItem urlCoverMenu = new("Copertă din URL…");
    private readonly ToolStripMenuItem removeCoverMenu = new("Elimină coperta adăugată");

    private ToolStripMenuItem CreateCoverMenu()
    {
        setCover.Click += (_, _) => ChooseCover();
        setCoverMenu.Click += (_, _) => ChooseCover();
        urlCoverMenu.Click += (_, _) => ShowDownloadCovers(SelectedLibraryGame());
        removeCoverMenu.Click += (_, _) => RemoveCover();
        var menu = new ToolStripMenuItem("&Coperți");
        menu.DropDownItems.AddRange([
            setCoverMenu, urlCoverMenu, removeCoverMenu, new ToolStripSeparator(),
            MenuItem("Importă din dosar…", ImportCoverFolder),
            MenuItem("Descarcă coperțile lipsă…", () => ShowDownloadCovers(null)),
            MenuItem("Reîncarcă imaginile", () => RefreshCovers("Coperți reîncărcate.")),
            MenuItem("Deschide dosarul de coperți", () => OpenFolder(library.Covers.DirectoryPath))
        ]);
        return menu;
    }

    private ContextMenuStrip CreateGameContextMenu()
    {
        var menu = new ContextMenuStrip { Renderer = new AceTheme.MenuRenderer() };
        var start = MenuItem("Pornește jocul", RunSelected);
        var properties = MenuItem("Editează jocul…", ShowGameDetailsEditor);
        var remove = MenuItem("Elimină coperta adăugată", RemoveCover);
        var favorite = MenuItem("Adaugă la favorite", ToggleFavorite);
        menu.Items.AddRange([
            start, properties, MenuItem("Deschide dosarul jocului", OpenSelectedGameFolder),
            new ToolStripSeparator(),
            MenuItem("Setează coperta…", ChooseCover),
            MenuItem("Copertă din URL…", () => ShowDownloadCovers(SelectedLibraryGame())), remove,
            new ToolStripSeparator(), favorite, MenuItem("Ascunde din bibliotecă", HideSelectedGame)
        ]);
        menu.Opening += (_, e) =>
        {
            var item = SelectedLibraryGame();
            e.Cancel = item is null;
            if (item is null)
                return;
            start.Enabled = run.Enabled;
            remove.Enabled = library.Covers.HasManaged(item);
            favorite.Text = library.Preferences.Favorites.Contains(item.Path, StringComparer.OrdinalIgnoreCase)
                ? "Scoate din favorite" : "Adaugă la favorite";
        };
        Disposed += (_, _) => menu.Dispose();
        return menu;
    }

    private LibraryGame? SelectedLibraryGame() => game is null ? null : library.Describe(game);

    private void UpdateCoverControls()
    {
        var item = SelectedLibraryGame();
        var selected = item is not null;
        setCover.Enabled = setCoverMenu.Enabled = urlCoverMenu.Enabled = selected;
        removeCoverMenu.Enabled = item is not null && library.Covers.HasManaged(item);
        var title = removeCoverMenu.Enabled ? "Schimbă coperta…" : "Setează coperta…";
        setCoverMenu.Text = title;
        setCover.Text = title;
    }

    private void ChooseCover() => Try(() =>
    {
        if (SelectedLibraryGame() is not { } item)
            return;
        using var picker = new OpenFileDialog
        {
            Title = "Alege coperta pentru " + item.Title,
            Filter = "Coperți JPEG, PNG și WebP|*.jpg;*.jpeg;*.png;*.webp",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
            AssignCover(item, picker.FileName);
    });

    private void AssignCover(LibraryGame item, string imagePath)
    {
        library.Covers.SetFromFile(item, imagePath);
        RefreshCovers("Copertă salvată pentru " + item.Title + ".");
    }

    private void RemoveCover() => Try(() =>
    {
        if (SelectedLibraryGame() is { } item && library.Covers.HasManaged(item))
        {
            library.Covers.Remove(item);
            RefreshCovers("Coperta adăugată a fost eliminată.");
        }
    });

    private void RefreshCovers(string message)
    {
        libraryView.RefreshCovers();
        UpdateCoverControls();
        status.Text = message;
    }

    private void ImportCoverFolder() => Try(() =>
    {
        using var picker = new FolderBrowserDialog
        {
            Description = "Alege dosarul cu imagini de copertă",
            UseDescriptionForTitle = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
            _ = ImportCoversAsync(picker.SelectedPath);
    });

    private async Task ImportCoversAsync(string directory)
    {
        var missing = libraryGames.Where(item => !library.Covers.HasManaged(item)).ToArray();
        status.Text = "Se importă coperțile…";
        var imported = await Task.Run(() =>
        {
            var count = 0;
            foreach (var item in missing)
            {
                try
                {
                    foreach (var path in CoverLibrary.MatchingCovers(item, directory))
                    {
                        if (library.Covers.HasManaged(item))
                            break;
                        try
                        {
                            if (library.Covers.SetFromFile(item, path, overwrite: false))
                                count++;
                            break;
                        }
                        catch (Exception error) when (CoverError(error)) { }
                    }
                }
                catch (Exception error) when (CoverError(error)) { }
            }
            return count;
        });
        if (!IsDisposed)
            RefreshCovers(imported == 0 ? "Nicio copertă potrivită în dosarul ales." : $"Coperți importate: {imported}.");
    }

    private void ShowDownloadCovers(LibraryGame? selected)
    {
        var all = selected is null;
        var candidates = selected is not null ? [selected] : libraryGames.ToArray();
        using var dialog = CreateDialog(all ? "Descarcă coperțile lipsă" : "Copertă din URL", new Size(630, all ? 260 : 194));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(16) };
        layout.RowStyles.Add(new(SizeType.Absolute, all ? 62 : 41));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Absolute, 29));
        layout.RowStyles.Add(new(SizeType.Absolute, 44));
        var instructions = LabelFor(all
            ? "Introdu câte un șablon URL pe linie. Variabilele disponibile sunt " +
                $"{CoverLibrary.TitleToken}, {CoverLibrary.FileToken}, {CoverLibrary.SerialToken} și {CoverLibrary.CrcToken}."
            : "Introdu adresa directă a imaginii pentru " + selected!.Title + ".", 10, AceTheme.Text);
        layout.Controls.Add(instructions, 0, 0);
        var address = new TextBox
        {
            Multiline = all, AcceptsReturn = all, Dock = all ? DockStyle.Fill : DockStyle.Top,
            ScrollBars = all ? ScrollBars.Vertical : ScrollBars.None, BackColor = AceTheme.Surface, ForeColor = AceTheme.Text,
            AccessibleName = all ? "Șabloane URL pentru coperți" : "Adresa imaginii"
        };
        layout.Controls.Add(address, 0, 1);
        var progress = LabelFor("", 9, AceTheme.Muted);
        layout.Controls.Add(progress, 0, 2);
        var buttons = Row();
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var download = MakeButton("Descarcă", primary: true);
        var close = MakeButton("Închide");
        buttons.Controls.Add(close);
        buttons.Controls.Add(download);
        layout.Controls.Add(buttons, 0, 3);
        dialog.Controls.Add(layout);
        dialog.AcceptButton = download;
        CancellationTokenSource? active = null;
        close.Click += (_, _) =>
        {
            if (active is null)
                dialog.Close();
            else
                active.Cancel();
        };
        dialog.FormClosing += (_, e) =>
        {
            if (active is not null)
            {
                e.Cancel = true;
                active.Cancel();
            }
        };
        download.Click += async (_, _) =>
        {
            var sources = address.Lines.Select(line => line.Trim()).Where(line => line.Length > 0).Distinct().ToArray();
            if (sources.Length == 0 || !all && CoverLibrary.ImageUri(sources[0]) is null ||
                all && sources.Any(line => !HasCoverToken(line)))
            {
                progress.Text = all ? "Fiecare adresă trebuie să conțină o variabilă." : "Introdu o adresă HTTP sau HTTPS validă.";
                return;
            }
            using var cancellation = new CancellationTokenSource();
            active = cancellation;
            var saved = 0;
            var attempted = 0;
            string? failure = null;
            download.Enabled = false;
            address.Enabled = false;
            close.Text = "Oprește";
            try
            {
                foreach (var item in candidates)
                {
                    cancellation.Token.ThrowIfCancellationRequested();
                    if (all && library.Covers.Candidates(item).Any())
                        continue;
                    attempted++;
                    progress.Text = "Se descarcă pentru " + item.Title + "…";
                    foreach (var source in sources)
                    {
                        try
                        {
                            var url = all ? CoverLibrary.ExpandTemplate(source, item) : CoverLibrary.ImageUri(source);
                            if (url is null)
                                continue;
                            if (await library.Covers.DownloadAsync(item, url, cancellation.Token, overwrite: !all))
                                saved++;
                            break;
                        }
                        catch (Exception error) when (CoverError(error)) { failure = error.Message; }
                    }
                }
                progress.Text = all ? $"Coperți salvate: {saved} din {attempted} jocuri fără copertă."
                    : saved > 0 ? "Coperta a fost salvată." : failure ?? "Adresa nu a furnizat o imagine.";
            }
            catch (OperationCanceledException) { progress.Text = $"Descărcare oprită. Coperți salvate: {saved}."; }
            catch (Exception error) when (CoverError(error)) { progress.Text = error.Message; }
            finally
            {
                active = null;
                download.Enabled = true;
                address.Enabled = true;
                close.Text = "Închide";
                if (saved > 0)
                    RefreshCovers($"Coperți descărcate: {saved}.");
            }
        };
        dialog.ShowDialog(this);
    }

    private static bool HasCoverToken(string source) =>
        new[] { CoverLibrary.TitleToken, CoverLibrary.FileToken, CoverLibrary.SerialToken, CoverLibrary.CrcToken }
            .Any(token => source.Contains(token, StringComparison.Ordinal));

    private static bool CoverError(Exception error) => error is IOException or UnauthorizedAccessException
        or InvalidDataException or HttpRequestException or ArgumentException or EntryPointNotFoundException;

    private void OpenSelectedGameFolder()
    {
        if (SelectedLibraryGame() is { } item)
            OpenFolder(Directory.Exists(item.Path) ? item.Path : Path.GetDirectoryName(item.Path)!);
    }

    private void ToggleFavorite()
    {
        if (SelectedLibraryGame() is not { } item)
            return;
        var list = library.Preferences.Favorites;
        var removed = list.RemoveAll(path => StringComparer.OrdinalIgnoreCase.Equals(path, item.Path));
        if (removed == 0)
            list.Add(item.Path);
        SaveLibrary();
        libraryView.SetGames(libraryGames);
        status.Text = removed == 0 ? "Joc adăugat la favorite." : "Joc scos din favorite.";
    }

    private void HideSelectedGame()
    {
        if (SelectedLibraryGame() is not { } item)
            return;
        if (!library.Preferences.HiddenGames.Contains(item.Path, StringComparer.OrdinalIgnoreCase))
            library.Preferences.HiddenGames.Add(item.Path);
        SaveLibrary();
        libraryView.SetGames(libraryGames);
        if (!Playing)
        {
            game = null;
            libraryView.Highlight(null);
            selectedFile.Text = "Selectează un joc";
            selector.SelectedItem = null;
            RefreshState();
        }
        status.Text = "Joc ascuns din bibliotecă.";
    }
}
