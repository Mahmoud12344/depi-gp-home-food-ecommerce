using depiR5gp.Models.Users;
using depiR5gp.ViewModels;

namespace depiR5gp.Services.Interfaces;

public interface IAiAssistantService
{
    Task<AiAssistantPageVM> GetPageModelAsync(AppUser? user, CancellationToken cancellationToken = default);
    Task<AiAskResponseVM> AskAsync(AppUser? user, AiAskRequestVM request, CancellationToken cancellationToken = default);
    Task<int?> StartNewConversationAsync(AppUser user, CancellationToken cancellationToken = default);
}
