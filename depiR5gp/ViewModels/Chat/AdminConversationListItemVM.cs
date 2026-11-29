namespace depiR5gp.ViewModels.Chat
{
    public class AdminConversationListItemVM
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string KitchenName { get; set; } = string.Empty;
        public int MessageCount { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
    }
}
