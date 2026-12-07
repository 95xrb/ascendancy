namespace Uce;

internal sealed partial class MainWindow
{
    private void ShowGameDetailsEditor() => Try(() =>
    {
        if (game is not { } selected)
            return;
        var item = library.Describe(selected);
        using var dialog = CreateDialog("Editează jocul", new Size(550, 265));
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(19) };
        grid.ColumnStyles.Add(new(SizeType.Absolute, 109));
        grid.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (var index = 0; index < 3; index++)
            grid.RowStyles.Add(new(SizeType.Absolute, 47));
        grid.RowStyles.Add(new(SizeType.Absolute, 47));
        var title = new TextBox
        {
            Text = item.Details?.Title ?? "", PlaceholderText = new LibraryGame(selected).Title,
            MaxLength = 180, Dock = DockStyle.Top, BackColor = AceTheme.Surface, ForeColor = AceTheme.Text,
            AccessibleName = "Numele jocului în bibliotecă"
        };
        var region = new ComboBox { Dock = DockStyle.Top, AccessibleName = "Regiune" };
        AceTheme.StyleCombo(region);
        region.Items.AddRange(["Automată", "Europa", "America de Nord", "America de Sud", "Japonia", "Asia",
            "Australia", "Globală", "Necunoscută"]);
        region.SelectedIndex = item.Details?.Region is { } current ? Math.Max(0, region.Items.IndexOf(current)) : 0;
        var platform = new ComboBox { Dock = DockStyle.Top, AccessibleName = "Platformă" };
        AceTheme.StyleCombo(platform);
        platform.Items.Add("Automată");
        platform.Items.AddRange(Launch.Engines.Cast<object>().ToArray());
        platform.SelectedItem = Launch.Engines.FirstOrDefault(engine => engine.Id == Launch.NormalizeEngineId(item.Details?.Engine));
        if (platform.SelectedIndex < 0)
            platform.SelectedIndex = 0;
        grid.Controls.Add(LabelFor("Nume", 10, AceTheme.Text), 0, 0);
        grid.Controls.Add(title, 1, 0);
        grid.Controls.Add(LabelFor("Regiune", 10, AceTheme.Text), 0, 1);
        grid.Controls.Add(region, 1, 1);
        grid.Controls.Add(LabelFor("Platformă", 10, AceTheme.Text), 0, 2);
        grid.Controls.Add(platform, 1, 2);
        var buttons = Row();
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var save = MakeButton("Salvează", true);
        save.DialogResult = DialogResult.OK;
        var cancel = MakeButton("Anulează");
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        grid.Controls.Add(buttons, 0, 3);
        grid.SetColumnSpan(buttons, 2);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.Controls.Add(grid);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            ApplyGameDetails(selected, new(string.IsNullOrWhiteSpace(title.Text) ? null : title.Text.Trim(),
                region.SelectedIndex == 0 ? null : region.SelectedItem as string, (platform.SelectedItem as Engine)?.Id));
    });

    private void ApplyGameDetails(GameInput input, GameDetails details)
    {
        library.SetDetails(input, details);
        libraryGames = libraryGames.Select(item => library.Describe(item.Input)).ToList();
        libraryView.SetGames(libraryGames);
        SelectGame(input, remember: false);
        status.Text = "Detaliile jocului au fost salvate.";
    }
}
