// SPDX-License-Identifier: GPL-2.0-only
// Port of KytyPS5's shaderPixelParameter.cpp, shaderVertexMetadata.cpp and ExportOps.cpp.
namespace Ace.Ps5.Port;

public enum PixelParameterMode { FirstVertex, LastVertex, Rectangle }

public readonly record struct ShaderSemantic(uint Encoded)
{
    public int Semantic => (int)(Encoded & 255);
    public int HardwareMapping => (int)((Encoded >> 8) & 255);
    public int Elements => (int)((Encoded >> 16) & 15);
    public int HalfPrecision => (int)((Encoded >> 20) & 3);
    public bool Flat => (Encoded & (1u << 22)) != 0;
    public bool Linear => (Encoded & (1u << 23)) != 0;
    public bool Custom => (Encoded & (1u << 24)) != 0;
    public bool StaticVertexBufferIndex => (Encoded & (1u << 25)) != 0;
    public bool StaticAttribute => (Encoded & (1u << 26)) != 0;
    public int DefaultValue => (int)((Encoded >> 28) & 3);
    public int DefaultValueHigh => (int)((Encoded >> 30) & 3);
}

public sealed record VertexMetadata(int VertexBufferSgpr, int VertexAttributeSgpr, ReadOnlyMemory<ShaderSemantic> Semantics)
{
    private const int VertexBufferSlot = 8, VertexAttributeSlot = 10, ResourceCount = 11;
    private const ushort Missing = 0xffff;

    public static VertexMetadata Read(int declaredResources, ReadOnlySpan<ushort> offsets, int maxUserSgprs,
        int declaredSemantics, ReadOnlySpan<ShaderSemantic> semantics)
    {
        if (declaredResources < 0 || declaredResources > ResourceCount)
            throw new InvalidDataException("Direct-resource count exceeds the known resource domain.");
        if (offsets.Length < declaredResources)
            throw new InvalidDataException("Missing direct-resource offsets.");
        var buffer = Resource(offsets[..declaredResources], VertexBufferSlot);
        var attributes = Resource(offsets[..declaredResources], VertexAttributeSlot);
        if (attributes >= 0 && buffer < 0)
            throw new InvalidDataException("Vertex attribute table requires a vertex buffer table.");
        if (buffer < 0)
            return new(-1, -1, ReadOnlyMemory<ShaderSemantic>.Empty);
        if (buffer + 1 >= maxUserSgprs || (attributes >= 0 && attributes + 1 >= maxUserSgprs))
            throw new InvalidDataException("Vertex table pointer exceeds the user-SGPR domain.");
        if (attributes < 0)
            return new(buffer, -1, ReadOnlyMemory<ShaderSemantic>.Empty);
        if (declaredSemantics is < 1 or > 32)
            throw new InvalidDataException("Vertex semantic count is outside the supported domain.");
        if (semantics.Length < declaredSemantics)
            throw new InvalidDataException("Missing vertex input semantics.");
        return new(buffer, attributes, semantics[..declaredSemantics].ToArray());
    }

    private static int Resource(ReadOnlySpan<ushort> offsets, int index) =>
        index < offsets.Length && offsets[index] != Missing ? offsets[index] : -1;
}

public sealed class PixelParameters
{
    private const int ParameterCount = 32;
    private readonly uint[] settings;
    private readonly uint customInterpolation;
    public PixelParameterMode Mode { get; }

    public PixelParameters(ReadOnlySpan<uint> interpolators, uint customInterpolationMask, PixelParameterMode mode)
    {
        if (interpolators.Length > ParameterCount)
            throw new ArgumentOutOfRangeException(nameof(interpolators));
        settings = interpolators.ToArray();
        customInterpolation = customInterpolationMask;
        Mode = mode;
    }

    public static int ExportTarget(uint shaderMask, int exportIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exportIndex);
        for (var target = 0; target < 8; target++)
        {
            if (((shaderMask >> (target * 4)) & 15) == 0)
                continue;
            if (exportIndex-- == 0)
                return target;
        }
        return -1;
    }

    public int MappedLocation(int input)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(input);
        return input < settings.Length ? (int)(settings[input] & 31) : input;
    }

    public bool IsFlat(int input) =>
        (uint)input < settings.Length && (settings[input] & 0x400) != 0 && !IsCustom(input);

    public bool IsCustom(int input) => (uint)input < ParameterCount && (customInterpolation & (1u << input)) != 0;

    public int Location(ReadOnlySpan<int> activeInputs, int input)
    {
        if (Mode != PixelParameterMode.Rectangle)
            return MappedLocation(input);
        Span<bool> used = stackalloc bool[ParameterCount];
        used.Clear();
        Span<int> groups = stackalloc int[ParameterCount * 2];
        groups.Fill(-1);
        foreach (var active in activeInputs)
        {
            if ((uint)active >= ParameterCount)
                throw new ArgumentOutOfRangeException(nameof(activeInputs));
            used[MappedLocation(active)] = true;
        }
        foreach (var active in activeInputs)
        {
            var mapped = MappedLocation(active);
            var group = mapped * 2 + (IsFlat(active) ? 1 : 0);
            if (groups[group] < 0)
            {
                var location = mapped;
                if (groups[group ^ 1] >= 0)
                {
                    location = used.IndexOf(false);
                    if (location < 0)
                        throw new InvalidDataException("No free location for the flat rectangle interpolator.");
                }
                groups[group] = location;
                used[location] = true;
            }
            if (active == input)
                return groups[group];
        }
        return MappedLocation(input);
    }
}

public readonly record struct ShaderExport(uint Pc, int Target, int Enabled, bool Compressed, bool Done,
    bool ValidMask, int SourceCount, uint RegisterWord)
{
    public static ShaderExport Decode(uint pc, ReadOnlySpan<uint> words)
    {
        if (words.Length < 2)
            throw new InvalidDataException("PS5 EXP instruction requires two words.");
        uint control = words[0];
        int target = (int)((control >> 4) & 63), enabled = (int)(control & 15);
        bool compressed = (control & 0x400) != 0, done = (control & 0x800) != 0;
        int sources = enabled == 0 ? 0 : target == 0x14 && done && enabled == 1 ? 1 : compressed ? 2 : 4;
        return new(pc, target, enabled, compressed, done, (control & 0x1000) != 0, sources, words[1]);
    }

    public int SourceRegister(int source)
    {
        if ((uint)source >= 4)
            throw new ArgumentOutOfRangeException(nameof(source));
        return (int)((RegisterWord >> (8 * source)) & 255);
    }
}
