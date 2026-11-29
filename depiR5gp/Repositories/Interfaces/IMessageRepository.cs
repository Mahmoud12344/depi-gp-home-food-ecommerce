using depiR5gp.Models.Messaging;

namespace depiR5gp.Repositories.Interfaces;

public interface IMessageRepository : IGenericRepository<Message>
{
    /// Latest page ascending (oldest first). Pass beforeMessageId to page backwards. No-tracking.
    Task<List<Message>> GetPageAsync(int conversationId, int? beforeMessageId, int take);

    /// Tracked: messages sent by the other party that the recipient has not seen yet.
    Task<List<Message>> GetUnseenForRecipientAsync(int conversationId, int recipientUserId);

    /// Tracked: messages addressed to the user that were never delivered (includes Conversation.ChefProfile).
    Task<List<Message>> GetUndeliveredForRecipientAsync(int recipientUserId);

    Task<MessageAttachment?> GetAttachmentWithConversationAsync(int attachmentId);
}
