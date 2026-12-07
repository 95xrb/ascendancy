using System.Drawing.Drawing2D;

namespace Uce;

internal sealed class GameLibraryView : UserControl
{
    private readonly LibraryPreferences preferences;
    private readonly CoverLibrary covers;
    private ContextMenuStrip? gameMenu;
    private (int Column, bool Descending) sort;
    private readonly TextBox search = new() { PlaceholderText = "Titlu sau fișier", BorderStyle = BorderStyle.None };
    private readonly ComboBox platform = new();
    private readonly ComboBox region = new();
    private readonly Button gridButton = CreateButton("Grilă");
    private readonly Button listButton = CreateButton("Listă");
    private readonly TrackBar zoom = new() { Minimum = 124, Maximum = 212, TickStyle = TickStyle.None };
    private readonly Label count = new() { AutoSize = true };
    private readonly Label empty = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
    private readonly FlowLayoutPanel grid = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly ListView table = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, BorderStyle = BorderStyle.None, OwnerDraw = true, HeaderStyle = ColumnHeaderStyle.Clickable
    };
    private readonly LibraryScrollBar gridScroll;
    private readonly LibraryScrollBar listScroll;
    private readonly Dictionary<string, CoverCard> cards = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<LibraryGame> games = [];
    private string? selectedPath;
    private bool rebuilding;

    internal event Action<LibraryGame>? GameSelected;
    internal event Action<LibraryGame>? GameActivated;
    internal event Action? ViewChanged;

    internal GameLibraryView(LibraryPreferences preferences, CoverLibrary covers)
    {
        this.preferences = preferences;
        this.covers = covers;
        BackColor = AceTheme.Base;
        ForeColor = AceTheme.Text;
        Margin = Padding.Empty;
        Dock = DockStyle.Fill;

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        content.ColumnStyles.Add(new(SizeType.Percent, 100));
        content.RowStyles.Add(new(SizeType.Absolute, 42));
        content.RowStyles.Add(new(SizeType.Absolute, 36));
        content.RowStyles.Add(new(SizeType.Percent, 100));
        Controls.Add(content);

        var filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
        filters.ColumnStyles.Add(new(SizeType.Percent, 100));
        filters.RowStyles.Add(new(SizeType.Percent, 100));
        foreach (var width in new[] { 145, 134, 61, 61 })
            filters.ColumnStyles.Add(new(SizeType.Absolute, width));
        var searchBox = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = AceTheme.Surface, Padding = new Padding(10, 0, 7, 0),
            Margin = new Padding(0, 0, 10, 4), ColumnCount = 2, RowCount = 1
        };
        searchBox.ColumnStyles.Add(new(SizeType.Absolute, 54));
        searchBox.ColumnStyles.Add(new(SizeType.Percent, 100));
        searchBox.RowStyles.Add(new(SizeType.Percent, 100));
        var searchLabel = new Label { Text = "Caută", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
        search.BackColor = AceTheme.Surface;
        search.ForeColor = AceTheme.Text;
        search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        search.AccessibleName = "Caută în bibliotecă";
        searchLabel.Click += (_, _) => search.Focus();
        searchBox.Controls.Add(searchLabel, 0, 0);
        searchBox.Controls.Add(search, 1, 0);
        filters.Controls.Add(searchBox, 0, 0);
        platform.AccessibleName = "Filtru platformă";
        region.AccessibleName = "Filtru regiune";
        foreach (var combo in new[] { platform, region })
        {
            AceTheme.StyleCombo(combo);
            combo.Dock = DockStyle.Top;
            combo.Margin = new Padding(0, 0, 9, 0);
        }
        filters.Controls.Add(platform, 1, 0);
        filters.Controls.Add(region, 2, 0);
        filters.Controls.Add(gridButton, 3, 0);
        filters.Controls.Add(listButton, 4, 0);
        content.Controls.Add(filters, 0, 0);

        var resultBar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        count.Location = new Point(0, 7);
        count.ForeColor = AceTheme.Muted;
        resultBar.Controls.Add(count);
        zoom.Dock = DockStyle.Right;
        zoom.Width = 118;
        zoom.BackColor = AceTheme.Base;
        zoom.AccessibleName = "Dimensiunea coperților";
        zoom.Value = Math.Clamp(preferences.CoverWidth, zoom.Minimum, zoom.Maximum);
        resultBar.Controls.Add(zoom);
        content.Controls.Add(resultBar, 0, 1);

        var body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        body.Controls.Add(grid);
        body.Controls.Add(table);
        empty.ForeColor = AceTheme.Muted;
        body.Controls.Add(empty);
        gridScroll = new LibraryScrollBar(grid, position => grid.AutoScrollPosition = new Point(0, position));
        listScroll = new LibraryScrollBar(table, position => LibraryScrollBar.ScrollList(table, position));
        body.Controls.Add(gridScroll);
        body.Controls.Add(listScroll);
        gridScroll.BringToFront();
        listScroll.BringToFront();
        content.Controls.Add(body, 0, 2);

        table.BackColor = AceTheme.Mantle;
        table.ForeColor = AceTheme.Text;
        table.Columns.Add("Titlu", 270);
        table.Columns.Add("Platformă", 125);
        table.Columns.Add("Regiune", 137);
        table.ClientSizeChanged += (_, _) => table.Columns[0].Width = Math.Max(100, table.ClientSize.Width - 262);
        table.DrawColumnHeader += (_, e) => DrawTableCell(e.Graphics, e.Bounds, e.Header?.Text ?? "", AceTheme.Surface, AceTheme.Text);
        table.DrawSubItem += (_, e) =>
        {
            var back = e.Item!.Selected ? AceTheme.Surface1 : e.ItemIndex % 2 == 0 ? AceTheme.Mantle : AceTheme.Base;
            DrawTableCell(e.Graphics, e.Bounds, e.SubItem!.Text, back, e.ColumnIndex == 0 ? AceTheme.Text : AceTheme.Muted);
        };
        table.SelectedIndexChanged += (_, _) =>
        {
            if (!rebuilding && table.SelectedItems.Count == 1 && table.SelectedItems[0].Tag is LibraryGame game)
                Select(game);
        };
        table.ColumnClick += (_, e) =>
        {
            sort = (e.Column, sort.Column == e.Column && !sort.Descending);
            UpdateResults();
        };
        table.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && table.GetItemAt(e.X, e.Y)?.Tag is LibraryGame game)
                Select(game);
        };
        table.ItemActivate += (_, _) =>
        {
            if (table.SelectedItems.Count == 1 && table.SelectedItems[0].Tag is LibraryGame game)
                GameActivated?.Invoke(game);
        };
        search.TextChanged += (_, _) => UpdateResults();
        platform.SelectedIndexChanged += (_, _) => UpdateResults();
        region.SelectedIndexChanged += (_, _) => UpdateResults();
        gridButton.Click += (_, _) => SetGrid(true);
        listButton.Click += (_, _) => SetGrid(false);
        zoom.ValueChanged += (_, _) =>
        {
            preferences.CoverWidth = zoom.Value;
            grid.SuspendLayout();
            foreach (var card in cards.Values)
                card.ResizeCover(zoom.Value);
            grid.ResumeLayout(true);
            grid.Invalidate(true);
            gridScroll.UpdateFromTarget();
        };
        zoom.MouseUp += (_, _) => ViewChanged?.Invoke();
        zoom.KeyUp += (_, _) => ViewChanged?.Invoke();

        SetGames([]);
    }

    internal void SetGameMenu(ContextMenuStrip menu)
    {
        gameMenu = menu;
        table.ContextMenuStrip = menu;
    }

    internal void RefreshCovers()
    {
        foreach (var card in cards.Values)
            card.RefreshCover();
    }

    internal void FocusSearch()
    {
        search.Focus();
        search.SelectAll();
    }

    internal void SetGrid(bool useGrid)
    {
        preferences.Grid = useGrid;
        UpdateResults();
        ViewChanged?.Invoke();
    }

    internal void SetGames(IReadOnlyList<LibraryGame> next)
    {
        var hidden = new HashSet<string>(preferences.HiddenGames, StringComparer.OrdinalIgnoreCase);
        var favorites = new HashSet<string>(preferences.Favorites, StringComparer.OrdinalIgnoreCase);
        games = next.Where(game => !hidden.Contains(game.Path) &&
            (!preferences.FavoritesOnly || favorites.Contains(game.Path))).ToArray();
        rebuilding = true;
        FillFilter(platform, "Platforme", games.Select(game => game.Platform));
        FillFilter(region, "Regiuni", games.Select(game => game.Region));
        rebuilding = false;
        UpdateResults();
    }

    internal void Highlight(string? path)
    {
        selectedPath = path;
        foreach (var card in cards.Values)
            card.SetSelected(StringComparer.OrdinalIgnoreCase.Equals(card.Game.Path, path));
        rebuilding = true;
        foreach (ListViewItem row in table.Items)
            row.Selected = StringComparer.OrdinalIgnoreCase.Equals(((LibraryGame)row.Tag!).Path, path);
        rebuilding = false;
    }

    private static void FillFilter(ComboBox combo, string label, IEnumerable<string> values)
    {
        var previous = combo.SelectedItem;
        combo.Items.Clear();
        combo.Items.Add(label);
        combo.Items.AddRange(values.Distinct().Order().Cast<object>().ToArray());
        combo.SelectedIndex = previous is null ? 0 : Math.Max(0, combo.Items.IndexOf(previous));
    }

    private void UpdateResults()
    {
        if (rebuilding)
            return;
        rebuilding = true;
        var query = search.Text.Trim();
        var shown = games.Where(game =>
                (platform.SelectedIndex <= 0 || game.Platform == platform.SelectedItem as string) &&
                (region.SelectedIndex <= 0 || game.Region == region.SelectedItem as string) &&
                (game.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                 game.Path.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (!preferences.Grid && sort.Column != 0)
            shown = SortBy(shown, sort.Column, sort.Descending);
        else
            shown = SortBy(shown, 0, !preferences.Grid && sort.Descending);
        count.Text = shown.Length == 1 ? "1 joc" : $"{shown.Length} jocuri";
        empty.Text = games.Count == 0
            ? (preferences.FavoritesOnly ? "Nu ai jocuri favorite." : "Biblioteca este goală. Adaugă un dosar de jocuri sau deschide un fișier.")
            : "Niciun joc nu corespunde filtrelor.";
        empty.Visible = shown.Length == 0;
        grid.Visible = preferences.Grid && shown.Length > 0;
        table.Visible = !preferences.Grid && shown.Length > 0;
        zoom.Visible = preferences.Grid;
        gridButton.BackColor = preferences.Grid ? AceTheme.Blue : AceTheme.Surface;
        gridButton.ForeColor = preferences.Grid ? AceTheme.Crust : AceTheme.Text;
        listButton.BackColor = preferences.Grid ? AceTheme.Surface : AceTheme.Blue;
        listButton.ForeColor = preferences.Grid ? AceTheme.Text : AceTheme.Crust;

        grid.SuspendLayout();
        foreach (var card in cards.Values)
            card.Dispose();
        cards.Clear();
        table.BeginUpdate();
        table.Items.Clear();
        foreach (var game in shown)
        {
            var isSelected = StringComparer.OrdinalIgnoreCase.Equals(game.Path, selectedPath);
            if (preferences.Grid)
            {
                var card = new CoverCard(game, zoom.Value, covers, preferences.ShowCoverTitles)
                {
                    ContextMenuStrip = gameMenu
                };
                card.MouseDown += (_, e) =>
                {
                    if (e.Button == MouseButtons.Right)
                        Select(game);
                };
                card.SetSelected(isSelected);
                card.Click += (_, _) => Select(game);
                card.DoubleClick += (_, _) => GameActivated?.Invoke(game);
                card.KeyDown += (_, e) =>
                {
                    if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space)
                        return;
                    if (e.KeyCode == Keys.Enter)
                        GameActivated?.Invoke(game);
                    else
                        Select(game);
                    e.SuppressKeyPress = true;
                };
                cards.Add(game.Path, card);
                grid.Controls.Add(card);
            }
            else
            {
                var row = new ListViewItem([game.Title, game.Platform, game.Region]) { Tag = game, Selected = isSelected };
                table.Items.Add(row);
            }
        }
        grid.ResumeLayout();
        table.EndUpdate();
        gridScroll.UpdateFromTarget();
        listScroll.UpdateFromTarget();
        rebuilding = false;
    }

    private static LibraryGame[] SortBy(LibraryGame[] items, int column, bool descending)
    {
        string Key(LibraryGame game) => column switch
        {
            1 => game.Platform,
            2 => game.Region,
            _ => game.Title
        };
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return (descending ? items.OrderByDescending(Key, comparer) : items.OrderBy(Key, comparer))
            .ThenBy(game => game.Title, comparer).ToArray();
    }

    private void Select(LibraryGame game)
    {
        Highlight(game.Path);
        GameSelected?.Invoke(game);
    }

    private static Button CreateButton(string label)
    {
        var button = new Button
        {
            Text = label, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 2, 4),
            BackColor = AceTheme.Surface, ForeColor = AceTheme.Text, Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private void DrawTableCell(Graphics graphics, Rectangle bounds, string text, Color back, Color foreground)
    {
        using var brush = new SolidBrush(back);
        graphics.FillRectangle(brush, bounds);
        bounds.Inflate(-8, 0);
        TextRenderer.DrawText(graphics, text, Font, bounds, foreground,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private sealed class CoverCard : Control
    {
        private Bitmap? cover;
        private bool coverChecked, selected, hovered;
        internal LibraryGame Game { get; }

        private readonly CoverLibrary covers;
        private readonly bool showTitle;

        internal CoverCard(LibraryGame game, int width, CoverLibrary covers, bool showTitle)
        {
            Game = game;
            this.covers = covers;
            this.showTitle = showTitle;
            AccessibleName = game.Title;
            AccessibleRole = AccessibleRole.PushButton;
            TabStop = true;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 16, 16);
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
            ResizeCover(width);
        }

        internal void ResizeCover(int width) => Size = new Size(width, (int)(width * 1.26) + 48);

        internal void RefreshCover()
        {
            cover?.Dispose();
            cover = null;
            coverChecked = false;
            Invalidate();
        }

        internal void SetSelected(bool value)
        {
            selected = value;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) == Keys.Enter || base.IsInputKey(keyData);
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            LoadCover();
            var g = e.Graphics;
            var surface = selected || hovered ? AceTheme.Surface1 : AceTheme.Mantle;
            using (var background = new SolidBrush(surface))
                g.FillRectangle(background, e.ClipRectangle);
            var artwork = new Rectangle(4, 4, Width - 8, Height - 52);
            var accent = Game.Platform switch
            {
                "PlayStation 2" => AceTheme.Blue,
                "PSP" => AceTheme.Mauve,
                "NES" => AceTheme.Peach,
                _ => AceTheme.Teal
            };
            if (cover is not null)
            {
                using var fill = new SolidBrush(AceTheme.Crust);
                g.FillRectangle(fill, artwork);
                var scale = Math.Min((double)artwork.Width / cover.Width, (double)artwork.Height / cover.Height);
                var width = (int)(cover.Width * scale);
                var height = (int)(cover.Height * scale);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(cover, artwork.X + (artwork.Width - width) / 2, artwork.Y + (artwork.Height - height) / 2, width, height);
            }
            else
            {
                using var gradient = new LinearGradientBrush(artwork, AceTheme.Surface, AceTheme.Crust, 118f);
                g.FillRectangle(gradient, artwork);
                var state = g.Save();
                g.SetClip(artwork);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var ring = new Pen(Color.FromArgb(90, accent), 1.6f);
                using var halo = new SolidBrush(Color.FromArgb(30, accent));
                var disc = new Rectangle(artwork.Right - Width * 3 / 4, artwork.Top + 5, Width - 6, Width - 6);
                g.FillEllipse(halo, disc);
                g.DrawEllipse(ring, disc);
                disc.Inflate(-13, -13);
                g.DrawEllipse(ring, disc);
                disc.Inflate(-20, -20);
                g.DrawEllipse(ring, disc);
                var size = Game.Title.Length > 20 ? 13f : 16f;
                using var titleFont = new Font("Segoe UI Semibold", size, GraphicsUnit.Point);
                var title = Rectangle.Inflate(artwork, -15, -13);
                const TextFormatFlags titleFormat = TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                var height = TextRenderer.MeasureText(g, Game.Title, titleFont, new Size(title.Width, title.Height), titleFormat).Height;
                height = Math.Clamp(height, 1, title.Height);
                title.Y = title.Bottom - height;
                title.Height = height;
                TextRenderer.DrawText(g, Game.Title, titleFont, title, AceTheme.Text, titleFormat);
                g.Restore(state);
            }

            var caption = new Rectangle(10, Height - 44, Width - 20, 22);
            TextRenderer.DrawText(g, cover is null || !showTitle ? Game.Platform : Game.Title, Font, caption, AceTheme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            caption.Y += 20;
            caption.Height = 19;
            TextRenderer.DrawText(g, cover is null || !showTitle ? Game.Region : Game.Platform, Font,
                caption, AceTheme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using var border = new Pen(selected || Focused ? AceTheme.Blue : AceTheme.Surface, selected ? 2 : 1);
            g.DrawRectangle(border, 0.5f, 0.5f, Width - 2, Height - 2);
        }

        private void LoadCover()
        {
            if (coverChecked)
                return;
            coverChecked = true;
            cover = covers.Preview(Game);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                cover?.Dispose();
            base.Dispose(disposing);
        }
    }
}
