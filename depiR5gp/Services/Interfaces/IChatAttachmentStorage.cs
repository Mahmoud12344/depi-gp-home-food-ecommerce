namespace depiR5gp.Services.Interfaces;

public interface IChatAttachmentStorage
{
    /// Saves the stream and returns the stored file name (not a public URL).
    Task<string> SaveAsync(Stream content, string extension);
    Task<Stream?> OpenReadAsync(string storedFileName);
    Task DeleteAsync(string storedFileName);
}