// Scanline and dot timing adapted from UCE and fogleman/nes.
// See licenses/fogleman-nes-MIT.txt.
namespace Uce;

internal sealed class Ppu
{
    private readonly record struct Sprite(int X, bool Behind, bool First, uint Pattern);
    private readonly Cartridge cart;
    private readonly byte[] nametables = new byte[0x800], colors = new byte[32], oam = new byte[256];
    private readonly Sprite[] sprites = new Sprite[8];
    private int spriteCount, oamAddress, v, t, fineX, dot, line = 261;
    private byte control, mask, status, latch, buffer, name, attribute, low, high;
    private bool secondWrite, odd = true;
    private ulong pixels;
    private byte[] back = new byte[Nes.Width * Nes.Height * 3];
    internal byte[] Front { get; private set; } = new byte[Nes.Width * Nes.Height * 3];
    internal long Frame { get; private set; }
    internal bool NmiPending { get; set; }

    internal Ppu(Cartridge cart)
    {
        this.cart = cart;
        Array.Fill(oam, (byte)0xff);
    }

    private int NametableIndex(int address)
    {
        var offset = address & 0x0fff;
        var table = offset >> 10;
        var page = cart.Vertical ? table & 1 : table >> 1;
        return (page << 10) | (offset & 0x3ff);
    }

    private static int ColorIndex(int address)
    {
        var index = address & 31;
        return (index & 0x13) == 0x10 ? index - 16 : index;
    }

    private byte Read(int address)
    {
        address &= 0x3fff;
        return address switch
        {
            < 0x2000 => cart.Chr[address],
            < 0x3f00 => nametables[NametableIndex(address)],
            _ => colors[ColorIndex(address)]
        };
    }

    private void Write(int address, byte value)
    {
        address &= 0x3fff;
        if (address < 0x2000)
        {
            if (cart.ChrRam)
                cart.Chr[address] = value;
        }
        else if (address < 0x3f00)
            nametables[NametableIndex(address)] = value;
        else
            colors[ColorIndex(address)] = (byte)(value & 0x3f);
    }

    private void IncrementVram() => v = (v + ((control & 4) != 0 ? 32 : 1)) & 0x7fff;

    internal byte ReadRegister(int register)
    {
        byte value;
        switch (register)
        {
            case 2:
                value = (byte)(status | (latch & 0x1f));
                status &= 0x7f;
                secondWrite = false;
                break;
            case 4: value = oam[oamAddress]; break;
            case 7:
                var address = v & 0x3fff;
                IncrementVram();
                if (address < 0x3f00)
                {
                    value = buffer;
                    buffer = Read(address);
                }
                else
                {
                    buffer = Read(address - 0x1000);
                    value = (byte)(Read(address) | (latch & 0xc0));
                }
                break;
            default: value = latch; break;
        }
        return latch = value;
    }

    internal void WriteRegister(int register, byte value)
    {
        latch = value;
        switch (register)
        {
            case 0:
                if ((status & value & ~control & 0x80) != 0)
                    NmiPending = true;
                control = value;
                t = (t & ~0x0c00) | ((value & 3) << 10);
                break;
            case 1: mask = value; break;
            case 3: oamAddress = value; break;
            case 4:
                oam[oamAddress] = value;
                oamAddress = (oamAddress + 1) & 0xff;
                break;
            case 5:
                if (secondWrite)
                    t = (t & ~0x73e0) | ((value & 0xf8) << 2) | ((value & 7) << 12);
                else
                {
                    t = (t & ~0x001f) | (value >> 3);
                    fineX = value & 7;
                }
                secondWrite = !secondWrite;
                break;
            case 6:
                if (secondWrite)
                {
                    t = (t & 0x7f00) | value;
                    v = t;
                }
                else
                    t = (t & 0xff) | ((value & 0x3f) << 8);
                secondWrite = !secondWrite;
                break;
            case 7:
                Write(v, value);
                IncrementVram();
                break;
        }
    }

    private void IncrementY()
    {
        if ((v & 0x7000) != 0x7000)
        {
            v += 0x1000;
            return;
        }
        var row = (v >> 5) & 31;
        v &= ~0x73e0;
        if (row == 29)
            v ^= 0x0800;
        else if (row != 31)
            v |= (row + 1) << 5;
    }

    private static uint Pattern(byte low, byte high, int palette, bool flip)
    {
        uint row = 0;
        for (var x = 0; x < 8; x++)
        {
            var bit = flip ? x : 7 - x;
            var pixel = palette | ((low >> bit) & 1) | (((high >> bit) & 1) << 1);
            row = (row << 4) | (uint)pixel;
        }
        return row;
    }

