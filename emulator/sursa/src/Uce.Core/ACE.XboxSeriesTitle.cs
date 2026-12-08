using System.Buffers.Binary;
using System.Xml;
using System.Xml.Linq;

namespace Uce;

public static class XboxSeriesTitle
{
    public static string? FindExecutable(string path) => FindPackage(path)?.Executable;

    public static (string Directory, string Executable)? FindPackage(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var isDirectory = Directory.Exists(fullPath);
        if (!isDirectory && !Path.GetExtension(fullPath).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            return null;

        var directory = isDirectory ? fullPath : Path.GetDirectoryName(fullPath);
        if (directory is null)
            return null;

        for (var folder = new DirectoryInfo(directory); folder is not null; folder = folder.Parent)
        {
            var manifest = Path.Combine(folder.FullName, "MicrosoftGame.config");
            if (File.Exists(manifest))
            {
                var executable = ReadExecutable(folder.FullName, manifest, isDirectory ? null : fullPath);
                return executable is null ? null : (folder.FullName, executable);
            }
            if (isDirectory)
                break;
        }
        return null;
    }

    private static string? ReadExecutable(string directory, string manifest, string? selected)
    {
        try
        {
            using var reader = XmlReader.Create(manifest, new XmlReaderSettings { MaxCharactersInDocument = 1024 * 1024 });
            var config = XDocument.Load(reader);
            var root = config.Root;
            if (root?.Name.LocalName != "Game")
                return null;

            var executables = root.Elements(root.Name.Namespace + "ExecutableList")
                .Elements(root.Name.Namespace + "Executable")
                .OrderBy(item => string.Equals((string?)item.Attribute("IsDevOnly"), "true", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(item => string.Equals((string?)item.Attribute("Id"), "Game", StringComparison.OrdinalIgnoreCase));
            foreach (var item in executables)
            {
                var family = (string?)item.Attribute("TargetDeviceFamily");
                var architecture = (string?)item.Attribute("Architecture");
                var name = (string?)item.Attribute("Name");
                if (!string.Equals(family, "Scarlett", StringComparison.OrdinalIgnoreCase) ||
                    (architecture is not null && !architecture.Equals("x64", StringComparison.OrdinalIgnoreCase)) ||
                    string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
                    Path.IsPathRooted(name) || name.Contains(':') ||
                    !Path.GetExtension(name).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                var executable = Path.GetFullPath(name, directory);
                var relative = Path.GetRelativePath(directory, executable);
                if (Path.IsPathRooted(relative) || relative.Equals("..", StringComparison.Ordinal) ||
                    relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    (selected is not null && !executable.Equals(selected, StringComparison.OrdinalIgnoreCase)))
                    continue;

                if (IsAmd64Executable(executable))
                    return executable;
            }
            return null;
        }
        catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsAmd64Executable(string path)
    {
        if (!File.Exists(path))
            return false;

        using var stream = File.OpenRead(path);
        Span<byte> dos = stackalloc byte[64];
        if (stream.Length < dos.Length)
            return false;
        stream.ReadExactly(dos);
        var offset = BinaryPrimitives.ReadInt32LittleEndian(dos[60..]);
        Span<byte> header = stackalloc byte[6];
        if (!dos[..2].SequenceEqual("MZ"u8) || offset < dos.Length || offset > stream.Length - header.Length)
            return false;

        stream.Position = offset;
        stream.ReadExactly(header);
        return header[..4].SequenceEqual("PE\0\0"u8) &&
            BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) == 0x8664;
    }
}
