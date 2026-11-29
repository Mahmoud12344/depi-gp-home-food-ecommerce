using depiR5gp.Models.Messaging;
using depiR5gp.ViewModels.Chat;

namespace depiR5gp.Repositories.Interfaces;

public interface IConversationRepository : IGenericRepository<Conversation>
{
    /// Tracked; includes CustomerUser and ChefProfile.User.
    Task<Conversation?> GetWithParticipantsAsync(int conversationId);
    Task<Conversation?> GetByParticipantsAsync(int customerUserId, int chefProfileId);
    Task<List<ConversationListItemVM>> GetInboxAsync(int userId);
    Task<(IReadOnlyList<AdminConversationListItemVM> Items, int Total)> GetAdminPagedAsync(AdminConversationFilter filter, int page, int pageSize);
}