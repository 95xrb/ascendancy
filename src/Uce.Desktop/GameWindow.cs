using System.Runtime.InteropServices;

namespace Uce;

internal enum PictureMode { Original, Wide, Fill }

internal static class PictureLayout
{
    internal static Rectangle Fit(Size canvas, double aspect, PictureMode mode)
    {
        if (canvas.Width <= 0 || canvas.Height <= 0)
            return Rectangle.Empty;
        if (mode == PictureMode.Fill)
            return new Rectangle(Point.Empty, canvas);
        if (mode == PictureMode.Wide)
            aspect = 16d / 9;
        var width = Math.Min(canvas.Width, Math.Max(1, (int)Math.Round(canvas.Height * aspect)));
        var height = Math.Min(canvas.Height, Math.Max(1, (int)Math.Round(width / aspect)));
        return new((canvas.Width - width) / 2, (canvas.Height - height) / 2, width, height);
    }
}

internal sealed class GameWindow : Form
{
    private readonly MenuStrip menu;
    private readonly Control surface;
    private readonly ToolStripMenuItem pauseItem, captureItem, saveItem, loadItem;
    private Rectangle windowed;
    private int style;
    private PictureMode mode;
    private bool detached, f11Down, f7Down;
    internal int StateSlot { get; private set; } = 1;
    internal bool Fullscreen { get; private set; }
    internal bool Xbox { get; }
    internal event Action? StopRequested;
    internal event Action? PauseRequested;
    internal event Action? CaptureRequested;
    internal event Action? RestartRequested;
    internal event Action? SaveRequested;
    internal event Action? LoadRequested;
    internal event Action<PictureMode>? PictureChanged;

    internal GameWindow(Control surface, string title, PictureMode initialMode, bool xbox)
    {
        this.surface = surface;
        Xbox = xbox;
        mode = initialMode;
        Text = title + " · ACE";
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        ForeColor = AceTheme.Text;
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(400, 300);
        menu = new MenuStrip { BackColor = AceTheme.Crust, ForeColor = AceTheme.Text, Renderer = new AceTheme.MenuRenderer() };
        var session = new ToolStripMenuItem("Joc");
        pauseItem = Item("Pauză", () => PauseRequested?.Invoke(), "F9");
        captureItem = Item("Captură PNG", () => CaptureRequested?.Invoke(), "F8");
        saveItem = Item("Salvează starea", () => SaveRequested?.Invoke(), "F2");
        loadItem = Item("Încarcă starea", () => LoadRequested?.Invoke(), "F4");
        var slots = new ToolStripMenuItem("Slot de stare");
        for (var index = 1; index <= 5; index++)
        {
            var number = index;
            slots.DropDownItems.Add(Item($"Slot {number}", () => StateSlot = number));
        }
        slots.DropDownOpening += (_, _) =>
        {
            for (var index = 0; index < slots.DropDownItems.Count; index++)
                ((ToolStripMenuItem)slots.DropDownItems[index]).Checked = index + 1 == StateSlot;
        };
        slots.Enabled = !xbox;
        session.DropDownItems.AddRange([pauseItem, Item("Repornește jocul", () => RestartRequested?.Invoke()),
            captureItem, slots, saveItem, loadItem, new ToolStripSeparator(),
            Item("Oprește jocul", () => StopRequested?.Invoke())]);
        var display = new ToolStripMenuItem("Imagine");
        var choices = new ToolStripMenuItem[3];
        var names = new[] { "Proporții originale", "Format 16:9", "Umple monitorul" };
        for (var index = 0; index < choices.Length; index++)
        {
            var selected = (PictureMode)index;
            choices[index] = Item(names[index], () => SetPicture(selected));
        }
        display.DropDownOpening += (_, _) =>
        {
            for (var index = 0; index < choices.Length; index++)
                choices[index].Checked = index == (int)mode;
        };
        display.DropDownItems.AddRange(choices);
        display.DropDownItems.Add(new ToolStripSeparator());
        display.DropDownItems.Add(Item("Schimbă proporțiile", CyclePicture, "F7"));
        display.DropDownItems.Add(Item("Comută ecran complet", ToggleFullscreen, "F11"));
        menu.Items.AddRange([session, display]);
        MainMenuStrip = menu;
        surface.Dock = DockStyle.Fill;
        Controls.Add(surface);
        Controls.Add(menu);
        UpdateButtons(false, false);
    }

