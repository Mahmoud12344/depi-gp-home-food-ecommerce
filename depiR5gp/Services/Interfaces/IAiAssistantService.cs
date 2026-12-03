using depiR5gp.Models.Users;
using depiR5gp.ViewModels;

namespace depiR5gp.Services.Interfaces;

public interface IAiAssistantService
{
    Task<AiAssistantPageVM> GetPageModelAsync(AppUser? user, CancellationToken cancellationToken = default);
    Task<AiAskResponseVM> AskAsync(AppUser? user, AiAskRequestVM request, CancellationToken cancellationToken = default);
    Task<AiAskResponseVM> AskStreamAsync(
        AppUser? user,
        AiAskRequestVM request,
        Func<AiStreamEvent, Task> onEvent,
        CancellationToken cancellationToken = default);
    Task<int?> StartNewConversationAsync(AppUser user, CancellationToken cancellationToken = default);
    Task<List<AiConversationSummaryVM>> GetRecentConversationsAsync(AppUser user, CancellationToken cancellationToken = default);
    Task<List<AiChatTurnVM>?> GetConversationMessagesAsync(AppUser user, int conversationId, CancellationToken cancellationToken = default);
    Task<bool> DeleteConversationAsync(AppUser user, int conversationId, CancellationToken cancellationToken = default);
}
