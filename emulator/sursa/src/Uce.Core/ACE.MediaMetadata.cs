using System.Buffers.Binary;
using System.Text;

namespace Uce;

internal static class MediaMetadata
{
    internal static (string Engine, string Evidence)? IdentifyPlayStation(string directory)
    {
        if (File.Exists(Path.Combine(directory, "sce_sys", "param.json")))
            return ("ps5", "sce_sys/param.json (PS5)");
        var sfo = Path.Combine(directory, "sce_sys", "param.sfo");
        if (!File.Exists(sfo))
            return null;
        using var file = File.OpenRead(sfo);
        if (file.Length is < 20 or > 65536)
            return null;
        Span<byte> data = new byte[(int)file.Length];
        file.ReadExactly(data);
        if (!data[..4].SequenceEqual("\0PSF"u8))
            return null;
        var keys = U32(data[8..]);
        var values = U32(data[12..]);
        var count = U32(data[16..]);
        if (keys >= data.Length || values < keys || values >= data.Length || count > (data.Length - 20) / 16)
            return null;
        var hasSystemVersion = false;
        for (var index = 0; index < count; index++)
        {
            var entry = data.Slice(20 + index * 16, 16);
            long key = keys + (long)U16(entry);
            long value = values + (long)U32(entry[12..]);
            var length = U32(entry[4..]);
            if (key + 11 <= values && data.Slice((int)key, 11).SequenceEqual("SYSTEM_VER\0"u8))
                hasSystemVersion = true;
            if (key + 9 > values || value + length > data.Length || length < 4 ||
                !data.Slice((int)key, 9).SequenceEqual("TITLE_ID\0"u8))
                continue;
            var prefix = data.Slice((int)value, 4);
            if (prefix.SequenceEqual("CUSA"u8) || prefix.SequenceEqual("BREW"u8))
                return ("ps4", "ID PlayStation 4 în antetul param.sfo");
            if (prefix[..3].SequenceEqual("PCS"u8))
                return ("vita", "ID PlayStation Vita în antetul param.sfo");
        }
        var eboot = Path.Combine(directory, "eboot.bin");
        if (hasSystemVersion && File.Exists(eboot))
        {
            using var executable = File.OpenRead(eboot);
            Span<byte> signature = stackalloc byte[4];
            if (executable.ReadAtLeast(signature, 4, false) == 4 &&
                signature.SequenceEqual<byte>([0x4f, 0x15, 0x3d, 0x1d]))
                return ("ps4", "Antet SELF PlayStation și SYSTEM_VER în param.sfo");
        }
        return null;
    }

    // XDVDFS layout and common partition offsets cross-checked with
    // Xenia src/xenia/vfs/devices/disc_image_device.cc. See licenses/ACE-Xbox360-Graphics-BSD.txt.
    internal static GameInput? IdentifyXboxDisc(FileStream file)
    {
        const int sector = 2048;
        Span<byte> header = stackalloc byte[28];
        foreach (var basis in new[] { 0L, 0xfb20L, 0x20600L, 0x2080000L, 0xfd90000L })
        {
            var volume = basis + (32 * sector);
            if (!Read(file, volume, header) || !header[..20].SequenceEqual("MICROSOFT*XBOX*MEDIA"u8))
                continue;
            var rootOffset = basis + (long)U32(header[20..]) * sector;
            var rootLength = U32(header[24..]);
            if (rootLength is >= 14 and <= 262144)
            {
                var dir = new byte[(int)rootLength];
                if (Read(file, rootOffset, dir))
                {
                    var files = ReadXboxDirectory(dir);
                    if (files is (true, false))
                        return new("", "default.xbe în directorul rădăcină XDVDFS", ["xbox"]);
                    if (files is (false, true))
                        return new("", "default.xex în directorul rădăcină XDVDFS", ["x360"]);
                }
            }
            return new("", "XDVDFS este comun Xbox și Xbox 360. Alege generația.", ["xbox", "x360"]);
        }
        return null;
    }

    private static (bool Xbe, bool Xex) ReadXboxDirectory(ReadOnlySpan<byte> directory)
    {
        var visited = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(0);
        var xbe = false;
        var xex = false;
        while (pending.TryPop(out var offset))
        {
            if (offset > directory.Length - 14 || !visited.Add(offset))
                continue;
            var entry = directory[offset..];
            int left = U16(entry) * 4, right = U16(entry[2..]) * 4;
            if (left != 0) pending.Push(left);
            if (right != 0) pending.Push(right);
            if ((entry[12] & 0x10) != 0 || entry[13] != 11 || entry.Length < 25)
                continue;
            var name = Encoding.ASCII.GetString(entry.Slice(14, 11));
            xbe |= name.Equals("default.xbe", StringComparison.OrdinalIgnoreCase);
            xex |= name.Equals("default.xex", StringComparison.OrdinalIgnoreCase);
        }
        return (xbe, xex);
    }

    private static bool Read(FileStream file, long offset, Span<byte> destination)
    {
        if (offset > file.Length - destination.Length)
            return false;
        file.Position = offset;
        file.ReadExactly(destination);
        return true;
    }

    private static uint U32(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt32LittleEndian(data);
    private static ushort U16(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt16LittleEndian(data);
}
