using System.Runtime.InteropServices;

namespace Uce;

internal readonly record struct PadState(ushort Buttons, short LeftX, short LeftY, short RightX, short RightY,
    short LeftTrigger, short RightTrigger)
{
    internal byte Nes => (byte)(((Buttons & 0x001) != 0 ? 1 : 0) |
        ((Buttons & 0x100) != 0 ? 2 : 0) | (Buttons & 0xfc));
}

internal sealed class Gamepad : IDisposable
{
    private const uint GamepadInit = 0x2000;
    private bool initialized, useSdl;
    private nint device;
    private long nextProbe;
    private string? preference;
    internal string? Name { get; private set; }

    internal string? Preference
    {
        get => preference;
        set
        {
            if (preference == value)
                return;
            preference = value;
            if (device != 0)
                SDL_CloseGamepad(device);
            device = 0;
            nextProbe = 0;
        }
    }

    internal PadState Read()
    {
        if (!initialized)
        {
            initialized = true;
            try { useSdl = SDL_InitSubSystem(GamepadInit) != 0; }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { }
        }
        if (useSdl)
        {
            SDL_UpdateGamepads();
            if (device != 0 && SDL_GamepadConnected(device) == 0)
            {
                SDL_CloseGamepad(device);
                device = 0;
            }
            if (device == 0 && Environment.TickCount64 >= nextProbe)
            {
                nextProbe = Environment.TickCount64 + 500;
                var ids = SDL_GetGamepads(out var count);
                if (ids != 0)
                {
                    try
                    {
                        uint fallback = 0;
                        for (var index = 0; index < count; index++)
                        {
                            var id = unchecked((uint)Marshal.ReadInt32(ids, index * sizeof(uint)));
                            if (fallback == 0)
                                fallback = id;
                            if (preference is null || Marshal.PtrToStringUTF8(SDL_GetGamepadNameForID(id)) == preference)
                            {
                                device = SDL_OpenGamepad(id);
                                if (device != 0)
                                    break;
                            }
                        }
                        if (device == 0 && fallback != 0)
                            device = SDL_OpenGamepad(fallback);
                    }
                    finally { SDL_free(ids); }
                }
            }
            if (device != 0)
            {
                Name = Marshal.PtrToStringUTF8(SDL_GetGamepadName(device)) ?? "Controler SDL";
                ReadOnlySpan<int> buttonIds = [0, 8, 1, 9, 2, -1, 3, 14, 15, 10, 11, 4, 5, 6, 7];
                ushort buttons = 0;
                for (var button = 0; button < buttonIds.Length; button++)
                    if (buttonIds[button] >= 0 && SDL_GetGamepadButton(device, button) != 0)
                        buttons |= (ushort)(1 << buttonIds[button]);
                var left = SDL_GetGamepadAxis(device, 4);
                var right = SDL_GetGamepadAxis(device, 5);
                return MakeState(buttons, SDL_GetGamepadAxis(device, 0), SDL_GetGamepadAxis(device, 1),
                    SDL_GetGamepadAxis(device, 2), SDL_GetGamepadAxis(device, 3), left, right);
            }
        }

        for (uint port = 0; port < 4; port++)
        {
            if (XInputGetState(port, out var state) != 0)
                continue;
            Name = $"Controler XInput {port + 1}";
            return ConvertXInput(state.Buttons, state.LeftX, state.LeftY, state.RightX, state.RightY,
                state.LeftTrigger, state.RightTrigger);
        }
        Name = null;
        return default;
    }

    internal static PadState ConvertXInput(ushort buttons, short lx, short ly, short rx, short ry, byte lt, byte rt)
    {
        ReadOnlySpan<int> map = [4, 5, 6, 7, 3, 2, 14, 15, 10, 11, -1, -1, 0, 8, 1, 9];
        ushort retro = 0;
        for (var index = 0; index < map.Length; index++)
            if (map[index] >= 0 && (buttons & (1 << index)) != 0)
                retro |= (ushort)(1 << map[index]);
        return MakeState(retro, lx, Invert(ly), rx, Invert(ry), (short)(lt * 32767 / 255), (short)(rt * 32767 / 255));
    }

    internal string[] ConnectedNames()
    {
        _ = Read();
        if (!useSdl)
            return Name is null ? [] : [Name];
        var result = new List<string>();
        var ids = SDL_GetGamepads(out var count);
        if (ids == 0)
            return [];
        try
        {
            for (var index = 0; index < count; index++)
                if (Marshal.PtrToStringUTF8(SDL_GetGamepadNameForID(unchecked((uint)Marshal.ReadInt32(ids, index * sizeof(uint))))) is { } name)
                    result.Add(name);
            return result.Distinct().ToArray();
        }
        finally { SDL_free(ids); }
    }

    private static short Invert(short value) => (short)Math.Clamp(-(int)value, short.MinValue, short.MaxValue);
    private static short Deadzone(short value) => Math.Abs((int)value) < 3500 ? (short)0 : value;

    private static PadState MakeState(ushort buttons, short lx, short ly, short rx, short ry, short lt, short rt)
    {
        if (lt > 3500) buttons |= 1 << 12;
        if (rt > 3500) buttons |= 1 << 13;
        return new(buttons, Deadzone(lx), Deadzone(ly), Deadzone(rx), Deadzone(ry), lt, rt);
    }

    public void Dispose()
    {
        if (device != 0)
            SDL_CloseGamepad(device);
        if (useSdl)
            SDL_QuitSubSystem(GamepadInit);
        device = 0;
        useSdl = false;
        initialized = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        internal uint Packet;
        internal ushort Buttons;
        internal byte LeftTrigger, RightTrigger;
        internal short LeftX, LeftY, RightX, RightY;
    }

    [DllImport("xinput1_4.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint XInputGetState(uint index, out XInputState state);

    private const string Sdl = "SDL3.dll";
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern byte SDL_InitSubSystem(uint flags);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern void SDL_QuitSubSystem(uint flags);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern void SDL_UpdateGamepads();
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern nint SDL_GetGamepads(out int count);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern void SDL_free(nint value);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern nint SDL_OpenGamepad(uint id);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern void SDL_CloseGamepad(nint gamepad);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern byte SDL_GamepadConnected(nint gamepad);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern nint SDL_GetGamepadName(nint gamepad);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern nint SDL_GetGamepadNameForID(uint instance);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern byte SDL_GetGamepadButton(nint gamepad, int button);
    [DllImport(Sdl, CallingConvention = CallingConvention.Cdecl)] private static extern short SDL_GetGamepadAxis(nint gamepad, int axis);
}
