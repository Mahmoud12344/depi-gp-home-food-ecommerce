namespace depiR5gp.ViewModels.Chat
{
    public class ChatInboxVM
    {
        public int CurrentUserId { get; set; }
        public List<ConversationListItemVM> Conversations { get; set; } = new();
        public ChatThreadVM? SelectedThread { get; set; }
    }
}
