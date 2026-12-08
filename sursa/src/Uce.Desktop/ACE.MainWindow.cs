using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Uce;

internal sealed partial class MainWindow : Form
{

    private static readonly Color Background = Frappe.Base;
    private static readonly Color Surface = Frappe.Surface;
    private static readonly Color TextColor = Frappe.Text;
    private static readonly Color Muted = Frappe.Muted;
    private static readonly Color Accent = Frappe.Blue;
    private readonly ComboBox selector = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
    private readonly Label selectedFile = LabelFor("Selectează un joc", 12, TextColor);
    private readonly Label gameHint = new()
    {
        AutoSize = true, Dock = DockStyle.Fill, ForeColor = Muted, Margin = Padding.Empty,
        Font = new Font("Segoe UI", 9)
    };
    private readonly Label status = LabelFor("Pregătit", 10, Accent);
    private readonly Button run = MakeButton("Pornește jocul", true);
    private readonly VideoCanvas video = new() { Dock = DockStyle.Fill, TabStop = true };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 8 };
    private readonly Stopwatch clock = new();
    private readonly byte[] input = new byte[2];
    private GameInput? game;
    private Nes? nes;
    private LibretroSession? retro;
    private XboxSeriesSession? xboxSeries;
    private WaveAudio? audio;
    private ushort retroInput;
    private int retroStick;
    private double lastFrame;
    private bool Playing => nes is not null || retro is not null || xboxSeries is not null;
    private double RefreshHz => retro?.RefreshHz ?? Nes.RefreshHz;

    internal MainWindow(string? path)
    {
        Text = "Ascendancy Console Engine";
        ClientSize = new Size(1200, 740);
        MinimumSize = new Size(920, 565);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Background;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 10);
        AllowDrop = true;
        video.AllowDrop = true;

        libraryView = new GameLibraryView(library.Preferences, library.Covers);
        BuildLayout();
        gamepad.Preference = library.Preferences.Controller;

        selector.SelectedIndexChanged += (_, _) => RefreshState();
        run.Click += (_, _) => RunSelected();
        timer.Tick += (_, _) => RenderTick();
        DragEnter += AcceptDrop;
        DragDrop += OpenDrop;
        video.DragEnter += AcceptDrop;
        video.DragDrop += OpenDrop;
        video.KeyDown += (_, e) => ReadKey(e, true);
        video.KeyUp += (_, e) => ReadKey(e, false);
        video.LostFocus += (_, _) => ClearInputs();
        Deactivate += (_, _) => ClearInputs();
        HandleCreated += (_, _) => Frappe.StyleCaption(Handle);
        FormClosing += (_, _) =>
        {
            libraryScan?.Cancel();
            StopGame("");
        };
        FormClosed += (_, _) =>
        {
            timer.Dispose();
            gamepad.Dispose();
            video.Dispose();
        };
        RefreshState();
        Shown += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(path))
                SelectGame(path);
            _ = ScanLibraryAsync();
        };
    }

    private static Label LabelFor(string text, int size, Color color) => new()
    {
        Dock = DockStyle.Fill, Text = text, Font = new Font("Segoe UI", size),
        ForeColor = color, AutoEllipsis = true, Margin = new Padding(0)
    };

    private static Button MakeButton(string text, bool primary = false)
    {
        var button = new Button
        {
            AutoSize = true, Text = text, MinimumSize = new Size(114, 38), Padding = new Padding(9, 0, 9, 0),
            FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : Surface,
            ForeColor = primary ? Frappe.Crust : TextColor, Margin = new Padding(0, 0, 8, 4)
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = primary ? Frappe.Lavender : Frappe.Surface1;
        button.EnabledChanged += (_, _) => button.BackColor = button.Enabled && primary ? Accent : Surface;
        return button;
    }

    private static FlowLayoutPanel Row() => new()
    {
        Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0), Margin = new Padding(0)
    };

    private static void AddButton(Control bar, string text, EventHandler clicked, bool primary = false)
    {
        var button = MakeButton(text, primary);
        button.Click += clicked;
        bar.Controls.Add(button);
    }

    private void ChooseFile()
    {
        using var dialog = new OpenFileDialog { Title = "Selectează un joc", Filter = "Toate fișierele|*.*" };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            SelectGame(dialog.FileName);
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Directorul jocului extras" };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            SelectGame(dialog.SelectedPath);
    }

    private static void AcceptDrop(object? sender, DragEventArgs e) =>
        e.Effect = e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 }
            ? DragDropEffects.Copy : DragDropEffects.None;

    private void OpenDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
            SelectGame(paths[0]);
    }

    private void SelectGame(string path) => Try(() => SelectGame(Launch.Inspect(path), remember: true));

    private void SelectGame(GameInput found, bool remember)
    {
        game = found;
        var item = library.Describe(found);
        if (remember && !library.Preferences.Games.Contains(found.Path, StringComparer.OrdinalIgnoreCase))
        {
            library.Preferences.Games.Add(found.Path);
            libraryGames = libraryGames.Where(game => !StringComparer.OrdinalIgnoreCase.Equals(game.Path, found.Path))
                .Append(item).ToList();
            libraryView.SetGames(libraryGames);
            SaveLibrary();
        }
        selectedFile.Text = item.Title;
        libraryView.Highlight(found.Path);
        selector.SelectedItem = Launch.Engines.FirstOrDefault(engine => engine.Id == item.Engine);
        status.Text = "Joc selectat.";
        RefreshState();
    }

    private void RefreshState()
    {
        var engine = selector.SelectedItem as Engine;
        var pspReady = engine?.Id == "psp" && PspSession.ComponentReady(PspSession.DefaultComponentDirectory);
        var ps2Ready = engine?.Id == "ps2" && Ps2Session.ComponentReady && Ps2Session.BiosPresent;
        var xboxReady = XboxSeriesProfiles.Contains(engine?.Id) &&
            XboxSeriesSession.ComponentReady(library.Preferences.XboxEnhancedDirectory);
        run.Enabled = game is not null && (engine?.Id == "nes" || pspReady || ps2Ready || xboxReady);
        menuRun.Enabled = run.Enabled;
        editGame.Enabled = menuEditGame.Enabled = game is not null;
        UpdateCoverControls();
        menuPause.Enabled = CanPause;
        menuPause.Text = Playing && !timer.Enabled ? "Continuă" : "Pauză";
        menuStop.Enabled = Playing;
        menuPlayer.Enabled = Playing;
        menuFullscreen.Enabled = Playing && xboxSeries?.Standalone != true;
        selector.Enabled = game is not null;
        gameHint.Text = engine switch
        {
            _ when game is null || run.Enabled => "",
            null => "Alege platforma jocului.",
            { Id: "ps2" } when Ps2Session.ComponentReady => "Adaugă BIOS-ul din Setări.",
            { Id: "psp" or "ps2" or XboxSeriesProfiles.X or XboxSeriesProfiles.S } => "Componenta de redare lipsește.",
            _ => "Redarea pe această platformă este în lucru."
        };
        gameHint.Visible = gameHint.Text.Length > 0;
    }

    private bool CanPause => nes is not null || retro is not null;

    private void RunSelected() => Try(() =>
    {
        if (run.Enabled && game is { } chosen && selector.SelectedItem is Engine engine)
            StartGame(chosen, engine);
    });

    private void StartGame(GameInput chosen, Engine engine, bool preloadXboxShaders = false, bool standardXboxRenderer = false,
        string[]? xboxTitleArguments = null)
    {
        StopGame("Se încarcă jocul…");
        activeGame = chosen;
        activeEngine = engine;
        try
        {
            if (XboxSeriesProfiles.Contains(engine.Id))
            {
                var package = XboxSeriesTitle.FindPackage(chosen.Path)
                    ?? throw new InvalidDataException("Executabilul Scarlett nu a fost găsit.");
                var preferEnhanced = library.Preferences.XboxEnhancedRenderer && !standardXboxRenderer;
                var enhancedDirectory = library.Preferences.XboxEnhancedDirectory;
                var standalone = XboxSeriesSession.UsesLarpCity(package.Executable, preferEnhanced, enhancedDirectory);
                if (!standalone)
                    OpenPlayer(xbox: true);
                xboxSeries = new XboxSeriesSession(package, standalone ? 0 : video.Handle, engine.Id,
                    preloadXboxShaders, preferEnhanced, enhancedDirectory, xboxTitleArguments);
                timer.Interval = 32;
                timer.Start();
                RefreshState();
                return;
            }
            if (engine.Id == "nes")
                nes = Nes.Open(chosen.Path);
            else
            {
                retro = engine.Id == "psp"
                    ? new PspSession(chosen.Path, PspSession.DefaultComponentDirectory, SaveDirectory)
                    : new Ps2Session(chosen.Path, SaveDirectory, library.Preferences.Picture != PictureMode.Original);
                if (library.Preferences.Sound && Environment.GetEnvironmentVariable("UCE_MUTE_AUDIO") != "1")
                    audio = new WaveAudio((int)retro.AudioRate);
            }
            StartPlayback();
        }
        catch
        {
            StopGame("");
            throw;
        }
    }

    private void StartPlayback()
    {
        OpenPlayer(xbox: false);
        ClearInputs();
        lastFrame = -1 / RefreshHz;
        status.Text = "Joc în desfășurare.";
        clock.Restart();
        timer.Start();
        video.Focus();
        RefreshState();
        RenderTick();
    }

    private void StopGame(string message)
    {
        timer.Stop();
        timer.Interval = 8;
        clock.Stop();
        audio?.Dispose();
        audio = null;
        retro?.Dispose();
        retro = null;
        xboxSeries?.Dispose();
        xboxSeries = null;
        nes = null;
        video.Clear();
        ClosePlayer();
        status.Text = message;
        RefreshState();
    }

    private void TogglePause()
    {
        if (!CanPause)
            return;
        if (timer.Enabled)
        {
            timer.Stop();
            clock.Stop();
            audio?.Silence();
            status.Text = "Joc în pauză.";
        }
        else
        {
            clock.Start();
            timer.Start();
            status.Text = "Joc în desfășurare.";
            video.Focus();
        }
        playerWindow?.UpdateButtons(!timer.Enabled, retro is not null);
        RefreshState();
    }

    private void RenderTick()
    {
        if (xboxSeries is { } session)
        {
            playerWindow?.PollXboxKeys(!session.Enhanced);
            if (session.HasExited)
            {
                var code = session.ReportExit();
                if (!session.Standalone && (code is XboxSeriesSession.Restart or XboxSeriesSession.RestartWithPreload ||
                    session.Enhanced && code == XboxSeriesSession.UnsupportedBuild && XboxSeriesSession.StandardReady) &&
                    activeGame is { } input && activeEngine is { } engine)
                {
                    Try(() =>
                    {
                        var (next, args) = session.RestartGame(input);
                        StartGame(next, engine, code == XboxSeriesSession.RestartWithPreload,
                            standardXboxRenderer: !session.Enhanced || code == XboxSeriesSession.UnsupportedBuild, xboxTitleArguments: args);
                    });
                }
                else
                {
                    StopGame(code == 0 ? "Joc închis." : "Jocul s-a oprit. Găsești jurnalul în Ajutor.");
                }
            }
            else if (session.Fit(video.ClientSize, library.Preferences.XboxPicture))
                status.Text = $"Joc în desfășurare · Xbox Series {session.RendererName}";
            return;
        }
        if (!Playing)
            return;
        try
        {
            var now = clock.Elapsed.TotalSeconds;
            var frameTime = 1 / RefreshHz;
            lastFrame = Math.Max(lastFrame, now - 3 * frameTime);
            var frames = 0;
            var pad = now - lastFrame >= frameTime && playerWindow is { ContainsFocus: true } ? gamepad.Read() : default;
            var previousRetroFrame = retro?.RenderedFrames ?? 0;
            while (now - lastFrame >= frameTime && frames < 3)
            {
                if (retro is not null)
                {
                    var lx = Stick(1, 2);
                    var ly = Stick(4, 8);
                    retro.RunFrame((ushort)(retroInput | pad.Buttons), lx == 0 ? pad.LeftX : lx, ly == 0 ? pad.LeftY : ly,
                        pad.RightX, pad.RightY, pad.LeftTrigger, pad.RightTrigger);
                    audio?.Submit(retro.Audio);
                    if (retro.StopRequested)
                    {
                        StopGame(retro.CoreMessage ?? $"Joc {retro.Platform} închis.");
                        return;
                    }
                }
                else if (nes is not null)
                {
                    nes.SetButtons(0, (byte)(input[0] | pad.Nes));
                    nes.SetButtons(1, input[1]);
                    nes.RunFrame();
                }
                lastFrame += frameTime;
                frames++;
            }
            if (retro is not null && retro.RenderedFrames != previousRetroFrame)
                video.Display(retro.Rgb, retro.Width, retro.Height, retro.AspectRatio);
            else if (nes is not null && frames != 0)
                video.Display(nes.Rgb, Nes.Width, Nes.Height);
        }
        catch (InvalidDataException error)
        {
            StopGame(error.Message);
        }
    }

    private void ReadKey(KeyEventArgs e, bool down)
    {
        if (xboxSeries is not null)
            return;
        if (retro is not null)
        {
            ReadRetroKey(e, down);
            return;
        }
        var (port, bit) = e.KeyCode switch
        {
            Keys.Z => (0, 0), Keys.X => (0, 1), Keys.ShiftKey => (0, 2), Keys.RShiftKey => (0, 2),
            Keys.Enter => (0, 3), Keys.Up => (0, 4), Keys.Down => (0, 5), Keys.Left => (0, 6), Keys.Right => (0, 7),
            Keys.G => (1, 0), Keys.H => (1, 1), Keys.T => (1, 2), Keys.Y => (1, 3),
            Keys.W => (1, 4), Keys.S => (1, 5), Keys.A => (1, 6), Keys.D => (1, 7),
            _ => (-1, -1)
        };
        if (port < 0)
            return;
        input[port] = (byte)(down ? input[port] | (1 << bit) : input[port] & ~(1 << bit));
        e.SuppressKeyPress = true;
        e.Handled = true;
    }

    private void ReadRetroKey(KeyEventArgs e, bool down)
    {
        var button = e.KeyCode switch
        {
            Keys.Z => 0, Keys.A => 1, Keys.ShiftKey or Keys.RShiftKey => 2, Keys.Enter => 3,
            Keys.Up => 4, Keys.Down => 5, Keys.Left => 6, Keys.Right => 7,
            Keys.X => 8, Keys.S => 9, Keys.Q => 10, Keys.W => 11,
            Keys.E when retro?.Platform == "PS2" => 12, Keys.R when retro?.Platform == "PS2" => 13,
            _ => -1
        };
        int axis = e.KeyCode switch
        {
            Keys.J => 1, Keys.L => 2, Keys.I => 4, Keys.K => 8, _ => 0
        };
        if (button < 0 && axis == 0)
            return;
        if (button >= 0)
            retroInput = (ushort)(down ? retroInput | (1 << button) : retroInput & ~(1 << button));
        else
            retroStick = down ? retroStick | axis : retroStick & ~axis;
        e.SuppressKeyPress = true;
        e.Handled = true;
    }

    private short Stick(int negative, int positive) =>
        (short)(((retroStick & positive) != 0 ? 32767 : 0) - ((retroStick & negative) != 0 ? 32767 : 0));

    private void ClearInputs()
    {
        Array.Clear(input);
        retroInput = 0;
        retroStick = 0;
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or InvalidDataException or System.ComponentModel.Win32Exception
            or DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            status.Text = error.Message;
        }
    }

    private sealed class VideoCanvas : Control
    {
        private Bitmap? bitmap;
        private byte[] row = [];
        private bool hasFrame;
        private double displayAspect;
        internal PictureMode Picture;
        internal Bitmap? CaptureSnapshot() => hasFrame && bitmap is not null ? (Bitmap)bitmap.Clone() : null;

        internal VideoCanvas()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.Black;
            AccessibleName = "Imaginea jocului";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var settings = base.CreateParams;
                settings.Style |= 0x02000000; // WS_CLIPCHILDREN
                return settings;
            }
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter ||
            base.IsInputKey(keyData);

        internal void Display(ReadOnlySpan<byte> rgb, int width, int height, double aspect = 0)
        {
            displayAspect = aspect;
            if (bitmap is null || bitmap.Width != width || bitmap.Height != height)
            {
                bitmap?.Dispose();
                bitmap = new(width, height, PixelFormat.Format24bppRgb);
                row = new byte[width * 3];
            }
            var locked = bitmap.LockBits(new Rectangle(0, 0, width, height),
                ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                for (var y = 0; y < height; y++)
                {
                    var pixels = rgb.Slice(y * row.Length, row.Length);
                    for (var i = 0; i < row.Length; i += 3)
                    {
                        row[i] = pixels[i + 2];
                        row[i + 1] = pixels[i + 1];
                        row[i + 2] = pixels[i];
                    }
                    Marshal.Copy(row, 0, locked.Scan0 + locked.Stride * y, row.Length);
                }
            }
            finally { bitmap.UnlockBits(locked); }
            hasFrame = true;
            Invalidate();
        }

        internal void Clear()
        {
            hasFrame = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!hasFrame || bitmap is null)
            {
                TextRenderer.DrawText(e.Graphics, "Se pregătește imaginea…", Font, ClientRectangle, Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            var aspect = displayAspect > 0 ? displayAspect : (double)bitmap.Width / bitmap.Height;
            var target = PictureLayout.Fit(ClientSize, aspect, Picture);
            e.Graphics.CompositingMode = CompositingMode.SourceCopy;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (!target.IsEmpty)
                e.Graphics.DrawImage(bitmap, target);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                bitmap?.Dispose();
            base.Dispose(disposing);
        }
    }
}
