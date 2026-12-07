using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Uce;

internal sealed class CoverLibrary(string directory)
{
    internal const string TitleToken = "$" + "{title}", FileToken = "$" + "{filetitle}",
        SerialToken = "$" + "{serial}", CrcToken = "$" + "{crc}";
    private const int MaxFileSize = 20 * 1024 * 1024;
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".webp"];
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly string LegacyPs2CoverDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PCSX2", "covers");

    internal string DirectoryPath { get; } = directory;

    internal bool HasManaged(LibraryGame game) => File.Exists(ManagedPath(game));

    internal IEnumerable<string> Candidates(LibraryGame game)
    {
        var managed = ManagedPath(game);
        if (File.Exists(managed))
            yield return managed;
        foreach (var file in game.SidecarCovers())
            yield return file;
        foreach (var file in MatchingCovers(game, LegacyPs2CoverDirectory))
            yield return file;
    }

    internal static IEnumerable<string> MatchingCovers(LibraryGame game, string folder)
    {
        if (!Directory.Exists(folder))
            yield break;
        var names = new List<string> { game.FileTitle };
        if (game.Input.Serial is { } serial)
        {
            if (Directory.EnumerateFiles(folder, serial + "_*").Any() &&
                Launch.ReadPs2ExecutableCrc(game.Input) is uint crc)
                names.Add(FormattableString.Invariant($"{serial}_{crc:X8}"));
            names.Add(serial);
        }
        names.Add(game.Title);
        var invalid = Path.GetInvalidFileNameChars();
        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var safe = string.Concat(name.Select(character => invalid.Contains(character) ? '_' : character));
            foreach (var extension in ImageExtensions)
            {
                var path = Path.Combine(folder, safe + extension);
                if (File.Exists(path))
                    yield return path;
            }
        }
    }

    internal Bitmap? Preview(LibraryGame game)
    {
        try
        {
            foreach (var file in Candidates(game))
            {
                try { return Decode(ReadLocal(file)); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
        return null;
    }

    internal bool SetFromFile(LibraryGame game, string file, bool overwrite = true) => Store(game, ReadLocal(file), overwrite);

    internal void Remove(LibraryGame game) => File.Delete(ManagedPath(game));

    internal async Task<bool> DownloadAsync(LibraryGame game, Uri uri, CancellationToken cancellationToken, bool overwrite = true)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxFileSize)
                throw new InvalidDataException("Coperta depășește 20 MB.");
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var bytes = new MemoryStream();
            var buffer = new byte[65536];
            for (int count; (count = await stream.ReadAsync(buffer, deadline.Token)) > 0;)
            {
                if (bytes.Length + count > MaxFileSize)
                    throw new InvalidDataException("Coperta depășește 20 MB.");
                bytes.Write(buffer, 0, count);
            }
            deadline.Token.ThrowIfCancellationRequested();
            return Store(game, bytes.ToArray(), overwrite);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IOException("Serverul nu a trimis coperta în timpul disponibil.");
        }
    }

    internal static Uri? ImageUri(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var address) &&
        address.Scheme is "https" or "http" && address.UserInfo.Length == 0 ? address : null;

    internal static Uri? ExpandTemplate(string template, LibraryGame game)
    {
        if (template.Contains(SerialToken, StringComparison.Ordinal) && game.Input.Serial is null)
            return null;
        if (template.Contains(CrcToken, StringComparison.Ordinal))
        {
            if (Launch.ReadPs2ExecutableCrc(game.Input) is not uint crc)
                return null;
            template = template.Replace(CrcToken, crc.ToString("X8", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
        return ImageUri(template.Replace(TitleToken, Uri.EscapeDataString(game.Title), StringComparison.Ordinal)
            .Replace(FileToken, Uri.EscapeDataString(game.FileTitle), StringComparison.Ordinal)
            .Replace(SerialToken, Uri.EscapeDataString(game.Input.Serial ?? ""), StringComparison.Ordinal));
    }

    private static byte[] ReadLocal(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length is < 12 or > MaxFileSize)
            throw new InvalidDataException("Alege o imagine JPEG, PNG sau WebP de cel mult 20 MB.");
        var data = new byte[(int)file.Length];
        file.ReadExactly(data);
        return data;
    }

    private string ManagedPath(LibraryGame game)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(game.Path)).ToUpperInvariant())));
        return Path.Combine(DirectoryPath, key + ".png");
    }

    private bool Store(LibraryGame game, byte[] bytes, bool overwrite)
    {
        using var image = Decode(bytes);
        Directory.CreateDirectory(DirectoryPath);
        var path = ManagedPath(game);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                image.Save(file, ImageFormat.Png);
            File.Move(temporary, path, overwrite);
            return true;
        }
        catch (IOException) when (!overwrite && File.Exists(path)) { return false; }
        finally { File.Delete(temporary); }
    }

    private static Bitmap Decode(byte[] bytes)
    {
        if (bytes.Length < 12)
            throw new InvalidDataException("Fișierul nu conține o imagine validă.");
        if (bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8))
        {
            using var image = DecodeWebp(bytes);
            return MakeThumbnail(image);
        }
        try
        {
            using var stream = new MemoryStream(bytes);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
            return MakeThumbnail(image);
        }
        catch (Exception error) when (error is ArgumentException or ExternalException or OutOfMemoryException)
        {
            throw new InvalidDataException("Fișierul nu conține o imagine JPEG, PNG sau WebP validă.", error);
        }
    }

    private static Bitmap MakeThumbnail(Image image)
    {
        CheckDimensions(image.Width, image.Height);
        var scale = Math.Min(1d, Math.Min(720d / image.Width, 1080d / image.Height));
        var width = Math.Max(1, (int)Math.Round(image.Width * scale));
        var height = Math.Max(1, (int)Math.Round(image.Height * scale));
        var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        try
        {
            using var graphics = Graphics.FromImage(result);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.DrawImage(image, new Rectangle(0, 0, width, height));
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private static void CheckDimensions(int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 20_000_000)
            throw new InvalidDataException("Coperta are dimensiuni neacceptate.");
    }

    private static Bitmap DecodeWebp(byte[] bytes)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "components", "ui", "libwebp.dll");
        if (!NativeLibrary.TryLoad(path, typeof(CoverLibrary).Assembly,
            DllImportSearchPath.SafeDirectories | DllImportSearchPath.UseDllDirectoryForDependencies, out var library))
            throw new InvalidDataException("Decodorul WebP lipsește. Poți folosi JPEG sau PNG.");
        try
        {
            var info = Marshal.GetDelegateForFunctionPointer<WebpInfo>(NativeLibrary.GetExport(library, "WebPGetInfo"));
            var decode = Marshal.GetDelegateForFunctionPointer<WebpDecode>(NativeLibrary.GetExport(library, "WebPDecodeBGRAInto"));
            if (info(bytes, (nuint)bytes.Length, out var width, out var height) == 0)
                throw new InvalidDataException("Imaginea WebP este invalidă.");
            CheckDimensions(width, height);
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            try
            {
                var pixels = result.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    if (decode(bytes, (nuint)bytes.Length, pixels.Scan0, (nuint)(pixels.Stride * height), pixels.Stride) == 0)
                        throw new InvalidDataException("Imaginea WebP este incompletă.");
                }
                finally { result.UnlockBits(pixels); }
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }
        finally { NativeLibrary.Free(library); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int WebpInfo(byte[] data, nuint size, out int width, out int height);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint WebpDecode(byte[] data, nuint size, nint output, nuint outputSize, int stride);
}