    internal void Open(Form owner)
    {
        var screen = Screen.FromHandle(owner.Handle).Bounds;
        var width = Math.Min(1200, screen.Width - 80);
        var height = Math.Min(780, screen.Height - 80);
        Bounds = new(screen.Left + (screen.Width - width) / 2, screen.Top + (screen.Height - height) / 2, width, height);
        Opacity = owner.Opacity;
        Show(owner);
        SetFullscreen(true);
        FocusGame();
    }

    internal void UpdateButtons(bool paused, bool stateSupported)
    {
        pauseItem.Enabled = !Xbox;
        pauseItem.Text = paused ? "Continuă" : "Pauză";
        captureItem.Enabled = !Xbox;
        saveItem.Enabled = loadItem.Enabled = stateSupported;
    }

    internal void FocusGame() => surface.Focus();

    internal void PollXboxKeys(bool cyclePictureOnF7)
    {
        if (GetForegroundWindow() != Handle)
        {
            f11Down = f7Down = false;
            return;
        }
        var pressed = GetAsyncKeyState((int)Keys.F11) < 0;
        if (pressed && !f11Down)
            ToggleFullscreen();
        f11Down = pressed;
        pressed = GetAsyncKeyState((int)Keys.F7) < 0;
        if (cyclePictureOnF7 && pressed && !f7Down)
            CyclePicture();
        f7Down = pressed;
    }

    internal void ToggleFullscreen() => SetFullscreen(!Fullscreen);

    private void CyclePicture() => SetPicture((PictureMode)(((int)mode + 1) % 3));

    private void SetPicture(PictureMode next)
    {
        mode = next;
        PictureChanged?.Invoke(mode);
    }

    private void SetFullscreen(bool enabled)
    {
        if (enabled == Fullscreen)
            return;
        Fullscreen = enabled;
        menu.Visible = !enabled;
        if (enabled)
        {
            var monitor = Screen.FromHandle(Handle).Bounds;
            windowed = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            WindowState = FormWindowState.Normal;
            style = GetWindowLong(Handle, -16);
            SetWindowLong(Handle, -16, style & ~0x00C40000);
            SetBoundsWithFrame(monitor);
        }
        else
        {
            SetWindowLong(Handle, -16, style);
            SetBoundsWithFrame(windowed);
        }
        FocusGame();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AceTheme.StyleCaption(Handle);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (!Xbox)
        {
            switch (key)
            {
                case Keys.F11: ToggleFullscreen(); return true;
                case Keys.F7: CyclePicture(); return true;
                case Keys.Escape when Fullscreen: SetFullscreen(false); return true;
                case Keys.F9: PauseRequested?.Invoke(); return true;
                case Keys.F8: CaptureRequested?.Invoke(); return true;
                case Keys.F2 when saveItem.Enabled: SaveRequested?.Invoke(); return true;
                case Keys.F4 when loadItem.Enabled: LoadRequested?.Invoke(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!detached && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            BeginInvoke(() => StopRequested?.Invoke());
        }
        base.OnFormClosing(e);
    }

    internal void Release()
    {
        detached = true;
        Controls.Remove(surface);
        Dispose();
    }

    private void SetBoundsWithFrame(Rectangle bounds) =>
        SetWindowPos(Handle, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0224);

    private static ToolStripMenuItem Item(string title, Action execute, string key = "")
    {
        var item = new ToolStripMenuItem(title) { ShortcutKeyDisplayString = key };
        item.Click += (_, _) => execute();
        return item;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint handle, int index, int value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
