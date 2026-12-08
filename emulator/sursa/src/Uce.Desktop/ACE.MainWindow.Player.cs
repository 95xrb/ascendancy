using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;

namespace Uce;

internal sealed partial class MainWindow
{
    private readonly Gamepad gamepad = new();
    private GameWindow? playerWindow;
    private GameInput? activeGame;
    private Engine? activeEngine;

    private void OpenPlayer(bool xbox)
    {
        var picture = xbox ? library.Preferences.XboxPicture : library.Preferences.Picture;
        var window = new GameWindow(video, library.Describe(activeGame!).Title, picture, xbox);
        playerWindow = window;
        window.StopRequested += () => StopGame("Emulare oprită.");
        window.PauseRequested += TogglePause;
        window.CaptureRequested += CaptureFrame;
        window.SaveRequested += SaveState;
        window.LoadRequested += LoadState;
        window.RestartRequested += () =>
        {
            if (activeGame is { } input && activeEngine is { } engine)
                Try(() => StartGame(input, engine));
        };
        window.PictureChanged += mode =>
        {
            if (xbox)
                library.Preferences.XboxPicture = mode;
            else
                library.Preferences.Picture = mode;
            video.Picture = mode;
            video.Invalidate();
            xboxSeries?.Fit(video.ClientSize, mode);
            SaveLibrary();
        };
        video.Picture = picture;
        window.Deactivate += (_, _) => ClearInputs();
        window.UpdateButtons(false, retro is not null);
        window.Open(this);
    }

    private void ShowPlayerWindow()
    {
        if (playerWindow is { } window)
        {
            window.Activate();
            window.FocusGame();
        }
        else if (xboxSeries is { Standalone: true } session)
            session.ActivateWindow();
    }

    private void ClosePlayer()
    {
        var closing = playerWindow;
        playerWindow = null;
        closing?.Release();
        activeGame = null;
        activeEngine = null;
    }

    private void CaptureFrame() => Try(() =>
    {
        using var frame = video.CaptureSnapshot();
        if (frame is null)
            return;
        var directory = PlayerStorage("capturi");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + ".png");
        frame.Save(file, ImageFormat.Png);
        status.Text = "Captură salvată în " + directory;
    });

    private string PlayerStorage(string folder)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            (activeGame?.Path ?? "").ToUpperInvariant())))[..20];
        return Path.Combine(SaveDirectory, folder, activeEngine?.Id ?? "uce", key);
    }

    private string StatePath() => Path.Combine(PlayerStorage("stari"), $"slot-{playerWindow?.StateSlot ?? 1}.bin");

    private void SaveState() => Try(() =>
    {
        if (retro is null)
            return;
        var path = StatePath();
        var data = retro.SaveState();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
        status.Text = $"Stare salvată în slotul {playerWindow?.StateSlot}.";
    });

    private void LoadState() => Try(() =>
    {
        if (retro is null)
            return;
        var path = StatePath();
        if (!File.Exists(path))
            throw new FileNotFoundException("Slotul selectat este gol.");
        var file = new FileInfo(path);
        if (file.Length is <= 0 or > 128 * 1024 * 1024)
            throw new InvalidDataException("Fișierul de stare are o dimensiune invalidă.");
        audio?.Silence();
        retro.LoadState(File.ReadAllBytes(path));
        status.Text = $"Stare încărcată din slotul {playerWindow?.StateSlot}.";
    });

    private void ShowController()
    {
        using var dialog = CreateDialog("Controler", new Size(460, 218));
        var info = LabelFor("", 11, Frappe.Text);
        info.Padding = new Padding(16);
        dialog.Controls.Add(info);
        var selection = new ComboBox { Dock = DockStyle.Top, AccessibleName = "Controler preferat" };
        Frappe.StyleCombo(selection);
        selection.Items.Add("Detectare automată");
        selection.Items.AddRange(gamepad.ConnectedNames().Cast<object>().ToArray());
        selection.SelectedIndex = gamepad.Preference is { } preferred ? Math.Max(0, selection.Items.IndexOf(preferred)) : 0;
        selection.SelectedIndexChanged += (_, _) =>
        {
            gamepad.Preference = selection.SelectedIndex > 0 ? selection.SelectedItem as string : null;
            library.Preferences.Controller = gamepad.Preference;
            SaveLibrary();
        };
        dialog.Controls.Add(selection);
        using var poll = new System.Windows.Forms.Timer { Interval = 120 };
        void Update()
        {
            var pad = gamepad.Read();
            info.Text = gamepad.Name is { } name
                ? $"{name}\n\nButoane   {pad.Buttons:X4}\nStick stânga   {pad.LeftX} , {pad.LeftY}\nStick dreapta   {pad.RightX} , {pad.RightY}"
                : "Niciun controler detectat. Conectează unul prin USB sau Bluetooth.";
        }
        poll.Tick += (_, _) => Update();
        Update();
        poll.Start();
        dialog.ShowDialog(this);
    }
}
