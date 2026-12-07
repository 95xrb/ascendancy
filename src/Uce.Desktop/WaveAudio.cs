using System.Runtime.InteropServices;

namespace Uce;

internal sealed class WaveAudio : IDisposable
{
    private const uint Done = 1;
    private const int BufferSamples = 8192;
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<WaveHeader>();

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormat
    {
        internal ushort Format, Channels;
        internal uint SamplesPerSecond, BytesPerSecond;
        internal ushort BlockAlign, BitsPerSample, ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        internal nint Data;
        internal uint Length, BytesRecorded;
        internal nuint User;
        internal uint Flags, Loops;
        internal nint Next;
        internal nuint Reserved;
    }

    private sealed class Buffer : IDisposable
    {
        internal readonly short[] Samples = new short[BufferSamples];
        internal readonly nint Header = Marshal.AllocHGlobal((int)HeaderSize);
        internal GCHandle Pinned;
        internal bool Prepared;

        internal Buffer() => Pinned = GCHandle.Alloc(Samples, GCHandleType.Pinned);

        public void Dispose()
        {
            Marshal.FreeHGlobal(Header);
            Pinned.Free();
        }
    }

    private readonly Buffer[] buffers = Enumerable.Range(0, 6).Select(_ => new Buffer()).ToArray();
    private nint handle;
    private bool disposed;

    internal WaveAudio(int rate)
    {
        WaveFormat format = new()
        {
            Format = 1, Channels = 2, SamplesPerSecond = (uint)rate, BytesPerSecond = (uint)rate * 4,
            BlockAlign = 4, BitsPerSample = 16
        };
        if (WaveOutOpen(out handle, uint.MaxValue, ref format, 0, 0, 0) != 0)
            handle = 0;
    }

    internal void Submit(ReadOnlySpan<short> samples)
    {
        if (handle == 0 || samples.IsEmpty)
            return;
        foreach (var buffer in buffers)
        {
            if (!Release(buffer))
                continue;
            int length = Math.Min(samples.Length, BufferSamples);
            samples[..length].CopyTo(buffer.Samples);
            WaveHeader header = new() { Data = buffer.Pinned.AddrOfPinnedObject(), Length = (uint)length * 2 };
            Marshal.StructureToPtr(header, buffer.Header, false);
            if (WaveOutPrepareHeader(handle, buffer.Header, HeaderSize) != 0)
                return;
            buffer.Prepared = true;
            if (WaveOutWrite(handle, buffer.Header, HeaderSize) != 0)
            {
                WaveOutUnprepareHeader(handle, buffer.Header, HeaderSize);
                buffer.Prepared = false;
                return;
            }
            samples = samples[length..];
            if (samples.IsEmpty)
                return;
        }
    }

    private bool Release(Buffer buffer)
    {
        if (!buffer.Prepared)
            return true;
        if ((Marshal.PtrToStructure<WaveHeader>(buffer.Header).Flags & Done) == 0 ||
            WaveOutUnprepareHeader(handle, buffer.Header, HeaderSize) != 0)
            return false;
        buffer.Prepared = false;
        return true;
    }

    internal void Silence()
    {
        if (handle != 0)
            WaveOutReset(handle);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Silence();
        foreach (var buffer in buffers)
        {
            if (Release(buffer))
                buffer.Dispose();
        }
        if (handle != 0)
        {
            WaveOutClose(handle);
            handle = 0;
        }
    }

    [DllImport("winmm.dll", EntryPoint = "waveOutOpen")]
    private static extern uint WaveOutOpen(out nint handle, uint device, ref WaveFormat format,
        nint callback, nint instance, uint flags);
    [DllImport("winmm.dll", EntryPoint = "waveOutPrepareHeader")]
    private static extern uint WaveOutPrepareHeader(nint handle, nint header, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutUnprepareHeader")]
    private static extern uint WaveOutUnprepareHeader(nint handle, nint header, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutWrite")]
    private static extern uint WaveOutWrite(nint handle, nint header, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutReset")]
    private static extern uint WaveOutReset(nint handle);
    [DllImport("winmm.dll", EntryPoint = "waveOutClose")]
    private static extern uint WaveOutClose(nint handle);
}
