namespace depiR5gp.ViewModels.Chat
{
    public class AdminConversationListVM
    {
        public IReadOnlyList<AdminConversationListItemVM> Items { get; set; } = [];
        public string? Query { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; }
        public int Total { get; set; }
        public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (Total + PageSize - 1) / PageSize);
        public AdminConversationFilter Filter { get; set; } = new();
    }

    public sealed record ChatParticipants(int ConversationId, int CustomerUserId, int ChefUserId)
    {
        public int OtherUserId(int userId) => userId == CustomerUserId ? ChefUserId : CustomerUserId;
    }
}
