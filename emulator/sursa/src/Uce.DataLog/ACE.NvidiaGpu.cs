using System.Runtime.InteropServices;
using System.Text;

// NVIDIA NVML is optional and is loaded only from the Windows system directory.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
internal sealed class NvidiaGpu(nint device, string name) : IDisposable
{
    internal string Name { get; } = name;

    internal static NvidiaGpu? TryOpen()
    {
        try
        {
            if (Init() != 0)
                return null;
            var opened = false;
            try
            {
                if (GetHandle(0, out var device) != 0)
                    return null;
                var buffer = new byte[96];
                var length = GetName(device, buffer, (uint)buffer.Length) == 0 ? Array.IndexOf(buffer, (byte)0) : 0;
                var name = length > 0 ? Encoding.ASCII.GetString(buffer, 0, length) : "adaptor NVIDIA 0";
                opened = true;
                return new NvidiaGpu(device, name);
            }
            finally
            {
                if (!opened)
                    _ = Shutdown();
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return null;
        }
    }

    internal (uint? Usage, uint? Temperature, ulong? MemoryUsed, ulong? MemoryTotal) Read()
    {
        var haveMemory = GetMemory(device, out var memory) == 0;
        return (
            GetUtilization(device, out var utilization) == 0 ? utilization.Gpu : null,
            GetTemperature(device, 0, out var temperature) == 0 ? temperature : null,
            haveMemory ? memory.Used : null,
            haveMemory ? memory.Total : null);
    }

    public void Dispose() => _ = Shutdown();

    [StructLayout(LayoutKind.Sequential)]
    private struct Memory
    {
        internal ulong Total, Free, Used;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Utilization
    {
        internal uint Gpu, Memory;
    }

    [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Init();

    [DllImport("nvml.dll", EntryPoint = "nvmlShutdown", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Shutdown();

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GetHandle(uint index, out nint device);

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetName", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GetName(nint device, [Out] byte[] name, uint size);

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GetUtilization(nint device, out Utilization utilization);

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GetTemperature(nint device, uint sensor, out uint temperature);

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetMemoryInfo", CallingConvention = CallingConvention.Cdecl)]
    private static extern int GetMemory(nint device, out Memory memory);
}
