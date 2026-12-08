// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Ace.Psp.Port;

var vectors = 0;
var layouts = 0;
var pixels = new uint[16];
foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "psp-reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (fields[0] == "tiles")
    {
        var tilesWide = int.Parse(fields[1]);
        var tilesHigh = int.Parse(fields[2]);
        var pitch = int.Parse(fields[3]);
        var linear = new byte[tilesHigh * 8 * pitch];
        for (var i = 0; i < linear.Length; i++)
            linear[i] = (byte)((i * 37 + i / 7 + tilesWide * 53) & 255);
        var tiled = new byte[128 * tilesWide * tilesHigh];
        var output = new byte[linear.Length];
        Array.Fill(output, (byte)0xff);
        PspTextures.Swizzle(linear, tiled, tilesWide, tilesHigh, pitch);
        ulong hash = 14695981039346656037;
        foreach (var value in tiled)
            hash = unchecked((hash ^ value) * 1099511628211);
        Require(hash == ulong.Parse(fields[4], NumberStyles.HexNumber), $"PSP tile layout {line}");
        PspTextures.Unswizzle(tiled, output, tilesWide, tilesHigh, pitch);
        for (var i = 0; i < output.Length; i++)
            Require(output[i] == (i % pitch < tilesWide * 16 ? linear[i] : (byte)0xff), "PSP tiling round trip");
        layouts++;
        continue;
    }
    var format = fields[0] switch
    {
        "1" => BlockFormat.Dxt1,
        "3" => BlockFormat.Dxt3,
        "5" => BlockFormat.Dxt5,
        _ => throw new InvalidDataException("Unexpected reference format.")
    };
    int width = int.Parse(fields[1]), height = int.Parse(fields[2]);
    const uint sentinel = 0x89abcdef;
    Array.Fill(pixels, sentinel);
    var solid = PspTextures.DecodeBlock(format, Convert.FromHexString(fields[3]), pixels, width, height);
    var expectedSolid = true;
    for (var y = 0; y < 4; y++)
    {
        for (var x = 0; x < 4; x++)
        {
            var inBlock = y < height && x < width;
            var expected = inBlock ? uint.Parse(fields[4 + y * width + x], NumberStyles.HexNumber) : sentinel;
            Require(pixels[y * 4 + x] == expected, $"PSP DXT block at ({x}, {y}): {line}");
            if (inBlock)
                expectedSolid &= expected >> 24 == 255;
        }
    }
    Require(solid == expectedSolid, "PSP DXT alpha");
    vectors++;
}
Require(vectors == 3072 && layouts == 36, "PSP reference coverage");
Console.WriteLine($"{vectors} DXT blocks and {layouts} tiling layouts compared with PPSSPP C++");

static void Require(bool valid, string what)
{
    if (!valid)
        throw new InvalidOperationException(what);
}
