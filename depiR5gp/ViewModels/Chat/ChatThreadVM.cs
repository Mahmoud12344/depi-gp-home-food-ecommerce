namespace depiR5gp.ViewModels.Chat
{
    public class ChatThreadVM
    {
        public int ConversationId { get; set; }
        public int CurrentUserId { get; set; }
        public int OtherUserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? AvatarUrl { get; set; }
        public bool IsReadOnly { get; set; }
        public bool HasMore { get; set; }
        public Dictionary<int, string> SenderNames { get; set; } = new();
        public List<ChatMessageVM> Messages { get; set; } = new();
    }
}
