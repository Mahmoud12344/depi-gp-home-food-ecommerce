using depiR5gp.Services.Interfaces;

namespace depiR5gp.Services.Implementations;

/// Stores chat files OUTSIDE wwwroot so they can only be reached through the authorized endpoint.
/// Path is configurable with "Chat:StoragePath" (env var Chat__StoragePath).
public class LocalChatAttachmentStorage : IChatAttachmentStorage
{
    private readonly string _root;

    public LocalChatAttachmentStorage(IConfiguration configuration, IWebHostEnvironment env)
    {
        string? configured = configuration["Chat:StoragePath"];
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(env.ContentRootPath, "App_Data", "chat-uploads")
            : configured);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Stream content, string extension)
    {
        string storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        string path = Path.Combine(_root, storedName);

        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(file);
        return storedName;
    }

    public Task<Stream?> OpenReadAsync(string storedFileName)
    {
        string path = ResolvePath(storedFileName);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storedFileName)
    {
        string path = ResolvePath(storedFileName);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    // GetFileName blocks path traversal ("../")
    private string ResolvePath(string storedFileName) => Path.Combine(_root, Path.GetFileName(storedFileName));
}