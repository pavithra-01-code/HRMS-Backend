using Hrms.Models.Ems;

namespace Hrms.Services.Implementation.Ems;

/// <summary>
/// Screenshot bytes live on disk under App_Data. SQL stores only the relative path.
/// </summary>
public sealed class EmsScreenshotFileStore(IHostEnvironment environment)
{
    public const int MaxBytes = 2_000_000;

    public string Root => Path.Combine(environment.ContentRootPath, "App_Data", "ems-screenshots");

    public async Task SaveAsync(string relativePath, byte[] bytes, CancellationToken cancellationToken)
    {
        if (bytes.Length == 0 || bytes.Length > MaxBytes || ContentTypeOf(bytes) is null)
            throw new InvalidOperationException("Screenshot must be a JPEG or PNG under 2 MB.");
        var full = FullPath(relativePath);
        var directory = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(full, bytes, cancellationToken);
    }

    public EmsScreenshotFile? Open(string relativePath)
    {
        var full = FullPath(relativePath);
        if (!File.Exists(full))
            return null;
        Span<byte> header = stackalloc byte[8];
        using var stream = File.OpenRead(full);
        var read = stream.Read(header);
        var contentType = ContentTypeOf(header[..read]) ?? "application/octet-stream";
        return new EmsScreenshotFile(full, contentType);
    }

    string FullPath(string relativePath)
    {
        var trimmed = (relativePath ?? "").Replace('\\', '/').Trim().TrimStart('/');
        if (trimmed.Length == 0 || trimmed.Contains("..", StringComparison.Ordinal) || trimmed.Contains(':'))
            throw new InvalidOperationException("Screenshot path is not allowed.");
        var root = Path.GetFullPath(Root);
        var full = Path.GetFullPath(Path.Combine(root, trimmed.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Screenshot path is not allowed.");
        return full;
    }

    static string? ContentTypeOf(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";
        if (bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            return "image/png";
        return null;
    }
}
