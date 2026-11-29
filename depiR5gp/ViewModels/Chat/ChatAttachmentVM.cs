namespace depiR5gp.ViewModels.Chat
{
    public class ChatAttachmentVM
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public bool IsImage { get; set; }
        public string Url { get; set; } = string.Empty;
    }
}
