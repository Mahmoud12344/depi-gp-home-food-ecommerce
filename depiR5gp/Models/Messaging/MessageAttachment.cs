namespace depiR5gp.Models.Messaging;

public class MessageAttachment
{
    public int Id { get; set; }
    public int MessageId { get; set; }
    public string FileName { get; set; } = string.Empty;        // original name (display only)
    public string StoredFileName { get; set; } = string.Empty;  // guid + extension in storage
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool IsImage { get; set; }

    public virtual Message Message { get; set; } = null!;
}