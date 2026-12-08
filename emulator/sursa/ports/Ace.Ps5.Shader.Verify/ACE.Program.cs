// SPDX-License-Identifier: GPL-2.0-only
using System.Globalization;
using Ace.Ps5.Port;

int pixel = 0, exports = 0, vertex = 0;
foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ace-ps5-shader-reference.txt")))
{
    if (line.StartsWith('#'))
        continue;
    var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    var data = fields.Skip(1).Select(v => long.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    switch (fields[0])
    {
        case "P":
            CheckPixels(line, data);
            pixel++;
            break;
        case "E":
            CheckExport(line, data);
            exports++;
            break;
        case "V":
            CheckVertex(line, data);
            vertex++;
            break;
        default:
            throw new InvalidDataException("Unrecognized KytyPS5 reference format.");
    }
}
Require(pixel == 2048 && exports == 2048 && vertex == 96, "KytyPS5 shader verification coverage");
Console.WriteLine($"{pixel} pixel parameter maps, {exports} exports and {vertex} vertex metadata cases compared with KytyPS5 C++");

static void CheckPixels(string line, long[] data)
{
    var pixel = new PixelParameters(data.Skip(6).Take((int)data[1]).Select(x => (uint)x).ToArray(),
        (uint)data[2], (PixelParameterMode)data[0]);
    var active = data.Skip(38).Take(16).Select(x => (int)x).ToArray();
    var input = (int)data[5];
    long[] actual =
    [
        PixelParameters.ExportTarget((uint)data[3], (int)data[4]), pixel.MappedLocation(input),
        pixel.Location(active, input), B(pixel.IsFlat(input)), B(pixel.IsCustom(input))
    ];
    Require(data.AsSpan(54).SequenceEqual(actual), line);
}

static void CheckExport(string line, long[] data)
{
    var export = ShaderExport.Decode(0x80, [(uint)data[0], (uint)data[1]]);
    long[] actual = [export.Target, export.Enabled, B(export.Compressed), B(export.Done), B(export.ValidMask),
        export.SourceCount, export.SourceRegister(0), export.SourceRegister(1), export.SourceRegister(2), export.SourceRegister(3)];
    Require(export.Pc == 0x80 && data.AsSpan(2).SequenceEqual(actual), line);
}

static void CheckVertex(string line, long[] data)
{
    Span<ushort> offsets = stackalloc ushort[11];
    offsets.Fill(ushort.MaxValue);
    offsets[8] = (ushort)data[0];
    offsets[10] = (ushort)data[1];
    try
    {
        var metadata = VertexMetadata.Read((int)data[2], offsets, (int)data[4], (int)data[3], new ShaderSemantic[32]);
        Require(data[5] == 1 && metadata.VertexBufferSgpr == data[6] && metadata.VertexAttributeSgpr == data[7] &&
            metadata.Semantics.Length == data[8], line);
    }
    catch (InvalidDataException)
    {
        Require(data[5] == 0, line);
    }
}

static int B(bool value) => value ? 1 : 0;
static void Require(bool result, string label)
{
    if (!result)
        throw new InvalidOperationException($"KytyPS5 mismatch: {label}");
}
