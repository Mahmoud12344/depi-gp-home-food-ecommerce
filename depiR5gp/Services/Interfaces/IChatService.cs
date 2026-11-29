using depiR5gp.ViewModels.Chat;

namespace depiR5gp.Services.Interfaces;

public interface IChatService
{
    Task<int> StartConversationAsync(int customerUserId, int chefProfileId);
    Task<ChatInboxVM> GetInboxAsync(int userId, int? selectedConversationId);
    Task<IReadOnlyList<ChatMessageVM>> GetMessagesAsync(int conversationId, int userId, bool isAdmin, int? beforeMessageId = null);
    Task<ChatParticipants?> GetParticipantsAsync(int conversationId, int userId);
    Task<bool> ConversationExistsAsync(int conversationId);

    Task<ChatMessageVM> SendMessageAsync(int senderUserId, int conversationId, string? text,
        IReadOnlyList<ChatAttachmentUpload>? attachments = null);
    Task MarkSeenAsync(int userId, int conversationId);
    Task MarkDeliveredForUserAsync(int userId);
    Task<ChatAttachmentFile?> GetAttachmentAsync(int attachmentId, int userId, bool isAdmin);

    // Admin monitoring (read-only)
    Task<AdminConversationListVM> GetAdminConversationsAsync(AdminConversationFilter filter, int page);
    Task<ChatThreadVM?> GetThreadForAdminAsync(int conversationId);

}