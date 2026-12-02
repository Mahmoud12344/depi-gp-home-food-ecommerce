namespace depiR5gp.ViewModels.Support
{
    public class SupportMessageVM
    {
        public string AuthorName { get; set; } = string.Empty;
        public string AuthorRole { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool IsInternalNote { get; set; }
        public bool IsMine { get; set; }
    }
}
