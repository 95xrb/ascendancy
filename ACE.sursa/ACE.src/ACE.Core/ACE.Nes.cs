// NROM mapping and timing follow the original UCE implementation.
// See licenses/fogleman-nes-MIT.txt for upstream attribution.
namespace Uce;

internal sealed record Cartridge(byte[] Prg, byte[] Chr, bool ChrRam, bool Vertical)
{
    internal static Cartridge Read(ReadOnlySpan<byte> image)
    {
        if (image.Length < 16 || !image[..4].SequenceEqual("NES\x1a"u8))
            throw new InvalidDataException("Antet iNES lipsește sau e incomplet.");
        if ((image[7] & 0x0f) != 0 || image[9..16].ContainsAnyExcept((byte)0))
            throw new InvalidDataException("Nucleul acceptă doar iNES 1.0 NTSC.");
        if (((image[6] | image[7]) & 0xf0) != 0)
            throw new InvalidDataException("Nucleul acceptă doar mapper 0 (NROM).");
        if ((image[6] & 0x0e) != 0 || image[8] > 1)
            throw new InvalidDataException("Trainerul, bateria, four-screen și PRG RAM extins nu sunt implementate.");
        if (image[4] is < 1 or > 2 || image[5] > 1)
            throw new InvalidDataException("NROM necesită 16/32 KiB PRG și 0/8 KiB CHR.");
        var prgEnd = 16 + image[4] * 0x4000;
        var chrLength = image[5] * 0x2000;
        if (image.Length != prgEnd + chrLength)
            throw new InvalidDataException("Lungimea imaginii diferă de antetul iNES.");
        return new(image[16..prgEnd].ToArray(), chrLength == 0 ? new byte[0x2000] : image[prgEnd..].ToArray(),
            chrLength == 0, (image[6] & 1) != 0);
    }

    internal byte ReadPrg(ushort address) => Prg[(address - 0x8000) % Prg.Length];
}

public sealed class Nes
{
    public const int Width = 256;
    public const int Height = 240;
    public const double RefreshHz = 60.0988;
    private readonly NesBus bus;
    private readonly Cpu cpu;
    public long Frames => bus.Video.Frame;
    public long Cycles => bus.Cycles;
    public ReadOnlySpan<byte> Rgb => bus.Video.Front;

    public Nes(ReadOnlySpan<byte> image)
    {
        bus = new NesBus(Cartridge.Read(image));
        cpu = Cpu.Reset(bus);
    }

    public static Nes Open(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is < 16 or > 16 + 0x8000 + 0x2000)
            throw new InvalidDataException("Imaginea are o dimensiune incompatibilă cu NROM.");
        var image = new byte[(int)stream.Length];
        stream.ReadExactly(image);
        return new Nes(image);
    }

    public void SetButtons(int port, byte buttons) => bus.SetButtons(port, buttons);

    public void RunFrame()
    {
        var frame = Frames;
        var start = Cycles;
        while (Frames == frame)
        {
            if (Cycles - start >= 31_000)
                throw new InvalidDataException("PPU nu a generat un cadru la timp.");
            if (bus.DmaActive)
                bus.RunDmaCycle(cpu.Pc);
            else if (bus.Video.NmiPending)
            {
                bus.Video.NmiPending = false;
                cpu.Nmi();
            }
            else
                cpu.Step();
        }
    }
}

internal sealed class NesBus(Cartridge cart) : ICpuBus
{
    private enum Dma { Idle, Halt, Align, Read, Write }
    private readonly byte[] ram = new byte[2048], prgRam = new byte[8192];
    private readonly byte[] buttons = new byte[2], shift = new byte[2];
    private bool strobe;
    private Dma dma;
    private ushort dmaAddress;
    private byte dmaValue, openBus;
    internal Ppu Video { get; } = new(cart);
    internal long Cycles { get; private set; }
    internal bool DmaActive => dma != Dma.Idle;

    internal void SetButtons(int port, byte value)
    {
        if ((uint)port >= buttons.Length)
            throw new ArgumentOutOfRangeException(nameof(port));
        buttons[port] = value;
    }

    public byte Read(ushort address)
    {
        var value = address switch
        {
            < 0x2000 => ram[address & 0x07ff],
            < 0x4000 => Video.ReadRegister(address & 7),
            0x4015 => (byte)0, // The original core has no APU.
            0x4016 or 0x4017 => ReadPad(address & 1),
            >= 0x8000 => cart.ReadPrg(address),
            >= 0x6000 => prgRam[address - 0x6000],
            _ => openBus
        };
        openBus = value;
        Clock();
        return value;
    }

    private byte ReadPad(int port)
    {
        var bit = (strobe ? buttons[port] : shift[port]) & 1;
        if (!strobe)
            shift[port] = (byte)((shift[port] >> 1) | 0x80);
        return (byte)((openBus & 0xe0) | bit);
    }

    public void Write(ushort address, byte value)
    {
        openBus = value;
        switch (address)
        {
            case < 0x2000: ram[address & 0x07ff] = value; break;
            case < 0x4000: Video.WriteRegister(address & 7, value); break;
            case 0x4014:
                dmaAddress = (ushort)(value << 8);
                dma = Dma.Halt;
                break;
            case 0x4016:
                if (strobe && (value & 1) == 0)
                    buttons.CopyTo(shift, 0);
                strobe = (value & 1) != 0;
                break;
            case >= 0x6000 and < 0x8000: prgRam[address - 0x6000] = value; break;
        }
        Clock();
    }

    private void Clock()
    {
        Cycles++;
        Video.Tick();
        Video.Tick();
        Video.Tick();
    }

    internal void RunDmaCycle(ushort pc)
    {
        switch (dma)
        {
            case Dma.Halt:
                dma = (Cycles & 1) != 0 ? Dma.Align : Dma.Read;
                Read(pc);
                break;
            case Dma.Align:
                Read(pc);
                dma = Dma.Read;
                break;
            case Dma.Read:
                dmaValue = Read(dmaAddress);
                dma = Dma.Write;
                break;
            case Dma.Write:
                Write(0x2004, dmaValue);
                if ((dmaAddress & 0xff) == 0xff)
                    dma = Dma.Idle;
                else
                {
                    dmaAddress++;
                    dma = Dma.Read;
                }
                break;
            default: throw new InvalidOperationException("DMA cycle without a transfer.");
        }
    }
}
