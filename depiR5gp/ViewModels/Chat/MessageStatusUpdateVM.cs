namespace depiR5gp.ViewModels.Chat
{
    public class MessageStatusUpdateVM
    {
        public int ConversationId { get; set; }
        public int[] MessageIds { get; set; } = [];
        public DateTime At { get; set; }
    }
}