namespace depiR5gp.Services.Interfaces;

/// Business-rule violation that is safe to show to the user.
public sealed class ChatException(string message) : Exception(message);

public sealed record ChatAttachmentUpload(Stream Content, string FileName, long Length);

public sealed record ChatAttachmentFile(Stream Content, string FileName, string ContentType, bool IsImage);