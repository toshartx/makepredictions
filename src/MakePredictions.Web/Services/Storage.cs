using Microsoft.AspNetCore.Components.Forms;

namespace MakePredictions.Web.Services;

public sealed class StorageOptions
{
    public required string UploadsPath { get; init; }
}

public interface IFileStorage
{
    Task<string> SaveImageAsync(IBrowserFile file, string folder, CancellationToken cancellationToken = default);
    Task DeleteAsync(string? url, CancellationToken cancellationToken = default);
}

public sealed class LocalFileStorage(StorageOptions options, ILogger<LocalFileStorage> logger) : IFileStorage
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp"
    };

    public async Task<string> SaveImageAsync(IBrowserFile file, string folder, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.Name).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException("validation.fileType");

        if (file.Size <= 0 || file.Size > MaxBytes)
            throw new InvalidOperationException("validation.fileSize");

        var segments = folder
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(segment => segment is not "." and not "..")
            .ToArray();
        folder = string.Join('/', segments);
        if (folder.Length == 0) throw new InvalidOperationException("validation.required");
        var directory = Path.Combine(options.UploadsPath, folder);
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(directory, fileName);

        await using var source = file.OpenReadStream(MaxBytes, cancellationToken);
        await using var target = File.Create(fullPath);
        await source.CopyToAsync(target, cancellationToken);

        logger.LogInformation("Saved upload {File} ({Bytes} bytes) to {Path}", fileName, file.Size, fullPath);
        return $"/uploads/{folder}/{fileName}";
    }

    public Task DeleteAsync(string? url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal))
            return Task.CompletedTask;

        var relative = url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(options.UploadsPath, relative));
        var root = Path.GetFullPath(options.UploadsPath);
        if (!fullPath.StartsWith(root, StringComparison.Ordinal))
            return Task.CompletedTask;

        try
        {
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Could not delete upload {Path}", fullPath);
        }

        return Task.CompletedTask;
    }
}
