using System.Diagnostics;

namespace Uce;

internal sealed partial class MainWindow
{
    private readonly GameLibrary library = new();
    private readonly GameLibraryView libraryView;
    private readonly Label heading = LabelFor("Bibliotecă de jocuri", 24, Frappe.Text);
    private readonly FlowLayoutPanel libraryActions = Row();
    private readonly Button editGame = MakeButton("Editează jocul…");
    private readonly ToolStripMenuItem menuEditGame = new("Editează jocul…");
    private readonly ToolStripMenuItem menuRun = new("Pornește jocul");
    private readonly ToolStripMenuItem menuPause = new("Pauză");
    private readonly ToolStripMenuItem menuStop = new("Oprește jocul");
    private readonly ToolStripMenuItem menuPlayer = new("Joc în rulare");
    private readonly ToolStripMenuItem menuFullscreen = new("Ecran complet");
    private List<LibraryGame> libraryGames = [];
    private CancellationTokenSource? libraryScan;
    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        root.ColumnStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.Absolute, 34));
        root.RowStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.Absolute, 33));
        Controls.Add(root);
        var menu = CreateMenu();
        MainMenuStrip = menu;
        root.Controls.Add(menu, 0, 0);

        var workspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(22, 10, 22, 15), ColumnCount = 2, RowCount = 2,
            Margin = Padding.Empty
        };
        workspace.ColumnStyles.Add(new(SizeType.Percent, 100));
        workspace.ColumnStyles.Add(new(SizeType.Absolute, 284));
        workspace.RowStyles.Add(new(SizeType.Absolute, 68));
        workspace.RowStyles.Add(new(SizeType.Percent, 100));
        root.Controls.Add(workspace, 0, 1);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.Absolute, 390));
        header.RowStyles.Add(new(SizeType.Percent, 100));
        heading.Font = new Font("Segoe UI Semibold", 24);
        heading.TextAlign = ContentAlignment.MiddleLeft;
        header.Controls.Add(heading, 0, 0);
        var actions = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 15, 0, 6) };
        libraryActions.FlowDirection = FlowDirection.RightToLeft;
        AddButton(libraryActions, "Adaugă dosar…", (_, _) => AddLibraryFolder(), primary: true);
        AddButton(libraryActions, "Deschide joc…", (_, _) => ChooseFile());
        actions.Controls.Add(libraryActions);
        header.Controls.Add(actions, 1, 0);
        workspace.Controls.Add(header, 0, 0);
        workspace.SetColumnSpan(header, 2);

        var viewport = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Frappe.Base };
        viewport.Controls.Add(libraryView);
        workspace.Controls.Add(viewport, 0, 1);
        workspace.Controls.Add(CreateInspector(), 1, 1);
        root.Controls.Add(CreateStatusBar(), 0, 2);

        libraryView.GameSelected += item => SelectGame(item.Input, remember: false);
        libraryView.GameActivated += item =>
        {
            SelectGame(item.Input, remember: false);
            if (run.Enabled)
                RunSelected();
        };
        libraryView.ViewChanged += SaveLibrary;
        libraryView.SetGameMenu(CreateGameContextMenu());
    }

    private Control CreateInspector()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Frappe.Mantle,
            Padding = new Padding(17), Margin = new Padding(15, 0, 0, 0), ColumnCount = 1, RowCount = 8
        };
        panel.ColumnStyles.Add(new(SizeType.Percent, 100));
        foreach (var height in new[] { 24, 66, 40, 0, 44, 44, 44 })
            panel.RowStyles.Add(height == 0 ? new(SizeType.AutoSize) : new(SizeType.Absolute, height));
        panel.RowStyles.Add(new(SizeType.Percent, 100));
        panel.Controls.Add(LabelFor("Joc selectat", 10, Frappe.Blue), 0, 0);
        selectedFile.Font = new Font("Segoe UI Semibold", 16);
        panel.Controls.Add(selectedFile, 0, 1);
        Frappe.StyleCombo(selector);
        selector.Items.AddRange(Launch.Engines.Select(engine => (object)engine).ToArray());
        selector.AccessibleName = "Platforma pentru jocul selectat";
        panel.Controls.Add(selector, 0, 2);
        gameHint.MaximumSize = new Size(230, 0);
        gameHint.Margin = new Padding(0, 0, 0, 8);
        panel.Controls.Add(gameHint, 0, 3);
        run.Dock = DockStyle.Fill;
        run.Margin = new Padding(0, 0, 0, 3);
        panel.Controls.Add(run, 0, 4);
        setCover.Dock = DockStyle.Fill;
        setCover.Margin = new Padding(0, 0, 0, 3);
        panel.Controls.Add(setCover, 0, 5);
        editGame.Dock = DockStyle.Fill;
        editGame.Margin = new Padding(0, 0, 0, 3);
        editGame.Click += (_, _) => ShowGameDetailsEditor();
        panel.Controls.Add(editGame, 0, 6);
        return panel;
    }

    private Control CreateStatusBar()
    {
        var bar = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Frappe.Crust,
            Padding = new Padding(15, 0, 12, 0), Margin = Padding.Empty
        };
        status.TextAlign = ContentAlignment.MiddleLeft;
        bar.Controls.Add(status);
        return bar;
    }

    private MenuStrip CreateMenu()
    {
        var menu = new MenuStrip
        {
            Dock = DockStyle.Fill, BackColor = Frappe.Crust, ForeColor = Frappe.Text,
            Padding = new Padding(11, 3, 6, 3), Margin = Padding.Empty, Renderer = new Frappe.MenuRenderer()
        };
        menu.Items.Add(new ToolStripLabel("ACE") { ForeColor = Frappe.Blue, Margin = new Padding(0, 1, 12, 2) });

        var system = new ToolStripMenuItem("&Joc");
        menuRun.Click += (_, _) => RunSelected();
        menuPause.Click += (_, _) => TogglePause();
        menuPause.ShortcutKeys = Keys.F9;
        menuStop.Click += (_, _) => StopGame("Emulare oprită.");
        system.DropDownItems.AddRange([
            MenuItem("Deschide fișier…", ChooseFile, Keys.Control | Keys.O),
            MenuItem("Deschide joc extras…", ChooseFolder),
            menuRun, menuPause, menuStop, new ToolStripSeparator(),
            MenuItem("Închide ACE", Close)
        ]);
        var collection = new ToolStripMenuItem("&Bibliotecă");
        collection.DropDownItems.AddRange([
            MenuItem("Adaugă dosar de jocuri…", AddLibraryFolder),
            MenuItem("Gestionează dosarele…", ShowSettings),
            MenuItem("Scanează din nou", () => _ = ScanLibraryAsync(), Keys.F5),
            MenuItem("Restaurează jocurile ascunse", () =>
            {
                library.Preferences.HiddenGames.Clear();
                SaveLibrary();
                libraryView.SetGames(libraryGames);
            }),
            MenuItem("Caută", libraryView.FocusSearch, Keys.Control | Keys.F)
        ]);
        var view = new ToolStripMenuItem("&Vizualizare");
        menuPlayer.Click += (_, _) => ShowPlayerWindow();
        menuFullscreen.Click += (_, _) => playerWindow?.ToggleFullscreen();
        menuFullscreen.ShortcutKeyDisplayString = "F11";
        var favorites = new ToolStripMenuItem("Doar favoritele") { CheckOnClick = true, Checked = library.Preferences.FavoritesOnly };
        favorites.CheckedChanged += (_, _) =>
        {
            library.Preferences.FavoritesOnly = favorites.Checked;
            SaveLibrary();
            libraryView.SetGames(libraryGames);
        };
        var titles = new ToolStripMenuItem("Afișează titlurile sub coperți") { CheckOnClick = true, Checked = library.Preferences.ShowCoverTitles };
        titles.CheckedChanged += (_, _) =>
        {
            library.Preferences.ShowCoverTitles = titles.Checked;
            SaveLibrary();
            libraryView.SetGames(libraryGames);
        };
        view.DropDownItems.AddRange([
            MenuItem("Grilă de coperți", () => libraryView.SetGrid(true)),
            MenuItem("Listă de jocuri", () => libraryView.SetGrid(false)),
            favorites, titles, new ToolStripSeparator(), menuPlayer, menuFullscreen
        ]);
        var settings = new ToolStripMenuItem("&Setări");
        var xboxRenderer = new ToolStripMenuItem("Randare Xbox Series");
        var enhanced = MenuItem("Cu shadere de înlocuire", () => SetXboxRenderer(true));
        var standard = MenuItem("Standard", () => SetXboxRenderer(false));
        xboxRenderer.DropDownItems.AddRange([
            enhanced, standard, new ToolStripSeparator(),
            MenuItem("Alege dosarul Enhanced…", SelectXboxEnhancedDirectory),
            MenuItem("Folosește motorul inclus", () =>
            {
                library.Preferences.XboxEnhancedDirectory = null;
                SetXboxRenderer(true);
                RefreshState();
            })
        ]);
        xboxRenderer.DropDownOpening += (_, _) =>
        {
            enhanced.Enabled = XboxSeriesSession.EnhancedReady(library.Preferences.XboxEnhancedDirectory);
            standard.Enabled = XboxSeriesSession.StandardReady;
            enhanced.Checked = enhanced.Enabled && (library.Preferences.XboxEnhancedRenderer || !standard.Enabled);
            standard.Checked = standard.Enabled && !enhanced.Checked;
        };
        menuEditGame.Click += (_, _) => ShowGameDetailsEditor();
        settings.DropDownItems.AddRange([
            MenuItem("Preferințe…", ShowSettings),
            MenuItem("Controler…", ShowController),
            xboxRenderer,
            menuEditGame,
            MenuItem("Dosar BIOS PlayStation 2", () => OpenFolder(Ps2Session.BiosDirectory)),
            MenuItem("Dosar de salvări", () => OpenFolder(SaveDirectory))
        ]);
        var help = new ToolStripMenuItem("&Ajutor");
        help.DropDownItems.Add(MenuItem("Comenzi de joc…", ShowControls));
        help.DropDownItems.Add(MenuItem("Jurnale Xbox Series", () => OpenFolder(XboxSeriesSession.LogDirectory)));
        help.DropDownItems.Add(MenuItem("Despre ACE…", () =>
        {
            var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
            MessageBox.Show(this, $"Ascendancy Console Engine {version}", "Despre ACE");
        }));
        menu.Items.AddRange([system, collection, view, CreateCoverMenu(), settings, help]);
        return menu;
    }

    private static ToolStripMenuItem MenuItem(string text, Action action, Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = shortcut };
        item.Click += (_, _) => action();
        return item;
    }

    private static string SaveDirectory => Environment.GetEnvironmentVariable("UCE_SAVE_PATH") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UCE", "saves");

    private void SetXboxRenderer(bool enhanced)
    {
        library.Preferences.XboxEnhancedRenderer = enhanced;
        SaveLibrary();
        if (xboxSeries is not null)
            status.Text = "Motorul ales se aplică la repornirea jocului.";
    }

    private void SelectXboxEnhancedDirectory() => Try(() =>
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Alege dosarul care conține " + XboxSeriesSession.EnhancedExecutable,
            UseDescriptionForTitle = true,
            SelectedPath = library.Preferences.XboxEnhancedDirectory ?? XboxSeriesSession.DefaultEnhancedDirectory
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        if (XboxSeriesSession.FindEnhanced(dialog.SelectedPath) is null)
            throw new FileNotFoundException($"Fișierul {XboxSeriesSession.EnhancedExecutable} lipsește din dosarul ales.");
        library.Preferences.XboxEnhancedDirectory = dialog.SelectedPath;
        SetXboxRenderer(true);
        RefreshState();
    });

    private void OpenFolder(string path) => Try(() =>
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    });

    private void AddLibraryFolder() => Try(() =>
    {
        using var dialog = new FolderBrowserDialog { Description = "Adaugă dosarul în bibliotecă", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dialog.SelectedPath));
        if (!library.Preferences.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            library.Preferences.Folders.Add(folder);
        SaveLibrary();
        _ = ScanLibraryAsync();
    });

    private void SaveLibrary() => Try(library.Save);

    private async Task ScanLibraryAsync()
    {
        libraryScan?.Cancel();
        using var scan = new CancellationTokenSource();
        libraryScan = scan;
        if (!Playing)
            status.Text = "Se scanează dosarele de jocuri…";
        try
        {
            var next = await library.ScanAsync(scan.Token);
            if (scan.IsCancellationRequested || IsDisposed)
                return;
            var manual = libraryGames.Where(item => library.Preferences.Games.Contains(item.Path, StringComparer.OrdinalIgnoreCase));
            libraryGames = next.Concat(manual).DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToList();
            libraryView.SetGames(libraryGames);
            if (!Playing)
                status.Text = libraryGames.Count > 0 ? "Bibliotecă actualizată." : "Adaugă un dosar de jocuri pentru a începe.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (!IsDisposed)
                status.Text = error.Message;
        }
        finally
        {
            if (ReferenceEquals(libraryScan, scan))
                libraryScan = null;
        }
    }

    private void ShowSettings() => Try(() =>
    {
        using var dialog = CreateDialog("Preferințe ACE", new Size(590, 360));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(17) };
        foreach (var height in new[] { 34, 32, 0, 50, 45 })
            layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
        var sound = new CheckBox { Text = "Redă sunetul (PSP și PlayStation 2)", Checked = library.Preferences.Sound, AutoSize = true };
        layout.Controls.Add(sound, 0, 0);
        layout.Controls.Add(LabelFor("Dosare de jocuri", 12, Frappe.Text), 0, 1);
        var folders = new ListBox { Dock = DockStyle.Fill, BackColor = Frappe.Mantle, ForeColor = Frappe.Text, BorderStyle = BorderStyle.None };
        folders.Items.AddRange(library.Preferences.Folders.Cast<object>().ToArray());
        layout.Controls.Add(folders, 0, 2);
        var folderTools = Row();
        AddButton(folderTools, "Adaugă…", (_, _) =>
        {
            using var browser = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = "Dosar de jocuri" };
            if (browser.ShowDialog(dialog) == DialogResult.OK &&
                !folders.Items.Cast<string>().Contains(browser.SelectedPath, StringComparer.OrdinalIgnoreCase))
                folders.Items.Add(Path.TrimEndingDirectorySeparator(browser.SelectedPath));
        });
        AddButton(folderTools, "Scoate din listă", (_, _) =>
        {
            if (folders.SelectedIndex >= 0)
                folders.Items.RemoveAt(folders.SelectedIndex);
        });
        layout.Controls.Add(folderTools, 0, 3);
        var buttons = Row();
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var save = MakeButton("Salvează", primary: true);
        save.DialogResult = DialogResult.OK;
        buttons.Controls.Add(save);
        var cancel = MakeButton("Anulează");
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 4);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.Controls.Add(layout);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        library.Preferences.Sound = sound.Checked;
        library.Preferences.Folders.Clear();
        library.Preferences.Folders.AddRange(folders.Items.Cast<string>());
        SaveLibrary();
        if (retro is not null)
        {
            if (!sound.Checked)
            {
                audio?.Dispose();
                audio = null;
            }
            else if (audio is null && Environment.GetEnvironmentVariable("UCE_MUTE_AUDIO") != "1")
                audio = new WaveAudio((int)retro.AudioRate);
        }
        _ = ScanLibraryAsync();
    });

    private void ShowControls()
    {
        using var dialog = CreateDialog("Comenzi de joc", new Size(570, 205));
        var help = LabelFor(
            "NES   Săgeți / Z și X / Enter și Shift\n\n" +
            "PSP și PS2   I/J/K/L pentru stick / Z, X, A, S pentru butoane\n" +
            "Săgeți pentru D-Pad / Q și W pentru L și R / Enter și Shift\n\n" +
            "Xbox Series   Controler / Enter pentru A / = pentru setări", 10, Frappe.Text);
        help.Padding = new Padding(20);
        dialog.Controls.Add(help);
        dialog.ShowDialog(this);
    }

    private static Form CreateDialog(string title, Size size)
    {
        var form = new Form
        {
            Text = title, ClientSize = size, FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            BackColor = Frappe.Base, ForeColor = Frappe.Text, Font = new Font("Segoe UI", 10),
            MinimizeBox = false, MaximizeBox = false
        };
        form.HandleCreated += (_, _) => Frappe.StyleCaption(form.Handle);
        return form;
    }
}
