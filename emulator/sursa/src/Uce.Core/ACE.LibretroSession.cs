using System.Runtime.InteropServices;

namespace Uce;

public abstract class LibretroSession : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint ApiVersion();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Procedure();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetCallback(nint callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetController(uint port, uint device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool LoadGame(ref GameInfo game);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GetAvInfo(out AvInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool EnvironmentCallback(uint command, nint data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void VideoCallback(nint data, uint width, uint height, nuint pitch);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void AudioCallback(short left, short right);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint AudioBatchCallback(nint data, nuint frames);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate short InputCallback(uint port, uint device, uint index, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void LogCallback(int level, nint format, nint category, nint message);

    [StructLayout(LayoutKind.Sequential)]
    private struct GameInfo
    {
        internal nint Path, Data;
        internal nuint Size;
        internal nint Metadata;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Geometry
    {
        internal uint Width, Height, MaxWidth, MaxHeight;
        internal float AspectRatio;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AvInfo
    {
        internal Geometry Geometry;
        internal double Fps, AudioRate;
    }

    private readonly List<Delegate> callbacks = [];
    private readonly List<nint> strings = [];
    private readonly Dictionary<string, nint> variables = new(StringComparer.Ordinal);
    private readonly short[] audio = new short[32768];
    private readonly nint libraryPath, systemPath, savePath;
    private readonly nint logCallback;
    public string Platform { get; }
    private nint library;
    private Procedure? run, deinit, unload;
    private byte[] pixels = [], sourceRow = [];
    private int pixelFormat, audioLength;
    private bool initialized, loaded;
    private ushort joypad;
    private short analogX, analogY, rightX, rightY, leftTrigger, rightTrigger;
    private Exception? callbackError;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public double AspectRatio { get; private set; }
    public double RefreshHz { get; private set; } = 60;
    public double AudioRate { get; private set; } = 44100;
    public long RenderedFrames { get; private set; }
    public bool StopRequested { get; private set; }
    public string? CoreMessage { get; private set; }
    public ReadOnlySpan<byte> Rgb => pixels;
    public ReadOnlySpan<short> Audio => audio.AsSpan(0, audioLength);

    protected LibretroSession(string contentPath, string libraryFile, string systemDirectory,
        string saveDirectory, string platform, IReadOnlyDictionary<string, string> options)
    {
        Platform = platform;
        contentPath = Path.GetFullPath(contentPath);
        if (!File.Exists(contentPath))
            throw new FileNotFoundException($"Alege fișierul {Platform} care trebuie pornit.", contentPath);
        Directory.CreateDirectory(saveDirectory);

        try
        {
            libraryPath = Utf8(Path.GetFullPath(libraryFile));
            systemPath = Utf8(Path.GetFullPath(systemDirectory));
            savePath = Utf8(Path.GetFullPath(saveDirectory));
            library = NativeLibrary.Load(Marshal.PtrToStringUTF8(libraryPath)!);
            if (Export<ApiVersion>("retro_api_version")() != 1)
                throw new InvalidDataException("Versiune libretro incompatibilă.");
            run = Export<Procedure>("retro_run");
            unload = Export<Procedure>("retro_unload_game");
            deinit = Export<Procedure>("retro_deinit");
            var init = Export<Procedure>("retro_init");
            var load = Export<LoadGame>("retro_load_game");
            var info = Export<GetAvInfo>("retro_get_system_av_info");

            foreach (var (key, value) in options)
                SetVariable(key, value);
            LogCallback logger = Log;
            callbacks.Add(logger);
            logCallback = Marshal.GetFunctionPointerForDelegate(logger);
            Register("retro_set_environment", (EnvironmentCallback)EnvironmentCall);
            Register("retro_set_video_refresh", (VideoCallback)ReceiveVideo);
            Register("retro_set_audio_sample", (AudioCallback)ReceiveSample);
            Register("retro_set_audio_sample_batch", (AudioBatchCallback)ReceiveAudio);
            Register("retro_set_input_poll", (Procedure)(() => { }));
            Register("retro_set_input_state", (InputCallback)ReadInput);

            init();
            initialized = true;
            Export<SetController>("retro_set_controller_port_device")(0, 1);
            GameInfo game = new() { Path = Utf8(contentPath) };
            loaded = load(ref game);
            CheckCallbackError();
            if (!loaded)
                throw new InvalidDataException(CoreMessage ?? $"Nucleul {Platform} nu a putut încărca jocul.");
            info(out var av);
            SetTiming(av);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void RunFrame(ushort buttons = 0, short stickX = 0, short stickY = 0) =>
        RunFrame(buttons, stickX, stickY, 0, 0, 0, 0);

    public void RunFrame(ushort buttons, short stickX, short stickY, short secondaryX, short secondaryY,
        short leftPressure, short rightPressure)
    {
        ObjectDisposedException.ThrowIf(library == 0, this);
        joypad = buttons;
        analogX = stickX;
        analogY = stickY;
        rightX = secondaryX;
        rightY = secondaryY;
        leftTrigger = leftPressure;
        rightTrigger = rightPressure;
        audioLength = 0;
        run!();
        CheckCallbackError();
    }

    public bool CanSaveState => library != 0 && Export<StateSize>("retro_serialize_size")() is > 0 and <= 128 * 1024 * 1024;

    public byte[] SaveState()
    {
        ObjectDisposedException.ThrowIf(library == 0, this);
        var size = Export<StateSize>("retro_serialize_size")();
        if (size is 0 or > 128 * 1024 * 1024)
            throw new InvalidOperationException("Nucleul nu oferă o stare salvabilă în acest moment.");
        var data = new byte[(int)size];
        if (!Export<StateOperation>("retro_serialize")(data, size))
            throw new InvalidOperationException("Nucleul nu a putut salva starea.");
        return data;
    }

    public void LoadState(byte[] data)
    {
        ObjectDisposedException.ThrowIf(library == 0, this);
        if (!Export<StateOperation>("retro_unserialize")(data, (nuint)data.Length))
            throw new InvalidDataException("Nucleul a respins această stare.");
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint StateSize();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool StateOperation([In, Out] byte[] data, nuint size);

    private void CheckCallbackError()
    {
        if (callbackError is not null)
            throw new InvalidDataException($"Eroare în transferul de date din nucleul {Platform}.", callbackError);
    }

    private void SetTiming(AvInfo av)
    {
        SetGeometry(av.Geometry);
        if (av.Fps is >= 10 and <= 240) RefreshHz = av.Fps;
        if (av.AudioRate is >= 8000 and <= 192000) AudioRate = av.AudioRate;
    }

    private void SetGeometry(Geometry geometry)
    {
        AspectRatio = geometry.AspectRatio is >= 0.5f and <= 4f ? geometry.AspectRatio : 0;
    }

    private T Export<T>(string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

    private void Register(string name, Delegate callback)
    {
        callbacks.Add(callback);
        Export<SetCallback>(name)(Marshal.GetFunctionPointerForDelegate(callback));
    }

    private nint Utf8(string value)
    {
        nint pointer = Marshal.StringToCoTaskMemUTF8(value);
        strings.Add(pointer);
        return pointer;
    }

    private void SetVariable(string key, string value) => variables[key] = Utf8(value);

    private bool EnvironmentCall(uint command, nint data)
    {
        try
        {
            if (command == (51u | 0x10000)) // GET_INPUT_BITMASKS accepts a null data pointer.
                return true;
            if (command == 7) // SHUTDOWN
            {
                StopRequested = true;
                return true;
            }
            if (data == 0)
                return false;
            switch (command)
            {
                case 3: // CAN_DUPE
                case 74: // JIT_CAPABLE
                    Marshal.WriteByte(data, 1);
                    return true;
                case 6: // SET_MESSAGE
                case 60: // SET_MESSAGE_EXT
                    CoreMessage = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data));
                    return true;
                case 9: Marshal.WriteIntPtr(data, systemPath); return true;
                case 10: // SET_PIXEL_FORMAT
                    var format = Marshal.ReadInt32(data);
                    if (format is < 0 or > 2)
                        return false;
                    pixelFormat = format;
                    return true;
                case 11: // INPUT_DESCRIPTORS
                case 35: // CONTROLLER_INFO
                    return true;
                case 37: // SET_GEOMETRY
                    SetGeometry(Marshal.PtrToStructure<Geometry>(data));
                    return true;
                case 15: return ReadVariable(data);
                case 16: ReadDefaults(data); return true;
                case 17: Marshal.WriteByte(data, 0); return true;
                case 19: Marshal.WriteIntPtr(data, libraryPath); return true;
                case 27: Marshal.WriteIntPtr(data, logCallback); return true;
                case 31: Marshal.WriteIntPtr(data, savePath); return true;
                case 32: SetTiming(Marshal.PtrToStructure<AvInfo>(data)); return true;
                case 39: // English guest language
                case 52: // Core options API v0
                    Marshal.WriteInt32(data, 0);
                    return true;
                case 47 | 0x10000: Marshal.WriteInt32(data, 3); return true; // Audio and video.
                case 59: Marshal.WriteInt32(data, 1); return true; // Core messages API.
                default:
                    return false;
            }
        }
        catch (Exception error)
        {
            callbackError = error;
            return false;
        }
    }

    private void Log(int level, nint format, nint category, nint message)
    {
        // PPSSPP's native bridge emits its formatted messages through "[%s] %s".
        // Other format strings are left untouched because the libretro callback is variadic.
        try
        {
            if (level < 3 && Environment.GetEnvironmentVariable("UCE_RETRO_LOG") != "1")
                return;
            var line = Marshal.PtrToStringUTF8(format);
            if (Platform == "PSP" && line == "[%s] %s")
                line = $"[{Marshal.PtrToStringUTF8(category)}] {Marshal.PtrToStringUTF8(message)}";
            if (level >= 3)
                CoreMessage = line;
            if (Environment.GetEnvironmentVariable("UCE_RETRO_LOG") == "1")
                Console.Error.WriteLine(line);
        }
        catch (Exception error)
        {
            callbackError = error;
        }
    }

    private bool ReadVariable(nint data)
    {
        var name = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data));
        Marshal.WriteIntPtr(data, IntPtr.Size, 0);
        if (name is null || !variables.TryGetValue(name, out var value))
            return false;
        Marshal.WriteIntPtr(data, IntPtr.Size, value);
        return true;
    }

    private void ReadDefaults(nint data)
    {
        for (int offset = 0; offset < 1024 * IntPtr.Size * 2; offset += 2 * IntPtr.Size)
        {
            var name = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data, offset));
            if (name is null)
                return;
            if (variables.ContainsKey(name))
                continue;
            var text = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data, offset + IntPtr.Size));
            var start = text?.IndexOf(';') ?? -1;
            if (start < 0)
                continue;
            var end = text!.IndexOf('|', start + 1);
            var value = end < 0 ? text[(start + 1)..] : text[(start + 1)..end];
            SetVariable(name, value.Trim());
        }
    }

    private short ReadInput(uint port, uint device, uint index, uint id)
    {
        if (port != 0)
            return 0;
        if (device == 1 && id == 256)
            return unchecked((short)joypad);
        if (device == 1 && id < 16)
            return (short)((joypad >> (int)id) & 1);
        if ((device & 0xff) == 5)
            return (index, id) switch
            {
                (0, 0) => analogX, (0, 1) => analogY,
                (1, 0) => rightX, (1, 1) => rightY,
                (2, 12) => leftTrigger, (2, 13) => rightTrigger,
                (2, < 16) when (joypad & (1 << (int)id)) != 0 => short.MaxValue,
                _ => 0
            };
        return 0;
    }

    private void ReceiveVideo(nint data, uint columns, uint rows, nuint pitch)
    {
        if (data == 0) // Duplicate the previous frame.
            return;
        try
        {
            if (data == -1 || columns is < 1 or > 2048 || rows is < 1 or > 2048 ||
                pitch > 1024 * 1024)
                throw new InvalidDataException($"Format video {Platform} incompatibil.");
            var width = (int)columns;
            var height = (int)rows;
            var size = pixelFormat == 1 ? 4 : 2;
            if (pitch < (nuint)(width * size))
                throw new InvalidDataException($"Linie video {Platform} incompletă.");
            if (pixels.Length != width * height * 3)
                pixels = new byte[width * height * 3];
            if (sourceRow.Length != width * size)
                sourceRow = new byte[width * size];
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(data + y * (int)pitch, sourceRow, 0, sourceRow.Length);
                var start = y * width * 3;
                if (size == 4)
                {
                    for (int x = 0; x < width; x++)
                    {
                        pixels[start++] = sourceRow[x * 4 + 2];
                        pixels[start++] = sourceRow[x * 4 + 1];
                        pixels[start++] = sourceRow[x * 4];
                    }
                }
                else
                {
                    for (int x = 0; x < width; x++)
                    {
                        int value = sourceRow[x * 2] | (sourceRow[x * 2 + 1] << 8);
                        int r = (value >> (pixelFormat == 2 ? 11 : 10)) & 31, b = value & 31;
                        int g = (value >> 5) & (pixelFormat == 2 ? 63 : 31);
                        pixels[start++] = (byte)((r << 3) | (r >> 2));
                        pixels[start++] = pixelFormat == 2 ? (byte)((g << 2) | (g >> 4)) : (byte)((g << 3) | (g >> 2));
                        pixels[start++] = (byte)((b << 3) | (b >> 2));
                    }
                }
            }
            Width = width;
            Height = height;
            RenderedFrames++;
        }
        catch (Exception error)
        {
            callbackError = error;
        }
    }

    private void ReceiveSample(short left, short right)
    {
        if (audioLength > audio.Length - 2)
            return;
        audio[audioLength++] = left;
        audio[audioLength++] = right;
    }

    private nuint ReceiveAudio(nint data, nuint frames)
    {
        if (data == 0 || frames == 0)
            return 0;
        try
        {
            var accepted = Math.Min((nuint)((audio.Length - audioLength) / 2), frames);
            var samples = (int)accepted * 2;
            Marshal.Copy(data, audio, audioLength, samples);
            audioLength += samples;
            return frames;
        }
        catch (Exception error)
        {
            callbackError = error;
            return 0;
        }
    }

    public void Dispose()
    {
        try
        {
            if (loaded)
            {
                loaded = false;
                unload!();
            }
        }
        finally
        {
            try
            {
                if (initialized)
                {
                    initialized = false;
                    deinit!();
                }
            }
            finally
            {
                if (library != 0)
                {
                    NativeLibrary.Free(library);
                    library = 0;
                }
                foreach (var pointer in strings)
                    Marshal.FreeCoTaskMem(pointer);
                strings.Clear();
                callbacks.Clear();
            }
        }
    }
}
