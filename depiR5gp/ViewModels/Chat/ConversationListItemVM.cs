namespace depiR5gp.ViewModels.Chat
{
    public class ConversationListItemVM
    {
        public int Id { get; set; }
        public int OtherUserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? AvatarUrl { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
        public int UnreadCount { get; set; }
    }
}