    private void FetchBackground()
    {
        pixels <<= 4;
        var plane = (control & 0x10) * 256 + name * 16 + (v >> 12);
        switch (dot % 8)
        {
            case 1: name = Read(0x2000 | (v & 0x0fff)); break;
            case 3:
                var address = 0x23c0 | (v & 0x0c00) | ((v >> 4) & 0x38) | ((v >> 2) & 7);
                var shift = ((v >> 4) & 4) | (v & 2);
                attribute = (byte)(((Read(address) >> shift) & 3) << 2);
                break;
            case 5: low = Read(plane); break;
            case 7: high = Read(plane + 8); break;
            case 0:
                pixels |= Pattern(low, high, attribute, false);
                v = (v & 31) == 31 ? (v & ~31) ^ 0x0400 : v + 1;
                break;
        }
    }

    private void EvaluateSprites()
    {
        spriteCount = 0;
        var tall = (control & 0x20) != 0;
        var height = tall ? 16 : 8;
        for (var index = 0; index < oam.Length; index += 4)
        {
            var row = line - oam[index];
            if ((uint)row >= height)
                continue;
            if (spriteCount == sprites.Length)
            {
                status |= 0x20;
                break;
            }
            var tile = oam[index + 1];
            var attr = oam[index + 2];
            if ((attr & 0x80) != 0)
                row = height - 1 - row;
            var address = tall
                ? (tile & 1) * 0x1000 + (tile & ~1) * 16 + (row & 8) * 2 + (row & 7)
                : (control & 8) * 512 + tile * 16 + row;
            sprites[spriteCount++] = new(oam[index + 3], (attr & 0x20) != 0, index == 0,
                Pattern(Read(address), Read(address + 8), (attr & 3) << 2, (attr & 0x40) != 0));
        }
    }

    private void RenderPixel(bool rendering)
    {
        var x = dot - 1;
        var index = 0;
        if (rendering)
        {
            if ((mask & 8) != 0 && (x >= 8 || (mask & 2) != 0))
            {
                var background = (int)((pixels >> (60 - fineX * 4)) & 15);
                if ((background & 3) != 0)
                    index = background;
            }
            if ((mask & 16) != 0 && (x >= 8 || (mask & 4) != 0))
            {
                for (var i = 0; i < spriteCount; i++)
                {
                    var sprite = sprites[i];
                    var offset = x - sprite.X;
                    if ((uint)offset >= 8)
                        continue;
                    var pixel = (int)((sprite.Pattern >> ((7 - offset) * 4)) & 15);
                    if ((pixel & 3) == 0)
                        continue;
                    if (index != 0 && x != 255 && sprite.First)
                        status |= 0x40;
                    if (index == 0 || !sprite.Behind)
                        index = pixel | 0x10;
                    break;
                }
            }
        }
        else if ((v & 0x3f00) == 0x3f00)
            index = v & 31;

        var color = colors[ColorIndex(index)];
        if ((mask & 1) != 0)
            color &= 0x30;
        var rgb = Palette.Rgb[color];
        var pixelOffset = (line * Nes.Width + x) * 3;
        back[pixelOffset] = (byte)(rgb >> 16);
        back[pixelOffset + 1] = unchecked((byte)(rgb >> 8));
        back[pixelOffset + 2] = unchecked((byte)rgb);
    }

    internal void Tick()
    {
        var rendering = (mask & 0x18) != 0;
        dot++;
        if (dot == 341 || (rendering && odd && line == 261 && dot == 340))
        {
            dot = 0;
            if (++line == 262)
            {
                line = 0;
                odd = !odd;
            }
        }

        var visible = line < 240;
        var prerender = line == 261;
        if (visible && dot is >= 1 and <= 256)
            RenderPixel(rendering);
        if (rendering && (visible || prerender))
        {
            if (dot is >= 1 and <= 256 or >= 321 and <= 336)
                FetchBackground();
            if (dot == 256)
                IncrementY();
            if (dot == 257)
            {
                v = (v & ~0x041f) | (t & 0x041f);
                if (visible)
                    EvaluateSprites();
                else
                    spriteCount = 0;
            }
            if (prerender && dot is >= 280 and <= 304)
                v = (v & ~0x7be0) | (t & 0x7be0);
        }
        if (line == 241 && dot == 1)
        {
            status |= 0x80;
            NmiPending |= (control & 0x80) != 0;
            (Front, back) = (back, Front);
            Frame++;
        }
        if (prerender && dot == 1)
            status &= 0x1f;
    }
}
