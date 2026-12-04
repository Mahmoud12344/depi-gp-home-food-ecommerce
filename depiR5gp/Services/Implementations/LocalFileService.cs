using depiR5gp.Options;
using depiR5gp.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace depiR5gp.Services.Implementations;

public class LocalFileService(IWebHostEnvironment env, IOptions<StorageOptions> storageOptions) : IFileService
{
    private const string UploadsRoot = "uploads";
    private const long MaxUploadSizeBytes = 5 * 1024 * 1024; // 5 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".pdf"
    };

    private string ResolveUploadsBasePath() =>
        Path.GetFullPath(storageOptions.Value.ResolveUploadsPath(env));

    private static string WithTrailingSeparator(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

    public async Task<string> SaveAsync(IFormFile file, string folder, string? fileLabel = null)
    {
        if (file is null || file.Length <= 0)
        {
            throw new InvalidOperationException("Uploaded file cannot be empty.");
        }

        if (file.Length > MaxUploadSizeBytes)
        {
            throw new InvalidOperationException("Uploaded file exceeds the 5 MB maximum size limit.");
        }

        string ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException("Only JPG, JPEG, PNG, WEBP, and PDF files are permitted.");
        }

        string safeFolder = folder.Trim().Trim('/', '\\');
        string uploadsBasePath = ResolveUploadsBasePath();
        string uploadsBaseWithSep = WithTrailingSeparator(uploadsBasePath);
        string physicalFolder = Path.GetFullPath(Path.Combine(uploadsBasePath, safeFolder));
        if (!string.Equals(physicalFolder, uploadsBasePath, StringComparison.Ordinal)
            && !physicalFolder.StartsWith(uploadsBaseWithSep, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid upload folder.");
        }

        Directory.CreateDirectory(physicalFolder);

        string label = string.IsNullOrWhiteSpace(fileLabel) ? "" : $"_{fileLabel}";
        string uniqueFileName = $"{Guid.NewGuid()}{label}{ext.ToLowerInvariant()}";
        string filePath = Path.Combine(physicalFolder, uniqueFileName);

        await using var fileStream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(fileStream);

        return $"/{UploadsRoot}/{safeFolder}/{uniqueFileName}";
    }

    public Task DeleteAsync(string? fileUrl)
    {
        if (string.IsNullOrWhiteSpace(fileUrl))
            return Task.CompletedTask;

        string trimmed = fileUrl.Trim().TrimStart('/');
        if (!trimmed.StartsWith(UploadsRoot + "/", StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        string subPath = trimmed[(UploadsRoot.Length + 1)..].Replace('/', Path.DirectorySeparatorChar);
        string uploadsBasePath = ResolveUploadsBasePath();
        string uploadsBaseWithSep = WithTrailingSeparator(uploadsBasePath);
        string fullPath = Path.GetFullPath(Path.Combine(uploadsBasePath, subPath));

        // Safety: only delete files inside the resolved uploads root (never delete app static icons/assets)
        if (fullPath.StartsWith(uploadsBaseWithSep, StringComparison.Ordinal) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
