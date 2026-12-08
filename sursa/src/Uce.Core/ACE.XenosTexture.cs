// Port of Xenia's src/xenia/gpu/texture_address.h.
// Copyright 2026 Ben Vanik. See licenses/ACE-Xbox360-Graphics-BSD.txt.
namespace Uce;

public static class XenosTexture
{
    // Coordinates and pitches are in texel blocks, including compressed formats.
    public static long Offset2D(int x, int y, int pitch, int bytesPerBlock)
    {
        var log2 = BlockSizeLog(bytesPerBlock);
        ValidatePitch(pitch);
        if (x is < -16384 or >= 16384 || y is < -8192 or >= 8192)
            throw new ArgumentOutOfRangeException(nameof(x), "Coordinates exceed the 2D tiled offset range.");
        return Offset2DUnchecked(x, y, pitch, log2);
    }

    public static long Offset3D(int x, int y, int z, int pitch, int storageHeight, int bytesPerBlock)
    {
        var log2 = BlockSizeLog(bytesPerBlock);
        ValidatePitch(pitch);
        if (storageHeight is < 32 or > 2048 || (storageHeight & 31) != 0)
            throw new ArgumentOutOfRangeException(nameof(storageHeight));
        if (x is < -16384 or >= 16384 || y is < -2048 or >= 2048 || z is < -1024 or >= 1024)
            throw new ArgumentOutOfRangeException(nameof(x), "Coordinates exceed the 3D tiled offset range.");
        var macro = ((z >> 2) * (storageHeight >> 4) + (y >> 4)) * (pitch >> 5) + (x >> 5);
        var micro = ((z & 3) << 5) | (((y >> 1) & 3) << 3) | (x & 7);
        var bank = ((y >> 3) ^ (z >> 2)) & 1;
        var pipe = ((x >> 3) & 3) ^ (bank << 1);
        return Combine((((long)macro << 7) | (uint)micro) << log2, bank, pipe, y);
    }

    public static byte[] Linearize2D(ReadOnlySpan<byte> tiled, int width, int height, int pitch, int bytesPerBlock)
    {
        var log2 = BlockSizeLog(bytesPerBlock);
        ValidatePitch(pitch);
        if (width is < 1 or > 16384 || height is < 1 or > 8192)
            throw new ArgumentOutOfRangeException(nameof(width));
        var size = (long)width * height * bytesPerBlock;
        if (size > tiled.Length || size > Array.MaxLength)
            throw new InvalidDataException("The tiled surface is shorter than the requested image.");
        var linear = new byte[(int)size];
        var target = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var source = Offset2DUnchecked(x, y, pitch, log2);
                if (source < 0 || source > tiled.Length - bytesPerBlock)
                    throw new InvalidDataException($"Tiled block ({x}, {y}) exceeds the supplied surface.");
                tiled.Slice((int)source, bytesPerBlock).CopyTo(linear.AsSpan(target, bytesPerBlock));
                target += bytesPerBlock;
            }
        }
        return linear;
    }

    private static long Offset2DUnchecked(int x, int y, int pitch, int log2)
    {
        var macro = (y >> 5) * (pitch >> 5) + (x >> 5);
        var micro = (((y >> 1) & 7) << 3) | (x & 7);
        var bank = (y >> 4) & 1;
        var pipe = ((x >> 3) & 3) ^ (((y >> 3) & 1) << 1);
        return Combine((((long)macro << 6) | (uint)micro) << log2, bank, pipe, y);
    }

    private static long Combine(long offset, int bank, int pipe, int y)
    {
        // Route address bits across the two bank and pipe interleave boundaries.
        return ((offset >> 8) << 12) | ((offset & 0xe0) << 3) |
            ((offset & 0x10) << 1) | (offset & 0xf) |
            (long)((bank << 11) | (pipe << 6) | ((y & 1) << 4));
    }

    private static void ValidatePitch(int pitch)
    {
        if (pitch is < 32 or > 16384 || (pitch & 31) != 0)
            throw new ArgumentOutOfRangeException(nameof(pitch), "Storage pitch must be a multiple of 32.");
    }

    private static int BlockSizeLog(int bytesPerBlock) => bytesPerBlock switch
    {
        1 => 0, 2 => 1, 4 => 2, 8 => 3, 16 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(bytesPerBlock))
    };
}
