// SPDX-License-Identifier: GPL-2.0-or-later
// Copyright (c) 2012- PPSSPP Project.
// C# port of the texture tiling and DXT block operations in GPU/Common/TextureDecoder.cpp.
using System.Buffers.Binary;

namespace Ace.Psp.Port;

public enum BlockFormat { Dxt1, Dxt3, Dxt5 }

public static class PspTextures
{
    // PSP texture tiles are 16 bytes wide and eight rows tall.
    public static void Swizzle(ReadOnlySpan<byte> linear, Span<byte> tiled, int tilesWide, int tilesHigh, int pitch) =>
        CopyTiles(tiled, linear, tilesWide, tilesHigh, pitch, toTiled: true);

    public static void Unswizzle(ReadOnlySpan<byte> tiled, Span<byte> linear, int tilesWide, int tilesHigh, int pitch) =>
        CopyTiles(linear, tiled, tilesWide, tilesHigh, pitch, toTiled: false);

    private static void CopyTiles(Span<byte> output, ReadOnlySpan<byte> input,
        int tilesWide, int tilesHigh, int pitch, bool toTiled)
    {
        if (tilesWide <= 0 || tilesHigh <= 0 || pitch < 16L * tilesWide || (pitch & 3) != 0)
            throw new ArgumentOutOfRangeException(nameof(pitch));
        var tiledLength = checked(128L * tilesWide * tilesHigh);
        var linearLength = checked((8L * tilesHigh - 1) * pitch + 16L * tilesWide);
        if ((toTiled ? input.Length : output.Length) < linearLength ||
            (toTiled ? output.Length : input.Length) < tiledLength)
            throw new ArgumentException("Texture buffers are shorter than the declared dimensions.");
        if (input.Overlaps(output))
            throw new ArgumentException("The tiled and linear buffers need separate storage.");

        var position = 0;
        for (var tileY = 0; tileY < tilesHigh; tileY++)
        {
            for (var tileX = 0; tileX < tilesWide; tileX++)
            {
                for (var row = 0; row < 8; row++)
                {
                    var offset = (tileY * 8 + row) * pitch + tileX * 16;
                    if (toTiled)
                        input.Slice(offset, 16).CopyTo(output.Slice(position, 16));
                    else
                        input.Slice(position, 16).CopyTo(output.Slice(offset, 16));
                    position += 16;
                }
            }
        }
    }

    /// <returns>True if the decoded texels all have a fully opaque alpha channel.</returns>
    public static bool DecodeBlock(BlockFormat format, ReadOnlySpan<byte> pspBlock, Span<uint> rgba,
        int width = 4, int height = 4, int pitch = 4)
    {
        var required = format switch
        {
            BlockFormat.Dxt1 => 8,
            BlockFormat.Dxt3 or BlockFormat.Dxt5 => 16,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        if (width is < 1 or > 4 || height is < 1 or > 4 || pitch < width ||
            (height - 1L) * pitch + width > rgba.Length)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (pspBlock.Length < required)
            throw new ArgumentException("Compressed PSP texture block is truncated.", nameof(pspBlock));

        Span<uint> palette = stackalloc uint[4];
        var color0 = Read16(pspBlock[4..]);
        var color1 = Read16(pspBlock[6..]);
        var baseAlpha = format == BlockFormat.Dxt1 ? 255 : 0;
        palette[0] = Color(color0, baseAlpha);
        palette[1] = Color(color1, baseAlpha);
        if (color0 > color1)
        {
            palette[2] = Mix(palette[0], palette[1], 2, 3, baseAlpha);
            palette[3] = Mix(palette[1], palette[0], 2, 3, baseAlpha);
        }
        else
        {
            palette[2] = Mix(palette[0], palette[1], 1, 2, baseAlpha);
            palette[3] = 0;
        }

        ulong indices = 0;
        Span<int> alphas = stackalloc int[8];
        if (format == BlockFormat.Dxt5)
        {
            indices = (ulong)Read16(pspBlock[12..]) << 32 | BinaryPrimitives.ReadUInt32LittleEndian(pspBlock[8..]);
            ReadAlphaPalette(pspBlock[14], pspBlock[15], alphas);
        }

        var solid = true;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var color = palette[(pspBlock[y] >> (2 * x)) & 3];
                if (format == BlockFormat.Dxt3)
                {
                    var nibbles = Read16(pspBlock[(8 + 2 * y)..]);
                    var alpha = (nibbles >> (4 * x)) & 15;
                    color |= (uint)alpha << 28;
                }
                else if (format == BlockFormat.Dxt5)
                    color |= (uint)alphas[(int)((indices >> (12 * y + 3 * x)) & 7)] << 24;
                rgba[y * pitch + x] = color;
                solid &= color >> 24 == 255;
            }
        }
        return solid;
    }

    private static int Read16(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);

    private static uint Color(int rgb565, int alpha) =>
        Pack((rgb565 >> 8) & 0xf8, (rgb565 >> 3) & 0xfc, (rgb565 << 3) & 0xf8, alpha);

    private static uint Mix(uint left, uint right, int weight, int total, int alpha)
    {
        int Component(int shift)
        {
            var a = (int)((left >> shift) & 255);
            var b = (int)((right >> shift) & 255);
            return (weight * a + (total - weight) * b) / total;
        }
        return Pack(Component(0), Component(8), Component(16), alpha);
    }

    private static uint Pack(int r, int g, int b, int a) =>
        (uint)r | ((uint)g << 8) | ((uint)b << 16) | ((uint)a << 24);

    private static void ReadAlphaPalette(int a, int b, Span<int> output)
    {
        output[0] = a;
        output[1] = b;
        var divisions = a > b ? 7 : 5;
        for (var i = 1; i < divisions; i++)
        {
            var left = a * ((divisions - i) << 8) / divisions;
            var right = b * (i << 8) / divisions;
            output[1 + i] = (left + right + 31) >> 8;
        }
        if (divisions == 5)
        {
            output[6] = 0;
            output[7] = 255;
        }
    }
}
