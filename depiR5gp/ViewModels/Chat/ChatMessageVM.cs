namespace depiR5gp.ViewModels.Chat
{
    public class ChatMessageVM
    {
        public int Id { get; set; }
        public int ConversationId { get; set; }
        public int SenderUserId { get; set; }
        public string Text { get; set; } = string.Empty;
        public DateTime SentAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? SeenAt { get; set; }
        public string Status { get; set; } = "Sent"; // Sent | Delivered | Seen
        public List<ChatAttachmentVM> Attachments { get; set; } = new();
    }
}
